using Microsoft.EntityFrameworkCore;
using Orless.Api.Contracts;
using Orless.Api.Data;
using Orless.Api.Domain;
using Orless.Api.Risk;

namespace Orless.Api.Services;

public class AlertSyncService(AppDbContext db)
{
    /// <summary>
    /// Reanalisa a conta e sincroniza os alertas. Alertas já tratados pelo usuário
    /// (reconhecidos ou contestados) nunca são alterados nem removidos.
    /// </summary>
    public async Task<AnalysisSummary> AnalyzeAsync(Guid accountId, CancellationToken ct)
    {
        var inputs = await db.Transactions.AsNoTracking()
            .Where(t => t.AccountId == accountId)
            .Select(t => new TxInput(t.Id, t.OccurredAt, t.Description, t.Amount))
            .ToListAsync(ct);

        var findings = RiskAnalyzer.Analyze(inputs).ToDictionary(f => f.TransactionId);
        var existing = await db.Alerts.Include(a => a.Reasons)
            .Where(a => a.AccountId == accountId)
            .ToListAsync(ct);

        int created = 0, updated = 0, removed = 0;

        foreach (var alert in existing)
        {
            if (findings.TryGetValue(alert.TransactionId, out var finding))
            {
                if (alert.Status == AlertStatus.Open)
                {
                    Apply(alert, finding);
                    updated++;
                }
                findings.Remove(alert.TransactionId);
            }
            else if (alert.Status == AlertStatus.Open)
            {
                db.Alerts.Remove(alert);
                removed++;
            }
        }

        foreach (var finding in findings.Values)
        {
            var alert = new FraudAlert { AccountId = accountId, TransactionId = finding.TransactionId };
            Apply(alert, finding);
            db.Alerts.Add(alert);
            created++;
        }

        await db.SaveChangesAsync(ct);

        var open = await db.Alerts.CountAsync(a => a.AccountId == accountId && a.Status == AlertStatus.Open, ct);
        return new AnalysisSummary(inputs.Count, created, updated, removed, open);
    }

    private static void Apply(FraudAlert alert, RiskFinding finding)
    {
        alert.Score = finding.Score;
        alert.Level = finding.Level;
        alert.Title = finding.Title;
        alert.RelatedCount = finding.RelatedCount;
        alert.UpdatedAt = DateTime.UtcNow;

        alert.Reasons.Clear();
        foreach (var reason in finding.Reasons)
            alert.Reasons.Add(new FraudAlertReason
            {
                RuleCode = reason.RuleCode,
                Points = reason.Points,
                Message = reason.Message
            });
    }
}
