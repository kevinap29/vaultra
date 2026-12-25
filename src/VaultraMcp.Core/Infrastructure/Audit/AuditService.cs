using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VaultraMcp.Core.Common;
using VaultraMcp.Core.Common.Security;
using VaultraMcp.Core.Data;
using VaultraMcp.Core.Data.Entities;
using VaultraMcp.Core.Infrastructure.Events;

namespace VaultraMcp.Core.Infrastructure.Audit;

public interface IAuditService
{
    Task RecordAsync(
        string clientLabel,
        string category,
        string action,
        string outcome,
        long latencyMs,
        string detail,
        string? requestId = null,
        string? sourceIp = null,
        CancellationToken ct = default);
}

public sealed class AuditService(
    IDbContextFactory<ControlPlaneDbContext> dbContextFactory,
    ISseEventBroadcaster sseBroadcaster,
    ILogger<AuditService> logger) : IAuditService
{
    public async Task RecordAsync(
        string clientLabel,
        string category,
        string action,
        string outcome,
        long latencyMs,
        string detail,
        string? requestId = null,
        string? sourceIp = null,
        CancellationToken ct = default)
    {
        try
        {
            var now = DateTime.UtcNow;
            var sanitizedDetail = CryptoTokenHelper.RedactSecrets(detail);
            if (sanitizedDetail.Length > 1000)
            {
                sanitizedDetail = sanitizedDetail[..1000] + "...";
            }

            var entity = new McpAuditLogEntity
            {
                Id = CryptoTokenHelper.GenerateShortId("aud"),
                TimestampUtc = now,
                ClientLabel = string.IsNullOrWhiteSpace(clientLabel) ? "Unknown Client" : clientLabel.Trim(),
                Category = category,
                Action = action,
                Outcome = outcome,
                LatencyMs = Math.Max(0, latencyMs),
                Detail = sanitizedDetail,
                RequestId = requestId,
                SourceIp = sourceIp
            };

            await using var db = await dbContextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
            db.AuditLogs.Add(entity);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);

            sseBroadcaster.Publish(VaultraConstants.SseEvents.AuditEntry, new
            {
                id = entity.Id,
                timestampUtc = entity.TimestampUtc,
                clientLabel = entity.ClientLabel,
                category = entity.Category,
                action = entity.Action,
                outcome = entity.Outcome,
                latencyMs = entity.LatencyMs,
                detail = entity.Detail
            });
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Failed to write audit log entry for action {Action}.", action);
        }
    }
}
