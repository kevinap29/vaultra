using System.ComponentModel;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using VaultraMcp.Core.Common;
using VaultraMcp.Core.Common.Mediator;
using VaultraMcp.Core.Features.Memories;
using VaultraMcp.Core.Infrastructure.Auth;

namespace VaultraMcp.Core.Mcp;

[McpServerToolType]
public sealed class VaultraMcpTools(
    IMediator mediator,
    IOptions<VaultraOptions> options,
    IHttpContextAccessor? httpContextAccessor = null)
{
    public const string ServerInstructions =
        "Vaultra MCP provides pluggable local-first and self-hosted AI agent memory across SQLite Hybrid (FTS5 + Vector RRF), Qdrant, or Obsidian Markdown vaults. " +
        "Use memory_search before scanning files to retrieve repo blueprints, architectural decisions, patterns, and notes. " +
        "Use memory_store to persist new architectural decisions, patterns, blueprints, or notes (never store raw secrets or credentials). " +
        "Use memory_forget only when removing obsolete records and after confirming with confirm=true (requires AllowRemoteDelete enabled). " +
        "Use memory_status to inspect active storage/embedding providers, capabilities, and allowed categories.";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [McpServerTool(Name = "memory_search")]
    [Description("Search memories using hybrid RRF, semantic vector, or lexical full-text search with optional category, repo_name, namespace, and search_mode filters.")]
    public async Task<CallToolResult> MemorySearchAsync(
        [Description("Search query text.")] string query,
        [Description("Filter category (e.g., 'blueprint', 'decision', 'pattern', 'note', 'reference', or 'any'; default 'any').")] string category = "any",
        [Description("Optional repository name filter (empty string searches all repos).")] string repo_name = "",
        [Description("Include 'global' memories when repo_name is specified (default true).")] bool include_global = true,
        [Description("Maximum hits to return (1..20, default 5).")] int limit = 5,
        [Description("Minimum similarity threshold (0.0..1.0, default 0.72).")] float min_score = 0.72f,
        [Description("Optional target namespace/collection (defaults to configured primary namespace).")] string @namespace = "",
        [Description("Search mode: 'auto', 'hybrid', 'semantic', or 'lexical' (default 'auto').")] string search_mode = "auto",
        CancellationToken ct = default)
    {
        var (clientLabel, _, sourceIp, _) = ResolveCallerContext();
        var result = await mediator.SendAsync(
            new SearchMemoryQuery(
                Query: query,
                Category: category,
                RepoName: repo_name,
                IncludeGlobal: include_global,
                Limit: limit,
                MinScore: min_score,
                Namespace: @namespace,
                SearchMode: search_mode,
                ClientLabel: clientLabel,
                SourceIp: sourceIp),
            ct).ConfigureAwait(false);

        if (!result.IsSuccess)
        {
            return ErrorResult(result.Error!);
        }

        var v = result.Value!;
        var payload = new
        {
            collection = v.Collection,
            @namespace = v.Namespace,
            provider = v.Provider,
            search_mode = v.SearchMode,
            hits = v.Hits.Select(h => new
            {
                point_id = h.PointId,
                score = h.Score,
                document = h.Document,
                category = h.Category,
                repo_name = h.RepoName,
                tags = h.Tags,
                topic_key = h.TopicKey,
                links = h.Links,
                stored_at = h.StoredAt,
                stored_by = h.StoredBy
            })
        };

        return OkResult(payload);
    }

    [McpServerTool(Name = "memory_store")]
    [Description("Store or deduplicate-upsert a memory record using deterministic UUIDv5. Runs Secret-Guard before embedding and writing.")]
    public async Task<CallToolResult> MemoryStoreAsync(
        [Description("Memory text content to store (must not contain raw secrets or tokens).")] string content,
        [Description("Memory category (e.g., 'blueprint', 'decision', 'pattern', 'note', 'reference').")] string category,
        [Description("Repository name (default 'global').")] string repo_name = "global",
        [Description("Optional relative subdirectory within repo (default '.').")] string subdir = ".",
        [Description("Optional keyword tags.")] string[]? tags = null,
        [Description("Optional stable topic key for deterministic UUIDv5 upsert deduplication.")] string topic_key = "",
        [Description("Optional related memory links or note titles (e.g. for [[wikilinks]] and graph links).")] string[]? links = null,
        [Description("Optional target namespace/collection (defaults to configured primary namespace).")] string @namespace = "",
        CancellationToken ct = default)
    {
        var (clientLabel, storedBy, sourceIp, _) = ResolveCallerContext();
        var result = await mediator.SendAsync(
            new StoreMemoryCommand(
                Namespace: @namespace,
                Content: content,
                Category: category,
                RepoName: repo_name,
                Subdir: subdir,
                Tags: tags,
                TopicKey: topic_key,
                Links: links,
                StoredBy: storedBy,
                ClientLabel: clientLabel,
                AuditCategory: VaultraConstants.AuditCategories.McpTools,
                SourceIp: sourceIp),
            ct).ConfigureAwait(false);

        if (!result.IsSuccess)
        {
            return ErrorResult(result.Error!);
        }

        var v = result.Value!;
        return OkResult(new
        {
            status = v.Status,
            point_id = v.PointId,
            collection = v.Collection,
            @namespace = v.Namespace,
            provider = v.Provider,
            metadata = new
            {
                category = v.Category,
                repo_name = v.RepoName,
                subdir = v.Subdir,
                tags = v.Tags,
                topic_key = v.TopicKey,
                links = v.Links,
                stored_at = v.StoredAt,
                stored_by = v.StoredBy
            }
        });
    }

    [McpServerTool(Name = "memory_forget")]
    [Description("Guarded deletion of a memory record by ID. Requires AllowRemoteDelete enabled; confirm=false returns preview first.")]
    public async Task<CallToolResult> MemoryForgetAsync(
        [Description("Target memory ID (UUID) to preview or delete.")] string point_id,
        [Description("Set false to preview record before deleting; set true to permanently delete (default false).")] bool confirm = false,
        [Description("Optional target namespace/collection (defaults to configured primary namespace).")] string @namespace = "",
        CancellationToken ct = default)
    {
        var (clientLabel, _, sourceIp, isStdio) = ResolveCallerContext();
        var result = await mediator.SendAsync(
            new ForgetMemoryCommand(
                PointId: point_id,
                Confirm: confirm,
                Namespace: @namespace,
                IsStdioCaller: isStdio,
                ClientLabel: clientLabel,
                SourceIp: sourceIp),
            ct).ConfigureAwait(false);

        if (!result.IsSuccess)
        {
            return ErrorResult(result.Error!);
        }

        var v = result.Value!;
        return OkResult(new
        {
            status = v.Status,
            point_id = v.PointId,
            document_preview = v.DocumentPreview,
            category = v.Category,
            repo_name = v.RepoName,
            stored_at = v.StoredAt,
            message = v.Message
        });
    }

    [McpServerTool(Name = "memory_status")]
    [Description("Inspect active Vaultra MCP storage provider, embedding model, supported search modes, default namespace, allowed categories, mirror state, and store capabilities.")]
    public async Task<CallToolResult> MemoryStatusAsync(CancellationToken ct = default)
    {
        var result = await mediator.SendAsync(new GetMemoryStatusQuery(), ct).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            return ErrorResult(result.Error!);
        }

        var v = result.Value!;
        return OkResult(new
        {
            version = v.Version,
            provider = v.Provider,
            embedding_provider = v.EmbeddingProvider,
            embedding_model = v.EmbeddingModel,
            search_modes = v.SearchModes,
            default_namespace = v.DefaultNamespace,
            allowed_categories = v.AllowedCategories,
            mirror_enabled = v.MirrorEnabled,
            capabilities = v.Capabilities
        });
    }

    private (string ClientLabel, string StoredBy, string? SourceIp, bool IsStdio) ResolveCallerContext()
    {
        var http = httpContextAccessor?.HttpContext;
        if (http is null)
        {
            return ("Local Stdio Client", "stdio", null, true);
        }

        var label = http.User.FindFirst(McpBearerAuthenticationHandler.ClientLabelClaimType)?.Value
            ?? http.User.Identity?.Name
            ?? "MCP Client";
        var storedBy = http.User.FindFirst(McpBearerAuthenticationHandler.StoredByClaimType)?.Value
            ?? "mcp";
        var ip = HttpRequestContextHelper.ResolveClientIp(http, options.Value);

        return (label, storedBy, ip, false);
    }

    private static CallToolResult OkResult(object payload) =>
        new()
        {
            IsError = false,
            Content =
            [
                new TextContentBlock { Text = JsonSerializer.Serialize(payload, JsonOptions) }
            ]
        };

    private static CallToolResult ErrorResult(AppError error) =>
        new()
        {
            IsError = true,
            Content =
            [
                new TextContentBlock
                {
                    Text = JsonSerializer.Serialize(new
                    {
                        errorCode = error.Code,
                        message = error.Message,
                        validationErrors = error.ValidationErrors
                    }, JsonOptions)
                }
            ]
        };
}
