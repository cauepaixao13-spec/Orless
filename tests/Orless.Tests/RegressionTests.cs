using Orless.Api.Domain;
using Orless.Api.Importing;
using Orless.Api.Risk;
using Orless.Api.Services;

namespace Orless.Tests;

public class RegressionTests
{
    private static FinancialAccount Account(string name = "Cartão", string institution = "Banco X", string? last4 = "1234", AccountType type = AccountType.CreditCard) =>
        new() { Name = name, InstitutionName = institution, Last4 = last4, Type = type };

    [Theory]
    [InlineData("Cartão", "Banco X", "1234", true)]
    [InlineData("Outro apelido", " BÂNCO  x", "1234", true)]   // os dígitos decidem
    [InlineData("cartao", "Banco X", null, true)]              // sem dígitos, vale o apelido
    [InlineData("Outro apelido", "Banco X", null, false)]
    [InlineData("Cartão", "Banco X", "9999", false)]
    [InlineData("Cartão", "Banco Y", "1234", false)]
    public void Detects_the_same_account(string name, string institution, string? last4, bool same) =>
        Assert.Equal(same, AccountIdentity.IsSame(Account(), Account(name, institution, last4)));

    [Fact]
    public void Different_account_types_are_not_the_same() =>
        Assert.False(AccountIdentity.IsSame(Account(), Account(type: AccountType.DebitCard)));

    [Fact]
    public void Statement_without_time_does_not_look_like_a_burst_or_night_purchase()
    {
        var csv = "data;descricao;valor\n" + string.Concat(Enumerable.Range(1, 12).SelectMany(d =>
            "ABCDE".Select(c => $"{d:00}/11/2026;LOJA {c};-{100 + d},00\n")));
        var batch = CsvStatementParser.Parse(new StringReader(csv)).ToTransactions();

        Assert.All(batch, t => Assert.False(t.HasTime));
        Assert.Empty(RiskEngine.AnalyzeHistorical(batch, "sal"));
    }

    [Fact]
    public void Same_placeholder_time_on_every_row_is_not_a_real_time()
    {
        var csv = "data;descricao;valor\n01/11/2026 12:00;A;-10,00\n02/11/2026 12:00;B;-10,00\n02/11/2026 12:00;C;-10,00\n";
        Assert.All(CsvStatementParser.Parse(new StringReader(csv)).ToTransactions(), t => Assert.False(t.HasTime));
    }

    [Fact]
    public void Future_rows_are_rejected()
    {
        var parsed = CsvStatementParser.Parse(new StringReader("data;descricao;valor\n01/11/2026;A;-10,00\n01/11/2099;B;-10,00\n"));
        parsed.RejectFuture(new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));

        Assert.Equal("A", Assert.Single(parsed.Rows).Description);
        Assert.Equal(3, Assert.Single(parsed.Errors).Line);
    }

    [Theory]
    [InlineData("-1.500", -1500)]
    [InlineData("1.234.567", 1234567)]
    [InlineData("1,234,567", 1234567)]
    [InlineData("R$\u00A01.234,56", 1234.56)]
    [InlineData("0.125", 0.13)]
    [InlineData("12.50", 12.5)]
    public void Parses_thousands_without_decimals_and_non_breaking_space(string raw, double expected)
    {
        Assert.True(CsvStatementParser.TryParseAmount(raw, out var value));
        Assert.Equal((decimal)expected, value);
    }

    [Fact]
    public void Ofx_decodes_entities_and_keeps_dot_as_decimal_separator()
    {
        var row = Assert.Single(OfxStatementParser.Parse(new StringReader(
            "<OFX><STMTTRN><DTPOSTED>20261201<TRNAMT>-12.500<NAME>C&amp;A MODAS</STMTTRN></OFX>")).Rows);
        Assert.Equal("C&A MODAS", row.Description);
        Assert.Equal(-12.5m, row.Amount);
    }

    [Fact]
    public void Reimporting_an_adjusted_subscription_only_repeats_the_original_alert()
    {
        var start = new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);
        var batch = new[] { 29.90m, 29.90m, 29.90m, 59.90m, 59.90m, 59.90m }
            .Select((v, i) => new Tx(start.AddMonths(i), "NETFLIX", -v))
            .Concat(Enumerable.Range(1, 12).Select(d => new Tx(start.AddDays(d), "MERCADO", -(50m + d)))).ToList();

        var original = RiskEngine.AnalyzeHistorical(batch, "sal");
        var profile = BehaviorProfile.FromBatch(batch, "sal");
        var again = RiskEngine.Analyze(batch, profile, profile, new HashSet<string>(), "sal");

        Assert.Equal(Assert.Single(original).Fingerprint, Assert.Single(again).Fingerprint);
    }
}
