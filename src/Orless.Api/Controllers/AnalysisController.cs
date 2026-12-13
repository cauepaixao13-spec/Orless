using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Orless.Api.Auth;
using Orless.Api.Contracts;
using Orless.Api.Data;
using Orless.Api.Services;

namespace Orless.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/accounts/{accountId:guid}/analyze")]
public class AnalysisController(AppDbContext db, AlertSyncService sync) : ControllerBase
{
    /// <summary>Executa o motor de regras sobre as transações da conta e atualiza os alertas.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(AnalysisSummary), StatusCodes.Status200OK)]
    public async Task<IActionResult> Analyze(Guid accountId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (!await db.Accounts.AnyAsync(a => a.Id == accountId && a.UserId == userId, ct))
            return NotFound();

        try
        {
            return Ok(await sync.AnalyzeAsync(accountId, ct));
        }
        catch (DbUpdateException)
        {
            return Conflict(new ProblemDetails { Title = "Outra análise estava em andamento. Tente novamente.", Status = 409 });
        }
    }
}
