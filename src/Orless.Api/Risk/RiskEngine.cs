using System.Globalization;
using Orless.Api.Domain;

namespace Orless.Api.Risk;

/// <summary>
/// Motor de risco explicável (regras determinísticas). Analisa apenas SAÍDAS.
/// Cada regra soma pontos (limitados a 100); a partir de <see cref="AlertThreshold"/> há alerta.
/// O resultado é um INDÍCIO a verificar: o motor nunca declara fraude confirmada.
/// A arquitetura recebe o perfil agregado por parâmetro, o que permite trocar ou complementar por um modelo
/// estatístico/ML no futuro sem alterar o restante do sistema.
/// </summary>
public static class RiskEngine
{
    public const int AlertThreshold = 40;
    public const int HighThreshold = 70;
    public const int MinHistory = 10;

    private const decimal MinAtypicalAmount = 500m;
    private const decimal TinyAmount = 5m;
    private const decimal NewMerchantMin = 300m;
    private const decimal NewTransferMin = 500m;
    private const decimal RecurringChange = 0.30m;
    private const decimal RecurringMin = 10m;
    private const int BurstMinSize = 4;
    private static readonly TimeSpan BurstGap = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan RepeatWindow = TimeSpan.FromMinutes(30);

    private sealed record Item(Tx Tx, string Key, string Hash, decimal Amount);

    public const string Disclaimer = "Isto é um indício a verificar, não uma confirmação de fraude.";

    /// <summary>Modo histórico (arquivo ou primeira sincronização): o próprio lote serve de base estatística.</summary>
    public static IReadOnlyList<RiskFinding> AnalyzeHistorical(IReadOnlyList<Tx> batch, string salt, IReadOnlySet<string>? trusted = null) =>
        Analyze(batch, BehaviorProfile.FromBatch(batch, salt), null, trusted ?? new HashSet<string>(), salt);

    /// <param name="stats">Base estatística (quantis, horários, internacional).</param>
    /// <param name="history">Perfil persistido, usado para estabelecimentos já conhecidos e cobranças recorrentes; null = sem histórico.</param>
    /// <param name="trusted">Hashes de estabelecimentos que o usuário já reconheceu.</param>
    public static IReadOnlyList<RiskFinding> Analyze(
        IReadOnlyList<Tx> batch, BehaviorProfile stats, BehaviorProfile? history, IReadOnlySet<string> trusted, string salt)
    {
        var items = batch
            .Where(t => t.Amount < 0)
            .OrderBy(t => t.OccurredAt).ThenBy(t => t.Description, StringComparer.Ordinal).ThenBy(t => t.Amount)
            .Select(t =>
            {
                var key = MerchantKey.Normalize(t.Description);
                return new Item(t, key, MerchantKey.Hash(key, salt), -t.Amount);
            })
            .ToList();
        if (items.Count == 0) return [];

        var hasStats = stats.DebitCount >= MinHistory;
        var q1 = stats.Quantile(0.25);
        var q3 = stats.Quantile(0.75);
        var atypicalLimit = Math.Max(q3 + 3m * (q3 - q1), MinAtypicalAmount);
        var nightShare = stats.NightShare;
        var internationalShare = stats.InternationalShare;

        var known = new HashSet<string>(history?.KnownMerchants ?? new HashSet<string>());
        var recurring = new Dictionary<string, RecurringInfo>();
        // O que já foi absorvido pelo perfil é reavaliado só com o próprio lote: comparar uma cobrança antiga com o valor
        // atual da assinatura geraria alertas falsos ao reimportar um extrato.
        var replayed = new Dictionary<string, RecurringInfo>();
        if (history is not null)
            foreach (var kv in history.Recurring)
                recurring[kv.Key] = new RecurringInfo { LastAmount = kv.Value.LastAmount, SameAmountCount = kv.Value.SameAmountCount, AmountToken = kv.Value.AmountToken };
        var priorDebits = history?.DebitCount ?? 0;

        var reasons = new List<RiskReason>?[items.Count];
        var related = new int[items.Count];
        var burstTitle = new string?[items.Count];
        var inBurst = new bool[items.Count];

        void Add(int index, string code, int points, string message)
        {
            reasons[index] ??= new List<RiskReason>();
            reasons[index]!.Add(new RiskReason(code, points, message));
        }

        // Rajada: sequência curta de saídas, um único alerta ancorado na primeira.
        // Itens sem horário ficam de fora: todos cairiam à meia-noite e pareceriam uma sequência.
        var timed = Enumerable.Range(0, items.Count).Where(i => items[i].Tx.HasTime).ToList();
        var first = 0;
        for (var i = 1; i <= timed.Count; i++)
        {
            if (i < timed.Count && items[timed[i]].Tx.OccurredAt - items[timed[i - 1]].Tx.OccurredAt <= BurstGap) continue;

            var burst = timed.GetRange(first, i - first);
            var size = burst.Count;
            if (size >= BurstMinSize)
            {
                var start = burst[0];
                var minutes = Math.Max(1, (int)Math.Ceiling((items[burst[^1]].Tx.OccurredAt - items[start].Tx.OccurredAt).TotalMinutes));
                var total = burst.Sum(k => items[k].Amount);
                Add(start, RuleCodes.Rajada, 40,
                    $"{size} compras em {minutes} min ({Brl(total)} no total), em sequência muito curta.");
                related[start] = size;
                burstTitle[start] = $"Rajada de {size} compras em {minutes} min";

                var tiny = burst.Count(k => items[k].Amount <= TinyAmount);
                if (tiny >= 3)
                    Add(start, RuleCodes.TesteDeCartao, 35,
                        $"{tiny} das compras têm valor muito baixo (até {Brl(TinyAmount)}), padrão compatível com teste de cartão.");
                foreach (var k in burst) inBurst[k] = true;
            }
            first = i;
        }

        var lastSeen = new Dictionary<(string, decimal), DateTime>();
        for (var i = 0; i < items.Count; i++)
        {
            var it = items[i];
            var isTrusted = trusted.Contains(it.Hash);
            var enough = priorDebits >= MinHistory;

            if (hasStats && it.Amount > atypicalLimit)
                Add(i, RuleCodes.ValorAtipico, it.Amount > 2m * atypicalLimit ? 55 : 45,
                    $"Valor de {Brl(it.Amount)} bem acima do padrão desta conta (limite calculado: {Brl(atypicalLimit)}).");

            if (it.Tx.HasTime && stats.TimedDebits >= MinHistory && it.Tx.OccurredAt.Hour < 5 && nightShare < 0.10m && it.Amount >= 100m)
                Add(i, RuleCodes.HorarioIncomum, 20,
                    $"Compra de {Brl(it.Amount)} às {it.Tx.OccurredAt.ToString("HH:mm", CultureInfo.InvariantCulture)}; apenas {Pct(nightShare)} das saídas ocorrem de madrugada.");

            var repeatKey = (it.Key, it.Tx.Amount);
            if (it.Tx.HasTime && !inBurst[i] && it.Amount >= 20m && lastSeen.TryGetValue(repeatKey, out var previous) && it.Tx.OccurredAt - previous <= RepeatWindow)
            {
                var gap = Math.Max(1, (int)Math.Round((it.Tx.OccurredAt - previous).TotalMinutes));
                Add(i, RuleCodes.CobrancaRepetida, 30,
                    $"Mesma cobrança ({Brl(it.Amount)} em \"{it.Tx.Description}\") repetida {gap} min depois da anterior.");
            }
            if (it.Tx.HasTime) lastSeen[repeatKey] = it.Tx.OccurredAt;

            if (hasStats && MerchantKey.IsInternationalHint(it.Tx.Description) && it.Amount >= 100m && internationalShare < 0.10m)
                Add(i, RuleCodes.PossivelInternacional, 15,
                    $"A descrição sugere transação internacional, rara no histórico ({Pct(internationalShare)} das saídas).");

            var isTransfer = MerchantKey.IsTransferLike(it.Key);
            if (enough && !isTrusted && !known.Contains(it.Hash))
            {
                if (isTransfer && it.Amount >= NewTransferMin)
                    Add(i, RuleCodes.TransferenciaNovoDestino, 35,
                        $"Transferência de {Brl(it.Amount)} para um destino que não aparece no histórico monitorado.");
                else if (!isTransfer && it.Amount >= NewMerchantMin && it.Amount > q3)
                    Add(i, RuleCodes.NovoEstabelecimento, 30,
                        $"Primeira compra neste estabelecimento ({Brl(it.Amount)}), acima do seu valor típico.");
            }

            var charges = history?.Watermark is { } watermark && it.Tx.OccurredAt <= watermark ? replayed : recurring;
            if (!inBurst[i] && it.Amount >= RecurringMin && charges.TryGetValue(it.Hash, out var info) && info.SameAmountCount >= 2 && info.LastAmount >= RecurringMin &&
                Math.Abs(it.Amount - info.LastAmount) / info.LastAmount >= RecurringChange)
                Add(i, RuleCodes.ReajusteRecorrente, 45,
                    $"Cobrança recorrente com valor diferente do habitual: {Brl(it.Amount)} em vez de {Brl(info.LastAmount)}.");

            known.Add(it.Hash);
            BehaviorProfile.UpdateRecurring(charges, it.Hash, it.Amount, BehaviorProfile.MaxRecurring, salt);
            priorDebits++;
        }

        // Aprendizado com feedback: estabelecimento reconhecido pelo usuário reduz o risco (explicado, nunca silencioso).
        for (var i = 0; i < items.Count; i++)
            if (reasons[i] is { Count: > 0 } list && list.Sum(r => r.Points) > 0 && trusted.Contains(items[i].Hash))
                Add(i, RuleCodes.EstabelecimentoReconhecido, -40, "Você já reconheceu este estabelecimento antes, o que reduz o risco.");

        var occurrences = new Dictionary<string, int>();
        var findings = new List<RiskFinding>();
        for (var i = 0; i < items.Count; i++)
        {
            var it = items[i];
            var baseKey = string.Join('|', it.Tx.OccurredAt.ToString("O", CultureInfo.InvariantCulture), it.Key, it.Tx.Amount.ToString(CultureInfo.InvariantCulture));
            occurrences[baseKey] = occurrences.TryGetValue(baseKey, out var n) ? n + 1 : 1;

            if (reasons[i] is not { Count: > 0 } list) continue;
            var score = Math.Clamp(list.Sum(r => r.Points), 0, 100);
            if (score < AlertThreshold) continue;

            var top = list.Where(r => r.Points > 0).OrderByDescending(r => r.Points).ToList();
            var title = burstTitle[i] ?? TitleFor(top[0].RuleCode);
            var explanation = BuildExplanation(title, top);
            var label = it.Tx.Description.Length > 80 ? it.Tx.Description[..80] : it.Tx.Description;

            findings.Add(new RiskFinding(
                MerchantKey.Hash($"{baseKey}|{occurrences[baseKey]}", salt), it.Tx.OccurredAt, label, it.Hash, it.Tx.Amount,
                score, score >= HighThreshold ? RiskLevel.High : RiskLevel.Medium,
                score >= HighThreshold ? AlertClass.Suspicion : AlertClass.Anomaly,
                title, explanation, Math.Max(related[i], 1), list));
        }

        return findings.OrderByDescending(f => f.Score).ThenBy(f => f.OccurredAt).ThenBy(f => f.Fingerprint, StringComparer.Ordinal).ToList();
    }

    private static string BuildExplanation(string title, List<RiskReason> top)
    {
        var factors = string.Join(" ", top.Take(3).Select(r => r.Message));
        var text = $"{title}. Fatores principais: {factors} {Disclaimer}";
        return text.Length > 780 ? text[..780] : text;
    }

    private static string TitleFor(string ruleCode) => ruleCode switch
    {
        RuleCodes.ValorAtipico => "Valor muito acima do seu padrão",
        RuleCodes.HorarioIncomum => "Compra em horário incomum",
        RuleCodes.CobrancaRepetida => "Cobrança repetida em poucos minutos",
        RuleCodes.PossivelInternacional => "Possível transação internacional",
        RuleCodes.Rajada => "Sequência de compras em poucos minutos",
        RuleCodes.TesteDeCartao => "Possível teste de cartão",
        RuleCodes.NovoEstabelecimento => "Compra de valor alto em estabelecimento novo",
        RuleCodes.TransferenciaNovoDestino => "Transferência para destino novo",
        RuleCodes.ReajusteRecorrente => "Cobrança recorrente com valor incomum",
        _ => "Movimentação fora do padrão"
    };

    private static string Brl(decimal value)
    {
        var s = value.ToString("#,##0.00", CultureInfo.InvariantCulture);
        return "R$ " + s.Replace(',', '#').Replace('.', ',').Replace('#', '.');
    }

    private static string Pct(decimal share) =>
        (share * 100m).ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',') + "%";
}
