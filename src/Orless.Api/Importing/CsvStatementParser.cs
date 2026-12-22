using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Orless.Api.Risk;

namespace Orless.Api.Importing;

public record ParsedTransaction(int Line, DateTime OccurredAt, string Description, decimal Amount);

public record ParseError(int Line, string Message);

public class StatementParseResult
{
    public List<ParsedTransaction> Rows { get; } = [];
    public List<ParseError> Errors { get; } = [];

    /// <summary>
    /// Descarta lançamentos futuros (ex.: parcelas a vencer). Além de ainda não terem ocorrido, avançariam a marca d'água
    /// do perfil e impediriam o aprendizado com extratos seguintes.
    /// </summary>
    public void RejectFuture(DateTime limitUtc)
    {
        Errors.AddRange(Rows.Where(r => r.OccurredAt > limitUtc).Select(r => new ParseError(r.Line, "Data futura; lançamento ignorado.")));
        Rows.RemoveAll(r => r.OccurredAt > limitUtc);
    }

    /// <summary>
    /// Converte para o formato do motor. Muitos extratos não têm horário: a data vem sozinha, à meia-noite ou com o mesmo
    /// horário fixo em todas as linhas (comum em OFX).
    /// </summary>
    public List<Tx> ToTransactions()
    {
        var fixedTime = Rows.Count >= 3
            && Rows.Select(r => r.OccurredAt.TimeOfDay).Distinct().Count() == 1
            && Rows.Select(r => r.OccurredAt.Date).Distinct().Count() > 1;
        return Rows.Select(r => new Tx(r.OccurredAt, r.Description, r.Amount, !fixedTime && r.OccurredAt.TimeOfDay != TimeSpan.Zero)).ToList();
    }
}

/// <summary>
/// Lê extratos em CSV com colunas data, descricao e valor (qualquer ordem).
/// Aceita separador ";" ou ",", datas yyyy-MM-dd ou dd/MM/yyyy (com hora opcional)
/// e valores como "-1.234,56", "-1234.56" ou "R$ 10,50".
/// </summary>
public static class CsvStatementParser
{
    // "1.500" ou "1.234.567": sem casas decimais, grupos de 3 dígitos são milhares (valores em reais têm 2 casas).
    private static readonly Regex Thousands = new(@"^[+-]?[1-9][0-9]{0,2}(?:([.,])[0-9]{3})(?:\1[0-9]{3})*$", RegexOptions.Compiled);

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

    public static bool TryParseAmount(string raw, out decimal value, bool groupedThousands = true)
    {
        value = 0;
        var s = string.Concat(raw.Replace("R$", "", StringComparison.OrdinalIgnoreCase).Where(c => !char.IsWhiteSpace(c)));   // inclui espaço não separável
        if (groupedThousands && Thousands.IsMatch(s)) s = s.Replace(".", "").Replace(",", "");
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
