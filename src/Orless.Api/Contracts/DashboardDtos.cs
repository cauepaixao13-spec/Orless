namespace Orless.Api.Contracts;

public enum SecurityIndicator { Calm, Review, Attention }

public record DailyPoint(DateOnly Date, decimal Outflow, int AlertCount);

public record DashboardResponse(
    int Accounts, int Transactions, decimal TotalOutflow, decimal TotalInflow,
    int OpenAlerts, int OpenHigh, int OpenMedium, int Recognized, int Disputed,
    SecurityIndicator Indicator, string IndicatorMessage,
    IReadOnlyList<DailyPoint> Last30Days, IReadOnlyList<AlertResponse> TopAlerts);
