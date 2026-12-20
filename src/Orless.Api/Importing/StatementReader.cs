using System.Text;

namespace Orless.Api.Importing;

/// <summary>Lê CSV ou OFX a partir dos bytes recebidos. Nada é gravado em disco nem no banco.</summary>
public static class StatementReader
{
    public const int MaxBytes = 5 * 1024 * 1024;

    public static StatementParseResult Read(string fileName, byte[] content)
    {
        using var reader = new StringReader(Decode(content));
        return Path.GetExtension(fileName).Equals(".ofx", StringComparison.OrdinalIgnoreCase)
            ? OfxStatementParser.Parse(reader)
            : CsvStatementParser.Parse(reader);
    }

    private static string Decode(byte[] bytes)
    {
        try { return new UTF8Encoding(false, true).GetString(bytes); }
        catch (DecoderFallbackException) { return Encoding.Latin1.GetString(bytes); } // extratos antigos costumam vir em ISO-8859-1
    }
}
