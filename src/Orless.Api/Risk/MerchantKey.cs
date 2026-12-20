using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Orless.Api.Risk;

/// <summary>
/// Normaliza descrições de extrato em uma chave estável de estabelecimento e a transforma em hash com sal.
/// O perfil comportamental guarda apenas o hash, nunca o nome do estabelecimento.
/// </summary>
public static class MerchantKey
{
    private static readonly Regex NonLetters = new(@"[^A-Z\s]+", RegexOptions.Compiled);
    private static readonly Regex Spaces = new(@"\s+", RegexOptions.Compiled);
    private static readonly Regex InternationalHint = new(
        @"\b(INTL|INTERNACIONAL|INTERNATIONAL|USD|EUR|GBP)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static string Normalize(string description)
    {
        var upper = RemoveDiacritics(description ?? string.Empty).ToUpperInvariant();
        var letters = NonLetters.Replace(upper, " ");
        var collapsed = Spaces.Replace(letters, " ").Trim();
        var key = string.Join(' ', collapsed.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(5));
        if (key.Length > 40) key = key[..40].Trim();
        return key.Length == 0 ? "DESCONHECIDO" : key;
    }

    public static string Hash(string key, string salt) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(salt + "|" + key))).ToLowerInvariant();

    /// <summary>Débito que parece transferência (Pix, TED, DOC): o "estabelecimento" é um destinatário.</summary>
    public static bool IsTransferLike(string normalizedKey) =>
        !normalizedKey.Contains("RECEB", StringComparison.Ordinal) &&
        (normalizedKey.StartsWith("PIX ", StringComparison.Ordinal) ||
         normalizedKey.StartsWith("TED ", StringComparison.Ordinal) ||
         normalizedKey.StartsWith("DOC ", StringComparison.Ordinal) ||
         normalizedKey.StartsWith("TRANSF", StringComparison.Ordinal));

    public static bool IsInternationalHint(string description) => InternationalHint.IsMatch(description ?? string.Empty);

    private static string RemoveDiacritics(string text)
    {
        var sb = new StringBuilder();
        foreach (var c in text.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString();
    }
}
