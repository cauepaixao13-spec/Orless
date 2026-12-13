namespace Orless.Api.Domain;

/// <summary>
/// Conta ou cartão monitorado. Por minimização de dados guardamos apenas os 4 últimos dígitos,
/// nunca o número completo, CVV ou credenciais de banco.
/// </summary>
public class FinancialAccount
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public string InstitutionName { get; set; } = string.Empty;
    public string? Last4 { get; set; }
    public AccountType Type { get; set; } = AccountType.CreditCard;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<Transaction> Transactions { get; set; } = [];
}
