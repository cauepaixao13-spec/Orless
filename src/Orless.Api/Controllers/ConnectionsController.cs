using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Orless.Api.Auth;
using Orless.Api.Contracts;
using Orless.Api.Data;
using Orless.Api.Domain;
using Orless.Api.Providers;
using Orless.Api.Services;

namespace Orless.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/connections")]
public class ConnectionsController(AppDbContext db, FinancialProviderRegistry registry, ConnectionService connections) : ControllerBase
{
    /// <summary>Provedores e instituições disponíveis. Provedores de demonstração vêm marcados como simulados.</summary>
    [HttpGet("institutions")]
    public async Task<ActionResult<IReadOnlyList<InstitutionGroup>>> Institutions(CancellationToken ct)
    {
        var groups = new List<InstitutionGroup>();
        foreach (var provider in registry.All)
        {
            var result = await provider.ListInstitutionsAsync(ct);
            var items = result.Ok
                ? result.Value!.Select(i => new InstitutionItem(i.Code, i.Name, i.IsDemo)).ToList()
                : [];
            groups.Add(new InstitutionGroup(provider.Code, provider.DisplayName, provider.IsDemo, items));
        }
        return Ok(groups);
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ConnectionResponse>>> List(CancellationToken ct)
    {
        await connections.ExpireDueAsync(ct);
        var userId = User.GetUserId();
        return Ok(await Load(userId, null, ct));
    }

    /// <summary>Cria a conexão (consentimento) e faz a primeira sincronização. Se o provedor falhar, a conexão é registrada com o motivo.</summary>
    [HttpPost]
    [EnableRateLimiting("heavy")]
    [ProducesResponseType(typeof(ConnectionResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateConnectionRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var (connection, error, errorStatus) = await connections.CreateAsync(userId, request.ProviderCode, request.InstitutionCode,
            request.Permissions ?? [], ct);

        if (connection is null)
            return StatusCode(errorStatus, new ProblemDetails { Title = error, Status = errorStatus });

        if (connection.Status == ConnectionStatus.Active)
            await connections.SyncAsync(connection, ct);

        var response = (await Load(userId, connection.Id, ct)).First();
        return StatusCode(StatusCodes.Status201Created, response);
    }

    /// <summary>Sincronização incremental: só processa o que é posterior ao que já foi analisado.</summary>
    [HttpPost("{id:guid}/sync")]
    [EnableRateLimiting("heavy")]
    [ProducesResponseType(typeof(SyncOutcome), StatusCodes.Status200OK)]
    public async Task<IActionResult> Sync(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var connection = await db.Connections.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, ct);
        if (connection is null) return NotFound();

        try
        {
            return Ok(await connections.SyncAsync(connection, ct));
        }
        catch (DbUpdateException)
        {
            return Conflict(new ProblemDetails { Title = "Outra sincronização estava em andamento. Tente novamente.", Status = 409 });
        }
    }

    /// <summary>Revoga o consentimento. Com deleteData=true, também apaga contas, perfis e alertas gerados por esta conexão.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Revoke(Guid id, [FromQuery] bool deleteData = true, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        var connection = await db.Connections.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, ct);
        if (connection is null) return NotFound();

        await connections.RevokeAsync(connection, deleteData, ct);
        return NoContent();
    }

    /// <summary>Apaga da lista uma conexão já encerrada, com contas, alertas e histórico. Se ainda estiver ativa, responde 409.</summary>
    [HttpDelete("{id:guid}/permanent")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeletePermanently(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var connection = await db.Connections.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, ct);
        if (connection is null) return NotFound();

        return await connections.DeleteAsync(connection, ct)
            ? NoContent()
            : Conflict(new ProblemDetails { Title = "Desconecte a instituição antes de apagá-la.", Status = 409 });
    }

    [HttpGet("{id:guid}/events")]
    public async Task<ActionResult<IReadOnlyList<ConsentEventResponse>>> Events(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (!await db.Connections.AnyAsync(c => c.Id == id && c.UserId == userId, ct)) return NotFound();

        var events = await db.ConsentEvents.AsNoTracking()
            .Where(e => e.ConnectionId == id && e.UserId == userId)
            .OrderByDescending(e => e.CreatedAt)
            .Select(e => new ConsentEventResponse(e.Type, e.Detail, e.CreatedAt))
            .ToListAsync(ct);
        return Ok(events);
    }

    /// <summary>
    /// Carrega as conexões em duas consultas simples e monta a resposta em memória. Evita projeção com lista aninhada
    /// (c.Accounts.Select(...).ToList()) dentro do LINQ, que o EF pode não conseguir traduzir para o SQL.
    /// </summary>
    private async Task<List<ConnectionResponse>> Load(Guid userId, Guid? onlyId, CancellationToken ct)
    {
        var conns = await db.Connections.AsNoTracking()
            .Where(c => c.UserId == userId && (onlyId == null || c.Id == onlyId))
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync(ct);

        var ids = conns.Select(c => c.Id).ToList();
        var accounts = await db.Accounts.AsNoTracking()
            .Where(a => a.ConnectionId != null && ids.Contains(a.ConnectionId.Value))
            .ToListAsync(ct);

        return conns.Select(c => new ConnectionResponse(
            c.Id, c.ProviderCode, c.InstitutionName, c.Status, c.IsDemo, c.Permissions, c.ConsentExpiresAt, c.LastSyncAt,
            c.LastSyncStatus, c.LastError, c.CreatedAt, c.RevokedAt,
            accounts.Where(a => a.ConnectionId == c.Id)
                .Select(a => new ConnectionAccount(a.Id, a.Name, a.Type))
                .ToList()))
            .ToList();
    }
}
