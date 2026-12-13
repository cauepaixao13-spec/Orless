using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Orless.Api.Auth;
using Orless.Api.Contracts;
using Orless.Api.Data;
using Orless.Api.Domain;

namespace Orless.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/dashboard")]
public class DashboardController(AppDbContext db) : ControllerBase
{
    /// <summary>Resumo de movimentações e alertas (todas as contas, ou uma específica via accountId).</summary>
    [HttpGet]
    public async Task<ActionResult<DashboardResponse>> Get([FromQuery] Guid? accountId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (accountId is not null && !await db.Accounts.AnyAsync(a => a.Id == accountId && a.UserId == userId, ct))
            return NotFound();

        var accounts = db.Accounts.AsNoTracking().Where(a => a.UserId == userId && (accountId == null || a.Id == accountId));
        var transactions = db.Transactions.AsNoTracking().Where(t => t.Account.UserId == userId && (accountId == null || t.AccountId == accountId));
        var alerts = db.Alerts.AsNoTracking().Where(a => a.Account.UserId == userId && (accountId == null || a.AccountId == accountId));

        var accountCount = await accounts.CountAsync(ct);
        var transactionCount = await transactions.CountAsync(ct);
        var outflow = await transactions.Where(t => t.Amount < 0).SumAsync(t => (decimal?)-t.Amount, ct) ?? 0m;
        var inflow = await transactions.Where(t => t.Amount > 0).SumAsync(t => (decimal?)t.Amount, ct) ?? 0m;

        var grouped = await alerts
            .GroupBy(a => new { a.Status, a.Level })
            .Select(g => new { g.Key.Status, g.Key.Level, Count = g.Count() })
            .ToListAsync(ct);

        int CountOf(AlertStatus status, RiskLevel? level = null) =>
            grouped.Where(g => g.Status == status && (level == null || g.Level == level)).Sum(g => g.Count);

        var openHigh = CountOf(AlertStatus.Open, RiskLevel.High);
        var openMedium = CountOf(AlertStatus.Open, RiskLevel.Medium);

        var series = new List<DailyPoint>();
        var maxDate = await transactions.MaxAsync(t => (DateTime?)t.OccurredAt, ct);
        if (maxDate is not null)
        {
            var end = maxDate.Value.Date;
            var start = end.AddDays(-29);

            var recent = await transactions.Where(t => t.OccurredAt >= start)
                .Select(t => new { t.OccurredAt, t.Amount }).ToListAsync(ct);
            var alertDates = await alerts.Where(a => a.Transaction.OccurredAt >= start)
                .Select(a => a.Transaction.OccurredAt).ToListAsync(ct);

            for (var day = start; day <= end; day = day.AddDays(1))
            {
                var dayOutflow = recent.Where(t => t.OccurredAt.Date == day && t.Amount < 0).Sum(t => -t.Amount);
                var dayAlerts = alertDates.Count(d => d.Date == day);
                series.Add(new DailyPoint(DateOnly.FromDateTime(day), dayOutflow, dayAlerts));
            }
        }

        var top = await alerts.Where(a => a.Status == AlertStatus.Open)
            .OrderByDescending(a => a.Score).ThenByDescending(a => a.Transaction.OccurredAt).ThenBy(a => a.Id)
            .Take(5)
            .ToResponse()
            .ToListAsync(ct);

        var (indicator, message) = (openHigh, openMedium) switch
        {
            ( > 0, _) => (SecurityIndicator.Attention,
                "Há alertas de risco alto em aberto. Revise agora e, se não reconhecer a compra, fale com o seu banco."),
            (_, > 0) => (SecurityIndicator.Review,
                "Há alertas de risco médio para revisar."),
            _ => (SecurityIndicator.Calm,
                "Nenhum alerta em aberto. Continue acompanhando suas movimentações.")
        };

        return Ok(new DashboardResponse(
            accountCount, transactionCount, outflow, inflow,
            openHigh + openMedium, openHigh, openMedium,
            CountOf(AlertStatus.Recognized), CountOf(AlertStatus.Disputed),
            indicator, message, series, top));
    }
}
