using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Orless.Api.Auth;
using Orless.Api.Contracts;
using Orless.Api.Data;
using Orless.Api.Domain;
using Orless.Api.Risk;

namespace Orless.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/dashboard")]
public class DashboardController(AppDbContext db) : ControllerBase
{
    /// <summary>
    /// Visão geral. A atividade vem dos agregados diários do perfil (nenhuma transação é lida ou guardada).
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<DashboardResponse>> Get(CancellationToken ct)
    {
        var userId = User.GetUserId();

        var accounts = await db.Accounts.AsNoTracking().Where(a => a.UserId == userId).Select(a => new { a.Id, a.IsDemo }).ToListAsync(ct);
        var connections = await db.Connections.AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new DashboardConnection(c.Id, c.InstitutionName, c.Status, c.IsDemo, c.LastSyncAt, c.ConsentExpiresAt))
            .ToListAsync(ct);

        var profiles = (await db.AccountProfiles.AsNoTracking()
                .Where(p => p.Account.UserId == userId)
                .Select(p => p.ProfileJson)
                .ToListAsync(ct))
            .Select(BehaviorProfile.Deserialize)
            .ToList();

        var grouped = await db.Alerts.AsNoTracking()
            .Where(a => a.Account.UserId == userId)
            .GroupBy(a => new { a.Status, a.Classification })
            .Select(g => new { g.Key.Status, g.Key.Classification, Count = g.Count() })
            .ToListAsync(ct);

        int Count(AlertStatus status, AlertClass? cls = null) =>
            grouped.Where(g => g.Status == status && (cls == null || g.Classification == cls)).Sum(g => g.Count);

        var openSuspicions = Count(AlertStatus.Open, AlertClass.Suspicion);
        var openAnomalies = Count(AlertStatus.Open, AlertClass.Anomaly);

        // Série dos últimos 30 dias, a partir dos agregados diários dos perfis.
        var byDay = new Dictionary<string, (int Debits, decimal Outflow)>();
        foreach (var d in profiles.SelectMany(p => p.Daily))
        {
            var current = byDay.GetValueOrDefault(d.Date);
            byDay[d.Date] = (current.Debits + d.Debits, current.Outflow + d.Outflow);
        }

        var activity = new List<DailyPoint>();
        var outflow30 = 0m;
        if (byDay.Count > 0)
        {
            var end = DateTime.ParseExact(byDay.Keys.Max(StringComparer.Ordinal)!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            var start = end.AddDays(-29);
            var startUtc = DateTime.SpecifyKind(start, DateTimeKind.Utc);

            var alertDays = (await db.Alerts.AsNoTracking()
                    .Where(a => a.Account.UserId == userId && a.OccurredAt >= startUtc)
                    .Select(a => a.OccurredAt)
                    .ToListAsync(ct))
                .GroupBy(d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                .ToDictionary(g => g.Key, g => g.Count());

            for (var day = start; day <= end; day = day.AddDays(1))
            {
                var key = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var agg = byDay.GetValueOrDefault(key);
                outflow30 += agg.Outflow;
                activity.Add(new DailyPoint(key, agg.Debits, agg.Outflow, alertDays.GetValueOrDefault(key)));
            }
        }

        var recent = await db.Alerts.AsNoTracking()
            .Where(a => a.Account.UserId == userId && a.Status == AlertStatus.Open)
            .OrderByDescending(a => a.Score).ThenByDescending(a => a.OccurredAt).ThenBy(a => a.Id)
            .Take(5)
            .ToResponse()
            .ToListAsync(ct);

        var (indicator, message) = (openSuspicions, openAnomalies) switch
        {
            ( > 0, _) => (SecurityIndicator.Attention,
                "Há suspeitas em aberto. Revise agora e, se não reconhecer a movimentação, fale com o seu banco."),
            (_, > 0) => (SecurityIndicator.Review, "Há anomalias para revisar."),
            _ => (SecurityIndicator.Calm, "Nenhum alerta em aberto. Isso não garante que não houve fraude; continue acompanhando.")
        };

        return Ok(new DashboardResponse(
            accounts.Count, connections.Count(c => c.Status == ConnectionStatus.Active), profiles.Sum(p => p.DebitCount), outflow30,
            openSuspicions + openAnomalies, openSuspicions, openAnomalies,
            Count(AlertStatus.Recognized), Count(AlertStatus.Disputed), Count(AlertStatus.ConfirmedFraud),
            indicator, message, accounts.Any(a => a.IsDemo) || recent.Any(a => a.IsDemo),
            connections, activity, recent));
    }
}
