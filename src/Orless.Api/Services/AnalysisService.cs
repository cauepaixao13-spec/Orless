using Microsoft.EntityFrameworkCore;
using Orless.Api.Data;
using Orless.Api.Domain;
using Orless.Api.Risk;

namespace Orless.Api.Services;

public record AnalysisOutcome(int Analyzed, int AlertsCreated, int AlertsAlreadyKnown, int DebitsMergedIntoProfile, bool ProfileUpdated);

/// <summary>
/// Executa o motor sobre um lote em memória. As transações NÃO são gravadas: persistem apenas os alertas
/// (metadados mínimos) e o perfil agregado. A marca d'água do perfil impede contar o mesmo período duas vezes.
/// </summary>
public class AnalysisService(AppDbContext db, TimeProvider clock)
{
    public async Task<AnalysisOutcome> AnalyzeAsync(FinancialAccount account, IReadOnlyList<Tx> batch, bool learn, CancellationToken ct)
    {
        // Uma análise por vez em cada conta: sem a trava, importações simultâneas contariam as mesmas saídas mais de uma vez.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await db.LockAccountAsync(account.Id, ct))
            throw new DbUpdateConcurrencyException("A conta foi removida durante a análise.");

        var salt = account.Id.ToString("N");
        var row = await db.AccountProfiles.FirstOrDefaultAsync(p => p.AccountId == account.Id, ct);
        var stored = BehaviorProfile.Deserialize(row?.ProfileJson);
        var usable = stored.DebitCount >= RiskEngine.MinHistory;

        var trusted = (await db.TrustedMerchants.AsNoTracking()
                .Where(t => t.AccountId == account.Id)
                .Select(t => t.MerchantHash)
                .ToListAsync(ct))
            .ToHashSet();

        var stats = usable ? stored : BehaviorProfile.FromBatch(batch, salt);
        var findings = RiskEngine.Analyze(batch, stats, usable ? stored : null, trusted, salt);

        var fingerprints = findings.Select(f => f.Fingerprint).ToList();
        var known = (await db.Alerts.AsNoTracking()
                .Where(a => a.AccountId == account.Id && fingerprints.Contains(a.Fingerprint))
                .Select(a => a.Fingerprint)
                .ToListAsync(ct))
            .ToHashSet();

        var now = clock.GetUtcNow().UtcDateTime;
        var created = 0;
        foreach (var finding in findings.Where(f => !known.Contains(f.Fingerprint)))
        {
            db.Alerts.Add(ToAlert(account, finding, now));
            created++;
        }

        var merged = 0;
        var updated = false;
        if (learn)
        {
            IReadOnlyList<Tx> fresh = stored.Watermark is null
                ? batch
                : batch.Where(t => t.OccurredAt > stored.Watermark).ToList();

            if (fresh.Count > 0)
            {
                merged = fresh.Count(t => t.Amount < 0);
                stored.Absorb(fresh, salt);
                if (row is null)
                {
                    row = new AccountProfile { AccountId = account.Id };
                    db.AccountProfiles.Add(row);
                }
                row.ProfileJson = stored.Serialize();
                row.WatermarkUtc = stored.Watermark;
                row.UpdatedAt = now;
                updated = true;
            }
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new AnalysisOutcome(batch.Count, created, findings.Count - created, merged, updated);
    }

    private static FraudAlert ToAlert(FinancialAccount account, RiskFinding f, DateTime now)
    {
        var alert = new FraudAlert
        {
            AccountId = account.Id,
            Fingerprint = f.Fingerprint,
            OccurredAt = f.OccurredAt,
            MerchantLabel = f.MerchantLabel,
            MerchantHash = f.MerchantHash,
            Amount = f.Amount,
            Score = f.Score,
            Level = f.Level,
            Classification = f.Classification,
            Title = f.Title,
            Explanation = f.Explanation,
            RelatedCount = f.RelatedCount,
            IsDemo = account.IsDemo,
            CreatedAt = now,
            UpdatedAt = now
        };
        foreach (var r in f.Reasons)
            alert.Reasons.Add(new FraudAlertReason { RuleCode = r.RuleCode, Points = r.Points, Message = r.Message });
        return alert;
    }
}
