namespace Orless.Api.Domain;

public enum AccountType { CreditCard, DebitCard, CheckingAccount }

public enum RiskLevel { Medium, High }

/// <summary>
/// Anomaly: movimentação que foge do padrão. Suspicion: combinação forte de sinais.
/// O motor NUNCA classifica algo como fraude confirmada; isso só existe como status informado pelo próprio usuário.
/// </summary>
public enum AlertClass { Anomaly, Suspicion }

/// <summary>ConfirmedFraud só é definido pelo usuário (ex.: o banco confirmou a fraude).</summary>
public enum AlertStatus { Open, Recognized, Disputed, ConfirmedFraud }

public enum ConnectionStatus { Pending, Active, Expired, Revoked, Error, ProviderUnavailable }
