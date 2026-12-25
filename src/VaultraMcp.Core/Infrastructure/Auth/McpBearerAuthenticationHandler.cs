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

namespace VaultraMcp.Core.Infrastructure.Auth;

public sealed class McpBearerAuthenticationOptions : AuthenticationSchemeOptions;

public sealed class McpBearerAuthenticationHandler(
    IOptionsMonitor<McpBearerAuthenticationOptions> authOptions,
    ILoggerFactory loggerFactory,
    UrlEncoder encoder,
    IDbContextFactory<ControlPlaneDbContext> dbContextFactory,
    IOptions<VaultraOptions> appOptions)
    : AuthenticationHandler<McpBearerAuthenticationOptions>(authOptions, loggerFactory, encoder)
{
    public const string StoredByClaimType = "vlt:stored_by";
    public const string ClientLabelClaimType = "vlt:client_label";
    public const string ScopeClaimType = "vlt:scope";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("Authorization", out var headerValues))
        {
            return AuthenticateResult.NoResult();
        }

        var header = headerValues.FirstOrDefault()?.Trim();
        if (string.IsNullOrWhiteSpace(header) ||
            !header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.Fail("Invalid Authorization header scheme.");
        }

        var token = header["Bearer ".Length..].Trim();
        if (string.IsNullOrWhiteSpace(token))
        {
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

        return AuthenticateResult.Fail("Unrecognized bearer token prefix.");
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        var origin = appOptions.Value.GetNormalizedPublicOrigin();
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers["WWW-Authenticate"] =
            $"Bearer resource_metadata=\"{origin}/.well-known/oauth-protected-resource\"";
        return Task.CompletedTask;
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
