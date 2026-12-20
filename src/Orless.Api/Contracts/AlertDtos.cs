using System.ComponentModel.DataAnnotations;
using Orless.Api.Domain;

namespace Orless.Api.Contracts;

public record ReasonResponse(string RuleCode, int Points, string Message);

public record AlertResponse(
    Guid Id, Guid AccountId, string AccountName, DateTime OccurredAt, string MerchantLabel, decimal Amount,
    int Score, RiskLevel Level, AlertClass Classification, AlertStatus Status, string Title, string Explanation,
    int RelatedCount, bool IsDemo, List<ReasonResponse> Reasons, string Notice, DateTime CreatedAt);

public class UpdateAlertStatusRequest
{
    [EnumDataType(typeof(AlertStatus))]
    public AlertStatus Status { get; set; }
}

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

public record GuidanceStep(string Title, string Description);

public record GuidanceResponse(string Title, string Notice, IReadOnlyList<GuidanceStep> Steps);

public static class AlertProjections
{
    public const string Notice = "Pontuação de risco é um indício a ser verificado, não uma confirmação de fraude.";

    public static IQueryable<AlertResponse> ToResponse(this IQueryable<FraudAlert> query) =>
        query.Select(a => new AlertResponse(
            a.Id, a.AccountId, a.Account.Name, a.OccurredAt, a.MerchantLabel, a.Amount,
            a.Score, a.Level, a.Classification, a.Status, a.Title, a.Explanation, a.RelatedCount, a.IsDemo,
            a.Reasons.OrderByDescending(r => r.Points).Select(r => new ReasonResponse(r.RuleCode, r.Points, r.Message)).ToList(),
            Notice, a.CreatedAt));
}
