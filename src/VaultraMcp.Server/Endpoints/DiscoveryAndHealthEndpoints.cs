using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VaultraMcp.Abstractions;
using VaultraMcp.Core.Common;
using VaultraMcp.Core.Data;

namespace VaultraMcp.Server.Endpoints;

public static class DiscoveryAndHealthEndpoints
{
    public static IEndpointRouteBuilder MapDiscoveryAndHealthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/healthz", async (
            IDbContextFactory<ControlPlaneDbContext> dbFactory,
            IMemoryStore memoryStore,
            IEmbeddingProvider embeddingProvider,
            IMemoryMirror memoryMirror,
            CancellationToken ct) =>
        {
            bool controlPlaneOk;
            try
            {
                await using var db = await dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
                controlPlaneOk = await db.Database.CanConnectAsync(ct).ConfigureAwait(false);
            }
            catch
            {
                controlPlaneOk = false;
            }

            var storeHealth = await memoryStore.CheckHealthAsync(ct).ConfigureAwait(false);
            var embedding = embeddingProvider.GetStatus();

            return Results.Ok(new
            {
                status = controlPlaneOk && storeHealth.IsHealthy ? "ok" : "degraded",
                version = VaultraVersion.Current,
                controlPlane = controlPlaneOk ? "ok" : "error",
                storageProvider = memoryStore.ProviderId,
                storageHealthy = storeHealth.IsHealthy,
                storageMessage = storeHealth.Message,
                embeddingProvider = embedding.ProviderId,
                embeddingReady = embedding.IsReady,
                mirrorEnabled = memoryMirror.IsEnabled
            });
        }).AllowAnonymous();

        static IResult ProtectedResourceHandler(IOptions<VaultraOptions> opts)
        {
            var origin = opts.Value.GetNormalizedPublicOrigin();
            var mcpUrl = opts.Value.GetPublicMcpUrl();
            return Results.Ok(new
            {
                resource = mcpUrl,
                authorization_servers = new[] { origin },
                bearer_methods_supported = new[] { "header" },
                scopes_supported = new[] { VaultraConstants.DefaultScope }
            });
        }

        // Dual RFC 9728 discovery routes for MCP OAuth clients (Gemini Web, Claude, Cursor)
        app.MapGet("/.well-known/oauth-protected-resource", ProtectedResourceHandler).AllowAnonymous();
        app.MapGet("/.well-known/oauth-protected-resource/mcp", ProtectedResourceHandler).AllowAnonymous();

        // RFC 8414 Authorization Server Metadata
        app.MapGet("/.well-known/oauth-authorization-server", (IOptions<VaultraOptions> opts) =>
        {
            var origin = opts.Value.GetNormalizedPublicOrigin();
            return Results.Ok(new
            {
                issuer = origin,
                authorization_endpoint = $"{origin}/oauth/authorize",
                token_endpoint = $"{origin}/oauth/token",
                revocation_endpoint = $"{origin}/oauth/revoke",
                response_types_supported = new[] { "code" },
                grant_types_supported = new[] { "authorization_code", "refresh_token" },
                token_endpoint_auth_methods_supported = new[] { "client_secret_post", "client_secret_basic" },
                code_challenge_methods_supported = new[] { "S256" },
                scopes_supported = new[] { VaultraConstants.DefaultScope }
            });
        }).AllowAnonymous();

        return app;
    }
}
