using Microsoft.EntityFrameworkCore;
using Orless.Api.Data;
using Orless.Api.Domain;
using Orless.Api.Providers;

namespace Orless.Api.Services;

public record SyncOutcome(ConnectionStatus Status, string Message, int AccountsSynced, int TransactionsAnalyzed, int AlertsCreated);

/// <summary>
/// Gerencia conexões e consentimentos sobre qualquer <see cref="IFinancialProvider"/>: criação, sincronização incremental,
/// expiração, revogação e tratamento de falhas do provedor. Não conhece detalhes de nenhum fornecedor específico.
/// </summary>
public class ConnectionService(
    AppDbContext db, FinancialProviderRegistry registry, AnalysisService analysis, AuditService audit, TimeProvider clock)
{
    private static readonly TimeSpan InitialWindow = TimeSpan.FromDays(60);

    public async Task<(FinancialConnection? Connection, string? Error, int ErrorStatus)> CreateAsync(
        Guid userId, string providerCode, string institutionCode, IReadOnlyList<string> permissions, CancellationToken ct)
    {
        var provider = registry.Find(providerCode);
        if (provider is null) return (null, "Provedor desconhecido ou desativado.", StatusCodes.Status400BadRequest);

        var now = clock.GetUtcNow().UtcDateTime;
        var institutions = await provider.ListInstitutionsAsync(ct);
        var institution = institutions.Value?.FirstOrDefault(i => i.Code == institutionCode);
        if (institution is null) return (null, "Instituição não disponível neste provedor.", StatusCodes.Status400BadRequest);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await db.LockUserAsync(userId, ct)) return (null, "Sessão inválida.", StatusCodes.Status401Unauthorized);

        var previous = await db.Connections
            .Where(c => c.UserId == userId && c.ProviderCode == provider.Code && c.InstitutionCode == institution.Code)
            .ToListAsync(ct);
        if (previous.Any(c => c.Status is not (ConnectionStatus.Revoked or ConnectionStatus.Expired) && c.ConsentExpiresAt > now))
            return (null, "Você já está conectado a esta instituição. Desconecte a conexão atual antes de criar outra.", StatusCodes.Status409Conflict);

        // Uma tentativa anterior que nunca obteve consentimento é reaproveitada, em vez de acumular conexões com falha.
        var connection = previous.FirstOrDefault(c => c.ConsentExpiresAt is null && c.Status != ConnectionStatus.Revoked);
        if (connection is null)
        {
            connection = new FinancialConnection { UserId = userId, ProviderCode = provider.Code, InstitutionCode = institution.Code };
            db.Connections.Add(connection);
        }
        connection.InstitutionName = institution.Name;
        connection.IsDemo = provider.IsDemo;
        connection.Status = ConnectionStatus.Pending;
        connection.LastError = null;
        connection.CreatedAt = now;

        var grant = await provider.CreateConsentAsync(new ConsentRequest(userId, institutionCode, permissions), ct);
        if (!grant.Ok)
        {
            var (status, message) = MapFailure(grant.Failure);
            connection.Status = status;
            connection.LastError = message;
            connection.ExternalConsentId = "n/a";
            db.ConsentEvents.Add(Event(connection, userId, "CONSENT_FAILED", message, now));
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return (connection, null, 0);
        }

        connection.ExternalConsentId = grant.Value!.ExternalConsentId;
        connection.ConsentExpiresAt = grant.Value.ExpiresAtUtc;
        connection.Permissions = string.Join(',', grant.Value.Permissions);
        connection.Status = ConnectionStatus.Active;
        db.ConsentEvents.Add(Event(connection, userId, "CONSENT_GRANTED", $"Validade até {grant.Value.ExpiresAtUtc:yyyy-MM-dd HH:mm} UTC", now));

        var accounts = await provider.ListAccountsAsync(connection.ExternalConsentId, ct);
        if (accounts.Ok)
        {
            // Ao reconectar depois de expirar ou revogar, as contas mantidas passam para a nova conexão (com perfil e alertas),
            // em vez de aparecerem duplicadas.
            var previousIds = previous.Where(c => c.Id != connection.Id).Select(c => (Guid?)c.Id).ToList();
            var orphans = await db.Accounts.Where(a => previousIds.Contains(a.ConnectionId))
                .OrderByDescending(a => a.CreatedAt).ToListAsync(ct);

            foreach (var a in accounts.Value!)
            {
                var kept = orphans.FirstOrDefault(o => o.ExternalAccountId == a.ExternalId)
                    ?? orphans.FirstOrDefault(o => o.Type == a.Type && o.Name == a.DisplayName && o.Last4 == a.Last4);
                if (kept is not null)
                {
                    orphans.Remove(kept);
                    kept.Connection = connection;
                    kept.ExternalAccountId = a.ExternalId;
                    continue;
                }

                db.Accounts.Add(new FinancialAccount
                {
                    UserId = userId,
                    Connection = connection,
                    ExternalAccountId = a.ExternalId,
                    Name = a.DisplayName,
                    InstitutionName = connection.InstitutionName,
                    Last4 = a.Last4,
                    Type = a.Type,
                    IsDemo = provider.IsDemo,
                    CreatedAt = now
                });
            }
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        await audit.WriteAsync(userId, AuditEvents.ConnectionCreated, $"{provider.Code}/{institution.Code}", ct: ct);
        return (connection, null, 0);
    }

    public async Task<SyncOutcome> SyncAsync(FinancialConnection connection, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;

        if (connection.Status is ConnectionStatus.Revoked)
            return new SyncOutcome(connection.Status, "A conexão foi revogada e não pode ser sincronizada.", 0, 0, 0);

        // Conexão que nunca obteve consentimento (falha na criação) não pode virar "ativa" por sincronização.
        if (connection.ConsentExpiresAt is null)
            return new SyncOutcome(connection.Status, connection.LastError ?? "Esta conexão não tem consentimento ativo. Remova e crie novamente.", 0, 0, 0);

        if (connection.ConsentExpiresAt is { } expires && expires <= now)
        {
            await MarkAsync(connection, ConnectionStatus.Expired, "O consentimento expirou. Crie uma nova conexão para voltar a monitorar.", "CONSENT_EXPIRED", now, ct);
            return new SyncOutcome(connection.Status, connection.LastError!, 0, 0, 0);
        }

        var provider = registry.Find(connection.ProviderCode);
        if (provider is null)
        {
            await MarkAsync(connection, ConnectionStatus.Error, "Provedor indisponível nesta instalação.", null, now, ct);
            return new SyncOutcome(connection.Status, connection.LastError!, 0, 0, 0);
        }

        var accounts = await db.Accounts.Where(a => a.ConnectionId == connection.Id).ToListAsync(ct);
        int synced = 0, analyzed = 0, alerts = 0;

        foreach (var account in accounts)
        {
            var watermark = await db.AccountProfiles.AsNoTracking()
                .Where(p => p.AccountId == account.Id).Select(p => p.WatermarkUtc).FirstOrDefaultAsync(ct);
            var from = watermark?.AddDays(-1) ?? now - InitialWindow;

            var fetched = await provider.GetTransactionsAsync(connection.ExternalConsentId, account.ExternalAccountId ?? string.Empty, from, now, ct);
            if (!fetched.Ok)
            {
                var (status, message) = MapFailure(fetched.Failure);
                await MarkAsync(connection, status, message, status == ConnectionStatus.Expired ? "CONSENT_EXPIRED" : null, now, ct);
                return new SyncOutcome(connection.Status, message, synced, analyzed, alerts);
            }

            var batch = fetched.Value!.Select(ProviderNormalizer.ToTx).Where(t => t is not null).Select(t => t!).ToList();
            var outcome = await analysis.AnalyzeAsync(account, batch, learn: true, ct);
            synced++;
            analyzed += outcome.Analyzed;
            alerts += outcome.AlertsCreated;
        }

        connection.Status = ConnectionStatus.Active;
        connection.LastSyncAt = now;
        connection.LastSyncStatus = "OK";
        connection.LastError = null;
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync(connection.UserId, AuditEvents.ConnectionSync, $"contas={synced}; alertas={alerts}", ct: ct);
        return new SyncOutcome(connection.Status, "Sincronização concluída.", synced, analyzed, alerts);
    }

    /// <summary>
    /// Revogar interrompe o acesso: o provedor é avisado, a conexão passa a Revoked, nenhuma nova sincronização é aceita
    /// e os perfis derivados são apagados. Com deleteData, contas e alertas gerados também são excluídos.
    /// </summary>
    public async Task RevokeAsync(FinancialConnection connection, bool deleteData, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var provider = registry.Find(connection.ProviderCode);
        string detail = "Revogado pelo usuário.";

        var alreadyRevoked = connection.Status == ConnectionStatus.Revoked;
        if (provider is not null && !alreadyRevoked && connection.ConsentExpiresAt is not null)
        {
            var result = await provider.RevokeConsentAsync(connection.ExternalConsentId, ct);
            if (!result.Ok) detail = "Revogado localmente; o provedor não confirmou a revogação (verifique no banco).";
        }

        // Repetir a revogação é permitido (ex.: para apagar os dados depois), mas não gera novo evento nem muda a data.
        if (!alreadyRevoked)
        {
            connection.Status = ConnectionStatus.Revoked;
            connection.RevokedAt = now;
            db.ConsentEvents.Add(Event(connection, connection.UserId, "CONSENT_REVOKED", detail, now));
        }

        var accountIds = await db.Accounts.Where(a => a.ConnectionId == connection.Id).Select(a => a.Id).ToListAsync(ct);
        await db.AccountProfiles.Where(p => accountIds.Contains(p.AccountId)).ExecuteDeleteAsync(ct);
        if (deleteData)
            await db.Accounts.Where(a => a.ConnectionId == connection.Id).ExecuteDeleteAsync(ct);

        await db.SaveChangesAsync(ct);
        await audit.WriteAsync(connection.UserId, AuditEvents.ConnectionRevoked, deleteData ? "com exclusão de dados" : "mantendo alertas", ct: ct);
    }

    /// <summary>
    /// Apaga de vez uma conexão encerrada (revogada, expirada ou que nunca obteve consentimento), com contas, perfis, alertas
    /// e histórico do consentimento. Devolve false se ela ainda tem consentimento válido: é preciso desconectar antes.
    /// </summary>
    public async Task<bool> DeleteAsync(FinancialConnection connection, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var closed = connection.Status is ConnectionStatus.Revoked or ConnectionStatus.Expired
            || connection.ConsentExpiresAt is null || connection.ConsentExpiresAt <= now;
        if (!closed) return false;

        await db.Connections.Where(c => c.Id == connection.Id).ExecuteDeleteAsync(ct);   // o banco apaga o restante em cascata
        await audit.WriteAsync(connection.UserId, AuditEvents.ConnectionDeleted, ct: ct);
        return true;
    }

    /// <summary>Marca como expiradas as conexões cujo consentimento venceu.</summary>
    public async Task<int> ExpireDueAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var due = await db.Connections
            .Where(c => (c.Status == ConnectionStatus.Active || c.Status == ConnectionStatus.ProviderUnavailable || c.Status == ConnectionStatus.Error)
                && c.ConsentExpiresAt != null && c.ConsentExpiresAt <= now)
            .ToListAsync(ct);
        foreach (var c in due)
        {
            c.Status = ConnectionStatus.Expired;
            c.LastError = "O consentimento expirou.";
            db.ConsentEvents.Add(Event(c, c.UserId, "CONSENT_EXPIRED", null, now));
        }
        if (due.Count > 0) await db.SaveChangesAsync(ct);
        return due.Count;
    }

    private async Task MarkAsync(FinancialConnection c, ConnectionStatus status, string message, string? eventType, DateTime now, CancellationToken ct)
    {
        c.Status = status;
        c.LastError = message;
        c.LastSyncStatus = "FALHOU";
        if (eventType is not null) db.ConsentEvents.Add(Event(c, c.UserId, eventType, message, now));
        await db.SaveChangesAsync(ct);
    }

    private static ConsentEvent Event(FinancialConnection c, Guid userId, string type, string? detail, DateTime now) =>
        new() { Connection = c, UserId = userId, Type = type, Detail = detail, CreatedAt = now };

    private static (ConnectionStatus, string) MapFailure(ProviderFailure failure) => failure switch
    {
        ProviderFailure.Unavailable => (ConnectionStatus.ProviderUnavailable, "O provedor está indisponível no momento. Tente novamente mais tarde."),
        ProviderFailure.ConsentExpired => (ConnectionStatus.Expired, "O consentimento expirou. Crie uma nova conexão para voltar a monitorar."),
        ProviderFailure.ConsentRevoked => (ConnectionStatus.Revoked, "O consentimento foi revogado na instituição."),
        ProviderFailure.RateLimited => (ConnectionStatus.Active, "Limite de consultas do provedor atingido. Tente novamente em alguns minutos."),
        ProviderFailure.Unauthorized => (ConnectionStatus.Error, "Falha de autorização com o provedor."),
        _ => (ConnectionStatus.Error, "Erro inesperado ao consultar o provedor.")
    };
}
