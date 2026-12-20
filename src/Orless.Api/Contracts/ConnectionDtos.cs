using System.ComponentModel.DataAnnotations;
using Orless.Api.Domain;

namespace Orless.Api.Contracts;

public record InstitutionItem(string Code, string Name, bool IsDemo);

public record InstitutionGroup(string ProviderCode, string ProviderName, bool IsDemo, IReadOnlyList<InstitutionItem> Institutions);

public class CreateConnectionRequest
{
    [Required, StringLength(40)]
    public string ProviderCode { get; set; } = string.Empty;

    [Required, StringLength(60)]
    public string InstitutionCode { get; set; } = string.Empty;

    public List<string>? Permissions { get; set; }
}

public record ConnectionAccount(Guid Id, string Name, AccountType Type);

public record ConnectionResponse(
    Guid Id, string ProviderCode, string InstitutionName, ConnectionStatus Status, bool IsDemo, string Permissions,
    DateTime? ConsentExpiresAt, DateTime? LastSyncAt, string? LastSyncStatus, string? LastError, DateTime CreatedAt,
    DateTime? RevokedAt, List<ConnectionAccount> Accounts);

public record ConsentEventResponse(string Type, string? Detail, DateTime CreatedAt);
