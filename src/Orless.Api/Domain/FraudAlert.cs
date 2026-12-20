namespace Orless.Api.Domain;

/// <summary>
/// Alerta de possível anomalia. É um INDÍCIO calculado por regras, nunca uma confirmação de fraude.
/// Guarda apenas os metadados mínimos para explicar o alerta (data, rótulo, valor, motivos); não existe tabela
/// de transações. Alertas têm prazo de retenção.
/// </summary>
public class FraudAlert
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AccountId { get; set; }
    public FinancialAccount Account { get; set; } = null!;

    /// <summary>Hash que evita duplicar o alerta ao reimportar ou ressincronizar.</summary>
    public string Fingerprint { get; set; } = string.Empty;
    public DateTime OccurredAt { get; set; }
    public string MerchantLabel { get; set; } = string.Empty;
    public string MerchantHash { get; set; } = string.Empty;
    public decimal Amount { get; set; }

    public int Score { get; set; }
    public RiskLevel Level { get; set; }
    public AlertClass Classification { get; set; }
    public AlertStatus Status { get; set; } = AlertStatus.Open;
    public string Title { get; set; } = string.Empty;
    public string Explanation { get; set; } = string.Empty;
    public int RelatedCount { get; set; } = 1;
    public bool IsDemo { get; set; }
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

/// <summary>Estabelecimento (somente hash) que o usuário reconheceu; reduz o risco de ocorrências futuras.</summary>
public class TrustedMerchant
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AccountId { get; set; }
    public FinancialAccount Account { get; set; } = null!;
    public string MerchantHash { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Trilha de segurança. Nunca contém dado financeiro, e-mail em claro ou senha.</summary>
public class AuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? UserId { get; set; }
    public string Event { get; set; } = string.Empty;
    public string? ActorKey { get; set; }
    public string? Detail { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
