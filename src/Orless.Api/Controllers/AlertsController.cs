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
public class AlertsController(AppDbContext db, AuditService audit) : ControllerBase
{
    /// <summary>Alertas do usuário, do maior para o menor risco. Filtros: accountId, level, classification, status.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<AlertResponse>>> List(
        [FromQuery] Guid? accountId = null,
        [FromQuery] RiskLevel? level = null,
        [FromQuery] AlertClass? classification = null,
        [FromQuery] AlertStatus? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        page = Math.Clamp(page, 1, 1_000_000);   // o teto evita estouro no cálculo do deslocamento
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.Alerts.AsNoTracking().Where(a => a.Account.UserId == userId);
        if (accountId is not null) query = query.Where(a => a.AccountId == accountId);
        if (level is not null) query = query.Where(a => a.Level == level);
        if (classification is not null) query = query.Where(a => a.Classification == classification);
        if (status is not null) query = query.Where(a => a.Status == status);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(a => a.Score).ThenByDescending(a => a.OccurredAt).ThenBy(a => a.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToResponse()
            .ToListAsync(ct);

        return Ok(new PagedResult<AlertResponse>(items, page, pageSize, total));
    }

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

    /// <summary>
    /// Open / Recognized (reconheço) / Disputed (contestei) / ConfirmedFraud (o usuário informa que a fraude foi confirmada).
    /// Reconhecer um estabelecimento ensina o motor a reduzir o risco das próximas ocorrências dele nesta conta.
    /// </summary>
    [HttpPatch("{id:guid}/status")]
    public async Task<ActionResult<AlertResponse>> UpdateStatus(Guid id, UpdateAlertStatusRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var alert = await db.Alerts.FirstOrDefaultAsync(a => a.Id == id && a.Account.UserId == userId, ct);
        if (alert is null) return NotFound();

        alert.Status = request.Status;
        alert.UpdatedAt = DateTime.UtcNow;

        var trusted = await db.TrustedMerchants.FirstOrDefaultAsync(t => t.AccountId == alert.AccountId && t.MerchantHash == alert.MerchantHash, ct);
        if (request.Status == AlertStatus.Recognized)
        {
            if (trusted is null)
                db.TrustedMerchants.Add(new TrustedMerchant { AccountId = alert.AccountId, MerchantHash = alert.MerchantHash });
        }
        else if (trusted is not null)
        {
            db.TrustedMerchants.Remove(trusted);
        }

        await db.SaveChangesAsync(ct);
        await audit.WriteAsync(userId, AuditEvents.AlertStatus, request.Status.ToString(), ct: ct);

        var response = await db.Alerts.AsNoTracking().Where(a => a.Id == id).ToResponse().FirstAsync(ct);
        return Ok(response);
    }

    /// <summary>Orientações de segurança sob medida para os motivos deste alerta.</summary>
    [HttpGet("{id:guid}/guidance")]
    public async Task<ActionResult<GuidanceResponse>> Guidance(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (!await db.Alerts.AnyAsync(a => a.Id == id && a.Account.UserId == userId, ct)) return NotFound();

        var codes = await db.Alerts.AsNoTracking()
            .Where(a => a.Id == id && a.Account.UserId == userId)
            .SelectMany(a => a.Reasons.Select(r => r.RuleCode))
            .ToListAsync(ct);

        return Ok(SecurityGuidance.ForAlert(codes));
    }
}
