using Orless.Api.Importing;

namespace Orless.Tests;

public class OfxStatementParserTests
{
    private static StatementParseResult Parse(string text) => OfxStatementParser.Parse(new StringReader(text));

    private const string Sgml = """
        OFXHEADER:100
        DATA:OFXSGML
        VERSION:102
        CHARSET:1252

        <OFX><BANKMSGSRSV1><STMTTRNRS><STMTRS><BANKTRANLIST>
        <STMTTRN>
        <TRNTYPE>DEBIT
        <DTPOSTED>20261203024700[-3:BRT]
        <TRNAMT>-4890.00
        <FITID>1
        <MEMO>ELETRONICOS GLOBAL SHOP
        </STMTTRN>
        <STMTTRN>
        <TRNTYPE>CREDIT
        <DTPOSTED>20261204
        <TRNAMT>1500.00
        <FITID>2
        <NAME>SALARIO
        </STMTTRN>
        </BANKTRANLIST></STMTRS></STMTTRNRS></BANKMSGSRSV1></OFX>
        """;

    private const string Xml = """
        <?xml version="1.0"?>
        <OFX><CREDITCARDMSGSRSV1><CCSTMTTRNRS><CCSTMTRS><BANKTRANLIST>
        <STMTTRN><TRNTYPE>DEBIT</TRNTYPE><DTPOSTED>20261205143000</DTPOSTED><TRNAMT>-12,50</TRNAMT><FITID>9</FITID><NAME>PADARIA</NAME><MEMO>PAO QUENTE</MEMO></STMTTRN>
        </BANKTRANLIST></CCSTMTRS></CCSTMTTRNRS></CREDITCARDMSGSRSV1></OFX>
        """;

    [Fact]
    public void Parses_sgml_ofx_1x()
    {
        var result = Parse(Sgml);

        Assert.Empty(result.Errors);
        Assert.Equal(2, result.Rows.Count);
        Assert.Equal(-4890m, result.Rows[0].Amount);
        Assert.Equal("ELETRONICOS GLOBAL SHOP", result.Rows[0].Description);
        Assert.Equal(new DateTime(2026, 12, 3, 2, 47, 0), result.Rows[0].OccurredAt);
        Assert.Equal(1500m, result.Rows[1].Amount);
    }

    [Fact]
    public void Parses_xml_ofx_2x_and_joins_name_and_memo()
    {
        var result = Parse(Xml);

        var row = Assert.Single(result.Rows);
        Assert.Equal(-12.5m, row.Amount);
        Assert.Equal("PADARIA PAO QUENTE", row.Description);
        Assert.Equal(new DateTime(2026, 12, 5, 14, 30, 0), row.OccurredAt);
    }

    [Fact]
    public void Rejects_files_that_are_not_ofx()
    {
        var result = Parse("data;descricao;valor\n01/01/2026;X;-1,00");
        Assert.Empty(result.Rows);
        Assert.Single(result.Errors);
    }

    [Fact]
    public void Reports_bad_entries_but_keeps_the_good_ones()
    {
        var text = "<OFX><STMTTRN><DTPOSTED>20261201<TRNAMT>-5.00<MEMO>OK</STMTTRN>" +
                   "<STMTTRN><DTPOSTED>xx<TRNAMT>-5.00<MEMO>DATA RUIM</STMTTRN>" +
                   "<STMTTRN><DTPOSTED>20261201<TRNAMT>abc<MEMO>VALOR RUIM</STMTTRN></OFX>";

        var result = Parse(text);

        Assert.Single(result.Rows);
        Assert.Equal(2, result.Errors.Count);
    }

    [Fact]
    public void Statement_reader_chooses_the_parser_by_extension_and_handles_latin1()
    {
        var latin1 = System.Text.Encoding.Latin1.GetBytes("data;descricao;valor\n05/12/2026;PÃO QUENTE;-10,00\n");

        var csv = StatementReader.Read("extrato.csv", latin1);
        var ofx = StatementReader.Read("extrato.ofx", System.Text.Encoding.UTF8.GetBytes(Sgml));

        Assert.Equal("PÃO QUENTE", Assert.Single(csv.Rows).Description);
        Assert.Equal(2, ofx.Rows.Count);
    }
}
