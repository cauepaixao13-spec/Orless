using Orless.Api.Importing;
using Orless.Api.Risk;

namespace Orless.Tests;

/// <summary>Integra parser + motor usando o extrato fictício da demonstração.</summary>
public class SampleStatementTests
{
    [Fact]
    public void Demo_statement_flags_exactly_the_planted_patterns()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "samples", "extrato_demo.csv");
        using var reader = new StreamReader(path);
        var parsed = CsvStatementParser.Parse(reader);

        Assert.Empty(parsed.Errors);

        var inputs = parsed.Rows
            .Select(r => new TxInput(Guid.NewGuid(), r.OccurredAt, r.Description, r.Amount))
            .ToList();
        var descriptionById = inputs.ToDictionary(i => i.Id, i => i.Description);

        var findings = RiskAnalyzer.Analyze(inputs);
        var flagged = findings.Select(f => descriptionById[f.TransactionId]).OrderBy(d => d).ToList();

        Assert.Equal(
            new[]
            {
                "ELETRONICOS GLOBAL SHOP", "INTL MARKETPLACE LTD USD", "INTL MARKETPLACE LTD USD",
                "PAYSVC TESTE", "SAQUE INTERNACIONAL"
            },
            flagged);
    }
}
