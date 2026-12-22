using Microsoft.EntityFrameworkCore;
using Orless.Api.Data;
using Orless.Api.Domain;
using Orless.Api.Risk;

namespace Orless.Api.Services;

/// <summary>Registra eventos de segurança. Nunca recebe dado financeiro, senha nem e-mail em claro.</summary>
public class AuditService(AppDbContext db, TimeProvider clock)
{
    private const int MaxFailures = 5;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    public async Task WriteAsync(Guid? userId, string evt, string? detail = null, string? actorKey = null, CancellationToken ct = default)
    {
        db.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            Event = evt,
            Detail = detail is { Length: > 200 } ? detail[..200] : detail,
            ActorKey = actorKey,
            CreatedAt = clock.GetUtcNow().UtcDateTime
        });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Identificador pseudonimizado de quem tenta autenticar (hash do e-mail), usado no bloqueio temporário.</summary>
    public static string ActorKeyFor(string email) => MerchantKey.Hash(email.Trim().ToLowerInvariant(), "audit-actor");

    public async Task<bool> IsLockedOutAsync(string actorKey, CancellationToken ct)
    {
        var since = clock.GetUtcNow().UtcDateTime - Window;
        var failures = await db.AuditLogs.CountAsync(a => a.ActorKey == actorKey && a.Event == AuditEvents.LoginFailure && a.CreatedAt >= since, ct);
        return failures >= MaxFailures;
    }
}

public static class AuditEvents
{
    public const string Register = "REGISTER";
    public const string LoginSuccess = "LOGIN_SUCCESS";
    public const string LoginFailure = "LOGIN_FAILURE";
    public const string PasswordChanged = "PASSWORD_CHANGED";
    public const string Import = "IMPORT";
    public const string ConnectionCreated = "CONNECTION_CREATED";
    public const string ConnectionSync = "CONNECTION_SYNC";
    public const string ConnectionRevoked = "CONNECTION_REVOKED";
    public const string ConnectionDeleted = "CONNECTION_DELETED";
    public const string AlertStatus = "ALERT_STATUS";
    public const string DataExport = "DATA_EXPORT";
    public const string DataDeleted = "DATA_DELETED";
    public const string AccountDeleted = "ACCOUNT_DELETED";
}
