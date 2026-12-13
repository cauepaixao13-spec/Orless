namespace Orless.Api.Domain;

public class Transaction
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AccountId { get; set; }
    public FinancialAccount Account { get; set; } = null!;

    /// <summary>Data/hora da movimentação (UTC por simplificação do MVP).</summary>
    public DateTime OccurredAt { get; set; }

    public string Description { get; set; } = string.Empty;

    /// <summary>Convenção: valor negativo = saída (compra/débito); positivo = entrada.</summary>
    public decimal Amount { get; set; }

    /// <summary>Hash que identifica a movimentação, para não duplicar ao reimportar o mesmo arquivo.</summary>
    public string DedupKey { get; set; } = string.Empty;

    public DateTime ImportedAt { get; set; } = DateTime.UtcNow;
}
