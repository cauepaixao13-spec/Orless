using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Orless.Api.Auth;
using Orless.Api.Contracts;
using Orless.Api.Data;
using Orless.Api.Domain;
using Orless.Api.Services;

namespace Orless.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/alerts")]
public class AlertsController(AppDbContext db) : ControllerBase
{
    /// <summary>Lista alertas do usuário, do maior para o menor risco. Filtros: accountId, level, status.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<AlertResponse>>> List(
        [FromQuery] Guid? accountId = null,
        [FromQuery] RiskLevel? level = null,
        [FromQuery] AlertStatus? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.Alerts.AsNoTracking().Where(a => a.Account.UserId == userId);
        if (accountId is not null) query = query.Where(a => a.AccountId == accountId);
        if (level is not null) query = query.Where(a => a.Level == level);
        if (status is not null) query = query.Where(a => a.Status == status);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(a => a.Score).ThenByDescending(a => a.Transaction.OccurredAt).ThenBy(a => a.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToResponse()
            .ToListAsync(ct);

        return Ok(new PagedResult<AlertResponse>(items, page, pageSize, total));
    }

    /// <summary>Detalha um alerta, com os motivos que o geraram.</summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AlertResponse>> Get(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var alert = await db.Alerts.AsNoTracking()
            .Where(a => a.Id == id && a.Account.UserId == userId)
            .ToResponse()
            .FirstOrDefaultAsync(ct);

        return alert is null ? NotFound() : Ok(alert);
    }

    /// <summary>Marca o alerta como Open, Recognized (reconheço) ou Disputed (contestei).</summary>
    [HttpPatch("{id:guid}/status")]
    public async Task<ActionResult<AlertResponse>> UpdateStatus(Guid id, UpdateAlertStatusRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var alert = await db.Alerts.FirstOrDefaultAsync(a => a.Id == id && a.Account.UserId == userId, ct);
        if (alert is null) return NotFound();

        alert.Status = request.Status;
        alert.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        var response = await db.Alerts.AsNoTracking().Where(a => a.Id == id).ToResponse().FirstAsync(ct);
        return Ok(response);
    }

    /// <summary>Orientações de segurança sob medida para os motivos deste alerta.</summary>
    [HttpGet("{id:guid}/guidance")]
    public async Task<ActionResult<GuidanceResponse>> Guidance(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var codes = await db.Alerts.AsNoTracking()
            .Where(a => a.Id == id && a.Account.UserId == userId)
            .SelectMany(a => a.Reasons.Select(r => r.RuleCode))
            .ToListAsync(ct);

        if (codes.Count == 0 && !await db.Alerts.AnyAsync(a => a.Id == id && a.Account.UserId == userId, ct))
            return NotFound();

        return Ok(SecurityGuidance.ForAlert(codes));
    }
}
