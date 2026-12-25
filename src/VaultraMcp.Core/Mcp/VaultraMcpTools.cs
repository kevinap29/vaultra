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

    [McpServerTool(
        Name = "memory_search",
        Title = "Search Memories",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false)]
    [Description(
        "Read-only memory search with no state changes or side effects. Use before scanning files to retrieve stored blueprints, architectural decisions, patterns, notes, or references (HTTP /mcp requires Bearer auth; local --stdio requires no auth). " +
        "Search modes ('search_mode'): 'auto' (default; runs 'hybrid' RRF when embeddings are active and falls back to 'lexical' FTS5 when embedding provider is 'none'), " +
        "'hybrid' (best for mixed conceptual + exact code/symbol queries), 'semantic' (abstract conceptual queries; requires an active embedding provider), " +
        "and 'lexical' (exact keywords, identifiers, or error codes without embeddings). " +
        "Filters: 'repo_name' narrows to one repository ('include_global=true' also includes 'global' memories; set false for repo-only), 'min_score' (0.0..1.0) drops low-relevance hits, " +
        "and empty 'namespace' searches the configured default namespace. " +
        "Returns JSON { collection, namespace, provider, search_mode, hits: [{ point_id, score, document, category, repo_name, tags, topic_key, links, stored_at, stored_by }] } " +
        "sorted descending by 'score', or hits: [] when nothing exceeds 'min_score' (errors return { errorCode, message, validationErrors } with IsError=true).")]
    public async Task<CallToolResult> MemorySearchAsync(
        [Description("Search query text (1..4000 characters).")] string query,
        [Description("Filter category (e.g., 'blueprint', 'decision', 'pattern', 'note', 'reference', or 'any'; default 'any'). Call memory_status to list allowed categories.")] string category = "any",
        [Description("Optional repository name filter (empty string searches all repositories).")] string repo_name = "",
        [Description("When repo_name is set, also include 'global' memories (default true; set false for repo-only matches).")] bool include_global = true,
        [Description("Maximum hits to return (1..20, default 5).")] int limit = 5,
        [Description("Minimum similarity/relevance threshold (0.0..1.0, default 0.72); hits below this score are omitted.")] float min_score = 0.72f,
        [Description("Optional target namespace/collection (empty searches the configured default namespace).")] string @namespace = "",
        [Description("Search mode: 'auto' (hybrid when embeddings active, else lexical), 'hybrid', 'semantic' (requires embeddings), or 'lexical' (FTS5 only). Default 'auto'.")] string search_mode = "auto",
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

    [McpServerTool(
        Name = "memory_store",
        Title = "Store Memory",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false)]
    [Description(
        "Persist or upsert an architectural decision, blueprint, pattern, note, or reference across sessions using deterministic UUIDv5. " +
        "Secret-Guard: scans content, topic_key, tags, links, repo_name, subdir, and namespace before embedding or writing; if a secret or credential pattern is detected, aborts with IsError=true (errorCode='SECRET_BLOCKED') and performs no embedding and no write. " +
        "UUIDv5 deduplication & overwrite: supplying an existing topic_key within the same category, repo_name, subdir, and namespace produces the same deterministic UUIDv5 and fully overwrites/replaces (does not merge) the existing record; omitting topic_key deduplicates by content hash (or repo_name/subdir for 'blueprint'). " +
        "Namespace, auth & side effects: empty namespace targets the configured default namespace (auto-created on SQLite/Obsidian; browse_only namespaces reject writes); if optional Obsidian Mode B one-way mirror is enabled, also writes/updates a managed .md projection; HTTP /mcp requires Bearer auth (OAuth 2.1 or PAT), while local --stdio requires no auth. " +
        "Returns JSON { status, point_id, collection, namespace, provider, metadata: { category, repo_name, subdir, tags, topic_key, links, stored_at, stored_by } } on success, or { errorCode, message, validationErrors } with IsError=true on failure.")]
    public async Task<CallToolResult> MemoryStoreAsync(
        [Description("Memory text content to store (1..32000 characters; scanned by Secret-Guard, must not contain raw secrets or credentials).")] string content,
        [Description("Memory category (e.g., 'blueprint', 'decision', 'pattern', 'note', 'reference'). Call memory_status to list allowed categories.")] string category,
        [Description("Repository name scope (default 'global'; max 128 characters).")] string repo_name = "global",
        [Description("Optional relative subdirectory within repo_name (default '.'; max 256 characters).")] string subdir = ".",
        [Description("Optional keyword tags (up to 50 items, max 64 characters each; scanned by Secret-Guard).")] string[]? tags = null,
        [Description("Optional stable topic key for deterministic UUIDv5 upsert (max 128 characters). Reusing a topic_key within the same category/repo_name/subdir/namespace fully overwrites the existing record.")] string topic_key = "",
        [Description("Optional related memory links or note titles for [[wikilinks]] and graph links (up to 100 items, max 256 characters each; scanned by Secret-Guard).")] string[]? links = null,
        [Description("Optional target namespace/collection (empty targets the configured default namespace; auto-created on SQLite/Obsidian; browse_only namespaces reject writes).")] string @namespace = "",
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

    [McpServerTool(
        Name = "memory_forget",
        Title = "Forget Memory",
        ReadOnly = false,
        Destructive = true,
        Idempotent = true,
        OpenWorld = false)]
    [Description(
        "Destructive two-step guarded deletion of a single memory record by UUID. " +
        "Requires server-side AllowRemoteDelete=true (disabled by default; local --stdio may alternatively enable AllowStdioDelete=true; HTTP /mcp requires Bearer auth). " +
        "Always call first with confirm=false (default, read-only preview with no deletion) to inspect { status, point_id, document_preview, category, repo_name, stored_at, message }; " +
        "then call with confirm=true to permanently delete the record (and prune its mirrored .md file if Obsidian Mode B mirror with DeleteRemovedFiles is enabled). " +
        "Missing IDs ('NOT_FOUND'), invalid UUIDs, or disabled remote delete ('REMOTE_DELETE_DISABLED') abort with IsError=true ({ errorCode, message, validationErrors }).")]
    public async Task<CallToolResult> MemoryForgetAsync(
        [Description("Target memory ID (UUID) returned by memory_search or memory_store.")] string point_id,
        [Description("Two-step safety gate: false (default) performs a read-only preview without deleting; true permanently deletes the record.")] bool confirm = false,
        [Description("Optional target namespace/collection (empty targets the configured default namespace).")] string @namespace = "",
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

    [McpServerTool(
        Name = "memory_status",
        Title = "Memory Server Status",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false)]
    [Description(
        "Strictly read-only server capability discovery with zero side effects. Call before memory_search or memory_store when unsure of active storage/embedding providers, supported search modes, default namespace, or allowed categories (HTTP /mcp requires Bearer auth; local --stdio requires no auth). " +
        "Returns JSON { version, provider, embedding_provider, embedding_model, search_modes, default_namespace, allowed_categories, mirror_enabled, capabilities }.")]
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
