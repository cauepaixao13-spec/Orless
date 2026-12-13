using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Orless.Api.Auth;
using Orless.Api.Contracts;
using Orless.Api.Data;
using Orless.Api.Importing;
using Orless.Api.Services;

namespace Orless.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/accounts/{accountId:guid}/transactions")]
public class TransactionsController(AppDbContext db, StatementImportService importer) : ControllerBase
{
    private const long MaxUploadBytes = 5 * 1024 * 1024;

    /// <summary>Lista transações da conta, da mais recente para a mais antiga.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<TransactionResponse>>> List(
        Guid accountId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        CancellationToken ct = default)
    {
        if (!await OwnsAccount(accountId, ct)) return NotFound();

        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var query = db.Transactions.AsNoTracking().Where(t => t.AccountId == accountId);
        if (from is not null) query = query.Where(t => t.OccurredAt >= AsUtc(from.Value));
        if (to is not null) query = query.Where(t => t.OccurredAt <= AsUtc(to.Value));

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(t => t.OccurredAt).ThenBy(t => t.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(t => new TransactionResponse(t.Id, t.OccurredAt, t.Description, t.Amount))
            .ToListAsync(ct);

        return Ok(new PagedResult<TransactionResponse>(items, page, pageSize, total));
    }

    /// <summary>
    /// Importa um extrato CSV (colunas data, descricao, valor). Reimportar o mesmo arquivo não duplica registros.
    /// </summary>
    [HttpPost("import")]
    [RequestSizeLimit(MaxUploadBytes)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(ImportResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ImportResult), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Import(Guid accountId, IFormFile file, CancellationToken ct)
    {
        if (!await OwnsAccount(accountId, ct)) return NotFound();

        if (file is null || file.Length == 0)
            return BadRequest(new ProblemDetails { Title = "Envie um arquivo CSV não vazio.", Status = 400 });
        if (file.Length > MaxUploadBytes)
            return BadRequest(new ProblemDetails { Title = "Arquivo maior que 5 MB.", Status = 400 });
        if (!Path.GetExtension(file.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new ProblemDetails { Title = "Apenas arquivos .csv são aceitos.", Status = 400 });

        StatementParseResult parsed;
        await using (var stream = file.OpenReadStream())
        using (var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
        {
            parsed = CsvStatementParser.Parse(reader);
        }

        if (parsed.Rows.Count == 0)
            return UnprocessableEntity(new ImportResult(0, 0, parsed.Errors.Count, parsed.Errors.Take(20).ToList()));

        try
        {
            return Ok(await importer.ImportAsync(accountId, parsed, ct));
        }
        catch (DbUpdateException)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Outra importação do mesmo arquivo estava em andamento. Tente novamente.",
                Status = 409
            });
        }
    }

    private Task<bool> OwnsAccount(Guid accountId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        return db.Accounts.AnyAsync(a => a.Id == accountId && a.UserId == userId, ct);
    }

    private static DateTime AsUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
