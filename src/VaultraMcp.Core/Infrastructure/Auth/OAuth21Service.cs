using System.Data;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using VaultraMcp.Core.Common;
using VaultraMcp.Core.Common.Security;
using VaultraMcp.Core.Data;
using VaultraMcp.Core.Data.Entities;
using VaultraMcp.Core.Infrastructure.Audit;
using VaultraMcp.Core.Infrastructure.Events;

namespace VaultraMcp.Core.Infrastructure.Auth;

public sealed record OAuthAuthorizeStartInput(
    string? ResponseType,
    string? ClientId,
    string? RedirectUri,
    string? Scope,
    string? State,
    string? CodeChallenge,
    string? CodeChallengeMethod,
    string SourceIp,
    string UserAgent,
    bool HasAdminSession,
    string CspNonce);

public sealed record OAuthAuthorizeStartOutput(
    int StatusCode,
    string? RequestId,
    string? PollCookieToken,
    string? HtmlBody,
    string? ErrorCode,
    string? ErrorDescription,
    int? RetryAfterSeconds = null,
    string? RedirectOrigin = null);

public sealed record OAuthAuthorizeDecisionOutput(
    int StatusCode,
    string? RedirectUrl,
    string? ErrorCode,
    string? ErrorDescription);

public sealed record OAuthConsentStatusOutput(
    int StatusCode,
    string Status,
    string? RedirectUrl,
    int ExpiresInSeconds,
    string? Message);

public sealed record OAuthTokenExchangeInput(
    string? GrantType,
    string? ClientId,
    string? ClientSecret,
    string? Code,
    string? RedirectUri,
    string? CodeVerifier,
    string? RefreshToken,
    string SourceIp);

public sealed record OAuthTokenExchangeOutput(
    int StatusCode,
    string? AccessToken = null,
    string? TokenType = null,
    int ExpiresIn = 0,
    string? RefreshToken = null,
    string? Scope = null,
    string? Error = null,
    string? ErrorDescription = null,
    int? RetryAfterSeconds = null);

public sealed record OAuthRevokeInput(
    string? ClientId,
    string? ClientSecret,
    string? Token,
    string? TokenTypeHint,
    string SourceIp);

public sealed record OAuthRevokeOutput(
    int StatusCode,
    string? Error = null,
    string? ErrorDescription = null,
    int? RetryAfterSeconds = null);

public interface IOAuth21Service
{
    Task<OAuthAuthorizeStartOutput> StartAuthorizeAsync(OAuthAuthorizeStartInput input, CancellationToken ct = default);

    Task<OAuthAuthorizeDecisionOutput> SubmitAuthorizeDecisionAsync(
        string reqId,
        string? pollCookieToken,
        bool approve,
        string? passphrase,
        bool hasAdminSession,
        string sourceIp,
        CancellationToken ct = default);

    Task<OAuthConsentStatusOutput> GetConsentStatusAsync(string reqId, string? pollCookieToken, CancellationToken ct = default);

    Task<Result<string>> ResolveConsentFromDashboardAsync(
        string reqId,
        bool approve,
        string? reason,
        string sourceIp,
        CancellationToken ct = default);

    Task<OAuthTokenExchangeOutput> ExchangeTokenAsync(OAuthTokenExchangeInput input, CancellationToken ct = default);
    Task<OAuthRevokeOutput> RevokeTokenAsync(OAuthRevokeInput input, CancellationToken ct = default);
}

public sealed partial class OAuth21Service(
    IDbContextFactory<ControlPlaneDbContext> dbContextFactory,
    IAdminAuthService adminAuthService,
    IpRateLimiter rateLimiter,
    IAuditService auditService,
    ISseEventBroadcaster sseBroadcaster,
    IOptions<VaultraOptions> options) : IOAuth21Service
{
    private const int MaxAuthorizeRequestsPerMinute = 10;
    private const int MaxClientAuthFailuresPerMinute = 10;
    private const int MaxScopeLength = 128;
    private static readonly TimeSpan RateWindow = TimeSpan.FromMinutes(1);

    [GeneratedRegex(@"^[A-Za-z0-9_-]{43,128}$", RegexOptions.Compiled, 100)]
    private static partial Regex PkceRegex();

    /// <summary>
    /// Supports both RFC 6749 <c>client_secret_basic</c> (with <see cref="Uri.UnescapeDataString"/>)
    /// and <c>client_secret_post</c>.
    /// </summary>
    public static (string? ClientId, string? ClientSecret) ExtractClientCredentials(
        HttpRequest request,
        IFormCollection form)
    {
        if (request.Headers.TryGetValue("Authorization", out var authHeaderValues))
        {
            var authHeader = authHeaderValues.FirstOrDefault()?.Trim();
            if (!string.IsNullOrWhiteSpace(authHeader) &&
                authHeader.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
            {
                var encoded = authHeader["Basic ".Length..].Trim();
                try
                {
                    var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(encoded));
                    var colonIndex = decoded.IndexOf(':');
                    if (colonIndex > 0)
                    {
                        var rawId = decoded[..colonIndex];
                        var rawSecret = decoded[(colonIndex + 1)..];
                        return (UnescapeFormComponent(rawId), UnescapeFormComponent(rawSecret));
                    }
                }
                catch (FormatException)
                {
                    return (null, null);
                }
            }
        }

        return (form["client_id"].FirstOrDefault(), form["client_secret"].FirstOrDefault());
    }

    private static string UnescapeFormComponent(string value) =>
        Uri.UnescapeDataString(value.Replace("+", "%20", StringComparison.Ordinal));

    public async Task<OAuthAuthorizeStartOutput> StartAuthorizeAsync(OAuthAuthorizeStartInput input, CancellationToken ct = default)
    {
        var rateKey = $"oauth_authorize:{input.SourceIp}";
        if (rateLimiter.RecordAndCheckExceeded(rateKey, MaxAuthorizeRequestsPerMinute, RateWindow))
        {
            return new OAuthAuthorizeStartOutput(
                StatusCodes.Status429TooManyRequests,
                null,
                null,
                null,
                "temporarily_unavailable",
                "Too many authorization requests. Retry after 60 seconds.",
                60);
        }

        if (!string.Equals(input.ResponseType?.Trim(), "code", StringComparison.Ordinal))
        {
            return BadAuthorize("unsupported_response_type", "Only response_type=code is supported.");
        }

        if (string.IsNullOrWhiteSpace(input.ClientId))
        {
            return BadAuthorize("invalid_request", "Missing required parameter 'client_id'.");
        }

        await using var db = await dbContextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var client = await db.OAuthClients
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.ClientId == input.ClientId.Trim() && c.Enabled, ct)
            .ConfigureAwait(false);

        if (client is null)
        {
            return BadAuthorize("unauthorized_client", "Unknown or disabled OAuth client_id.");
        }

        if (!RedirectUriValidator.IsAllowed(input.RedirectUri, options.Value.Auth.AllowedRedirectUriPatterns, out var parsedRedirectUri))
        {
            return BadAuthorize("invalid_request", "redirect_uri is missing or not permitted by allowlist.");
        }

        if (!string.Equals(input.CodeChallengeMethod?.Trim(), "S256", StringComparison.Ordinal))
        {
            return BadAuthorize("invalid_request", "PKCE code_challenge_method=S256 is mandatory.");
        }

        var challenge = input.CodeChallenge?.Trim() ?? string.Empty;
        if (!PkceRegex().IsMatch(challenge))
        {
            return BadAuthorize("invalid_request", "Invalid PKCE code_challenge format.");
        }

        if (!TryValidateAndNormalizeScope(input.Scope, client.AllowedScopes, out var normalizedScope, out var scopeError))
        {
            return BadAuthorize("invalid_scope", scopeError!);
        }

        var now = DateTime.UtcNow;
        var ttlSeconds = Math.Clamp(options.Value.Auth.ConsentRequestTtlSeconds, 60, 600);
        var reqId = CryptoTokenHelper.GenerateShortId("req");
        var pollToken = CryptoTokenHelper.GenerateToken(VaultraConstants.TokenPrefixes.PollToken, 24);

        var consent = new OAuthConsentRequestEntity
        {
            Id = reqId,
            ClientId = client.ClientId,
            RedirectUri = parsedRedirectUri!.AbsoluteUri,
            Scope = normalizedScope,
            State = input.State,
            CodeChallenge = challenge,
            CodeChallengeMethod = "S256",
            PollTokenHash = CryptoTokenHelper.Sha256Hex(pollToken),
            Status = "pending",
            SourceIp = input.SourceIp,
            UserAgent = input.UserAgent.Length > 256 ? input.UserAgent[..256] : input.UserAgent,
            CreatedUtc = now,
            ExpiresUtc = now.AddSeconds(ttlSeconds)
        };

        db.OAuthConsentRequests.Add(consent);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        await auditService.RecordAsync(
            $"{client.ClientName} ({client.ClientId})",
            VaultraConstants.AuditCategories.OAuth,
            "oauth_authorize_pending",
            VaultraConstants.AuditOutcomes.Pending,
            5,
            $"PKCE S256 consent queued (req={reqId}, scope={normalizedScope}).",
            sourceIp: input.SourceIp,
            ct: ct).ConfigureAwait(false);

        sseBroadcaster.Publish(VaultraConstants.SseEvents.OAuthConsentPending, new
        {
            id = consent.Id,
            clientId = consent.ClientId,
            clientName = client.ClientName,
            scope = consent.Scope,
            redirectUri = consent.RedirectUri,
            createdUtc = consent.CreatedUtc,
            expiresUtc = consent.ExpiresUtc
        });

        var html = BuildConsentHtml(
            consent,
            client.ClientName,
            options.Value.Storage.GetNormalizedProvider(),
            options.Value.Storage.GetEffectiveDefaultNamespace(),
            input.HasAdminSession,
            input.CspNonce);

        var redirectOrigin = parsedRedirectUri!.GetLeftPart(UriPartial.Authority).TrimEnd('/');

        return new OAuthAuthorizeStartOutput(
            StatusCodes.Status200OK,
            reqId,
            pollToken,
            html,
            null,
            null,
            RedirectOrigin: redirectOrigin);
    }

    public async Task<OAuthAuthorizeDecisionOutput> SubmitAuthorizeDecisionAsync(
        string reqId,
        string? pollCookieToken,
        bool approve,
        string? passphrase,
        bool hasAdminSession,
        string sourceIp,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reqId))
        {
            return new OAuthAuthorizeDecisionOutput(StatusCodes.Status400BadRequest, null, "invalid_request", "Missing req_id.");
        }

        if (string.IsNullOrWhiteSpace(pollCookieToken))
        {
            return new OAuthAuthorizeDecisionOutput(
                StatusCodes.Status403Forbidden,
                null,
                "access_denied",
                "Missing consent session cookie.");
        }

        var trimmedReqId = reqId.Trim();
        var pollTokenHash = CryptoTokenHelper.Sha256Hex(pollCookieToken.Trim());

        await using (var db = await dbContextFactory.CreateDbContextAsync(ct).ConfigureAwait(false))
        {
            var consent = await db.OAuthConsentRequests
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == trimmedReqId, ct)
                .ConfigureAwait(false);

            if (consent is null)
            {
                return new OAuthAuthorizeDecisionOutput(
                    StatusCodes.Status404NotFound,
                    null,
                    "invalid_request",
                    "Consent request not found.");
            }

            if (string.IsNullOrWhiteSpace(consent.PollTokenHash) ||
                !CryptoTokenHelper.FixedTimeEqualsAscii(pollTokenHash, consent.PollTokenHash))
            {
                await auditService.RecordAsync(
                    $"Consent ({sourceIp})",
                    VaultraConstants.AuditCategories.DeniedError,
                    "oauth_authorize",
                    VaultraConstants.AuditOutcomes.Denied,
                    2,
                    $"Rejected consent decision for {trimmedReqId}: invalid or mismatched poll session cookie.",
                    sourceIp: sourceIp,
                    ct: ct).ConfigureAwait(false);

                return new OAuthAuthorizeDecisionOutput(
                    StatusCodes.Status403Forbidden,
                    null,
                    "access_denied",
                    "Invalid consent session cookie.");
            }
        }

        if (approve && !hasAdminSession)
        {
            var rateKey = $"oauth_consent_passphrase:{sourceIp}";
            if (rateLimiter.IsExceeded(rateKey, 5, RateWindow))
            {
                return new OAuthAuthorizeDecisionOutput(
                    StatusCodes.Status429TooManyRequests,
                    null,
                    "temporarily_unavailable",
                    "Too many failed passphrase attempts. Retry in 60 seconds.");
            }

            if (!adminAuthService.VerifyOwnerPassphrase(passphrase))
            {
                rateLimiter.RecordAndCheckExceeded(rateKey, 5, RateWindow);
                await auditService.RecordAsync(
                    $"Consent ({sourceIp})",
                    VaultraConstants.AuditCategories.DeniedError,
                    "oauth_authorize",
                    VaultraConstants.AuditOutcomes.Denied,
                    3,
                    $"Invalid owner passphrase for consent {trimmedReqId}.",
                    sourceIp: sourceIp,
                    ct: ct).ConfigureAwait(false);

                return new OAuthAuthorizeDecisionOutput(
                    StatusCodes.Status401Unauthorized,
                    null,
                    "access_denied",
                    "Invalid owner passphrase.");
            }

            rateLimiter.Reset(rateKey);
        }

        var resolution = await ResolveConsentCoreAsync(
            trimmedReqId,
            approve,
            approve ? "Approved on consent page" : "Denied on consent page",
            sourceIp,
            ct).ConfigureAwait(false);

        if (!resolution.IsSuccess)
        {
            return new OAuthAuthorizeDecisionOutput(
                resolution.Error!.StatusCode,
                null,
                "invalid_request",
                resolution.Error.Message);
        }

        return new OAuthAuthorizeDecisionOutput(StatusCodes.Status302Found, resolution.Value, null, null);
    }

    public async Task<OAuthConsentStatusOutput> GetConsentStatusAsync(string reqId, string? pollCookieToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reqId) || string.IsNullOrWhiteSpace(pollCookieToken))
        {
            return new OAuthConsentStatusOutput(StatusCodes.Status403Forbidden, "forbidden", null, 0, "Missing consent session cookie.");
        }

        var trimmedReqId = reqId.Trim();
        var tokenHash = CryptoTokenHelper.Sha256Hex(pollCookieToken.Trim());

        await using var db = await dbContextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var snapshot = await db.OAuthConsentRequests
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == trimmedReqId, ct)
            .ConfigureAwait(false);

        if (snapshot is null)
        {
            return new OAuthConsentStatusOutput(StatusCodes.Status404NotFound, "not_found", null, 0, "Consent request not found.");
        }

        if (string.IsNullOrWhiteSpace(snapshot.PollTokenHash) ||
            !CryptoTokenHelper.FixedTimeEqualsAscii(tokenHash, snapshot.PollTokenHash))
        {
            return new OAuthConsentStatusOutput(StatusCodes.Status403Forbidden, "forbidden", null, 0, "Invalid consent session cookie.");
        }

        var now = DateTime.UtcNow;
        if (snapshot.Status == "pending" && snapshot.ExpiresUtc > now)
        {
            var remaining = Math.Max(0, (int)(snapshot.ExpiresUtc - now).TotalSeconds);
            return new OAuthConsentStatusOutput(StatusCodes.Status200OK, "pending", null, remaining, "Awaiting owner approval.");
        }

        if (snapshot.Status == "denied")
        {
            var deniedRedirect = BuildErrorRedirectUri(snapshot.RedirectUri, "access_denied", snapshot.State);
            return new OAuthConsentStatusOutput(StatusCodes.Status200OK, "denied", deniedRedirect, 0, "Authorization denied by owner.");
        }

        if (snapshot.Status == "expired")
        {
            return new OAuthConsentStatusOutput(StatusCodes.Status200OK, "expired", null, 0, "Authorization request expired.");
        }

        await using var tx = await BeginImmediateTransactionAsync(db, ct).ConfigureAwait(false);
        var consent = await db.OAuthConsentRequests
            .FirstOrDefaultAsync(c => c.Id == trimmedReqId, ct)
            .ConfigureAwait(false);

        if (consent is null)
        {
            await tx.RollbackAsync(ct).ConfigureAwait(false);
            return new OAuthConsentStatusOutput(StatusCodes.Status404NotFound, "not_found", null, 0, "Consent request not found.");
        }

        now = DateTime.UtcNow;
        if (consent.Status == "pending" && consent.ExpiresUtc <= now)
        {
            consent.Status = "expired";
            consent.DecidedUtc = now;
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await tx.CommitAsync(ct).ConfigureAwait(false);
            return new OAuthConsentStatusOutput(StatusCodes.Status200OK, "expired", null, 0, "Authorization request expired.");
        }

        if (consent.Status == "approved")
        {
            var existingCode = await db.OAuthAuthCodes
                .AsNoTracking()
                .AnyAsync(a => a.ConsentRequestId == consent.Id, ct)
                .ConfigureAwait(false);

            if (existingCode)
            {
                await tx.RollbackAsync(ct).ConfigureAwait(false);
                return new OAuthConsentStatusOutput(StatusCodes.Status200OK, "consumed", null, 0, "Authorization code already delivered.");
            }

            var rawCode = await MintAuthorizationCodeAsync(db, consent, ct).ConfigureAwait(false);
            await tx.CommitAsync(ct).ConfigureAwait(false);
            var redirectUrl = BuildCodeRedirectUri(consent.RedirectUri, rawCode, consent.State);
            return new OAuthConsentStatusOutput(StatusCodes.Status200OK, "approved", redirectUrl, 0, "Approved.");
        }

        await tx.RollbackAsync(ct).ConfigureAwait(false);
        if (consent.Status == "denied")
        {
            var deniedRedirect = BuildErrorRedirectUri(consent.RedirectUri, "access_denied", consent.State);
            return new OAuthConsentStatusOutput(StatusCodes.Status200OK, "denied", deniedRedirect, 0, "Authorization denied by owner.");
        }

        return new OAuthConsentStatusOutput(StatusCodes.Status200OK, consent.Status, null, 0, null);
    }

    public Task<Result<string>> ResolveConsentFromDashboardAsync(
        string reqId,
        bool approve,
        string? reason,
        string sourceIp,
        CancellationToken ct = default)
    {
        return ResolveConsentCoreAsync(
            reqId,
            approve,
            reason ?? (approve ? "Approved from Dashboard" : "Denied from Dashboard"),
            sourceIp,
            ct,
            deferCodeMintToPoll: true);
    }

    private async Task<Result<string>> ResolveConsentCoreAsync(
        string reqId,
        bool approve,
        string reason,
        string sourceIp,
        CancellationToken ct,
        bool deferCodeMintToPoll = false)
    {
        string? clientId;
        string? consentId;
        string? status;
        DateTime? decidedUtc;
        string redirectUrl;

        await using (var db = await dbContextFactory.CreateDbContextAsync(ct).ConfigureAwait(false))
        await using (var tx = await BeginImmediateTransactionAsync(db, ct).ConfigureAwait(false))
        {
            var consent = await db.OAuthConsentRequests
                .FirstOrDefaultAsync(c => c.Id == reqId, ct)
                .ConfigureAwait(false);

            if (consent is null)
            {
                await tx.RollbackAsync(ct).ConfigureAwait(false);
                return Result<string>.Failure(VaultraConstants.ErrorCodes.NotFound, "Consent request not found.", StatusCodes.Status404NotFound);
            }

            var now = DateTime.UtcNow;
            if (consent.Status != "pending")
            {
                await tx.RollbackAsync(ct).ConfigureAwait(false);
                return Result<string>.Failure(VaultraConstants.ErrorCodes.Conflict, $"Consent request is already '{consent.Status}'.", StatusCodes.Status409Conflict);
            }

            if (consent.ExpiresUtc <= now)
            {
                consent.Status = "expired";
                consent.DecidedUtc = now;
                await db.SaveChangesAsync(ct).ConfigureAwait(false);
                await tx.CommitAsync(ct).ConfigureAwait(false);
                return Result<string>.Failure(VaultraConstants.ErrorCodes.Conflict, "Consent request has expired.", StatusCodes.Status410Gone);
            }

            consent.Status = approve ? "approved" : "denied";
            consent.DecidedUtc = now;
            consent.DecisionReason = reason;

            if (approve)
            {
                if (deferCodeMintToPoll)
                {
                    await db.SaveChangesAsync(ct).ConfigureAwait(false);
                    redirectUrl = string.Empty;
                }
                else
                {
                    var rawCode = await MintAuthorizationCodeAsync(db, consent, ct).ConfigureAwait(false);
                    redirectUrl = BuildCodeRedirectUri(consent.RedirectUri, rawCode, consent.State);
                }
            }
            else
            {
                await db.SaveChangesAsync(ct).ConfigureAwait(false);
                redirectUrl = BuildErrorRedirectUri(consent.RedirectUri, "access_denied", consent.State);
            }

            await tx.CommitAsync(ct).ConfigureAwait(false);
            clientId = consent.ClientId;
            consentId = consent.Id;
            status = consent.Status;
            decidedUtc = consent.DecidedUtc;
        }

        await auditService.RecordAsync(
            clientId!,
            VaultraConstants.AuditCategories.OAuth,
            "oauth_authorize",
            approve ? VaultraConstants.AuditOutcomes.Success : VaultraConstants.AuditOutcomes.Denied,
            8,
            $"Consent {consentId} {(approve ? "approved" : "denied")} ({reason}).",
            sourceIp: sourceIp,
            ct: ct).ConfigureAwait(false);

        sseBroadcaster.Publish(VaultraConstants.SseEvents.OAuthConsentResolved, new
        {
            id = consentId,
            status,
            decidedUtc
        });

        return Result<string>.Success(redirectUrl);
    }

    private async Task<string> MintAuthorizationCodeAsync(
        ControlPlaneDbContext db,
        OAuthConsentRequestEntity consent,
        CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var ttl = Math.Clamp(options.Value.Auth.AuthorizationCodeTtlSeconds, 30, 300);
        var rawCode = CryptoTokenHelper.GenerateToken(VaultraConstants.TokenPrefixes.AuthCode, 32);

        db.OAuthAuthCodes.Add(new OAuthAuthCodeEntity
        {
            CodeHash = CryptoTokenHelper.Sha256Hex(rawCode),
            ConsentRequestId = consent.Id,
            ClientId = consent.ClientId,
            RedirectUri = consent.RedirectUri,
            Scope = consent.Scope,
            CodeChallenge = consent.CodeChallenge,
            CodeChallengeMethod = consent.CodeChallengeMethod,
            CreatedUtc = now,
            ExpiresUtc = now.AddSeconds(ttl)
        });

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return rawCode;
    }

    public async Task<OAuthTokenExchangeOutput> ExchangeTokenAsync(OAuthTokenExchangeInput input, CancellationToken ct = default)
    {
        var grantType = input.GrantType?.Trim();
        if (string.IsNullOrWhiteSpace(grantType))
        {
            return TokenError(StatusCodes.Status400BadRequest, "invalid_request", "Missing grant_type.");
        }

        var authRateKey = $"oauth_client_auth:{input.SourceIp}";
        if (rateLimiter.IsExceeded(authRateKey, MaxClientAuthFailuresPerMinute, RateWindow))
        {
            await auditService.RecordAsync(
                input.ClientId ?? $"Unknown ({input.SourceIp})",
                VaultraConstants.AuditCategories.DeniedError,
                "oauth_token",
                VaultraConstants.AuditOutcomes.Denied,
                1,
                "Rate limit exceeded on /oauth/token due to repeated client authentication failures.",
                sourceIp: input.SourceIp,
                ct: ct).ConfigureAwait(false);

            return TokenError(
                StatusCodes.Status429TooManyRequests,
                "temporarily_unavailable",
                "Too many failed client authentication attempts. Retry after 60 seconds.",
                retryAfterSeconds: 60);
        }

        await using var db = await dbContextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var client = await AuthenticateClientAsync(db, input.ClientId, input.ClientSecret, ct).ConfigureAwait(false);
        if (client is null)
        {
            rateLimiter.RecordAndCheckExceeded(authRateKey, MaxClientAuthFailuresPerMinute, RateWindow);
            await auditService.RecordAsync(
                input.ClientId ?? $"Unknown ({input.SourceIp})",
                VaultraConstants.AuditCategories.DeniedError,
                "oauth_token",
                VaultraConstants.AuditOutcomes.Denied,
                5,
                "Client authentication failed (invalid client_id or client_secret).",
                sourceIp: input.SourceIp,
                ct: ct).ConfigureAwait(false);

            return TokenError(StatusCodes.Status401Unauthorized, "invalid_client", "Client authentication failed.");
        }

        rateLimiter.Reset(authRateKey);

        if (string.Equals(grantType, "authorization_code", StringComparison.Ordinal))
        {
            return await ExchangeAuthorizationCodeAsync(db, client, input, ct).ConfigureAwait(false);
        }

        if (string.Equals(grantType, "refresh_token", StringComparison.Ordinal))
        {
            return await ExchangeRefreshTokenAsync(db, client, input, ct).ConfigureAwait(false);
        }

        return TokenError(StatusCodes.Status400BadRequest, "unsupported_grant_type", $"Unsupported grant_type '{grantType}'.");
    }

    private async Task<OAuthTokenExchangeOutput> ExchangeAuthorizationCodeAsync(
        ControlPlaneDbContext db,
        OAuthClientEntity client,
        OAuthTokenExchangeInput input,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Code) ||
            string.IsNullOrWhiteSpace(input.RedirectUri) ||
            string.IsNullOrWhiteSpace(input.CodeVerifier))
        {
            return TokenError(StatusCodes.Status400BadRequest, "invalid_request", "code, redirect_uri, and code_verifier are required.");
        }

        var codeHash = CryptoTokenHelper.Sha256Hex(input.Code.Trim());
        var now = DateTime.UtcNow;

        string? failureAuditDetail = null;
        string? failureDescription = null;
        string? familyId = null;
        string? scope = null;
        string? accessToken = null;
        string? refreshToken = null;
        int expiresIn = 0;

        await using (var tx = await BeginImmediateTransactionAsync(db, ct).ConfigureAwait(false))
        {
            var codeEntity = await db.OAuthAuthCodes
                .FirstOrDefaultAsync(c => c.CodeHash == codeHash, ct)
                .ConfigureAwait(false);

            var canonicalTokenRedirectUri = RedirectUriValidator.IsAllowed(
                input.RedirectUri,
                options.Value.Auth.AllowedRedirectUriPatterns,
                out var parsedTokenRedirectUri)
                ? parsedTokenRedirectUri!.AbsoluteUri
                : null;

            if (codeEntity is null ||
                codeEntity.ConsumedUtc is not null ||
                codeEntity.ExpiresUtc <= now ||
                !string.Equals(codeEntity.ClientId, client.ClientId, StringComparison.Ordinal) ||
                canonicalTokenRedirectUri is null ||
                !string.Equals(codeEntity.RedirectUri, canonicalTokenRedirectUri, StringComparison.Ordinal))
            {
                await tx.RollbackAsync(ct).ConfigureAwait(false);
                failureAuditDetail = "invalid_grant: authorization code missing, expired, reused, or redirect_uri mismatch.";
                failureDescription = "Authorization code is invalid or expired.";
            }
            else if (!CryptoTokenHelper.VerifyPkceS256(input.CodeVerifier.Trim(), codeEntity.CodeChallenge))
            {
                await tx.RollbackAsync(ct).ConfigureAwait(false);
                failureAuditDetail = "invalid_grant: PKCE code_verifier mismatch.";
                failureDescription = "PKCE code_verifier verification failed.";
            }
            else
            {
                codeEntity.ConsumedUtc = now;
                client.LastUsedUtc = now;

                familyId = CryptoTokenHelper.GenerateShortId("fam");
                scope = string.IsNullOrWhiteSpace(codeEntity.Scope) ? VaultraConstants.DefaultScope : codeEntity.Scope;
                (accessToken, refreshToken, expiresIn) = CreateTokenPair(db, client, familyId, scope, now);

                await db.SaveChangesAsync(ct).ConfigureAwait(false);
                await tx.CommitAsync(ct).ConfigureAwait(false);
            }
        }

        if (failureAuditDetail is not null)
        {
            await auditService.RecordAsync(
                client.ClientName,
                VaultraConstants.AuditCategories.DeniedError,
                "oauth_token",
                VaultraConstants.AuditOutcomes.Denied,
                6,
                failureAuditDetail,
                sourceIp: input.SourceIp,
                ct: ct).ConfigureAwait(false);

            return TokenError(StatusCodes.Status400BadRequest, "invalid_grant", failureDescription!);
        }

        await auditService.RecordAsync(
            client.ClientName,
            VaultraConstants.AuditCategories.OAuth,
            "oauth_token",
            VaultraConstants.AuditOutcomes.Success,
            12,
            $"Issued access_token + refresh_token (scope={scope}, family={familyId}).",
            sourceIp: input.SourceIp,
            ct: ct).ConfigureAwait(false);

        sseBroadcaster.Publish(VaultraConstants.SseEvents.TokensChanged, new { action = "issued", familyId });

        return new OAuthTokenExchangeOutput(
            StatusCodes.Status200OK,
            AccessToken: accessToken,
            TokenType: "Bearer",
            ExpiresIn: expiresIn,
            RefreshToken: refreshToken,
            Scope: scope);
    }

    private async Task<OAuthTokenExchangeOutput> ExchangeRefreshTokenAsync(
        ControlPlaneDbContext db,
        OAuthClientEntity client,
        OAuthTokenExchangeInput input,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.RefreshToken))
        {
            return TokenError(StatusCodes.Status400BadRequest, "invalid_request", "Missing refresh_token.");
        }

        var tokenHash = CryptoTokenHelper.Sha256Hex(input.RefreshToken.Trim());
        var now = DateTime.UtcNow;

        bool replayDetected = false;
        string? errorDescription = null;
        string? familyId = null;
        string? scope = null;
        string? newAccessToken = null;
        string? newRefreshToken = null;
        int expiresIn = 0;

        await using (var tx = await BeginImmediateTransactionAsync(db, ct).ConfigureAwait(false))
        {
            var refreshEntity = await db.OAuthRefreshTokens
                .FirstOrDefaultAsync(r => r.TokenHash == tokenHash, ct)
                .ConfigureAwait(false);

            if (refreshEntity is null || !string.Equals(refreshEntity.ClientId, client.ClientId, StringComparison.Ordinal))
            {
                await tx.RollbackAsync(ct).ConfigureAwait(false);
                errorDescription = "Refresh token is invalid.";
            }
            else if (refreshEntity.RotatedUtc is not null || refreshEntity.RevokedUtc is not null)
            {
                familyId = refreshEntity.FamilyId;
                await RevokeFamilyLockedAsync(db, familyId, now, "refresh_token_reuse_detected", ct).ConfigureAwait(false);
                await db.SaveChangesAsync(ct).ConfigureAwait(false);
                await tx.CommitAsync(ct).ConfigureAwait(false);
                replayDetected = true;
            }
            else if (refreshEntity.ExpiresUtc <= now)
            {
                await tx.RollbackAsync(ct).ConfigureAwait(false);
                errorDescription = "Refresh token has expired.";
            }
            else
            {
                familyId = refreshEntity.FamilyId;
                scope = string.IsNullOrWhiteSpace(refreshEntity.Scope) ? VaultraConstants.DefaultScope : refreshEntity.Scope;
                string newRefreshId;
                (newAccessToken, newRefreshToken, expiresIn, newRefreshId) = CreateTokenPairWithId(db, client, familyId, scope, now);

                await db.SaveChangesAsync(ct).ConfigureAwait(false);

                refreshEntity.RotatedUtc = now;
                refreshEntity.LastUsedUtc = now;
                refreshEntity.ReplacedById = newRefreshId;
                client.LastUsedUtc = now;

                await db.SaveChangesAsync(ct).ConfigureAwait(false);
                await tx.CommitAsync(ct).ConfigureAwait(false);
            }
        }

        if (replayDetected)
        {
            await auditService.RecordAsync(
                client.ClientName,
                VaultraConstants.AuditCategories.DeniedError,
                "oauth_token_replay",
                VaultraConstants.AuditOutcomes.Blocked,
                9,
                $"Refresh token reuse detected for family {familyId}; entire family revoked.",
                sourceIp: input.SourceIp,
                ct: ct).ConfigureAwait(false);

            sseBroadcaster.Publish(VaultraConstants.SseEvents.TokensChanged, new { action = "family_revoked", familyId });
            return TokenError(StatusCodes.Status400BadRequest, "invalid_grant", "Refresh token reuse detected; token family revoked.");
        }

        if (errorDescription is not null)
        {
            return TokenError(StatusCodes.Status400BadRequest, "invalid_grant", errorDescription);
        }

        await auditService.RecordAsync(
            client.ClientName,
            VaultraConstants.AuditCategories.OAuth,
            "oauth_refresh",
            VaultraConstants.AuditOutcomes.Success,
            10,
            $"Rotated refresh token in family {familyId}.",
            sourceIp: input.SourceIp,
            ct: ct).ConfigureAwait(false);

        sseBroadcaster.Publish(VaultraConstants.SseEvents.TokensChanged, new { action = "rotated", familyId });

        return new OAuthTokenExchangeOutput(
            StatusCodes.Status200OK,
            AccessToken: newAccessToken,
            TokenType: "Bearer",
            ExpiresIn: expiresIn,
            RefreshToken: newRefreshToken,
            Scope: scope);
    }

    public async Task<OAuthRevokeOutput> RevokeTokenAsync(OAuthRevokeInput input, CancellationToken ct = default)
    {
        var authRateKey = $"oauth_client_auth:{input.SourceIp}";
        if (rateLimiter.IsExceeded(authRateKey, MaxClientAuthFailuresPerMinute, RateWindow))
        {
            await auditService.RecordAsync(
                input.ClientId ?? $"Unknown ({input.SourceIp})",
                VaultraConstants.AuditCategories.DeniedError,
                "oauth_revoke",
                VaultraConstants.AuditOutcomes.Denied,
                1,
                "Rate limit exceeded on /oauth/revoke due to repeated client authentication failures.",
                sourceIp: input.SourceIp,
                ct: ct).ConfigureAwait(false);

            return new OAuthRevokeOutput(
                StatusCodes.Status429TooManyRequests,
                "temporarily_unavailable",
                "Too many failed client authentication attempts. Retry after 60 seconds.",
                RetryAfterSeconds: 60);
        }

        await using var db = await dbContextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var client = await AuthenticateClientAsync(db, input.ClientId, input.ClientSecret, ct).ConfigureAwait(false);
        if (client is null)
        {
            rateLimiter.RecordAndCheckExceeded(authRateKey, MaxClientAuthFailuresPerMinute, RateWindow);
            await auditService.RecordAsync(
                input.ClientId ?? $"Unknown ({input.SourceIp})",
                VaultraConstants.AuditCategories.DeniedError,
                "oauth_revoke",
                VaultraConstants.AuditOutcomes.Denied,
                5,
                "Client authentication failed on /oauth/revoke (invalid client_id or client_secret).",
                sourceIp: input.SourceIp,
                ct: ct).ConfigureAwait(false);

            return new OAuthRevokeOutput(StatusCodes.Status401Unauthorized, "invalid_client", "Client authentication failed.");
        }

        rateLimiter.Reset(authRateKey);

        if (string.IsNullOrWhiteSpace(input.Token))
        {
            return new OAuthRevokeOutput(StatusCodes.Status200OK);
        }

        var hash = CryptoTokenHelper.Sha256Hex(input.Token.Trim());
        var now = DateTime.UtcNow;
        string? revokedFamilyId = null;
        string? revokedAccessTokenId = null;

        await using (var tx = await BeginImmediateTransactionAsync(db, ct).ConfigureAwait(false))
        {
            var rt = await db.OAuthRefreshTokens
                .FirstOrDefaultAsync(r => r.TokenHash == hash && r.ClientId == client.ClientId, ct)
                .ConfigureAwait(false);

            if (rt is not null)
            {
                await RevokeFamilyLockedAsync(db, rt.FamilyId, now, "rfc7009_revoke", ct).ConfigureAwait(false);
                await db.SaveChangesAsync(ct).ConfigureAwait(false);
                await tx.CommitAsync(ct).ConfigureAwait(false);
                revokedFamilyId = rt.FamilyId;
            }
            else
            {
                var at = await db.OAuthAccessTokens
                    .FirstOrDefaultAsync(a => a.TokenHash == hash && a.ClientId == client.ClientId, ct)
                    .ConfigureAwait(false);

                if (at is not null && at.RevokedUtc is null)
                {
                    at.RevokedUtc = now;
                    await db.SaveChangesAsync(ct).ConfigureAwait(false);
                    await tx.CommitAsync(ct).ConfigureAwait(false);
                    revokedAccessTokenId = at.Id;
                }
                else
                {
                    await tx.RollbackAsync(ct).ConfigureAwait(false);
                }
            }
        }

        if (revokedFamilyId is not null)
        {
            sseBroadcaster.Publish(VaultraConstants.SseEvents.TokensChanged, new { action = "revoked", familyId = revokedFamilyId });
        }
        else if (revokedAccessTokenId is not null)
        {
            sseBroadcaster.Publish(VaultraConstants.SseEvents.TokensChanged, new { action = "revoked", tokenId = revokedAccessTokenId });
        }

        await auditService.RecordAsync(
            client.ClientName,
            VaultraConstants.AuditCategories.OAuth,
            "oauth_revoke",
            VaultraConstants.AuditOutcomes.Revoked,
            5,
            "Processed RFC 7009 token revocation.",
            sourceIp: input.SourceIp,
            ct: ct).ConfigureAwait(false);

        return new OAuthRevokeOutput(StatusCodes.Status200OK);
    }

    private (string AccessToken, string RefreshToken, int ExpiresIn) CreateTokenPair(
        ControlPlaneDbContext db,
        OAuthClientEntity client,
        string familyId,
        string scope,
        DateTime now)
    {
        var (at, rt, exp, _) = CreateTokenPairWithId(db, client, familyId, scope, now);
        return (at, rt, exp);
    }

    private (string AccessToken, string RefreshToken, int ExpiresIn, string RefreshTokenId) CreateTokenPairWithId(
        ControlPlaneDbContext db,
        OAuthClientEntity client,
        string familyId,
        string scope,
        DateTime now)
    {
        var accessTtlHours = Math.Clamp(options.Value.Auth.AccessTokenHours, 1, 168);
        var refreshTtlDays = Math.Clamp(options.Value.Auth.RefreshTokenDays, 1, 180);

        var rawAccess = CryptoTokenHelper.GenerateToken(VaultraConstants.TokenPrefixes.AccessToken, 32);
        var rawRefresh = CryptoTokenHelper.GenerateToken(VaultraConstants.TokenPrefixes.RefreshToken, 32);

        var accessEntity = new OAuthAccessTokenEntity
        {
            Id = CryptoTokenHelper.GenerateShortId("at"),
            FamilyId = familyId,
            ClientId = client.ClientId,
            ClientLabel = client.ClientName,
            TokenHash = CryptoTokenHelper.Sha256Hex(rawAccess),
            TokenFingerprint = CryptoTokenHelper.ComputeFingerprint(rawAccess),
            Scope = scope,
            CreatedUtc = now,
            ExpiresUtc = now.AddHours(accessTtlHours)
        };

        var refreshEntity = new OAuthRefreshTokenEntity
        {
            Id = CryptoTokenHelper.GenerateShortId("rt"),
            FamilyId = familyId,
            ClientId = client.ClientId,
            ClientLabel = client.ClientName,
            TokenHash = CryptoTokenHelper.Sha256Hex(rawRefresh),
            TokenFingerprint = CryptoTokenHelper.ComputeFingerprint(rawRefresh),
            Scope = scope,
            CreatedUtc = now,
            ExpiresUtc = now.AddDays(refreshTtlDays)
        };

        db.OAuthAccessTokens.Add(accessEntity);
        db.OAuthRefreshTokens.Add(refreshEntity);

        return (rawAccess, rawRefresh, accessTtlHours * 3600, refreshEntity.Id);
    }

    private static async Task RevokeFamilyLockedAsync(
        ControlPlaneDbContext db,
        string familyId,
        DateTime now,
        string reason,
        CancellationToken ct)
    {
        var refreshTokens = await db.OAuthRefreshTokens
            .Where(r => r.FamilyId == familyId && r.RevokedUtc == null)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        foreach (var item in refreshTokens)
        {
            item.RevokedUtc = now;
            item.RevokeReason = reason;
        }

        var accessTokens = await db.OAuthAccessTokens
            .Where(a => a.FamilyId == familyId && a.RevokedUtc == null)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        foreach (var item in accessTokens)
        {
            item.RevokedUtc = now;
        }
    }

    private static async Task<OAuthClientEntity?> AuthenticateClientAsync(
        ControlPlaneDbContext db,
        string? clientId,
        string? clientSecret,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
        {
            return null;
        }

        var client = await db.OAuthClients
            .FirstOrDefaultAsync(c => c.ClientId == clientId.Trim() && c.Enabled, ct)
            .ConfigureAwait(false);

        if (client is null)
        {
            return null;
        }

        var providedHash = CryptoTokenHelper.Sha256Hex(clientSecret.Trim());
        if (CryptoTokenHelper.FixedTimeEqualsAscii(providedHash, client.ClientSecretHash))
        {
            return client;
        }

        if (!string.IsNullOrWhiteSpace(client.PreviousSecretHash) &&
            client.PreviousSecretExpiresUtc is not null &&
            client.PreviousSecretExpiresUtc.Value > DateTime.UtcNow &&
            CryptoTokenHelper.FixedTimeEqualsAscii(providedHash, client.PreviousSecretHash))
        {
            return client;
        }

        return null;
    }

    private static string BuildCodeRedirectUri(string redirectUri, string code, string? state)
    {
        var separator = redirectUri.Contains('?', StringComparison.Ordinal) ? "&" : "?";
        var sb = new StringBuilder(redirectUri);
        sb.Append(separator).Append("code=").Append(Uri.EscapeDataString(code));
        if (!string.IsNullOrEmpty(state))
        {
            sb.Append("&state=").Append(Uri.EscapeDataString(state));
        }

        return sb.ToString();
    }

    private static string BuildErrorRedirectUri(string redirectUri, string error, string? state)
    {
        var separator = redirectUri.Contains('?', StringComparison.Ordinal) ? "&" : "?";
        var sb = new StringBuilder(redirectUri);
        sb.Append(separator).Append("error=").Append(Uri.EscapeDataString(error));
        if (!string.IsNullOrEmpty(state))
        {
            sb.Append("&state=").Append(Uri.EscapeDataString(state));
        }

        return sb.ToString();
    }

    private static bool TryValidateAndNormalizeScope(
        string? requestedScope,
        string? clientAllowedScopes,
        out string normalizedScope,
        out string? errorDescription)
    {
        normalizedScope = VaultraConstants.DefaultScope;
        errorDescription = null;

        var allowed = new HashSet<string>(
            (string.IsNullOrWhiteSpace(clientAllowedScopes) ? VaultraConstants.DefaultScope : clientAllowedScopes)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            StringComparer.Ordinal);

        if (string.IsNullOrWhiteSpace(requestedScope))
        {
            if (!allowed.Contains(VaultraConstants.DefaultScope))
            {
                errorDescription = $"Default scope '{VaultraConstants.DefaultScope}' is not permitted for this client.";
                return false;
            }

            normalizedScope = VaultraConstants.DefaultScope;
            return true;
        }

        var trimmed = requestedScope.Trim();
        if (trimmed.Length > MaxScopeLength)
        {
            errorDescription = $"Requested scope exceeds maximum length of {MaxScopeLength} characters.";
            return false;
        }

        var tokens = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Length == 0)
        {
            normalizedScope = VaultraConstants.DefaultScope;
            return allowed.Contains(normalizedScope);
        }

        var accepted = new List<string>(tokens.Length);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var token in tokens)
        {
            if (!allowed.Contains(token))
            {
                errorDescription = $"Requested scope '{token}' is not allowed for this OAuth client.";
                return false;
            }

            if (seen.Add(token))
            {
                accepted.Add(token);
            }
        }

        normalizedScope = string.Join(' ', accepted);
        return true;
    }

    private sealed class ImmediateTransactionScope(
        IDbContextTransaction efTransaction,
        SqliteTransaction? ownedSqliteTransaction) : IAsyncDisposable
    {
        public Task CommitAsync(CancellationToken ct) => efTransaction.CommitAsync(ct);
        public Task RollbackAsync(CancellationToken ct) => efTransaction.RollbackAsync(ct);

        public async ValueTask DisposeAsync()
        {
            await efTransaction.DisposeAsync().ConfigureAwait(false);
            if (ownedSqliteTransaction is not null)
            {
                await ownedSqliteTransaction.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    private static async Task<ImmediateTransactionScope> BeginImmediateTransactionAsync(
        ControlPlaneDbContext db,
        CancellationToken ct)
    {
        if (db.Database.GetDbConnection() is SqliteConnection sqliteConn)
        {
            if (sqliteConn.State != ConnectionState.Open)
            {
                await db.Database.OpenConnectionAsync(ct).ConfigureAwait(false);
            }

            var sqliteTx = sqliteConn.BeginTransaction(deferred: false);
            try
            {
                var efTx = await db.Database.UseTransactionAsync(sqliteTx, ct).ConfigureAwait(false)
                    ?? throw new InvalidOperationException("Failed to attach SQLite BEGIN IMMEDIATE transaction to EF Core.");
                return new ImmediateTransactionScope(efTx, sqliteTx);
            }
            catch
            {
                await sqliteTx.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }

        var fallbackTx = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        return new ImmediateTransactionScope(fallbackTx, null);
    }

    private static OAuthAuthorizeStartOutput BadAuthorize(string error, string description) =>
        new(StatusCodes.Status400BadRequest, null, null, null, error, description);

    private static OAuthTokenExchangeOutput TokenError(int statusCode, string error, string description, int? retryAfterSeconds = null) =>
        new(statusCode, Error: error, ErrorDescription: description, RetryAfterSeconds: retryAfterSeconds);

    private static string BuildConsentHtml(
        OAuthConsentRequestEntity consent,
        string clientName,
        string storageProvider,
        string defaultNamespace,
        bool hasAdminSession,
        string cspNonce)
    {
        var safeClient = WebUtility.HtmlEncode(clientName);
        var safeClientId = WebUtility.HtmlEncode(consent.ClientId);
        var safeScope = WebUtility.HtmlEncode(consent.Scope);
        var safeRedirect = WebUtility.HtmlEncode(consent.RedirectUri);
        var safeReqId = WebUtility.HtmlEncode(consent.Id);
        var safeProvider = WebUtility.HtmlEncode(storageProvider);
        var safeNamespace = WebUtility.HtmlEncode(defaultNamespace);
        var safeNonce = WebUtility.HtmlEncode(cspNonce);

        var passphraseField = hasAdminSession
            ? """<p class="hint">Authenticated via active Operator Dashboard session.</p>"""
            : """<label class="lbl" for="passphrase">Owner Passphrase</label><input id="passphrase" name="passphrase" type="password" required autocomplete="current-password" placeholder="Enter owner passphrase" />""";

        return $$"""
<!doctype html>
<html lang="en">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width,initial-scale=1" />
  <title>Authorize Vaultra MCP</title>
  <style>
    body { margin:0; font-family: ui-sans-serif, system-ui, sans-serif; background:#09090b; color:#f4f4f5; display:grid; place-items:center; min-height:100vh; padding:16px; }
    .card { width:100%; max-width:460px; background:#18181b; border:1px solid #27272a; border-radius:16px; padding:24px; box-shadow:0 20px 50px rgba(0,0,0,.45); }
    .brand { display:flex; align-items:center; gap:10px; margin-bottom:14px; }
    .brand svg { width:28px; height:28px; flex:0 0 auto; }
    .brand-title { font-size:15px; font-weight:700; letter-spacing:-0.01em; color:#f4f4f5; }
    .brand-sub { font-size:11px; color:#a1a1aa; }
    h1 { margin:0 0 8px; font-size:18px; }
    p { margin:0 0 16px; color:#a1a1aa; font-size:13px; line-height:1.5; }
    .meta { background:#09090b; border:1px solid #27272a; border-radius:10px; padding:12px; font-size:12px; margin-bottom:16px; }
    .meta div { display:flex; justify-content:space-between; gap:12px; margin:4px 0; }
    .meta span:first-child { color:#71717a; }
    .meta code { color:#818cf8; word-break:break-all; text-align:right; }
    .lbl { display:block; font-size:12px; color:#d4d4d8; margin-bottom:6px; }
    input { width:100%; box-sizing:border-box; padding:10px 12px; border-radius:10px; border:1px solid #3f3f46; background:#09090b; color:#f4f4f5; margin-bottom:16px; }
    .hint { color:#f59e0b; font-size:12px; margin-bottom:16px; }
    .actions { display:flex; gap:10px; }
    button { flex:1; padding:10px 14px; border-radius:10px; border:none; font-weight:600; cursor:pointer; }
    .approve { background:#6366f1; color:#ffffff; }
    .deny { background:#27272a; color:#f4f4f5; }
    .status { margin-top:14px; font-size:12px; color:#a1a1aa; text-align:center; }
  </style>
</head>
<body>
  <main class="card">
    <div class="brand">
      <svg xmlns="http://www.w3.org/2000/svg" width="32" height="32" viewBox="0 0 32 32" fill="none" aria-hidden="true">
        <rect x="2.5" y="2.5" width="27" height="27" rx="7.5" fill="#09090b" />
        <rect x="2.5" y="2.5" width="27" height="27" rx="7.5" fill="#6366f1" fill-opacity="0.16" stroke="#6366f1" stroke-width="1.9" />
        <path d="M8.5 9.5L16 22.8L23.5 9.5" stroke="#6366f1" stroke-width="3" stroke-linecap="round" stroke-linejoin="round" />
        <circle cx="8.5" cy="9.5" r="2.4" fill="#818cf8" stroke="#6366f1" stroke-width="1.3" />
        <circle cx="23.5" cy="9.5" r="2.4" fill="#818cf8" stroke="#6366f1" stroke-width="1.3" />
        <path d="M16 19.6L19.1 22.8L16 26L12.9 22.8Z" fill="#f59e0b" />
      </svg>
      <div>
        <div class="brand-title">Vaultra MCP</div>
        <div class="brand-sub">OAuth 2.1 Authorization (PKCE S256)</div>
      </div>
    </div>
    <h1>Authorize Vaultra MCP</h1>
    <p><strong>{{safeClient}}</strong> is requesting OAuth 2.1 (PKCE S256) access to your Vaultra memory vault (<code>{{safeProvider}}</code> / <code>{{safeNamespace}}</code>).</p>
    <div class="meta">
      <div><span>Client ID</span><code>{{safeClientId}}</code></div>
      <div><span>Scope</span><code>{{safeScope}}</code></div>
      <div><span>Redirect URI</span><code>{{safeRedirect}}</code></div>
      <div><span>Request ID</span><code>{{safeReqId}}</code></div>
    </div>
    <form method="post" action="/oauth/authorize">
      <input type="hidden" name="req_id" value="{{safeReqId}}" />
      {{passphraseField}}
      <div class="actions">
        <button class="deny" type="submit" name="decision" value="deny" formnovalidate>Deny</button>
        <button class="approve" type="submit" name="decision" value="approve">Approve Access</button>
      </div>
    </form>
    <div id="poll-status" class="status">You can also approve or deny this request live from the Operator Dashboard.</div>
  </main>
  <script nonce="{{safeNonce}}">
    (function () {
      const reqId = "{{safeReqId}}";
      const statusEl = document.getElementById("poll-status");
      async function poll() {
        try {
          const res = await fetch("/oauth/authorize/" + encodeURIComponent(reqId) + "/status", { credentials: "same-origin" });
          if (!res.ok) return;
          const data = await res.json();
          if (data.redirectUrl && (data.status === "approved" || data.status === "denied")) {
            statusEl.textContent = "Decision recorded (" + data.status + "). Redirecting...";
            window.location.assign(data.redirectUrl);
            return;
          }
          if (data.status === "expired") {
            statusEl.textContent = "Authorization request expired. Please restart from your MCP client.";
            return;
          }
        } catch (_) {}
        setTimeout(poll, 2000);
      }
      setTimeout(poll, 2000);
    })();
  </script>
</body>
</html>
""";
    }
}
