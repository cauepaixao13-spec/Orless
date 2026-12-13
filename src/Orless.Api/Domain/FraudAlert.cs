namespace Orless.Api.Domain;

/// <summary>
/// Alerta de possível anomalia. É um INDÍCIO calculado por regras, nunca uma confirmação de fraude.
/// </summary>
public class FraudAlert
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AccountId { get; set; }
    public FinancialAccount Account { get; set; } = null!;

    /// <summary>Transação âncora (em rajadas, a primeira da sequência).</summary>
    public Guid TransactionId { get; set; }
    public Transaction Transaction { get; set; } = null!;

    public int Score { get; set; }
    public RiskLevel Level { get; set; }
    public AlertStatus Status { get; set; } = AlertStatus.Open;
    public string Title { get; set; } = string.Empty;
    public int RelatedCount { get; set; } = 1;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public List<FraudAlertReason> Reasons { get; set; } = [];
}

public class FraudAlertReason
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AlertId { get; set; }
    public FraudAlert Alert { get; set; } = null!;
    public string RuleCode { get; set; } = string.Empty;
    public int Points { get; set; }
    public string Message { get; set; } = string.Empty;
}
