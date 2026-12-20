using Orless.Api.Domain;

namespace Orless.Api.Contracts;

public enum SecurityIndicator { Calm, Review, Attention }

public record DailyPoint(string Date, int Debits, decimal Outflow, int Alerts);

public record DashboardConnection(Guid Id, string InstitutionName, ConnectionStatus Status, bool IsDemo, DateTime? LastSyncAt, DateTime? ConsentExpiresAt);

public record DashboardResponse(
    int Accounts, int ActiveConnections, int MonitoredDebits, decimal Outflow30Days,
    int OpenAlerts, int OpenSuspicions, int OpenAnomalies, int Recognized, int Disputed, int ConfirmedFraud,
    SecurityIndicator Indicator, string IndicatorMessage, bool HasDemoData,
    IReadOnlyList<DashboardConnection> Connections, IReadOnlyList<DailyPoint> Activity, IReadOnlyList<AlertResponse> RecentAlerts);
