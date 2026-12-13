using System.ComponentModel.DataAnnotations;
using Orless.Api.Domain;

namespace Orless.Api.Contracts;

public record ReasonResponse(string RuleCode, int Points, string Message);

public record AlertResponse(
    Guid Id, Guid AccountId, string AccountName, Guid TransactionId,
    DateTime OccurredAt, string Description, decimal Amount,
    int Score, RiskLevel Level, AlertStatus Status, string Title, int RelatedCount,
    List<ReasonResponse> Reasons, string Notice);

public class UpdateAlertStatusRequest
{
    [EnumDataType(typeof(AlertStatus))]
    public AlertStatus Status { get; set; }
}

public record AnalysisSummary(int TransactionsAnalyzed, int AlertsCreated, int AlertsUpdated, int AlertsRemoved, int OpenAlerts);

public record GuidanceStep(string Title, string Description);

public record GuidanceResponse(string Title, string Notice, IReadOnlyList<GuidanceStep> Steps);

public static class AlertProjections
{
    public const string Notice =
        "Pontuação de risco é um indício a ser verificado, não uma confirmação de fraude.";

    public static IQueryable<AlertResponse> ToResponse(this IQueryable<FraudAlert> query) =>
        query.Select(a => new AlertResponse(
            a.Id, a.AccountId, a.Account.Name, a.TransactionId,
            a.Transaction.OccurredAt, a.Transaction.Description, a.Transaction.Amount,
            a.Score, a.Level, a.Status, a.Title, a.RelatedCount,
            a.Reasons.OrderByDescending(r => r.Points)
                .Select(r => new ReasonResponse(r.RuleCode, r.Points, r.Message)).ToList(),
            Notice));
}
