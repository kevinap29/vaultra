using Microsoft.Extensions.Options;
using VaultraMcp.Core.Common;
using VaultraMcp.Core.Common.Mediator;
using VaultraMcp.Core.Features.Admin;
using VaultraMcp.Core.Features.Memories;
using VaultraMcp.Core.Infrastructure.Auth;
using VaultraMcp.Core.Infrastructure.Events;

namespace VaultraMcp.Server.Endpoints;

public sealed record AdminLoginRequest(string Passphrase);
public sealed record MirrorSyncRequest(string? Namespace = null);
public sealed record RotateSecretRequest(string? Mode = "grace_10m");
public sealed record SetRemoteDeleteRequest(bool AllowRemoteDelete);
public sealed record ConsentDecisionRequest(string? Reason = null);
public sealed record CreatePatRequest(string Label, int? ExpiresInDays = 90);

public static class AdminApiEndpoints
{
    public static IEndpointRouteBuilder MapAdminApiEndpoints(this IEndpointRouteBuilder app)
    {
        // --- Auth endpoints (unauthenticated entrypoints) ---
        app.MapPost("/admin/api/auth/login", async (
            AdminLoginRequest body,
            HttpContext context,
            IAdminAuthService adminAuthService,
            IOptions<VaultraOptions> options,
            CancellationToken ct) =>
        {
            context.Response.Headers["Cache-Control"] = "no-store";
            if (!HttpRequestContextHelper.IsSameOriginRequest(context, options.Value))
            {
                return CreateCrossOriginForbiddenResult();
            }

            var clientIp = HttpRequestContextHelper.ResolveClientIp(context, options.Value);
            var isSecure = HttpRequestContextHelper.IsSecureRequest(context, options.Value.TrustProxyHeaders);
            var result = await adminAuthService.LoginAsync(
                body.Passphrase,
                clientIp,
                context.Request.Headers.UserAgent.ToString(),
                ct).ConfigureAwait(false);

            if (!result.Succeeded)
            {
                return Results.Json(
                    new ApiErrorPayload(
                        result.StatusCode == StatusCodes.Status429TooManyRequests
                            ? VaultraConstants.ErrorCodes.RateLimited
                            : VaultraConstants.ErrorCodes.Unauthorized,
                        result.ErrorMessage ?? "Authentication failed."),
                    statusCode: result.StatusCode);
            }

            context.Response.Cookies.Append(
                VaultraConstants.AdminCookieName,
                result.RawCookieToken!,
                new CookieOptions
                {
                    HttpOnly = true,
                    Secure = isSecure,
                    SameSite = SameSiteMode.Strict,
                    Path = "/",
                    IsEssential = true,
                    Expires = result.ExpiresUtc
                });

            return Results.Ok(new AuthMeDto(true, result.ExpiresUtc, VaultraVersion.Current));
        }).AllowAnonymous();

        app.MapPost("/admin/api/auth/logout", async (
            HttpContext context,
            IAdminAuthService adminAuthService,
            IOptions<VaultraOptions> options,
            CancellationToken ct) =>
        {
            context.Response.Headers["Cache-Control"] = "no-store";
            if (!HttpRequestContextHelper.IsSameOriginRequest(context, options.Value))
            {
                return CreateCrossOriginForbiddenResult();
            }

            context.Request.Cookies.TryGetValue(VaultraConstants.AdminCookieName, out var token);
            var clientIp = HttpRequestContextHelper.ResolveClientIp(context, options.Value);
            var isSecure = HttpRequestContextHelper.IsSecureRequest(context, options.Value.TrustProxyHeaders);
            await adminAuthService.LogoutAsync(token, clientIp, ct).ConfigureAwait(false);
            context.Response.Cookies.Delete(
                VaultraConstants.AdminCookieName,
                new CookieOptions
                {
                    Path = "/",
                    HttpOnly = true,
                    Secure = isSecure,
                    SameSite = SameSiteMode.Strict
                });
            return Results.Ok(new { authenticated = false });
        }).AllowAnonymous();

        app.MapGet("/admin/api/auth/me", async (
            HttpContext context,
            IAdminAuthService adminAuthService,
            CancellationToken ct) =>
        {
            context.Response.Headers["Cache-Control"] = "no-store";
            context.Request.Cookies.TryGetValue(VaultraConstants.AdminCookieName, out var token);
            var session = await adminAuthService.ValidateSessionCookieAsync(token, ct).ConfigureAwait(false);
            return Results.Ok(new AuthMeDto(session.Authenticated, session.ExpiresUtc, VaultraVersion.Current));
        }).AllowAnonymous();

        // --- Protected Admin API Group ---
        var admin = app.MapGroup("/admin/api")
            .AddEndpointFilter(async (invocationContext, next) =>
            {
                var http = invocationContext.HttpContext;
                var options = http.RequestServices.GetRequiredService<IOptions<VaultraOptions>>();
                if (IsStateChangingMethod(http.Request.Method) &&
                    !HttpRequestContextHelper.IsSameOriginRequest(http, options.Value))
                {
                    return CreateCrossOriginForbiddenResult();
                }

                var auth = http.RequestServices.GetRequiredService<IAdminAuthService>();
                http.Request.Cookies.TryGetValue(VaultraConstants.AdminCookieName, out var token);
                var session = await auth.ValidateSessionCookieAsync(token, http.RequestAborted).ConfigureAwait(false);
                if (!session.Authenticated)
                {
                    return Results.Json(
                        new ApiErrorPayload(
                            VaultraConstants.ErrorCodes.Unauthorized,
                            "Admin session required. Please sign in with the Owner Passphrase."),
                        statusCode: StatusCodes.Status401Unauthorized);
                }

                http.Items[VaultraConstants.AdminSessionItemKey] = session;
                http.Response.Headers["Cache-Control"] = "no-store";
                http.Response.Headers["X-Content-Type-Options"] = "nosniff";
                return await next(invocationContext).ConfigureAwait(false);
            });

        // SSE live updates stream (bounded cap, session revocation/expiry, SemaphoreSlim-serialized writes)
        admin.MapGet("/events", async (
            HttpContext context,
            ISseEventBroadcaster sseBroadcaster,
            IAdminAuthService adminAuthService,
            CancellationToken ct) =>
        {
            var session = context.Items.TryGetValue(VaultraConstants.AdminSessionItemKey, out var value)
                ? value as AdminSessionInfo
                : null;
            var sessionId = session?.SessionId;
            Func<CancellationToken, Task<bool>>? verifyActive = string.IsNullOrWhiteSpace(sessionId)
                ? null
                : token => adminAuthService.IsSessionActiveAsync(sessionId, token);

            await sseBroadcaster.StreamToResponseAsync(
                context,
                sessionId,
                session?.ExpiresUtc,
                verifyActive,
                ct).ConfigureAwait(false);
        });

        admin.MapGet("/overview", async (IMediator mediator, CancellationToken ct) =>
            ToHttpResult(await mediator.SendAsync(new GetOverviewQuery(), ct).ConfigureAwait(false)));

        admin.MapGet("/namespaces", async (IMediator mediator, CancellationToken ct) =>
            ToHttpResult(await mediator.SendAsync(new ListNamespacesQuery(), ct).ConfigureAwait(false)));

        // Backward-compat alias for Qdrant / central-memory-mcp clients
        admin.MapGet("/collections", async (IMediator mediator, CancellationToken ct) =>
            ToHttpResult(await mediator.SendAsync(new ListNamespacesQuery(), ct).ConfigureAwait(false)));

        admin.MapGet("/memories", async (
            string? @namespace,
            string? collection,
            string? q,
            string? searchMode,
            string? category,
            string? repoName,
            int? limit,
            string? offset,
            string? sort,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var targetNs = !string.IsNullOrWhiteSpace(@namespace) ? @namespace : collection;
            var result = await mediator.SendAsync(
                new ListAdminMemoriesQuery(targetNs, q, category, repoName, limit ?? 20, offset, sort, searchMode),
                ct).ConfigureAwait(false);
            return ToHttpResult(result);
        });

        admin.MapPost("/memories", async (
            MemoryStoreRequest body,
            HttpContext context,
            IMediator mediator,
            IOptions<VaultraOptions> options,
            CancellationToken ct) =>
        {
            var ip = HttpRequestContextHelper.ResolveClientIp(context, options.Value);
            var targetNs = !string.IsNullOrWhiteSpace(body.Namespace)
                ? body.Namespace
                : !string.IsNullOrWhiteSpace(body.Collection)
                    ? body.Collection
                    : options.Value.Storage.GetEffectiveDefaultNamespace();

            var result = await mediator.SendAsync(
                new StoreMemoryCommand(
                    Namespace: targetNs,
                    Content: body.Content,
                    Category: body.Category,
                    RepoName: body.RepoName ?? VaultraConstants.DefaultRepoName,
                    Subdir: body.Subdir ?? VaultraConstants.DefaultSubdir,
                    Tags: body.Tags,
                    TopicKey: body.TopicKey,
                    Links: body.Links,
                    StoredBy: "dashboard",
                    ClientLabel: "Owner Dashboard",
                    AuditCategory: VaultraConstants.AuditCategories.Admin,
                    SourceIp: ip),
                ct).ConfigureAwait(false);
            return ToHttpResult(result, StatusCodes.Status201Created);
        });

        admin.MapDelete("/memories/{id}", async (
            string id,
            string? @namespace,
            string? collection,
            HttpContext context,
            IMediator mediator,
            IOptions<VaultraOptions> options,
            CancellationToken ct) =>
        {
            var ip = HttpRequestContextHelper.ResolveClientIp(context, options.Value);
            var targetNs = !string.IsNullOrWhiteSpace(@namespace)
                ? @namespace
                : !string.IsNullOrWhiteSpace(collection)
                    ? collection
                    : options.Value.Storage.GetEffectiveDefaultNamespace();

            var result = await mediator.SendAsync(
                new DeleteAdminMemoryCommand(targetNs, id, ip),
                ct).ConfigureAwait(false);
            return ToHttpResult(result);
        });

        admin.MapGet("/providers", async (IMediator mediator, CancellationToken ct) =>
            ToHttpResult(await mediator.SendAsync(new GetProvidersSummaryQuery(), ct).ConfigureAwait(false)));

        admin.MapPost("/providers/mirror/sync", async (
            MirrorSyncRequest? body,
            HttpContext context,
            IMediator mediator,
            IOptions<VaultraOptions> options,
            CancellationToken ct) =>
        {
            var ip = HttpRequestContextHelper.ResolveClientIp(context, options.Value);
            var result = await mediator.SendAsync(
                new TriggerMirrorSyncCommand(body?.Namespace, ip),
                ct).ConfigureAwait(false);
            return ToHttpResult(result);
        });

        admin.MapGet("/setup/snippets", async (IMediator mediator, CancellationToken ct) =>
            ToHttpResult(await mediator.SendAsync(new GetClientSnippetsQuery(), ct).ConfigureAwait(false)));

        admin.MapGet("/oauth/connector", async (IMediator mediator, CancellationToken ct) =>
            ToHttpResult(await mediator.SendAsync(new GetOAuthConnectorQuery(), ct).ConfigureAwait(false)));

        admin.MapPost("/oauth/rotate-secret", async (
            RotateSecretRequest? body,
            HttpContext context,
            IMediator mediator,
            IOptions<VaultraOptions> options,
            CancellationToken ct) =>
        {
            var ip = HttpRequestContextHelper.ResolveClientIp(context, options.Value);
            var result = await mediator.SendAsync(
                new RotateOAuthSecretCommand(body?.Mode ?? "grace_10m", ip),
                ct).ConfigureAwait(false);
            return ToHttpResult(result);
        });

        admin.MapPut("/settings/remote-delete", async (
            SetRemoteDeleteRequest body,
            HttpContext context,
            IMediator mediator,
            IOptions<VaultraOptions> options,
            CancellationToken ct) =>
        {
            var ip = HttpRequestContextHelper.ResolveClientIp(context, options.Value);
            var result = await mediator.SendAsync(
                new SetRemoteDeleteSettingCommand(body.AllowRemoteDelete, ip),
                ct).ConfigureAwait(false);
            return ToHttpResult(result);
        });

        admin.MapPost("/oauth/requests/{id}/approve", async (
            string id,
            ConsentDecisionRequest? body,
            HttpContext context,
            IMediator mediator,
            IOptions<VaultraOptions> options,
            CancellationToken ct) =>
        {
            var ip = HttpRequestContextHelper.ResolveClientIp(context, options.Value);
            var result = await mediator.SendAsync(
                new ResolveOAuthConsentCommand(id, Approve: true, body?.Reason, ip),
                ct).ConfigureAwait(false);
            return result.IsSuccess
                ? Results.Ok(new { id, status = "approved" })
                : ToHttpResult(result);
        });

        admin.MapPost("/oauth/requests/{id}/deny", async (
            string id,
            ConsentDecisionRequest? body,
            HttpContext context,
            IMediator mediator,
            IOptions<VaultraOptions> options,
            CancellationToken ct) =>
        {
            var ip = HttpRequestContextHelper.ResolveClientIp(context, options.Value);
            var result = await mediator.SendAsync(
                new ResolveOAuthConsentCommand(id, Approve: false, body?.Reason, ip),
                ct).ConfigureAwait(false);
            return result.IsSuccess
                ? Results.Ok(new { id, status = "denied" })
                : ToHttpResult(result);
        });

        admin.MapGet("/tokens", async (IMediator mediator, CancellationToken ct) =>
            ToHttpResult(await mediator.SendAsync(new GetTokensQuery(), ct).ConfigureAwait(false)));

        admin.MapPost("/tokens/pat", async (
            CreatePatRequest body,
            HttpContext context,
            IMediator mediator,
            IOptions<VaultraOptions> options,
            CancellationToken ct) =>
        {
            var ip = HttpRequestContextHelper.ResolveClientIp(context, options.Value);
            var result = await mediator.SendAsync(
                new CreatePatCommand(body.Label, body.ExpiresInDays, ip),
                ct).ConfigureAwait(false);
            return ToHttpResult(result, StatusCodes.Status201Created);
        });

        admin.MapDelete("/tokens/{id}", async (
            string id,
            HttpContext context,
            IMediator mediator,
            IOptions<VaultraOptions> options,
            CancellationToken ct) =>
        {
            var ip = HttpRequestContextHelper.ResolveClientIp(context, options.Value);
            var result = await mediator.SendAsync(
                new RevokeTokenByIdCommand(id, ip),
                ct).ConfigureAwait(false);
            return result.IsSuccess
                ? Results.Ok(new { revoked = true, id })
                : ToHttpResult(result);
        });

        admin.MapGet("/audit-logs", async (
            string? q,
            string? category,
            int? limit,
            string? sort,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.SendAsync(
                new GetAuditLogsQuery(q, category, limit ?? 50, sort),
                ct).ConfigureAwait(false);
            return ToHttpResult(result);
        });

        return app;
    }

    private static bool IsStateChangingMethod(string method) =>
        !HttpMethods.IsGet(method) &&
        !HttpMethods.IsHead(method) &&
        !HttpMethods.IsOptions(method);

    private static IResult CreateCrossOriginForbiddenResult() =>
        Results.Json(
            new ApiErrorPayload(
                VaultraConstants.ErrorCodes.Forbidden,
                "Cross-origin state-changing request rejected."),
            statusCode: StatusCodes.Status403Forbidden);

    private static IResult ToHttpResult<T>(Result<T> result, int successStatusCode = StatusCodes.Status200OK)
    {
        if (result.IsSuccess)
        {
            return Results.Json(result.Value, statusCode: successStatusCode);
        }

        var err = result.Error!;
        return Results.Json(
            new ApiErrorPayload(err.Code, err.Message, err.ValidationErrors),
            statusCode: err.StatusCode);
    }
}
