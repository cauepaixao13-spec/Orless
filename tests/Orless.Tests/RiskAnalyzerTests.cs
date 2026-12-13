using Orless.Api.Domain;
using Orless.Api.Risk;

namespace Orless.Tests;

public class RiskAnalyzerTests
{
    private static readonly DateTime Start = new(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>30 saídas diurnas, de R$ 20 a R$ 99, uma por dia, sem repetições.</summary>
    private static List<TxInput> NormalHistory()
    {
        var list = new List<TxInput>();
        for (var i = 0; i < 30; i++)
        {
            var when = Start.AddDays(i).AddHours(10 + i % 8);
            list.Add(new TxInput(Guid.NewGuid(), when, $"LOJA {i % 5}", -(20 + (i * 7) % 80)));
        }
        return list;
    }

    private static TxInput Tx(DateTime when, string description, decimal amount) =>
        new(Guid.NewGuid(), when, description, amount);

    private static DateTime Day(int offset, int hour, int minute = 0) =>
        Start.AddDays(offset).AddHours(hour).AddMinutes(minute);

    [Fact]
    public void Normal_history_generates_no_alerts()
    {
        Assert.Empty(RiskAnalyzer.Analyze(NormalHistory()));
    }

    [Fact]
    public void Very_high_value_at_night_is_high_risk_with_both_reasons()
    {
        var data = NormalHistory();
        var big = Tx(Day(31, 3, 10), "ELETRONICOS GLOBAL SHOP", -3000m);
        data.Add(big);

        var finding = Assert.Single(RiskAnalyzer.Analyze(data));

        Assert.Equal(big.Id, finding.TransactionId);
        Assert.Equal(75, finding.Score);
        Assert.Equal(RiskLevel.High, finding.Level);
        Assert.Contains(finding.Reasons, r => r.RuleCode == RuleCodes.ValorAtipico);
        Assert.Contains(finding.Reasons, r => r.RuleCode == RuleCodes.HorarioIncomum);
    }

    [Fact]
    public void Moderately_atypical_value_is_medium_risk()
    {
        var data = NormalHistory();
        data.Add(Tx(Day(31, 14), "LOJA DE MOVEIS", -700m));

        var finding = Assert.Single(RiskAnalyzer.Analyze(data));

        Assert.Equal(45, finding.Score);
        Assert.Equal(RiskLevel.Medium, finding.Level);
    }

    [Fact]
    public void Burst_of_tiny_charges_becomes_one_card_testing_alert()
    {
        var data = NormalHistory();
        foreach (var minute in new[] { 10, 11, 13, 14, 16 })
            data.Add(Tx(Day(31, 23, minute), "PAYSVC TESTE", -1m));

        var finding = Assert.Single(RiskAnalyzer.Analyze(data));

        Assert.Equal(5, finding.RelatedCount);
        Assert.Equal(75, finding.Score);
        Assert.Equal(RiskLevel.High, finding.Level);
        Assert.Contains(finding.Reasons, r => r.RuleCode == RuleCodes.Rajada);
        Assert.Contains(finding.Reasons, r => r.RuleCode == RuleCodes.TesteDeCartao);
    }

    [Fact]
    public void Repeated_charge_flags_the_second_occurrence_with_repeat_reason()
    {
        var data = NormalHistory();
        var first = Tx(Day(31, 15, 0), "JOALHERIA CENTRO", -600m);
        var second = Tx(Day(31, 15, 10), "JOALHERIA CENTRO", -600m);
        data.AddRange(new[] { first, second });

        var findings = RiskAnalyzer.Analyze(data);

        Assert.Equal(2, findings.Count);
        var secondFinding = findings.Single(f => f.TransactionId == second.Id);
        Assert.Contains(secondFinding.Reasons, r => r.RuleCode == RuleCodes.CobrancaRepetida);
        var firstFinding = findings.Single(f => f.TransactionId == first.Id);
        Assert.DoesNotContain(firstFinding.Reasons, r => r.RuleCode == RuleCodes.CobrancaRepetida);
    }

    [Fact]
    public void Too_little_history_skips_statistical_rules()
    {
        var data = new List<TxInput>();
        for (var i = 0; i < 5; i++) data.Add(Tx(Day(i, 12), "LOJA", -30m));
        data.Add(Tx(Day(6, 3), "COMPRA GRANDE", -5000m));

        Assert.Empty(RiskAnalyzer.Analyze(data));
    }

    [Fact]
    public void Credits_are_ignored()
    {
        var data = NormalHistory();
        data.Add(Tx(Day(31, 3), "SALARIO", 9000m));

        Assert.Empty(RiskAnalyzer.Analyze(data));
    }

    [Fact]
    public void International_hint_alone_does_not_create_an_alert()
    {
        var data = NormalHistory();
        data.Add(Tx(Day(31, 14), "LOJA ONLINE INTL USD", -150m));

        Assert.Empty(RiskAnalyzer.Analyze(data));
    }

    [Fact]
    public void Findings_are_ordered_by_score_descending()
    {
        var data = NormalHistory();
        data.Add(Tx(Day(31, 14), "LOJA DE MOVEIS", -700m));              // 45
        data.Add(Tx(Day(32, 3, 10), "ELETRONICOS GLOBAL SHOP", -3000m)); // 75

        var scores = RiskAnalyzer.Analyze(data).Select(f => f.Score).ToList();

        Assert.Equal(scores.OrderByDescending(s => s).ToList(), scores);
        Assert.Equal(2, scores.Count);
    }

    [Fact]
    public void Analysis_is_deterministic()
    {
        var data = NormalHistory();
        data.Add(Tx(Day(31, 3, 10), "ELETRONICOS", -3000m));

        var a = RiskAnalyzer.Analyze(data).Select(f => (f.TransactionId, f.Score)).ToList();
        var b = RiskAnalyzer.Analyze(data).Select(f => (f.TransactionId, f.Score)).ToList();

        Assert.Equal(a, b);
    }
}
