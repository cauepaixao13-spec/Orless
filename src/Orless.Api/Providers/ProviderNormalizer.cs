using Orless.Api.Risk;

namespace Orless.Api.Providers;

/// <summary>Converte a transação de qualquer provedor no formato interno usado pelo motor. Só existe em memória.</summary>
public static class ProviderNormalizer
{
    public static Tx? ToTx(ProviderTransaction p)
    {
        if (p.Amount == 0) return null;

        var description = (p.Description ?? string.Empty).Trim();
        if (description.Length == 0) description = "SEM DESCRICAO";
        if (description.Length > 200) description = description[..200];

        var when = p.OccurredAt.Kind switch
        {
            DateTimeKind.Utc => p.OccurredAt,
            DateTimeKind.Local => p.OccurredAt.ToUniversalTime(),
            _ => DateTime.SpecifyKind(p.OccurredAt, DateTimeKind.Utc)
        };

        return new Tx(when, description, Math.Round(p.Amount, 2, MidpointRounding.AwayFromZero));
    }
}
