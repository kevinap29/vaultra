using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using VaultraMcp.Core.Common;
using VaultraMcp.Core.Common.Security;
using VaultraMcp.Core.Data;
using VaultraMcp.Core.Data.Entities;
using VaultraMcp.Core.Infrastructure.Audit;
using VaultraMcp.Core.Infrastructure.Events;

namespace VaultraMcp.Core.Infrastructure.Auth;

public sealed record AdminSessionInfo(bool Authenticated, string? SessionId, DateTime? ExpiresUtc);

public sealed record AdminLoginResult(
    bool Succeeded,
    int StatusCode,
    string? RawCookieToken,
    DateTime? ExpiresUtc,
    string? ErrorMessage);

public interface IAdminAuthService
{
    bool VerifyOwnerPassphrase(string? passphrase);
    Task<AdminLoginResult> LoginAsync(string? passphrase, string clientIp, string userAgent, CancellationToken ct = default);
    Task<AdminSessionInfo> ValidateSessionCookieAsync(string? rawCookieToken, CancellationToken ct = default);
    Task<bool> IsSessionActiveAsync(string sessionId, CancellationToken ct = default);
    Task LogoutAsync(string? rawCookieToken, string clientIp, CancellationToken ct = default);
}

public sealed class AdminAuthService(
    IDbContextFactory<ControlPlaneDbContext> dbContextFactory,
    IOptions<VaultraOptions> options,
    IpRateLimiter rateLimiter,
    IAuditService auditService,
    ISseEventBroadcaster sseBroadcaster,
    IHostEnvironment environment) : IAdminAuthService
{
    private const int MaxLoginFailuresPerMinute = 5;
    private static readonly TimeSpan LoginRateWindow = TimeSpan.FromMinutes(1);

    public bool VerifyOwnerPassphrase(string? passphrase)
    {
        if (string.IsNullOrEmpty(passphrase))
        {
            return false;
        }

        var auth = options.Value.Auth;
        if (!string.IsNullOrWhiteSpace(auth.OwnerPassphraseHash))
        {
            return CryptoTokenHelper.VerifyPassphrasePbkdf2(passphrase, auth.OwnerPassphraseHash);
        }

        if ((environment.IsDevelopment() || environment.IsEnvironment("Testing")) &&
            !string.IsNullOrWhiteSpace(auth.DevOwnerPassphrase))
        {
            return CryptoTokenHelper.FixedTimeEqualsAscii(passphrase, auth.DevOwnerPassphrase);
        }

        return false;
    }

    public async Task<AdminLoginResult> LoginAsync(
        string? passphrase,
        string clientIp,
        string userAgent,
        CancellationToken ct = default)
    {
        var rateKey = $"admin_login:{clientIp}";
        if (rateLimiter.IsExceeded(rateKey, MaxLoginFailuresPerMinute, LoginRateWindow))
        {
            await auditService.RecordAsync(
                $"Admin ({clientIp})",
                VaultraConstants.AuditCategories.DeniedError,
                "admin_login",
                VaultraConstants.AuditOutcomes.Denied,
                1,
                "Rate limit exceeded on admin login.",
                sourceIp: clientIp,
                ct: ct).ConfigureAwait(false);

            return new AdminLoginResult(false, StatusCodes.Status429TooManyRequests, null, null, "Too many failed login attempts. Retry in 60 seconds.");
        }

        if (!VerifyOwnerPassphrase(passphrase))
        {
            rateLimiter.RecordAndCheckExceeded(rateKey, MaxLoginFailuresPerMinute, LoginRateWindow);
            await auditService.RecordAsync(
                $"Admin ({clientIp})",
                VaultraConstants.AuditCategories.DeniedError,
                "admin_login",
                VaultraConstants.AuditOutcomes.Denied,
                2,
                "Invalid owner passphrase.",
                sourceIp: clientIp,
                ct: ct).ConfigureAwait(false);

            return new AdminLoginResult(false, StatusCodes.Status401Unauthorized, null, null, "Invalid owner passphrase.");
        }

        rateLimiter.Reset(rateKey);

        var now = DateTime.UtcNow;
        var ttlHours = Math.Clamp(options.Value.Auth.AdminSessionHours, 1, 168);
        var expiresUtc = now.AddHours(ttlHours);
        var rawToken = CryptoTokenHelper.GenerateToken(VaultraConstants.TokenPrefixes.AdminSession, 32);

        var entity = new AdminSessionEntity
        {
            Id = CryptoTokenHelper.GenerateShortId("sess"),
            SessionTokenHash = CryptoTokenHelper.Sha256Hex(rawToken),
            ClientIp = clientIp,
            UserAgent = userAgent.Length > 256 ? userAgent[..256] : userAgent,
            CreatedUtc = now,
            ExpiresUtc = expiresUtc,
            LastSeenUtc = now
        };

        await using var db = await dbContextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        db.AdminSessions.Add(entity);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        await auditService.RecordAsync(
            "Owner Dashboard",
            VaultraConstants.AuditCategories.Admin,
            "admin_login",
            VaultraConstants.AuditOutcomes.Success,
            3,
            $"Admin session created ({entity.Id}).",
            sourceIp: clientIp,
            ct: ct).ConfigureAwait(false);

        return new AdminLoginResult(true, StatusCodes.Status200OK, rawToken, expiresUtc, null);
    }

    public async Task<AdminSessionInfo> ValidateSessionCookieAsync(string? rawCookieToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(rawCookieToken) ||
            !rawCookieToken.StartsWith(VaultraConstants.TokenPrefixes.AdminSession, StringComparison.Ordinal))
        {
            return new AdminSessionInfo(false, null, null);
        }

        var hash = CryptoTokenHelper.Sha256Hex(rawCookieToken.Trim());
        var now = DateTime.UtcNow;

        await using var db = await dbContextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var session = await db.AdminSessions
            .FirstOrDefaultAsync(s => s.SessionTokenHash == hash, ct)
            .ConfigureAwait(false);

        if (session is null || session.RevokedUtc is not null || session.ExpiresUtc <= now)
        {
            return new AdminSessionInfo(false, null, null);
        }

        if (session.LastSeenUtc is null || (now - session.LastSeenUtc.Value).TotalMinutes >= 5)
        {
            session.LastSeenUtc = now;
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }

        return new AdminSessionInfo(true, session.Id, session.ExpiresUtc);
    }

    public async Task<bool> IsSessionActiveAsync(string sessionId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return false;
        }

        var now = DateTime.UtcNow;
        await using var db = await dbContextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        return await db.AdminSessions
            .AsNoTracking()
            .AnyAsync(s => s.Id == sessionId && s.RevokedUtc == null && s.ExpiresUtc > now, ct)
            .ConfigureAwait(false);
    }

    public async Task LogoutAsync(string? rawCookieToken, string clientIp, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(rawCookieToken))
        {
            return;
        }

        var hash = CryptoTokenHelper.Sha256Hex(rawCookieToken.Trim());
        await using var db = await dbContextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var session = await db.AdminSessions
            .FirstOrDefaultAsync(s => s.SessionTokenHash == hash, ct)
            .ConfigureAwait(false);

        if (session is not null)
        {
            if (session.RevokedUtc is null)
            {
                session.RevokedUtc = DateTime.UtcNow;
                await db.SaveChangesAsync(ct).ConfigureAwait(false);

                // Disconnect active SSE streams immediately upon revocation BEFORE emitting audit events.
                sseBroadcaster.DisconnectSession(session.Id);

                await auditService.RecordAsync(
                    "Owner Dashboard",
                    VaultraConstants.AuditCategories.Admin,
                    "admin_logout",
                    VaultraConstants.AuditOutcomes.Revoked,
                    1,
                    $"Admin session revoked ({session.Id}).",
                    sourceIp: clientIp,
                    ct: ct).ConfigureAwait(false);
            }
            else
            {
                sseBroadcaster.DisconnectSession(session.Id);
            }
        }
    }
}
