using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using VaultraMcp.Core.Common;
using VaultraMcp.Core.Infrastructure.Auth;

namespace VaultraMcp.Server.Endpoints;

public static class OAuthEndpoints
{
    public static IEndpointRouteBuilder MapOAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/oauth/authorize", async (
            HttpContext context,
            IOAuth21Service oauthService,
            IAdminAuthService adminAuthService,
            IOptions<VaultraOptions> options,
            CancellationToken ct) =>
        {
            ApplyNoStoreHeaders(context.Response);
            var q = context.Request.Query;
            var sourceIp = HttpRequestContextHelper.ResolveClientIp(context, options.Value);
            var isSecure = HttpRequestContextHelper.IsSecureRequest(context, options.Value.TrustProxyHeaders);
            var cspNonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();

            context.Request.Cookies.TryGetValue(VaultraConstants.AdminCookieName, out var adminCookie);
            var adminSession = await adminAuthService.ValidateSessionCookieAsync(adminCookie, ct).ConfigureAwait(false);

            var result = await oauthService.StartAuthorizeAsync(
                new OAuthAuthorizeStartInput(
                    ResponseType: q["response_type"].FirstOrDefault(),
                    ClientId: q["client_id"].FirstOrDefault(),
                    RedirectUri: q["redirect_uri"].FirstOrDefault(),
                    Scope: q["scope"].FirstOrDefault(),
                    State: q["state"].FirstOrDefault(),
                    CodeChallenge: q["code_challenge"].FirstOrDefault(),
                    CodeChallengeMethod: q["code_challenge_method"].FirstOrDefault(),
                    SourceIp: sourceIp,
                    UserAgent: context.Request.Headers.UserAgent.ToString(),
                    HasAdminSession: adminSession.Authenticated,
                    CspNonce: cspNonce),
                ct).ConfigureAwait(false);

            if (result.RetryAfterSeconds.HasValue)
            {
                context.Response.Headers["Retry-After"] = result.RetryAfterSeconds.Value.ToString();
            }

            if (result.StatusCode != StatusCodes.Status200OK || string.IsNullOrEmpty(result.HtmlBody))
            {
                return Results.Json(
                    new
                    {
                        error = result.ErrorCode ?? "invalid_request",
                        error_description = result.ErrorDescription ?? "Authorization request failed."
                    },
                    statusCode: result.StatusCode);
            }

            var formAction = IsSafeCspOrigin(result.RedirectOrigin)
                ? $"'self' {result.RedirectOrigin}"
                : "'self'";

            context.Response.Headers["Content-Security-Policy"] =
                $"default-src 'self'; script-src 'nonce-{cspNonce}'; style-src 'unsafe-inline'; connect-src 'self'; base-uri 'self'; form-action {formAction}; frame-ancestors 'none'";

            context.Response.Cookies.Append(
                VaultraConstants.OAuthPollCookieName,
                result.PollCookieToken!,
                new CookieOptions
                {
                    HttpOnly = true,
                    SameSite = SameSiteMode.Strict,
                    Secure = isSecure,
                    Path = "/oauth/authorize",
                    IsEssential = true,
                    MaxAge = TimeSpan.FromMinutes(10)
                });

            return Results.Content(result.HtmlBody, "text/html; charset=utf-8");
        }).AllowAnonymous();

        app.MapPost("/oauth/authorize", async (
            HttpContext context,
            IOAuth21Service oauthService,
            IAdminAuthService adminAuthService,
            IOptions<VaultraOptions> options,
            CancellationToken ct) =>
        {
            ApplyNoStoreHeaders(context.Response);
            if (!HttpRequestContextHelper.IsSameOriginRequest(context, options.Value))
            {
                return Results.Json(
                    new
                    {
                        error = "access_denied",
                        error_description = "Cross-origin authorization submission rejected."
                    },
                    statusCode: StatusCodes.Status403Forbidden);
            }

            if (!context.Request.HasFormContentType)
            {
                return Results.Json(
                    new { error = "invalid_request", error_description = "Form body required." },
                    statusCode: StatusCodes.Status400BadRequest);
            }

            var form = await context.Request.ReadFormAsync(ct).ConfigureAwait(false);
            var reqId = form["req_id"].FirstOrDefault() ?? string.Empty;
            var decision = form["decision"].FirstOrDefault() ?? "deny";
            var passphrase = form["passphrase"].FirstOrDefault();
            var approve = string.Equals(decision.Trim(), "approve", StringComparison.OrdinalIgnoreCase);

            var sourceIp = HttpRequestContextHelper.ResolveClientIp(context, options.Value);
            var isSecure = HttpRequestContextHelper.IsSecureRequest(context, options.Value.TrustProxyHeaders);
            context.Request.Cookies.TryGetValue(VaultraConstants.AdminCookieName, out var adminCookie);
            context.Request.Cookies.TryGetValue(VaultraConstants.OAuthPollCookieName, out var pollCookie);
            var adminSession = await adminAuthService.ValidateSessionCookieAsync(adminCookie, ct).ConfigureAwait(false);

            var result = await oauthService.SubmitAuthorizeDecisionAsync(
                reqId,
                pollCookie,
                approve,
                passphrase,
                adminSession.Authenticated,
                sourceIp,
                ct).ConfigureAwait(false);

            if (result.StatusCode == StatusCodes.Status302Found && !string.IsNullOrWhiteSpace(result.RedirectUrl))
            {
                context.Response.Cookies.Delete(
                    VaultraConstants.OAuthPollCookieName,
                    new CookieOptions
                    {
                        HttpOnly = true,
                        SameSite = SameSiteMode.Strict,
                        Secure = isSecure,
                        Path = "/oauth/authorize"
                    });

                return Results.Redirect(result.RedirectUrl, permanent: false);
            }

            return Results.Json(
                new
                {
                    error = result.ErrorCode ?? "invalid_request",
                    error_description = result.ErrorDescription ?? "Authorization failed."
                },
                statusCode: result.StatusCode);
        }).AllowAnonymous();

        app.MapGet("/oauth/authorize/{reqId}/status", async (
            string reqId,
            HttpContext context,
            IOAuth21Service oauthService,
            CancellationToken ct) =>
        {
            ApplyNoStoreHeaders(context.Response);
            context.Request.Cookies.TryGetValue(VaultraConstants.OAuthPollCookieName, out var pollCookie);
            var status = await oauthService.GetConsentStatusAsync(reqId, pollCookie, ct).ConfigureAwait(false);
            return Results.Json(
                new
                {
                    status = status.Status,
                    redirectUrl = status.RedirectUrl,
                    expiresInSeconds = status.ExpiresInSeconds,
                    message = status.Message
                },
                statusCode: status.StatusCode);
        }).AllowAnonymous();

        app.MapPost("/oauth/token", async (
            HttpContext context,
            IOAuth21Service oauthService,
            IOptions<VaultraOptions> options,
            CancellationToken ct) =>
        {
            ApplyNoStoreHeaders(context.Response);
            if (!context.Request.HasFormContentType)
            {
                return Results.Json(
                    new
                    {
                        error = "invalid_request",
                        error_description = "Content-Type must be application/x-www-form-urlencoded."
                    },
                    statusCode: StatusCodes.Status400BadRequest);
            }

            var form = await context.Request.ReadFormAsync(ct).ConfigureAwait(false);
            var (clientId, clientSecret) = OAuth21Service.ExtractClientCredentials(context.Request, form);
            var sourceIp = HttpRequestContextHelper.ResolveClientIp(context, options.Value);

            var result = await oauthService.ExchangeTokenAsync(
                new OAuthTokenExchangeInput(
                    GrantType: form["grant_type"].FirstOrDefault(),
                    ClientId: clientId,
                    ClientSecret: clientSecret,
                    Code: form["code"].FirstOrDefault(),
                    RedirectUri: form["redirect_uri"].FirstOrDefault(),
                    CodeVerifier: form["code_verifier"].FirstOrDefault(),
                    RefreshToken: form["refresh_token"].FirstOrDefault(),
                    SourceIp: sourceIp),
                ct).ConfigureAwait(false);

            if (result.RetryAfterSeconds.HasValue)
            {
                context.Response.Headers["Retry-After"] = result.RetryAfterSeconds.Value.ToString();
            }

            if (result.StatusCode != StatusCodes.Status200OK)
            {
                if (result.StatusCode == StatusCodes.Status401Unauthorized)
                {
                    context.Response.Headers["WWW-Authenticate"] = "Basic realm=\"vaultra\"";
                }

                return Results.Json(
                    new
                    {
                        error = result.Error ?? "invalid_request",
                        error_description = result.ErrorDescription ?? "Token exchange failed."
                    },
                    statusCode: result.StatusCode);
            }

            return Results.Json(
                new
                {
                    access_token = result.AccessToken,
                    token_type = result.TokenType ?? "Bearer",
                    expires_in = result.ExpiresIn,
                    refresh_token = result.RefreshToken,
                    scope = result.Scope ?? VaultraConstants.DefaultScope
                },
                statusCode: StatusCodes.Status200OK);
        }).AllowAnonymous();

        app.MapPost("/oauth/revoke", async (
            HttpContext context,
            IOAuth21Service oauthService,
            IOptions<VaultraOptions> options,
            CancellationToken ct) =>
        {
            ApplyNoStoreHeaders(context.Response);
            if (!context.Request.HasFormContentType)
            {
                return Results.Json(
                    new
                    {
                        error = "invalid_request",
                        error_description = "Content-Type must be application/x-www-form-urlencoded."
                    },
                    statusCode: StatusCodes.Status400BadRequest);
            }

            var form = await context.Request.ReadFormAsync(ct).ConfigureAwait(false);
            var (clientId, clientSecret) = OAuth21Service.ExtractClientCredentials(context.Request, form);
            var sourceIp = HttpRequestContextHelper.ResolveClientIp(context, options.Value);

            var result = await oauthService.RevokeTokenAsync(
                new OAuthRevokeInput(
                    ClientId: clientId,
                    ClientSecret: clientSecret,
                    Token: form["token"].FirstOrDefault(),
                    TokenTypeHint: form["token_type_hint"].FirstOrDefault(),
                    SourceIp: sourceIp),
                ct).ConfigureAwait(false);

            if (result.RetryAfterSeconds.HasValue)
            {
                context.Response.Headers["Retry-After"] = result.RetryAfterSeconds.Value.ToString();
            }

            if (result.StatusCode != StatusCodes.Status200OK)
            {
                if (result.StatusCode == StatusCodes.Status401Unauthorized)
                {
                    context.Response.Headers["WWW-Authenticate"] = "Basic realm=\"vaultra\"";
                }

                return Results.Json(
                    new
                    {
                        error = result.Error ?? "invalid_client",
                        error_description = result.ErrorDescription ?? "Revocation failed."
                    },
                    statusCode: result.StatusCode);
            }

            return Results.Ok(new { revoked = true });
        }).AllowAnonymous();

        return app;
    }

    internal static bool IsSafeCspOrigin(string? origin)
    {
        if (string.IsNullOrWhiteSpace(origin))
        {
            return false;
        }

        foreach (var ch in origin)
        {
            if (char.IsWhiteSpace(ch) || char.IsControl(ch) || ch is ';' or '\'' or '"' or '*')
            {
                return false;
            }
        }

        if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return string.IsNullOrEmpty(uri.UserInfo) &&
               string.IsNullOrEmpty(uri.Query) &&
               string.IsNullOrEmpty(uri.Fragment) &&
               uri.AbsolutePath == "/";
    }

    private static void ApplyNoStoreHeaders(HttpResponse response)
    {
        response.Headers["Cache-Control"] = "no-store";
        response.Headers["Pragma"] = "no-cache";
        response.Headers["X-Content-Type-Options"] = "nosniff";
        response.Headers["Referrer-Policy"] = "same-origin";
    }
}
