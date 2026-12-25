using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VaultraMcp.Core.Common;
using VaultraMcp.Core.Common.Security;
using VaultraMcp.Core.Data;
using VaultraMcp.Core.Infrastructure.Audit;

namespace VaultraMcp.Core.Infrastructure.Auth;

public sealed class McpBearerAuthenticationOptions : AuthenticationSchemeOptions;

public sealed class McpBearerAuthenticationHandler(
    IOptionsMonitor<McpBearerAuthenticationOptions> authOptions,
    ILoggerFactory loggerFactory,
    UrlEncoder encoder,
    IDbContextFactory<ControlPlaneDbContext> dbContextFactory,
    IOptions<VaultraOptions> appOptions,
    IpRateLimiter rateLimiter,
    IAuditService auditService)
    : AuthenticationHandler<McpBearerAuthenticationOptions>(authOptions, loggerFactory, encoder)
{
    public const string StoredByClaimType = "vlt:stored_by";
    public const string ClientLabelClaimType = "vlt:client_label";
    public const string ScopeClaimType = "vlt:scope";

    public const int MaxAuthFailuresPerWindow = 20;
    public const int RateWindowSeconds = 60;
    private static readonly TimeSpan RateWindow = TimeSpan.FromSeconds(RateWindowSeconds);
    private const string RateLimitedJson =
        """{"error":"rate_limited","message":"Too many failed authentication attempts."}""";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("Authorization", out var headerValues))
        {
            return AuthenticateResult.NoResult();
        }

        var clientIp = HttpRequestContextHelper.ResolveClientIp(Context, appOptions.Value);
        var failBucketKey = $"mcp-auth-fail:{clientIp}";

        // Check per-IP failure rate limit BEFORE touching ControlPlaneDbContext / SQLite
        if (rateLimiter.IsExceeded(failBucketKey, MaxAuthFailuresPerWindow, RateWindow))
        {
            Context.Items[VaultraConstants.McpRateLimitedItemKey] = true;
            await RecordRateLimitedAuditAsync(clientIp, "MCP Bearer authentication rate limit exceeded.").ConfigureAwait(false);
            return AuthenticateResult.Fail("Too many failed authentication attempts.");
        }

        var header = headerValues.FirstOrDefault()?.Trim();
        if (string.IsNullOrWhiteSpace(header) ||
            !header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            await RecordFailureAsync(clientIp, failBucketKey, "Invalid Authorization header scheme.").ConfigureAwait(false);
            return AuthenticateResult.Fail("Invalid Authorization header scheme.");
        }

        var token = header["Bearer ".Length..].Trim();
        if (string.IsNullOrWhiteSpace(token))
        {
            await RecordFailureAsync(clientIp, failBucketKey, "Missing bearer token.").ConfigureAwait(false);
            return AuthenticateResult.Fail("Missing bearer token.");
        }

        var hash = CryptoTokenHelper.Sha256Hex(token);
        var now = DateTime.UtcNow;

        await using var db = await dbContextFactory.CreateDbContextAsync(Context.RequestAborted).ConfigureAwait(false);

        if (token.StartsWith(VaultraConstants.TokenPrefixes.AccessToken, StringComparison.Ordinal))
        {
            var access = await db.OAuthAccessTokens
                .FirstOrDefaultAsync(a => a.TokenHash == hash, Context.RequestAborted)
                .ConfigureAwait(false);

            if (access is null || access.RevokedUtc is not null || access.ExpiresUtc <= now)
            {
                await RecordFailureAsync(clientIp, failBucketKey, "OAuth access token is invalid, revoked, or expired.").ConfigureAwait(false);
                return AuthenticateResult.Fail("OAuth access token is invalid, revoked, or expired.");
            }

            if (access.LastUsedUtc is null || (now - access.LastUsedUtc.Value).TotalMinutes >= 1)
            {
                access.LastUsedUtc = now;
                await db.SaveChangesAsync(Context.RequestAborted).ConfigureAwait(false);
            }

            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, access.ClientId),
                new Claim(ClaimTypes.Name, access.ClientLabel),
                new Claim(ClientLabelClaimType, access.ClientLabel),
                new Claim(StoredByClaimType, "oauth"),
                new Claim(ScopeClaimType, access.Scope)
            };

            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
            return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
        }

        var acceptedPatPrefixes = appOptions.Value.Auth.GetAcceptedPatPrefixes();
        if (MatchesAnyPrefix(token, acceptedPatPrefixes))
        {
            var pat = await db.PersonalAccessTokens
                .FirstOrDefaultAsync(p => p.TokenHash == hash, Context.RequestAborted)
                .ConfigureAwait(false);

            if (pat is null || pat.RevokedUtc is not null || (pat.ExpiresUtc is not null && pat.ExpiresUtc <= now))
            {
                await RecordFailureAsync(clientIp, failBucketKey, "Personal access token is invalid, revoked, or expired.").ConfigureAwait(false);
                return AuthenticateResult.Fail("Personal access token is invalid, revoked, or expired.");
            }

            if (pat.LastUsedUtc is null || (now - pat.LastUsedUtc.Value).TotalMinutes >= 1)
            {
                pat.LastUsedUtc = now;
                await db.SaveChangesAsync(Context.RequestAborted).ConfigureAwait(false);
            }

            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, pat.Id),
                new Claim(ClaimTypes.Name, pat.Label),
                new Claim(ClientLabelClaimType, pat.Label),
                new Claim(StoredByClaimType, "pat"),
                new Claim(ScopeClaimType, pat.Scope)
            };

            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
            return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
        }

        await RecordFailureAsync(clientIp, failBucketKey, "Unrecognized bearer token prefix.").ConfigureAwait(false);
        return AuthenticateResult.Fail("Unrecognized bearer token prefix.");
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        if (Context.Items.TryGetValue(VaultraConstants.McpRateLimitedItemKey, out var rateLimited) &&
            rateLimited is true)
        {
            Response.StatusCode = StatusCodes.Status429TooManyRequests;
            Response.Headers["Retry-After"] = RateWindowSeconds.ToString(CultureInfo.InvariantCulture);
            Response.ContentType = "application/json; charset=utf-8";
            await Response.WriteAsync(RateLimitedJson, Context.RequestAborted).ConfigureAwait(false);
            return;
        }

        var origin = appOptions.Value.GetNormalizedPublicOrigin();
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers["WWW-Authenticate"] =
            $"Bearer resource_metadata=\"{origin}/.well-known/oauth-protected-resource\"";
    }

    private Task RecordFailureAsync(string clientIp, string failBucketKey, string sanitizedReason)
    {
        rateLimiter.RecordAndCheckExceeded(failBucketKey, MaxAuthFailuresPerWindow, RateWindow);
        return RecordRateLimitedAuditAsync(clientIp, sanitizedReason);
    }

    private async Task RecordRateLimitedAuditAsync(string clientIp, string sanitizedReason)
    {
        var auditBucketKey = $"mcp-auth-fail-audit:{clientIp}";
        if (rateLimiter.IsExceeded(auditBucketKey, 1, RateWindow))
        {
            return;
        }

        rateLimiter.RecordAndCheckExceeded(auditBucketKey, 1, RateWindow);
        await auditService.RecordAsync(
            $"MCP ({clientIp})",
            VaultraConstants.AuditCategories.DeniedError,
            "mcp_auth_failed",
            VaultraConstants.AuditOutcomes.Denied,
            0,
            sanitizedReason,
            sourceIp: clientIp,
            ct: Context.RequestAborted).ConfigureAwait(false);
    }

    internal static bool MatchesAnyPrefix(string token, IReadOnlyList<string> prefixes)
    {
        foreach (var prefix in prefixes)
        {
            if (!string.IsNullOrEmpty(prefix) && token.StartsWith(prefix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
