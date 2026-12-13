using System.Globalization;
using System.Text.RegularExpressions;
using Orless.Api.Domain;

namespace Orless.Api.Risk;

public record TxInput(Guid Id, DateTime OccurredAt, string Description, decimal Amount);

public record RiskReason(string RuleCode, int Points, string Message);

public record RiskFinding(
    Guid TransactionId, int Score, RiskLevel Level, string Title, int RelatedCount, IReadOnlyList<RiskReason> Reasons);

public static class RuleCodes
{
    public const string ValorAtipico = "VALOR_ATIPICO";
    public const string HorarioIncomum = "HORARIO_INCOMUM";
    public const string Rajada = "RAJADA";
    public const string TesteDeCartao = "TESTE_DE_CARTAO";
    public const string CobrancaRepetida = "COBRANCA_REPETIDA";
    public const string PossivelInternacional = "POSSIVEL_INTERNACIONAL";
}

/// <summary>
/// Motor de regras determinísticas. Analisa apenas SAÍDAS (valor negativo).
/// Cada regra soma pontos; a pontuação é limitada a 100. Só vira alerta a partir de <see cref="AlertThreshold"/>.
/// A pontuação indica um indício a ser verificado, nunca uma confirmação de fraude.
/// </summary>
public static class RiskAnalyzer
{
    public const int AlertThreshold = 40;
    public const int HighThreshold = 70;

    /// <summary>Mínimo de saídas para as regras que dependem do histórico (evita falso positivo com pouco dado).</summary>
    public const int MinHistory = 10;

    private const decimal MinAtypicalAmount = 500m;
    private const decimal TinyAmount = 5m;
    private const int BurstMinSize = 4;
    private static readonly TimeSpan BurstGap = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan RepeatWindow = TimeSpan.FromMinutes(30);

    private static readonly Regex InternationalHint = new(
        @"\b(INTL|INTERNACIONAL|INTERNATIONAL|USD|EUR|GBP)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static IReadOnlyList<RiskFinding> Analyze(IReadOnlyList<TxInput> transactions)
    {
        var debits = transactions
            .Where(t => t.Amount < 0)
            .OrderBy(t => t.OccurredAt).ThenBy(t => t.Id)
            .ToList();
        if (debits.Count == 0) return [];

        var hasHistory = debits.Count >= MinHistory;

        var sortedAmounts = debits.Select(t => -t.Amount).OrderBy(a => a).ToList();
        var q1 = Percentile(sortedAmounts, 0.25m);
        var q3 = Percentile(sortedAmounts, 0.75m);
        var atypicalLimit = Math.Max(q3 + 3m * (q3 - q1), MinAtypicalAmount);

        var nightShare = (decimal)debits.Count(t => IsNight(t.OccurredAt)) / debits.Count;
        var internationalShare = (decimal)debits.Count(t => IsInternational(t.Description)) / debits.Count;

        var reasons = new Dictionary<Guid, List<RiskReason>>();
        var relatedCount = new Dictionary<Guid, int>();
        var burstTitle = new Dictionary<Guid, string>();
        var inBurst = new HashSet<Guid>();

        void Add(Guid id, RiskReason reason)
        {
            if (!reasons.TryGetValue(id, out var list))
            {
                list = new List<RiskReason>();
                reasons[id] = list;
            }
            list.Add(reason);
        }

        // Regra: rajada de saídas em poucos minutos (um único alerta, ancorado na primeira transação).
        foreach (var cluster in Clusters(debits, BurstGap))
        {
            if (cluster.Count < BurstMinSize) continue;

            var first = cluster[0];
            var minutes = Math.Max(1, (int)Math.Ceiling((cluster[^1].OccurredAt - first.OccurredAt).TotalMinutes));
            var total = cluster.Sum(t => -t.Amount);

            Add(first.Id, new RiskReason(RuleCodes.Rajada, 40,
                $"{cluster.Count} compras em {minutes} min ({Brl(total)} no total), em sequência muito curta."));
            relatedCount[first.Id] = cluster.Count;
            burstTitle[first.Id] = $"Rajada de {cluster.Count} compras em {minutes} min";

            var tiny = cluster.Count(t => -t.Amount <= TinyAmount);
            if (tiny >= 3)
                Add(first.Id, new RiskReason(RuleCodes.TesteDeCartao, 35,
                    $"{tiny} das compras têm valor muito baixo (até {Brl(TinyAmount)}), padrão compatível com teste de cartão."));

            foreach (var t in cluster) inBurst.Add(t.Id);
        }

        var lastSeen = new Dictionary<(string, decimal), DateTime>();

        foreach (var t in debits)
        {
            var amount = -t.Amount;

            // Regra: valor muito acima do padrão da conta (quartis; piso de R$ 500).
            if (hasHistory && amount > atypicalLimit)
            {
                var points = amount > 2m * atypicalLimit ? 55 : 45;
                Add(t.Id, new RiskReason(RuleCodes.ValorAtipico, points,
                    $"Valor de {Brl(amount)} bem acima do padrão desta conta (limite calculado: {Brl(atypicalLimit)})."));
            }

            // Regra: horário raro no histórico (madrugada, 0h–5h).
            if (hasHistory && IsNight(t.OccurredAt) && nightShare < 0.10m && amount >= 100m)
                Add(t.Id, new RiskReason(RuleCodes.HorarioIncomum, 20,
                    $"Compra de {Brl(amount)} às {t.OccurredAt.ToString("HH:mm", CultureInfo.InvariantCulture)}; apenas {Pct(nightShare)} das suas saídas ocorrem de madrugada."));

            // Regra: mesma cobrança repetida em até 30 min (fora de rajadas).
            var key = (t.Description.Trim().ToUpperInvariant(), t.Amount);
            if (!inBurst.Contains(t.Id) && amount >= 20m &&
                lastSeen.TryGetValue(key, out var previous) && t.OccurredAt - previous <= RepeatWindow)
            {
                var gap = Math.Max(1, (int)Math.Round((t.OccurredAt - previous).TotalMinutes));
                Add(t.Id, new RiskReason(RuleCodes.CobrancaRepetida, 30,
                    $"Mesma cobrança ({Brl(amount)} em \"{t.Description}\") repetida {gap} min depois da anterior."));
            }
            lastSeen[key] = t.OccurredAt;

            // Regra: descrição sugere transação internacional, rara no histórico.
            if (hasHistory && IsInternational(t.Description) && amount >= 100m && internationalShare < 0.10m)
                Add(t.Id, new RiskReason(RuleCodes.PossivelInternacional, 15,
                    $"A descrição sugere transação internacional, rara no histórico ({Pct(internationalShare)} das saídas)."));
        }

        var findings = new List<RiskFinding>();
        foreach (var (id, list) in reasons)
        {
            var score = Math.Min(100, list.Sum(r => r.Points));
            if (score < AlertThreshold) continue;

            var level = score >= HighThreshold ? RiskLevel.High : RiskLevel.Medium;
            var title = burstTitle.TryGetValue(id, out var bt)
                ? bt
                : TitleFor(list.OrderByDescending(r => r.Points).First().RuleCode);

            findings.Add(new RiskFinding(id, score, level, title, relatedCount.GetValueOrDefault(id, 1), list));
        }

        return findings.OrderByDescending(f => f.Score).ThenBy(f => f.TransactionId).ToList();
    }

    private static IEnumerable<List<TxInput>> Clusters(List<TxInput> sorted, TimeSpan maxGap)
    {
        var current = new List<TxInput>();
        foreach (var t in sorted)
        {
            if (current.Count > 0 && t.OccurredAt - current[^1].OccurredAt > maxGap)
            {
                yield return current;
                current = new List<TxInput>();
            }
            current.Add(t);
        }
        if (current.Count > 0) yield return current;
    }

    private static bool IsNight(DateTime value) => value.Hour < 5;

    private static bool IsInternational(string description) => InternationalHint.IsMatch(description);

    /// <summary>Percentil com interpolação linear (p entre 0 e 1) sobre lista já ordenada.</summary>
    private static decimal Percentile(IReadOnlyList<decimal> sorted, decimal p)
    {
        var position = p * (sorted.Count - 1);
        var lower = (int)Math.Floor(position);
        var upper = Math.Min(lower + 1, sorted.Count - 1);
        return sorted[lower] + (sorted[upper] - sorted[lower]) * (position - lower);
    }

    private static string TitleFor(string ruleCode) => ruleCode switch
    {
        RuleCodes.ValorAtipico => "Valor muito acima do seu padrão",
        RuleCodes.HorarioIncomum => "Compra em horário incomum",
        RuleCodes.CobrancaRepetida => "Cobrança repetida em poucos minutos",
        RuleCodes.PossivelInternacional => "Possível transação internacional",
        RuleCodes.Rajada => "Sequência de compras em poucos minutos",
        RuleCodes.TesteDeCartao => "Possível teste de cartão",
        _ => "Movimentação fora do padrão"
    };

    private static string Brl(decimal value)
    {
        var s = value.ToString("#,##0.00", CultureInfo.InvariantCulture); // 1,234.50
        return "R$ " + s.Replace(',', '#').Replace('.', ',').Replace('#', '.');
    }

    private static string Pct(decimal share) =>
        (share * 100m).ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',') + "%";
}
