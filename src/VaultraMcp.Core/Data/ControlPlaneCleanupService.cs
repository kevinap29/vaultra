using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VaultraMcp.Core.Common;

namespace VaultraMcp.Core.Data;

public sealed record ControlPlaneCleanupResult(
    int DeletedAuthCodes,
    int DeletedConsentRequests,
    int DeletedAdminSessions,
    int DeletedAuditLogs);

/// <summary>
/// Lightweight hourly background maintenance service that prunes expired OAuth consent requests,
/// expired authorization codes, stale admin sessions, and old audit logs beyond configured retention.
/// Uses EF Core LINQ <c>ExecuteDeleteAsync</c> against DB-First SQLite control plane tables.
/// </summary>
public sealed class ControlPlaneCleanupService(
    IDbContextFactory<ControlPlaneDbContext> dbContextFactory,
    IOptions<VaultraOptions> options,
    ILogger<ControlPlaneCleanupService> logger) : BackgroundService
{
    private static readonly TimeSpan InitialDelay = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan CleanupInterval = TimeSpan.FromHours(1);
    private static readonly TimeSpan OAuthEphemeralGracePeriod = TimeSpan.FromHours(24);
    private static readonly TimeSpan AdminSessionGracePeriod = TimeSpan.FromDays(7);
    private const int AuditTrimBatchSize = 1000;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(InitialDelay, stoppingToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return;
        }

        await TryRunCleanupSweepAsync(stoppingToken).ConfigureAwait(false);

        using var timer = new PeriodicTimer(CleanupInterval);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                await TryRunCleanupSweepAsync(stoppingToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    public async Task<ControlPlaneCleanupResult> RunCleanupOnceAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var oauthCutoff = now - OAuthEphemeralGracePeriod;
        var sessionCutoff = now - AdminSessionGracePeriod;
        var retentionDays = Math.Clamp(options.Value.AuditLogRetentionDays, 1, 3650);
        var auditCutoff = now - TimeSpan.FromDays(retentionDays);
        var maxAuditRows = Math.Clamp(options.Value.AuditLogMaxRows, 100, 5_000_000);

        await using var db = await dbContextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);

        var deletedAuthCodes = await db.OAuthAuthCodes
            .Where(c => c.ExpiresUtc < oauthCutoff)
            .ExecuteDeleteAsync(ct)
            .ConfigureAwait(false);

        var deletedConsents = await db.OAuthConsentRequests
            .Where(c => c.ExpiresUtc < oauthCutoff)
            .ExecuteDeleteAsync(ct)
            .ConfigureAwait(false);

        var deletedSessions = await db.AdminSessions
            .Where(s => s.ExpiresUtc < sessionCutoff || (s.RevokedUtc != null && s.RevokedUtc < sessionCutoff))
            .ExecuteDeleteAsync(ct)
            .ConfigureAwait(false);

        var deletedAuditByAge = await db.AuditLogs
            .Where(a => a.TimestampUtc < auditCutoff)
            .ExecuteDeleteAsync(ct)
            .ConfigureAwait(false);

        var deletedAuditByCap = 0;
        var remainingAuditCount = await db.AuditLogs.CountAsync(ct).ConfigureAwait(false);
        if (remainingAuditCount > maxAuditRows)
        {
            var excess = remainingAuditCount - maxAuditRows;
            while (excess > 0)
            {
                var take = Math.Min(excess, AuditTrimBatchSize);
                var oldestIds = await db.AuditLogs
                    .AsNoTracking()
                    .OrderBy(a => a.TimestampUtc)
                    .ThenBy(a => a.Id)
                    .Select(a => a.Id)
                    .Take(take)
                    .ToListAsync(ct)
                    .ConfigureAwait(false);

                if (oldestIds.Count == 0)
                {
                    break;
                }

                var deletedBatch = await db.AuditLogs
                    .Where(a => oldestIds.Contains(a.Id))
                    .ExecuteDeleteAsync(ct)
                    .ConfigureAwait(false);

                deletedAuditByCap += deletedBatch;
                if (deletedBatch == 0)
                {
                    break;
                }

                excess -= deletedBatch;
            }
        }

        var totalDeletedAudit = deletedAuditByAge + deletedAuditByCap;
        if (deletedAuthCodes + deletedConsents + deletedSessions + totalDeletedAudit > 0)
        {
            logger.LogInformation(
                "Control-plane cleanup pruned auth_codes={AuthCodes}, consents={Consents}, sessions={Sessions}, audit_logs={AuditLogs}.",
                deletedAuthCodes,
                deletedConsents,
                deletedSessions,
                totalDeletedAudit);
        }

        return new ControlPlaneCleanupResult(deletedAuthCodes, deletedConsents, deletedSessions, totalDeletedAudit);
    }

    private async Task TryRunCleanupSweepAsync(CancellationToken ct)
    {
        try
        {
            await RunCleanupOnceAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Control-plane cleanup sweep failed.");
        }
    }
}
