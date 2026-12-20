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
[Route("api/accounts")]
public class AccountsController(AppDbContext db) : ControllerBase
{
    private const int MaxAccountsPerUser = 10;

    /// <summary>Contas e cartões monitorados, com indicadores do perfil agregado (nunca transações).</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AccountResponse>>> List(CancellationToken ct)
    {
        var userId = User.GetUserId();
        var accounts = await db.Accounts.AsNoTracking().Where(a => a.UserId == userId).OrderBy(a => a.Name).ToListAsync(ct);
        var ids = accounts.Select(a => a.Id).ToList();

        var profiles = (await db.AccountProfiles.AsNoTracking()
                .Where(p => ids.Contains(p.AccountId))
                .Select(p => new { p.AccountId, p.ProfileJson })
                .ToListAsync(ct))
            .ToDictionary(p => p.AccountId, p => p.ProfileJson);

        var openAlerts = (await db.Alerts.AsNoTracking()
                .Where(a => ids.Contains(a.AccountId) && a.Status == AlertStatus.Open)
                .Select(a => a.AccountId)
                .ToListAsync(ct))
            .GroupBy(x => x)
            .ToDictionary(g => g.Key, g => g.Count());

        return Ok(accounts.Select(a => Map(a, profiles.GetValueOrDefault(a.Id), openAlerts.GetValueOrDefault(a.Id))).ToList());
    }

    /// <summary>Cadastra uma conta/cartão para importação manual (somente nome, instituição e 4 últimos dígitos).</summary>
    [HttpPost]
    [ProducesResponseType(typeof(AccountResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CreateAccountRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();

        if (await db.Accounts.CountAsync(a => a.UserId == userId, ct) >= MaxAccountsPerUser)
            return Conflict(new ProblemDetails { Title = $"Limite de {MaxAccountsPerUser} contas atingido.", Status = 409 });

        var account = new FinancialAccount
        {
            UserId = userId,
            Name = request.Name.Trim(),
            InstitutionName = request.InstitutionName.Trim(),
            Last4 = request.Last4,
            Type = request.Type
        };

        db.Accounts.Add(account);
        await db.SaveChangesAsync(ct);
        return StatusCode(StatusCodes.Status201Created, Map(account, null, 0));
    }

    /// <summary>Remove a conta, o perfil agregado e os alertas.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var deleted = await db.Accounts.Where(a => a.Id == id && a.UserId == userId).ExecuteDeleteAsync(ct);
        return deleted == 0 ? NotFound() : NoContent();
    }

    internal static AccountResponse Map(FinancialAccount a, string? profileJson, int openAlerts)
    {
        ProfileSummary? summary = null;
        if (profileJson is not null)
        {
            var p = BehaviorProfile.Deserialize(profileJson);
            summary = new ProfileSummary(p.DebitCount, p.Watermark, p.Quantile(0.25), p.Quantile(0.75),
                Math.Round(p.NightShare * 100m, 1), p.KnownMerchants.Count);
        }
        return new AccountResponse(a.Id, a.Name, a.InstitutionName, a.Last4, a.Type, a.IsDemo, a.ConnectionId, a.CreatedAt, openAlerts, summary);
    }
}
