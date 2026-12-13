using System.ComponentModel.DataAnnotations;
using Orless.Api.Domain;

namespace Orless.Api.Contracts;

public class CreateAccountRequest
{
    [Required, StringLength(80, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(80, MinimumLength = 2)]
    public string InstitutionName { get; set; } = string.Empty;

    [RegularExpression(@"^\d{4}$", ErrorMessage = "Last4 deve ter exatamente 4 dígitos.")]
    public string? Last4 { get; set; }

    [EnumDataType(typeof(AccountType))]
    public AccountType Type { get; set; } = AccountType.CreditCard;
}

public record AccountResponse(
    Guid Id, string Name, string InstitutionName, string? Last4,
    AccountType Type, DateTime CreatedAt, int TransactionCount);
