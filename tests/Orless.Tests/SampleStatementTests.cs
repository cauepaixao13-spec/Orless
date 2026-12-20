using Orless.Api.Importing;
using Orless.Api.Risk;

namespace Orless.Tests;

/// <summary>Integra parser + motor v2 usando o extrato fictício da demonstração.</summary>
public class SampleStatementTests
{
    [Fact]
    public void Demo_statement_flags_exactly_the_planted_patterns()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "samples", "extrato_demo.csv");
        var parsed = StatementReader.Read("extrato_demo.csv", File.ReadAllBytes(path));
        Assert.Empty(parsed.Errors);

        var batch = parsed.Rows.Select(r => new Tx(r.OccurredAt, r.Description, r.Amount)).ToList();
        var findings = RiskEngine.AnalyzeHistorical(batch, "conta-demo");

        var flagged = findings.Select(f => f.MerchantLabel).OrderBy(d => d, StringComparer.Ordinal).ToList();
        Assert.Equal(
            new[]
            {
                "ELETRONICOS GLOBAL SHOP", "INTL MARKETPLACE LTD USD", "INTL MARKETPLACE LTD USD", "NETFLIX.COM",
                "PAYSVC TESTE", "PIX ENVIADO CARLOS M LIMA", "SAQUE INTERNACIONAL"
            },
            flagged);
        Assert.All(findings, f => Assert.False(string.IsNullOrWhiteSpace(f.Explanation)));
    }
}
