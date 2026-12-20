namespace Orless.Api.Domain;

/// <summary>
/// Conta ou cartão monitorado (manual ou vindo de uma conexão). Guarda somente os 4 últimos dígitos, nunca o
/// número completo, CVV ou credenciais.
/// </summary>
public class FinancialAccount
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public Guid? ConnectionId { get; set; }
    public FinancialConnection? Connection { get; set; }
    public string? ExternalAccountId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string InstitutionName { get; set; } = string.Empty;
    public string? Last4 { get; set; }
    public AccountType Type { get; set; } = AccountType.CreditCard;
    public bool IsDemo { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public AccountProfile? Profile { get; set; }
    public List<FraudAlert> Alerts { get; set; } = [];
}
