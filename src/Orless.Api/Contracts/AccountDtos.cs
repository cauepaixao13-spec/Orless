using System.ComponentModel.DataAnnotations;
using Orless.Api.Domain;

namespace Orless.Api.Contracts;

public class CreateAccountRequest
{
    [Required, StringLength(80, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(80, MinimumLength = 2)]
    public string InstitutionName { get; set; } = string.Empty;

    [RegularExpression(@"^[0-9]{4}$", ErrorMessage = "Last4 deve ter exatamente 4 dígitos.")]
    public string? Last4 { get; set; }

    [EnumDataType(typeof(AccountType))]
    public AccountType Type { get; set; } = AccountType.CreditCard;
}

/// <summary>Resumo do perfil agregado. Não expõe transações, apenas indicadores.</summary>
public record ProfileSummary(int MonitoredDebits, DateTime? LastEventAt, decimal TypicalMin, decimal TypicalMax, decimal NightSharePct, int KnownMerchants);

public record AccountResponse(
    Guid Id, string Name, string InstitutionName, string? Last4, AccountType Type, bool IsDemo,
    Guid? ConnectionId, DateTime CreatedAt, int OpenAlerts, ProfileSummary? Profile);
