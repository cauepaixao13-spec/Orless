namespace Orless.Api.Services;

/// <summary>Prazos de retenção (dias), configuráveis em "Retention". Valores padrão são uma proposta a validar com assessoria jurídica.</summary>
public class RetentionOptions
{
    public int AlertDays { get; set; } = 90;
    public int DisputedAlertDays { get; set; } = 180;
    public int AuditLogDays { get; set; } = 180;
}
