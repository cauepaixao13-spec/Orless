namespace Orless.Api.Domain;

/// <summary>Conexão com uma instituição por meio de um provedor de Open Finance, com o estado do consentimento.</summary>
public class FinancialConnection
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public string ProviderCode { get; set; } = string.Empty;
    public string InstitutionCode { get; set; } = string.Empty;
    public string InstitutionName { get; set; } = string.Empty;
    public string ExternalConsentId { get; set; } = string.Empty;
    public ConnectionStatus Status { get; set; } = ConnectionStatus.Pending;
    public string Permissions { get; set; } = string.Empty;
    public DateTime? ConsentExpiresAt { get; set; }
    public DateTime? LastSyncAt { get; set; }
    public string? LastSyncStatus { get; set; }
    public string? LastError { get; set; }
    public bool IsDemo { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? RevokedAt { get; set; }
    public List<FinancialAccount> Accounts { get; set; } = [];
    public List<ConsentEvent> Events { get; set; } = [];
}

/// <summary>Ciclo de vida do consentimento (concedido, renovado, expirado, revogado). Sem dado financeiro.</summary>
public class ConsentEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ConnectionId { get; set; }
    public FinancialConnection Connection { get; set; } = null!;
    public Guid UserId { get; set; }
    public string Type { get; set; } = string.Empty;
    public string? Detail { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
