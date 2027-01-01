using System.Security.Cryptography;
using System.Text.Encodings.Web;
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

            context.Response.Headers["Content-Security-Policy"] =
                $"default-src 'self'; script-src 'nonce-{cspNonce}'; style-src 'unsafe-inline'; connect-src 'self'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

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

                return RenderRedirectTrampolineHtml(context, result.RedirectUrl);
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

    private static IResult RenderRedirectTrampolineHtml(HttpContext context, string targetUrl)
    {
        var encUrl = HtmlEncoder.Default.Encode(targetUrl);

        context.Response.StatusCode = StatusCodes.Status200OK;
        ApplyNoStoreHeaders(context.Response);
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        context.Response.Headers["X-Frame-Options"] = "DENY";
        context.Response.Headers["Content-Security-Policy"] =
            "default-src 'none'; style-src 'unsafe-inline'; base-uri 'none'; frame-ancestors 'none'; form-action 'none'";

        var html = $$"""
            <!doctype html>
            <html lang="en">
            <head>
              <meta charset="utf-8" />
              <meta name="viewport" content="width=device-width, initial-scale=1" />
              <meta http-equiv="Refresh" content="0; URL={{encUrl}}" />
              <title>Redirecting — Vaultra MCP</title>
              <style>
                * { box-sizing: border-box; }
                body {
                  margin: 0; min-height: 100vh; display: grid; place-items: center;
                  background: #09090B; color: #F4F4F5;
                  font-family: Inter, -apple-system, BlinkMacSystemFont, "Segoe UI", sans-serif;
                  padding: 16px;
                }
                .card {
                  width: 100%; max-width: 420px; background: #18181B;
                  border: 1px solid #27272A; border-radius: 12px; padding: 24px;
                }
                .brand { color: #38BDF8; font-weight: 600; font-size: 14px; letter-spacing: 0.04em; margin-bottom: 12px; }
                h1 { margin: 0 0 8px; font-size: 20px; font-weight: 600; }
                p { margin: 0 0 18px; font-size: 14px; color: #A1A1AA; line-height: 1.5; }
                .continue {
                  display: inline-block; padding: 10px 16px; border-radius: 8px;
                  background: #0EA5E9; color: #09090B; text-decoration: none;
                  font-size: 14px; font-weight: 600;
                }
              </style>
            </head>
            <body>
              <main class="card">
                <div class="brand">VAULTRA MCP</div>
                <h1>Redirecting</h1>
                <p>Returning to your AI client. If you are not redirected automatically, continue below.</p>
                <a class="continue" href="{{encUrl}}" rel="noreferrer">Continue</a>
              </main>
            </body>
            </html>
            """;

        return Results.Content(html, "text/html; charset=utf-8", statusCode: StatusCodes.Status200OK);
    }

    private static void ApplyNoStoreHeaders(HttpResponse response)
    {
        response.Headers["Cache-Control"] = "no-store";
        response.Headers["Pragma"] = "no-cache";
        response.Headers["X-Content-Type-Options"] = "nosniff";
        response.Headers["Referrer-Policy"] = "same-origin";
    }
}
