using System.Globalization;
using System.Text;

namespace Orless.Api.Importing;

public record ParsedTransaction(int Line, DateTime OccurredAt, string Description, decimal Amount);

public record ParseError(int Line, string Message);

public class StatementParseResult
{
    public List<ParsedTransaction> Rows { get; } = [];
    public List<ParseError> Errors { get; } = [];
}

/// <summary>
/// Lê extratos em CSV com colunas data, descricao e valor (qualquer ordem).
/// Aceita separador ";" ou ",", datas yyyy-MM-dd ou dd/MM/yyyy (com hora opcional)
/// e valores como "-1.234,56", "-1234.56" ou "R$ 10,50".
/// </summary>
public static class CsvStatementParser
{
    public const int MaxRows = 5000;
    private const int MaxDescriptionLength = 200;

    private static readonly string[] DateFormats =
    [
        "yyyy-MM-dd", "yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-ddTHH:mm:ss",
        "dd/MM/yyyy", "dd/MM/yyyy HH:mm", "dd/MM/yyyy HH:mm:ss"
    ];

    public static StatementParseResult Parse(TextReader reader)
    {
        var result = new StatementParseResult();

        var headerLine = reader.ReadLine()?.TrimStart('\uFEFF');
        if (string.IsNullOrWhiteSpace(headerLine))
        {
            result.Errors.Add(new ParseError(1, "Arquivo vazio ou sem cabeçalho."));
            return result;
        }

        var delimiter = headerLine.Contains(';') ? ';' : ',';
        var headers = Split(headerLine, delimiter).Select(NormalizeHeader).ToList();

        var iDate = headers.IndexOf("data");
        var iDesc = headers.IndexOf("descricao");
        var iAmount = headers.IndexOf("valor");

        if (iDate < 0 || iDesc < 0 || iAmount < 0)
        {
            result.Errors.Add(new ParseError(1, "Cabeçalho inválido: são obrigatórias as colunas data, descricao e valor."));
            return result;
        }

        var maxIndex = Math.Max(iDate, Math.Max(iDesc, iAmount));
        var lineNumber = 1;

        while (reader.ReadLine() is { } line)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line)) continue;

            if (result.Rows.Count + result.Errors.Count >= MaxRows)
            {
                result.Errors.Add(new ParseError(lineNumber, $"Limite de {MaxRows} linhas excedido; o restante foi ignorado."));
                break;
            }

            var cols = Split(line, delimiter);
            if (cols.Count <= maxIndex)
            {
                result.Errors.Add(new ParseError(lineNumber, "Quantidade de colunas insuficiente."));
                continue;
            }

            if (!TryParseDate(cols[iDate], out var date))
            {
                result.Errors.Add(new ParseError(lineNumber, "Data inválida (use dd/MM/yyyy ou yyyy-MM-dd, com hora opcional)."));
                continue;
            }

            var description = cols[iDesc].Trim();
            if (description.Length == 0)
            {
                result.Errors.Add(new ParseError(lineNumber, "Descrição vazia."));
                continue;
            }
            if (description.Length > MaxDescriptionLength)
                description = description[..MaxDescriptionLength];

            if (!TryParseAmount(cols[iAmount], out var amount))
            {
                result.Errors.Add(new ParseError(lineNumber, "Valor inválido ou igual a zero."));
                continue;
            }

            result.Rows.Add(new ParsedTransaction(lineNumber, date, description, amount));
        }

        return result;
    }

    public static bool TryParseAmount(string raw, out decimal value)
    {
        value = 0;
        var s = raw.Trim().Replace("R$", "", StringComparison.OrdinalIgnoreCase).Replace(" ", "");
        if (s.Length == 0) return false;

        var lastComma = s.LastIndexOf(',');
        var lastDot = s.LastIndexOf('.');

        if (lastComma >= 0 && lastDot >= 0)
            s = lastComma > lastDot
                ? s.Replace(".", "").Replace(',', '.')   // 1.234,56
                : s.Replace(",", "");                    // 1,234.56
        else if (lastComma >= 0)
            s = s.Replace(',', '.');                     // 12,5

        if (!decimal.TryParse(s, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var parsed))
            return false;

        parsed = Math.Round(parsed, 2, MidpointRounding.AwayFromZero);
        if (parsed == 0 || Math.Abs(parsed) >= 1_000_000_000m) return false;

        value = parsed;
        return true;
    }

    private static bool TryParseDate(string raw, out DateTime date)
    {
        if (DateTime.TryParseExact(raw.Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            date = DateTime.SpecifyKind(parsed, DateTimeKind.Utc);
            return true;
        }

        date = default;
        return false;
    }

    private static string NormalizeHeader(string header)
    {
        var decomposed = header.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        return sb.ToString();
    }

    private static List<string> Split(string line, char delimiter)
    {
        var fields = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else inQuotes = !inQuotes;
            }
            else if (c == delimiter && !inQuotes)
            {
                fields.Add(current.ToString());
                current.Clear();
            }
            else current.Append(c);
        }

        fields.Add(current.ToString());
        return fields;
    }
}
