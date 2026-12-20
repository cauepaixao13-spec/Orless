using Orless.Api.Domain;
using Orless.Api.Risk;

namespace Orless.Tests;

public class RiskEngineTests
{
    private const string Salt = "conta-teste";
    private static readonly DateTime Start = new(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc);

    private static List<Tx> NormalHistory()
    {
        var list = new List<Tx>();
        for (var i = 0; i < 30; i++)
            list.Add(new Tx(Start.AddDays(i).AddHours(10 + i % 8), $"LOJA {i % 5}", -(20 + (i * 7) % 80)));
        return list;
    }

    private static Tx T(DateTime when, string description, decimal amount) => new(when, description, amount);
    private static DateTime Day(int offset, int hour, int minute = 0) => Start.AddDays(offset).AddHours(hour).AddMinutes(minute);
    private static IReadOnlyList<RiskFinding> Run(List<Tx> data, IReadOnlySet<string>? trusted = null) =>
        RiskEngine.AnalyzeHistorical(data, Salt, trusted);

    [Fact]
    public void Normal_history_generates_no_alerts() => Assert.Empty(Run(NormalHistory()));

    [Fact]
    public void Very_high_value_at_night_in_new_merchant_is_high_risk_suspicion()
    {
        var data = NormalHistory();
        data.Add(T(Day(31, 3, 10), "ELETRONICOS GLOBAL SHOP", -3000m));

        var finding = Assert.Single(Run(data));

        Assert.Equal(100, finding.Score);
        Assert.Equal(RiskLevel.High, finding.Level);
        Assert.Equal(AlertClass.Suspicion, finding.Classification);
        Assert.Contains(finding.Reasons, r => r.RuleCode == RuleCodes.ValorAtipico);
        Assert.Contains(finding.Reasons, r => r.RuleCode == RuleCodes.HorarioIncomum);
        Assert.Contains(finding.Reasons, r => r.RuleCode == RuleCodes.NovoEstabelecimento);
    }

    [Fact]
    public void Moderate_value_at_known_merchant_is_medium_anomaly()
    {
        var data = NormalHistory();
        data.Add(T(Day(31, 14), "LOJA 1", -700m));

        var finding = Assert.Single(Run(data));

        Assert.Equal(45, finding.Score);
        Assert.Equal(RiskLevel.Medium, finding.Level);
        Assert.Equal(AlertClass.Anomaly, finding.Classification);
    }

    [Fact]
    public void Burst_of_tiny_charges_becomes_one_card_testing_alert()
    {
        var data = NormalHistory();
        foreach (var minute in new[] { 10, 11, 13, 14, 16 }) data.Add(T(Day(31, 23, minute), "PAYSVC TESTE", -1m));

        var finding = Assert.Single(Run(data));

        Assert.Equal(5, finding.RelatedCount);
        Assert.Equal(75, finding.Score);
        Assert.Contains(finding.Reasons, r => r.RuleCode == RuleCodes.Rajada);
        Assert.Contains(finding.Reasons, r => r.RuleCode == RuleCodes.TesteDeCartao);
    }

    [Fact]
    public void Repeated_charge_flags_second_occurrence_with_repeat_reason()
    {
        var data = NormalHistory();
        data.Add(T(Day(31, 15, 0), "JOALHERIA CENTRO", -600m));
        data.Add(T(Day(31, 15, 10), "JOALHERIA CENTRO", -600m));

        var findings = Run(data);

        Assert.Equal(2, findings.Count);
        var second = findings.Single(f => f.OccurredAt == Day(31, 15, 10));
        var first = findings.Single(f => f.OccurredAt == Day(31, 15, 0));
        Assert.Contains(second.Reasons, r => r.RuleCode == RuleCodes.CobrancaRepetida);
        Assert.DoesNotContain(first.Reasons, r => r.RuleCode == RuleCodes.CobrancaRepetida);
        Assert.Contains(first.Reasons, r => r.RuleCode == RuleCodes.NovoEstabelecimento);
        Assert.DoesNotContain(second.Reasons, r => r.RuleCode == RuleCodes.NovoEstabelecimento);
    }

    [Fact]
    public void Transfer_to_new_destination_is_flagged_without_double_counting_new_merchant()
    {
        var data = NormalHistory();
        data.Add(T(Day(31, 14, 20), "PIX ENVIADO CARLOS M LIMA", -1800m));

        var finding = Assert.Single(Run(data));

        Assert.Equal(90, finding.Score);
        Assert.Contains(finding.Reasons, r => r.RuleCode == RuleCodes.TransferenciaNovoDestino);
        Assert.DoesNotContain(finding.Reasons, r => r.RuleCode == RuleCodes.NovoEstabelecimento);
    }

    [Fact]
    public void Transfer_to_known_recipient_is_not_treated_as_new_destination()
    {
        var data = NormalHistory();
        for (var i = 0; i < 3; i++) data.Add(T(Day(20 + i, 11), "PIX ENVIADO MARIA SOUZA", -100m));
        data.Add(T(Day(31, 11), "PIX ENVIADO MARIA SOUZA", -600m));

        var finding = Assert.Single(Run(data));

        Assert.DoesNotContain(finding.Reasons, r => r.RuleCode == RuleCodes.TransferenciaNovoDestino);
        Assert.Contains(finding.Reasons, r => r.RuleCode == RuleCodes.ValorAtipico);
    }

    [Fact]
    public void Recurring_charge_with_a_big_price_jump_is_flagged()
    {
        var data = NormalHistory();
        for (var m = 0; m < 3; m++) data.Add(T(Day(2 + m * 10, 9), "NETFLIX.COM", -39.90m));
        data.Add(T(Day(33, 9), "NETFLIX.COM", -189.90m));

        var finding = Assert.Single(Run(data));

        Assert.Equal(45, finding.Score);
        Assert.Contains(finding.Reasons, r => r.RuleCode == RuleCodes.ReajusteRecorrente);
    }

    [Fact]
    public void Recurring_charge_with_a_small_change_is_not_flagged()
    {
        var data = NormalHistory();
        for (var m = 0; m < 3; m++) data.Add(T(Day(2 + m * 10, 9), "NETFLIX.COM", -39.90m));
        data.Add(T(Day(33, 9), "NETFLIX.COM", -42.90m));

        Assert.Empty(Run(data));
    }

    [Fact]
    public void Tiny_repeated_amounts_are_not_mistaken_for_a_price_change()
    {
        var data = NormalHistory();
        data.Add(T(Day(31, 10, 0), "APP ASSINATURA", -1m));
        data.Add(T(Day(32, 10, 0), "APP ASSINATURA", -1m));
        data.Add(T(Day(33, 10, 0), "APP ASSINATURA", -2m));

        Assert.Empty(Run(data));
    }

    [Fact]
    public void Trusted_merchant_lowers_the_score_and_explains_why()
    {
        var data = NormalHistory();
        data.Add(T(Day(31, 3, 10), "ELETRONICOS GLOBAL SHOP", -3000m));
        var trusted = new HashSet<string> { MerchantKey.Hash(MerchantKey.Normalize("ELETRONICOS GLOBAL SHOP"), Salt) };

        // 55 (valor) + 20 (horário) - 40 (reconhecido) = 35, abaixo do limiar de alerta
        Assert.Empty(Run(data, trusted));
    }

    [Fact]
    public void Trusted_merchant_does_not_hide_a_very_strong_signal()
    {
        var data = NormalHistory();
        data.Add(T(Day(31, 3, 10), "ELETRONICOS GLOBAL SHOP", -3000m));
        for (var i = 0; i < 3; i++) data.Add(T(Day(31, 3, 20 + i), "ELETRONICOS GLOBAL SHOP", -3000m));
        var trusted = new HashSet<string> { MerchantKey.Hash(MerchantKey.Normalize("ELETRONICOS GLOBAL SHOP"), Salt) };

        var findings = Run(data, trusted);

        Assert.NotEmpty(findings);
        Assert.Contains(findings.SelectMany(f => f.Reasons), r => r.RuleCode == RuleCodes.EstabelecimentoReconhecido);
    }

    [Fact]
    public void Too_little_history_skips_statistical_and_novelty_rules()
    {
        var data = new List<Tx>();
        for (var i = 0; i < 5; i++) data.Add(T(Day(i, 12), "LOJA", -30m));
        data.Add(T(Day(6, 3), "COMPRA GRANDE", -5000m));

        Assert.Empty(Run(data));
    }

    [Fact]
    public void Credits_are_ignored()
    {
        var data = NormalHistory();
        data.Add(T(Day(31, 3), "SALARIO", 9000m));
        Assert.Empty(Run(data));
    }

    [Fact]
    public void International_hint_alone_does_not_create_an_alert()
    {
        var data = NormalHistory();
        data.Add(T(Day(31, 14), "LOJA ONLINE INTL USD", -150m));
        Assert.Empty(Run(data));
    }

    [Fact]
    public void Findings_are_ordered_by_score_descending_and_never_claim_confirmed_fraud()
    {
        var data = NormalHistory();
        data.Add(T(Day(31, 14), "LOJA 1", -700m));
        data.Add(T(Day(32, 3, 10), "ELETRONICOS GLOBAL SHOP", -3000m));

        var findings = Run(data);

        Assert.Equal(findings.OrderByDescending(f => f.Score).Select(f => f.Score).ToList(), findings.Select(f => f.Score).ToList());
        Assert.All(findings, f => Assert.Contains("não uma confirmação de fraude", f.Explanation.Replace("não é uma", "não uma")));
    }

    [Fact]
    public void Analysis_is_deterministic_and_fingerprints_are_stable()
    {
        var data = NormalHistory();
        data.Add(T(Day(31, 3, 10), "ELETRONICOS", -3000m));

        var a = Run(data).Select(f => (f.Fingerprint, f.Score)).ToList();
        var b = Run(data).Select(f => (f.Fingerprint, f.Score)).ToList();

        Assert.Equal(a, b);
        Assert.Equal(64, a[0].Fingerprint.Length);
    }

    [Fact]
    public void Incremental_mode_uses_the_stored_profile_instead_of_the_batch()
    {
        var history = BehaviorProfile.FromBatch(NormalHistory(), Salt);
        var batch = new List<Tx> { T(Day(40, 3, 10), "ELETRONICOS GLOBAL SHOP", -3000m) };

        var findings = RiskEngine.Analyze(batch, history, history, new HashSet<string>(), Salt);

        var finding = Assert.Single(findings);
        Assert.Equal(100, finding.Score);
    }
}
