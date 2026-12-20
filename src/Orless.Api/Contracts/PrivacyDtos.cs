namespace Orless.Api.Contracts;

public record RetentionInfo(int AlertDays, int DisputedAlertDays, int AuditLogDays);

public record PrivacyPolicyResponse(
    IReadOnlyList<string> Stored, IReadOnlyList<string> NotStored, RetentionInfo Retention,
    string Revocation, string Notes);

public record ExportAccount(string Name, string InstitutionName, string? Last4, string Type, bool IsDemo, ProfileSummary? Profile);

public record ExportAlert(string Account, DateTime OccurredAt, string MerchantLabel, decimal Amount, int Score, string Level,
    string Classification, string Status, string Title, string Explanation, IReadOnlyList<ReasonResponse> Reasons, DateTime CreatedAt);

public record ExportConnection(string Institution, string Status, bool IsDemo, string Permissions, DateTime? ConsentExpiresAt, DateTime? LastSyncAt, DateTime CreatedAt);

public record ExportConsentEvent(string Institution, string Type, string? Detail, DateTime CreatedAt);

public record PrivacyExport(
    DateTime GeneratedAt, string Name, string Email, DateTime AccountCreatedAt,
    IReadOnlyList<ExportConnection> Connections, IReadOnlyList<ExportAccount> Accounts,
    IReadOnlyList<ExportAlert> Alerts, IReadOnlyList<ExportConsentEvent> ConsentEvents, int TrustedMerchantsCount, string Note);
