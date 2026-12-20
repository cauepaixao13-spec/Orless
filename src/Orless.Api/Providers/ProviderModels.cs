using Orless.Api.Domain;

namespace Orless.Api.Providers;

public enum ProviderFailure { None, Unavailable, ConsentExpired, ConsentRevoked, RateLimited, Unauthorized, Unknown }

public sealed record ProviderResult<T>(T? Value, ProviderFailure Failure, string? Message)
{
    public bool Ok => Failure == ProviderFailure.None;
    public static ProviderResult<T> Success(T value) => new(value, ProviderFailure.None, null);
    public static ProviderResult<T> Fail(ProviderFailure failure, string message) => new(default, failure, message);
}

public sealed record ProviderInstitution(string Code, string Name, bool IsDemo);

public sealed record ConsentRequest(Guid UserId, string InstitutionCode, IReadOnlyList<string> Permissions);

/// <summary>AuthorizationUrl só é usada por provedores reais com redirecionamento; o provedor simulado não a usa.</summary>
public sealed record ConsentGrant(string ExternalConsentId, DateTime ExpiresAtUtc, IReadOnlyList<string> Permissions, string? AuthorizationUrl = null);

public enum ConsentState { Pending, Authorized, Expired, Revoked }

public sealed record ConsentInfo(string ExternalConsentId, ConsentState State, DateTime ExpiresAtUtc);

public sealed record ProviderAccount(string ExternalId, string DisplayName, AccountType Type, string? Last4);

public sealed record ProviderTransaction(string ExternalId, DateTime OccurredAt, string Description, decimal Amount, bool Simulated);

public static class Permissions
{
    public const string AccountsRead = "ACCOUNTS_READ";
    public const string CardsRead = "CARDS_READ";
    public const string TransactionsRead = "TRANSACTIONS_READ";
    public static readonly string[] All = [AccountsRead, CardsRead, TransactionsRead];
}
