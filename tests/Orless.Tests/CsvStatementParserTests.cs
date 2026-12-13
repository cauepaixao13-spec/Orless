using Orless.Api.Importing;

namespace Orless.Tests;

public class CsvStatementParserTests
{
    private static StatementParseResult Parse(string csv) => CsvStatementParser.Parse(new StringReader(csv));

    [Fact]
    public void Parses_semicolon_format_with_brazilian_date_and_decimal_comma()
    {
        var result = Parse("data;descricao;valor\n05/12/2026 14:30;MERCADO CENTRAL;-1.234,56\n");

        Assert.Empty(result.Errors);
        var row = Assert.Single(result.Rows);
        Assert.Equal(new DateTime(2026, 12, 5, 14, 30, 0), row.OccurredAt);
        Assert.Equal("MERCADO CENTRAL", row.Description);
        Assert.Equal(-1234.56m, row.Amount);
    }

    [Fact]
    public void Parses_comma_format_with_iso_date()
    {
        var result = Parse("data,descricao,valor\n2026-12-05,Padaria,-12.50\n");

        Assert.Empty(result.Errors);
        Assert.Equal(-12.50m, Assert.Single(result.Rows).Amount);
    }

    [Fact]
    public void Accepts_bom_and_accented_header_in_any_order()
    {
        var result = Parse("\uFEFFValor;Data;Descrição\n-10,00;05/12/2026;CAFE\n");

        Assert.Empty(result.Errors);
        var row = Assert.Single(result.Rows);
        Assert.Equal("CAFE", row.Description);
        Assert.Equal(-10m, row.Amount);
    }

    [Fact]
    public void Keeps_valid_rows_and_reports_each_invalid_line_with_its_number()
    {
        var csv = "data;descricao;valor\n" +
                  "05/12/2026;OK;-10,00\n" +      // linha 2 (válida)
                  "31/02/2026;DATA RUIM;-5,00\n" + // linha 3
                  "05/12/2026;VALOR RUIM;abc\n" +  // linha 4
                  "05/12/2026;POUCAS COLUNAS\n";   // linha 5

        var result = Parse(csv);

        Assert.Single(result.Rows);
        Assert.Equal(new[] { 3, 4, 5 }, result.Errors.Select(e => e.Line).ToArray());
    }

    [Fact]
    public void Missing_required_column_returns_single_error_and_no_rows()
    {
        var result = Parse("data;valor\n05/12/2026;-10,00\n");

        Assert.Empty(result.Rows);
        Assert.Single(result.Errors);
    }

    [Fact]
    public void Empty_file_returns_error()
    {
        var result = Parse("");

        Assert.Empty(result.Rows);
        Assert.Single(result.Errors);
    }

    [Fact]
    public void Quoted_description_can_contain_the_delimiter()
    {
        var result = Parse("data;descricao;valor\n05/12/2026;\"LOJA; FILIAL 2\";-10,00\n");

        Assert.Equal("LOJA; FILIAL 2", Assert.Single(result.Rows).Description);
    }

    [Fact]
    public void Zero_amount_is_rejected()
    {
        var result = Parse("data;descricao;valor\n05/12/2026;ZERO;0,00\n");

        Assert.Empty(result.Rows);
        Assert.Single(result.Errors);
    }

    [Theory]
    [InlineData("-1.234,56", -1234.56)]
    [InlineData("-1234.56", -1234.56)]
    [InlineData("R$ 10,5", 10.5)]
    [InlineData("1,234.50", 1234.50)]
    public void Parses_common_amount_formats(string raw, double expected)
    {
        Assert.True(CsvStatementParser.TryParseAmount(raw, out var value));
        Assert.Equal((decimal)expected, value);
    }
}
