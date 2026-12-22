using System.Globalization;
using System.Text;
using Orless.Api.Domain;

namespace Orless.Api.Services;

/// <summary>Decide se dois cadastros representam a mesma conta/cartão.</summary>
public static class AccountIdentity
{
    /// <summary>
    /// Mesma instituição e tipo, e: com os 4 últimos dígitos nos dois cadastros, eles decidem (o apelido não importa);
    /// se faltarem em algum deles, vale o apelido. Maiúsculas, acentos, espaços e pontuação são ignorados.
    /// </summary>
    public static bool IsSame(FinancialAccount a, FinancialAccount b)
    {
        if (a.Type != b.Type || Normalize(a.InstitutionName) != Normalize(b.InstitutionName)) return false;
        return string.IsNullOrEmpty(a.Last4) || string.IsNullOrEmpty(b.Last4)
            ? Normalize(a.Name) == Normalize(b.Name)
            : a.Last4 == b.Last4;
    }

    private static string Normalize(string text)
    {
        var sb = new StringBuilder();
        foreach (var c in text.Normalize(NormalizationForm.FormD))
            if (char.IsLetterOrDigit(c)) sb.Append(char.ToUpper(c, CultureInfo.InvariantCulture));
        return sb.Length > 0 ? sb.ToString() : text.Trim();
    }
}
