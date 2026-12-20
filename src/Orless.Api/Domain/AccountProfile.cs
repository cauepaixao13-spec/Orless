namespace Orless.Api.Domain;

/// <summary>
/// Perfil comportamental AGREGADO da conta (histogramas, contagens e hashes). Substitui o histórico bruto de
/// transações, que o ORLESS não armazena. Continua sendo dado derivado associado a uma pessoa.
/// </summary>
public class AccountProfile
{
    public Guid AccountId { get; set; }
    public FinancialAccount Account { get; set; } = null!;
    public string ProfileJson { get; set; } = "{}";
    public DateTime? WatermarkUtc { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
