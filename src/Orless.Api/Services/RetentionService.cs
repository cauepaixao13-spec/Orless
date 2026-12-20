using Microsoft.EntityFrameworkCore;
using Orless.Api.Data;
using Orless.Api.Domain;

namespace Orless.Api.Services;

/// <summary>
/// Aplica a política de retenção: apaga alertas e logs vencidos e marca consentimentos expirados.
/// Roda ao iniciar e a cada 6 horas. Prazos em <see cref="RetentionOptions"/>.
/// </summary>
public class RetentionService(IServiceScopeFactory scopes, RetentionOptions options, TimeProvider clock, ILogger<RetentionService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try { await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken); } catch (OperationCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try { await PurgeAsync(stoppingToken); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Falha ao aplicar a política de retenção.");
            }

            try { await Task.Delay(TimeSpan.FromHours(6), stoppingToken); } catch (OperationCanceledException) { return; }
        }
    }

    public async Task PurgeAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var connections = scope.ServiceProvider.GetRequiredService<ConnectionService>();
        var now = clock.GetUtcNow().UtcDateTime;

        var alertLimit = now.AddDays(-options.AlertDays);
        var disputedLimit = now.AddDays(-options.DisputedAlertDays);
        var auditLimit = now.AddDays(-options.AuditLogDays);

        var alerts = await db.Alerts.Where(a =>
            (a.Status != AlertStatus.Disputed && a.Status != AlertStatus.ConfirmedFraud && a.CreatedAt < alertLimit) ||
            a.CreatedAt < disputedLimit).ExecuteDeleteAsync(ct);
        var logs = await db.AuditLogs.Where(a => a.CreatedAt < auditLimit).ExecuteDeleteAsync(ct);
        var expired = await connections.ExpireDueAsync(ct);

        logger.LogInformation("Retenção: {Alerts} alertas, {Logs} logs removidos; {Expired} consentimentos expirados.", alerts, logs, expired);
    }
}
