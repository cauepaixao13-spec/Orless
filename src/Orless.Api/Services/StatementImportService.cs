using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Orless.Api.Contracts;
using Orless.Api.Data;
using Orless.Api.Domain;
using Orless.Api.Importing;

namespace Orless.Api.Services;

public class StatementImportService(AppDbContext db)
{
    private const int MaxReportedErrors = 20;

    public async Task<ImportResult> ImportAsync(Guid accountId, StatementParseResult parsed, CancellationToken ct)
    {
        // A mesma movimentação pode aparecer 2x legitimamente no arquivo; o contador de ocorrências
        // diferencia as duas, mas mantém a chave estável quando o mesmo arquivo é reimportado.
        var occurrences = new Dictionary<string, int>();
        var candidates = new List<Transaction>(parsed.Rows.Count);

        foreach (var row in parsed.Rows)
        {
            var baseKey = string.Join('|',
                row.OccurredAt.ToString("O", CultureInfo.InvariantCulture),
                row.Description.ToUpperInvariant(),
                row.Amount.ToString(CultureInfo.InvariantCulture));

            occurrences[baseKey] = occurrences.TryGetValue(baseKey, out var n) ? n + 1 : 1;

            candidates.Add(new Transaction
            {
                AccountId = accountId,
                OccurredAt = row.OccurredAt,
                Description = row.Description,
                Amount = row.Amount,
                DedupKey = Hash($"{baseKey}|{occurrences[baseKey]}")
            });
        }

        var keys = candidates.Select(c => c.DedupKey).ToList();
        var existing = (await db.Transactions.AsNoTracking()
                .Where(t => t.AccountId == accountId && keys.Contains(t.DedupKey))
                .Select(t => t.DedupKey)
                .ToListAsync(ct))
            .ToHashSet();

        var toInsert = candidates.Where(c => !existing.Contains(c.DedupKey)).ToList();
        db.Transactions.AddRange(toInsert);
        await db.SaveChangesAsync(ct);

        return new ImportResult(
            toInsert.Count,
            candidates.Count - toInsert.Count,
            parsed.Errors.Count,
            parsed.Errors.Take(MaxReportedErrors).ToList());
    }

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
}
