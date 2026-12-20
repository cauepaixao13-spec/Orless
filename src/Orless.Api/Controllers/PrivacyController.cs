using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Orless.Api.Auth;
using Orless.Api.Contracts;
using Orless.Api.Data;
using Orless.Api.Domain;
using Orless.Api.Services;

namespace Orless.Api.Controllers;

[ApiController]
[Route("api/privacy")]
public class PrivacyController(AppDbContext db, AuditService audit, ConnectionService connections, RetentionOptions retention) : ControllerBase
{
    /// <summary>O que o ORLESS armazena, o que não armazena e por quanto tempo. Pública, para transparência.</summary>
    [HttpGet("policy")]
    [AllowAnonymous]
    public ActionResult<PrivacyPolicyResponse> Policy() => Ok(new PrivacyPolicyResponse(
        Stored:
        [
            "Nome, e-mail e senha (somente o hash da senha).",
            "Contas e cartões monitorados: apelido, instituição e os 4 últimos dígitos.",
            "Conexões: instituição, estado e validade do consentimento, última sincronização.",
            "Perfil comportamental agregado por conta: contagens, histogramas, horários e hashes de estabelecimentos. Não contém compras individuais.",
            "Alertas: data, descrição resumida, valor, pontuação e motivos, apenas das movimentações sinalizadas.",
            "Trilha de segurança (logins, importações, mudanças de consentimento), sem dados financeiros."
        ],
        NotStored:
        [
            "Senhas, CVV ou códigos de autenticação do banco.",
            "Número completo de cartão.",
            "Arquivos CSV/OFX enviados: são processados em memória e descartados.",
            "Extrato ou histórico detalhado de transações."
        ],
        Retention: new RetentionInfo(retention.AlertDays, retention.DisputedAlertDays, retention.AuditLogDays),
        Revocation: "Ao revogar uma conexão, o provedor é avisado, nenhuma nova sincronização é aceita e os perfis derivados são apagados. " +
                    "Você pode apagar também as contas e os alertas gerados. A revogação no app do banco tem o mesmo efeito para novas coletas.",
        Notes: "Perfis e alertas associados a uma pessoa continuam sendo dados pessoais. Os prazos são configuráveis e devem ser validados juridicamente antes de operação comercial."));

    /// <summary>Exporta os dados do titular (somente derivados; não há extrato para exportar).</summary>
    [HttpGet("export")]
    [Authorize]
    [EnableRateLimiting("heavy")]
    public async Task<ActionResult<PrivacyExport>> Export(CancellationToken ct)
    {
        var userId = User.GetUserId();
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return Unauthorized();

        var accounts = await db.Accounts.AsNoTracking().Where(a => a.UserId == userId).ToListAsync(ct);
        var ids = accounts.Select(a => a.Id).ToList();
        var profiles = (await db.AccountProfiles.AsNoTracking().Where(p => ids.Contains(p.AccountId))
                .Select(p => new { p.AccountId, p.ProfileJson }).ToListAsync(ct))
            .ToDictionary(p => p.AccountId, p => p.ProfileJson);

        var exportAccounts = accounts.Select(a =>
        {
            var r = AccountsController.Map(a, profiles.GetValueOrDefault(a.Id), 0);
            return new ExportAccount(a.Name, a.InstitutionName, a.Last4, a.Type.ToString(), a.IsDemo, r.Profile);
        }).ToList();

        var alerts = await db.Alerts.AsNoTracking().Where(a => a.Account.UserId == userId)
            .OrderByDescending(a => a.CreatedAt)
            .Select(a => new ExportAlert(a.Account.Name, a.OccurredAt, a.MerchantLabel, a.Amount, a.Score, a.Level.ToString(),
                a.Classification.ToString(), a.Status.ToString(), a.Title, a.Explanation,
                a.Reasons.Select(r => new ReasonResponse(r.RuleCode, r.Points, r.Message)).ToList(), a.CreatedAt))
            .ToListAsync(ct);

        var conns = await db.Connections.AsNoTracking().Where(c => c.UserId == userId)
            .Select(c => new ExportConnection(c.InstitutionName, c.Status.ToString(), c.IsDemo, c.Permissions, c.ConsentExpiresAt, c.LastSyncAt, c.CreatedAt))
            .ToListAsync(ct);

        var events = await db.ConsentEvents.AsNoTracking().Where(e => e.UserId == userId)
            .OrderByDescending(e => e.CreatedAt)
            .Select(e => new ExportConsentEvent(e.Connection.InstitutionName, e.Type, e.Detail, e.CreatedAt))
            .ToListAsync(ct);

        var trusted = await db.TrustedMerchants.CountAsync(t => ids.Contains(t.AccountId), ct);
        await audit.WriteAsync(userId, AuditEvents.DataExport, ct: ct);

        return Ok(new PrivacyExport(DateTime.UtcNow, user.Name, user.Email, user.CreatedAt, conns, exportAccounts, alerts, events, trusted,
            "O ORLESS não armazena extratos. Aqui estão apenas os dados derivados e de cadastro associados a você."));
    }

    /// <summary>Apaga alertas, perfis agregados e estabelecimentos reconhecidos, mantendo contas e conexões.</summary>
    [HttpDelete("data")]
    [Authorize]
    [EnableRateLimiting("heavy")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteDerivedData(CancellationToken ct)
    {
        var userId = User.GetUserId();
        var accountIds = await db.Accounts.Where(a => a.UserId == userId).Select(a => a.Id).ToListAsync(ct);
        await db.Alerts.Where(a => accountIds.Contains(a.AccountId)).ExecuteDeleteAsync(ct);
        await db.AccountProfiles.Where(p => accountIds.Contains(p.AccountId)).ExecuteDeleteAsync(ct);
        await db.TrustedMerchants.Where(t => accountIds.Contains(t.AccountId)).ExecuteDeleteAsync(ct);
        await audit.WriteAsync(userId, AuditEvents.DataDeleted, "alertas, perfis e estabelecimentos reconhecidos", ct: ct);
        return NoContent();
    }

    /// <summary>
    /// Exclui a conta e tudo o que está associado a ela. Conexões ativas são revogadas no provedor. Os registros de
    /// segurança já gerados são desvinculados do usuário e expiram pela política de retenção.
    /// </summary>
    [HttpDelete("account")]
    [Authorize]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteAccount(DeleteAccountRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return Unauthorized();

        if (!BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            return BadRequest(new ProblemDetails { Title = "Senha incorreta.", Status = 400 });

        var active = await db.Connections.Where(c => c.UserId == userId && c.Status != ConnectionStatus.Revoked).ToListAsync(ct);
        foreach (var c in active) await connections.RevokeAsync(c, deleteData: true, ct);

        var logs = await db.AuditLogs.Where(a => a.UserId == userId).ToListAsync(ct);
        foreach (var log in logs) log.UserId = null;
        await db.SaveChangesAsync(ct);

        await db.Users.Where(u => u.Id == userId).ExecuteDeleteAsync(ct);
        await audit.WriteAsync(null, AuditEvents.AccountDeleted, ct: ct);
        return NoContent();
    }
}
