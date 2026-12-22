using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Orless.Api.Auth;
using Orless.Api.Contracts;
using Orless.Api.Data;
using Orless.Api.Importing;
using Orless.Api.Risk;
using Orless.Api.Services;

namespace Orless.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/accounts/{accountId:guid}/import")]
public class ImportController(AppDbContext db, AnalysisService analysis, AuditService audit, TimeProvider clock) : ControllerBase
{
    /// <summary>
    /// Analisa um extrato CSV ou OFX. O arquivo é lido em memória e DESCARTADO: não é gravado em disco nem no banco, e as
    /// transações não são armazenadas. Persistem apenas alertas (metadados mínimos) e, se learn=true, o perfil agregado.
    /// </summary>
    [HttpPost]
    [EnableRateLimiting("heavy")]
    [RequestSizeLimit(StatementReader.MaxBytes + 64 * 1024)]   // folga para o envelope multipart
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(ImportOutcome), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ImportOutcome), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Import(Guid accountId, IFormFile file, [FromQuery] bool learn = true, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        var account = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == accountId && a.UserId == userId, ct);
        if (account is null) return NotFound();

        if (file is null || file.Length == 0)
            return BadRequest(new ProblemDetails { Title = "Envie um arquivo CSV ou OFX não vazio.", Status = 400 });
        if (file.Length > StatementReader.MaxBytes)
            return BadRequest(new ProblemDetails { Title = "Arquivo maior que 5 MB.", Status = 400 });

        var ext = Path.GetExtension(file.FileName);
        if (!ext.Equals(".csv", StringComparison.OrdinalIgnoreCase) && !ext.Equals(".ofx", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new ProblemDetails { Title = "Apenas arquivos .csv ou .ofx são aceitos.", Status = 400 });

        byte[] content;
        await using (var stream = file.OpenReadStream())
        using (var buffer = new MemoryStream())
        {
            await stream.CopyToAsync(buffer, ct);
            content = buffer.ToArray();
        }

        var parsed = StatementReader.Read(file.FileName, content);
        parsed.RejectFuture(clock.GetUtcNow().UtcDateTime.AddDays(1));
        var errors = parsed.Errors.Take(20).ToList();
        const string discarded = "O arquivo foi processado em memória e descartado; nenhuma transação foi armazenada.";

        if (parsed.Rows.Count == 0)
            return UnprocessableEntity(new ImportOutcome(0, parsed.Errors.Count, 0, 0, 0, false, 0, false,
                "Nenhuma linha válida encontrada. " + discarded, errors));

        var batch = parsed.ToTransactions();

        AnalysisOutcome outcome;
        try
        {
            outcome = await analysis.AnalyzeAsync(account, batch, learn, ct);
        }
        catch (DbUpdateException)
        {
            return Conflict(new ProblemDetails { Title = "Outra análise desta conta estava em andamento. Tente novamente.", Status = 409 });
        }

        await audit.WriteAsync(userId, AuditEvents.Import, $"linhas={batch.Count}; alertas={outcome.AlertsCreated}", ct: ct);

        return Ok(new ImportOutcome(batch.Count, parsed.Errors.Count, outcome.Analyzed, outcome.AlertsCreated, outcome.AlertsAlreadyKnown,
            outcome.ProfileUpdated, outcome.DebitsMergedIntoProfile, false, discarded, errors));
    }
}
