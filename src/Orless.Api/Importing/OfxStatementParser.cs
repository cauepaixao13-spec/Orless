using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace Orless.Api.Importing;

/// <summary>
/// Lê extratos OFX (formato SGML 1.x e XML 2.x) exportados pelos bancos. O arquivo é processado em memória
/// e não é armazenado. Valor negativo = saída.
/// </summary>
public static class OfxStatementParser
{
    private static readonly Regex Block = new(
        @"<STMTTRN>(.*?)(?=<STMTTRN>|</STMTTRN>|</BANKTRANLIST>|</CCSTMTRS>|$)",
        RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex Date = new(@"^(\d{8})(\d{6})?", RegexOptions.Compiled);

    public static StatementParseResult Parse(TextReader reader)
    {
        var result = new StatementParseResult();
        var text = reader.ReadToEnd();

        if (!Regex.IsMatch(text, "<OFX", RegexOptions.IgnoreCase))
        {
            result.Errors.Add(new ParseError(1, "Arquivo não reconhecido como OFX."));
            return result;
        }

        var number = 0;
        foreach (Match match in Block.Matches(text))
        {
            number++;
            if (result.Rows.Count + result.Errors.Count >= CsvStatementParser.MaxRows)
            {
                result.Errors.Add(new ParseError(number, $"Limite de {CsvStatementParser.MaxRows} transações excedido; o restante foi ignorado."));
                break;
            }

            var body = match.Groups[1].Value;
            var posted = Field(body, "DTPOSTED");
            var amountRaw = Field(body, "TRNAMT");

            if (!TryParseDate(posted, out var when))
            {
                result.Errors.Add(new ParseError(number, "Data (DTPOSTED) inválida."));
                continue;
            }
            if (!CsvStatementParser.TryParseAmount(amountRaw, out var amount, groupedThousands: false))
            {
                result.Errors.Add(new ParseError(number, "Valor (TRNAMT) inválido ou igual a zero."));
                continue;
            }

            var description = string.Join(" ",
                new[] { Field(body, "NAME"), Field(body, "MEMO") }.Where(s => s.Length > 0).Distinct()).Trim();
            if (description.Length == 0) description = "SEM DESCRICAO";
            if (description.Length > 200) description = description[..200];

            result.Rows.Add(new ParsedTransaction(number, when, description, amount));
        }

        if (number == 0) result.Errors.Add(new ParseError(1, "Nenhuma transação (STMTTRN) encontrada no arquivo."));
        return result;
    }

    private static string Field(string block, string tag)
    {
        var m = Regex.Match(block, $"<{tag}>\\s*([^<\\r\\n]*)", RegexOptions.IgnoreCase);
        return m.Success ? WebUtility.HtmlDecode(m.Groups[1].Value).Trim() : string.Empty;
    }

    private static bool TryParseDate(string raw, out DateTime value)
    {
        value = default;
        var m = Date.Match(raw);
        if (!m.Success) return false;

        var day = m.Groups[1].Value;
        var time = m.Groups[2].Success ? m.Groups[2].Value : "000000";
        if (!DateTime.TryParseExact(day + time, "yyyyMMddHHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            return false;

        value = DateTime.SpecifyKind(parsed, DateTimeKind.Utc);
        return true;
    }
}
