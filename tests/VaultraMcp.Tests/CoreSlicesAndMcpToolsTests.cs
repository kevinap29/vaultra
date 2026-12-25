using System.Text;
using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using ModelContextProtocol.Protocol;
using VaultraMcp.Abstractions;
using VaultraMcp.Core.Common;
using VaultraMcp.Core.Common.Mediator;
using VaultraMcp.Core.Data;
using VaultraMcp.Core.Features.Admin;
using VaultraMcp.Core.Features.Memories;
using VaultraMcp.Core.Infrastructure.Audit;
using VaultraMcp.Core.Infrastructure.Auth;
using VaultraMcp.Core.Infrastructure.Events;
using VaultraMcp.Core.Infrastructure.Mirror;
using VaultraMcp.Core.Mcp;
using VaultraMcp.Embeddings.Http;
using VaultraMcp.Providers.Sqlite;
using Xunit;

namespace VaultraMcp.Tests;

public sealed class CoreSlicesAndMcpToolsTests
{
    [Fact]
    public async Task VaultraMcpTools_EndToEndWithSqliteAndNoneEmbedding_HonorsContractSecretGuardAndFourLayerForget()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"vaultra-core-e2e-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            var controlDbPath = Path.Combine(tempDir, "control.db");
            var storeDbPath = Path.Combine(tempDir, "store.db");

            var services = new ServiceCollection();
            services.AddLogging();
            services.Configure<VaultraOptions>(opts =>
            {
                opts.ControlPlaneSqlitePath = controlDbPath;
                opts.Storage.Provider = VaultraConstants.StorageProviders.Sqlite;
                opts.Storage.DefaultNamespace = "default";
                opts.Storage.Sqlite.DbPath = storeDbPath;
                opts.Embedding.Provider = VaultraConstants.EmbeddingProviders.None;
            });

            services.AddSingleton<SqlitePragmaConnectionInterceptor>();
            services.AddDbContextFactory<ControlPlaneDbContext>((sp, dbOpts) =>
            {
                var opts = sp.GetRequiredService<IOptions<VaultraOptions>>().Value;
                var interceptor = sp.GetRequiredService<SqlitePragmaConnectionInterceptor>();
                dbOpts.UseSqlite($"Data Source={opts.ControlPlaneSqlitePath};Mode=ReadWriteCreate")
                    .AddInterceptors(interceptor);
            });
            services.AddSingleton<DbFirstSchemaInitializer>();
            services.AddSingleton<ISseEventBroadcaster, SseEventHub>();
            services.AddSingleton<IAuditService, AuditService>();
            services.AddSingleton<IMemoryStore, SqliteMemoryStore>();
            services.AddSingleton<IEmbeddingProvider, NoneEmbeddingProvider>();
            services.AddSingleton<IMemoryMirror, NullMemoryMirror>();
            services.AddScoped<IMediator, Mediator>();
            services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
            services.AddValidatorsFromAssemblyContaining<SearchMemoryQueryValidator>();
            services.AddScoped<IRequestHandler<SearchMemoryQuery, Result<MemorySearchResponseDto>>, SearchMemoryHandler>();
            services.AddScoped<IRequestHandler<StoreMemoryCommand, Result<MemoryStoreResponseDto>>, StoreMemoryHandler>();
            services.AddScoped<IRequestHandler<ForgetMemoryCommand, Result<MemoryForgetResponseDto>>, ForgetMemoryHandler>();
            services.AddScoped<IRequestHandler<GetMemoryStatusQuery, Result<MemoryStatusDto>>, GetMemoryStatusHandler>();
            services.AddScoped<IRequestHandler<SetRemoteDeleteSettingCommand, Result<bool>>, SetRemoteDeleteSettingHandler>();
            services.AddScoped<VaultraMcpTools>();

            await using var provider = services.BuildServiceProvider();
            await provider.GetRequiredService<DbFirstSchemaInitializer>().InitializeAsync();

            using var scope = provider.CreateScope();
            var tools = scope.ServiceProvider.GetRequiredService<VaultraMcpTools>();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

            // 1. memory_status (works in stdio mode with null IHttpContextAccessor)
            var statusRes = await tools.MemoryStatusAsync();
            Assert.False(statusRes.IsError ?? false);
            using (var statusDoc = ParseToolJson(statusRes))
            {
                Assert.Equal("sqlite", statusDoc.RootElement.GetProperty("provider").GetString());
                Assert.Equal("none", statusDoc.RootElement.GetProperty("embedding_provider").GetString());
                Assert.Equal("default", statusDoc.RootElement.GetProperty("default_namespace").GetString());
                Assert.False(statusDoc.RootElement.GetProperty("mirror_enabled").GetBoolean());
            }

            // 2. memory_store blocks secret payloads in content AND metadata fields (topic_key, tags, links) with SECRET_BLOCKED
            var blockedRes = await tools.MemoryStoreAsync("Do not store ghp_1234567890abcdef1234567890", "note");
            Assert.True(blockedRes.IsError ?? false);
            using (var errDoc = ParseToolJson(blockedRes))
            {
                Assert.Equal(VaultraConstants.ErrorCodes.SecretBlocked, errDoc.RootElement.GetProperty("errorCode").GetString());
            }

            var blockedTopicRes = await tools.MemoryStoreAsync("Clean body text", "note", topic_key: "ghp_1234567890abcdef1234567890");
            Assert.True(blockedTopicRes.IsError ?? false);
            using (var errDoc = ParseToolJson(blockedTopicRes))
            {
                Assert.Equal(VaultraConstants.ErrorCodes.SecretBlocked, errDoc.RootElement.GetProperty("errorCode").GetString());
            }

            var blockedTagRes = await tools.MemoryStoreAsync("Clean body text", "note", tags: ["safe", "vlt_live_AbCdEf1234567890"]);
            Assert.True(blockedTagRes.IsError ?? false);
            using (var errDoc = ParseToolJson(blockedTagRes))
            {
                Assert.Equal(VaultraConstants.ErrorCodes.SecretBlocked, errDoc.RootElement.GetProperty("errorCode").GetString());
            }

            var blockedLinkRes = await tools.MemoryStoreAsync("Clean body text", "note", links: ["sk-proj-AbCdEf12345678901234567890"]);
            Assert.True(blockedLinkRes.IsError ?? false);
            using (var errDoc = ParseToolJson(blockedLinkRes))
            {
                Assert.Equal(VaultraConstants.ErrorCodes.SecretBlocked, errDoc.RootElement.GetProperty("errorCode").GetString());
            }

            // 3. memory_store succeeds cleanly with zero-dep SQLite + none embedding
            var storeRes = await tools.MemoryStoreAsync(
                content: "Vaultra MCP supports local stdio and remote Streamable HTTP transports.",
                category: "decision",
                repo_name: "vaultra-mcp",
                subdir: ".",
                tags: ["mcp", "stdio"],
                topic_key: "dual-transport",
                links: ["[[OAuth 2.1]]"]);
            Assert.False(storeRes.IsError ?? false);

            string pointId;
            using (var storeDoc = ParseToolJson(storeRes))
            {
                Assert.Equal("stored", storeDoc.RootElement.GetProperty("status").GetString());
                Assert.Equal("default", storeDoc.RootElement.GetProperty("namespace").GetString());
                Assert.Equal("sqlite", storeDoc.RootElement.GetProperty("provider").GetString());
                pointId = storeDoc.RootElement.GetProperty("point_id").GetString()!;
                var meta = storeDoc.RootElement.GetProperty("metadata");
                Assert.Equal("stdio", meta.GetProperty("stored_by").GetString());
                Assert.Equal("OAuth 2.1", meta.GetProperty("links")[0].GetString());
            }

            // 4. memory_search falls back cleanly to lexical FTS5 in auto mode
            var searchRes = await tools.MemorySearchAsync(query: "Streamable HTTP transports");
            Assert.False(searchRes.IsError ?? false);
            using (var searchDoc = ParseToolJson(searchRes))
            {
                Assert.Equal("lexical", searchDoc.RootElement.GetProperty("search_mode").GetString());
                Assert.Equal("sqlite", searchDoc.RootElement.GetProperty("provider").GetString());
                var hits = searchDoc.RootElement.GetProperty("hits");
                Assert.Equal(1, hits.GetArrayLength());
                Assert.Equal(pointId, hits[0].GetProperty("point_id").GetString());
            }

            // 5. memory_forget 4-layer guard: blocked when allow_remote_delete=false
            var deniedForget = await tools.MemoryForgetAsync(pointId, confirm: true);
            Assert.True(deniedForget.IsError ?? false);
            using (var deniedDoc = ParseToolJson(deniedForget))
            {
                Assert.Equal(VaultraConstants.ErrorCodes.RemoteDeleteDisabled, deniedDoc.RootElement.GetProperty("errorCode").GetString());
            }

            // Enable allow_remote_delete -> confirm=false returns preview -> confirm=true deletes
            var toggleRes = await mediator.SendAsync(new SetRemoteDeleteSettingCommand(true));
            Assert.True(toggleRes.IsSuccess);

            var previewForget = await tools.MemoryForgetAsync(pointId, confirm: false);
            Assert.False(previewForget.IsError ?? false);
            using (var previewDoc = ParseToolJson(previewForget))
            {
                Assert.Equal("confirmation_required", previewDoc.RootElement.GetProperty("status").GetString());
                Assert.Contains("Streamable HTTP", previewDoc.RootElement.GetProperty("document_preview").GetString());
            }

            var confirmedForget = await tools.MemoryForgetAsync(pointId, confirm: true);
            Assert.False(confirmedForget.IsError ?? false);
            using (var delDoc = ParseToolJson(confirmedForget))
            {
                Assert.Equal("deleted", delDoc.RootElement.GetProperty("status").GetString());
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void OAuth21Service_ExtractClientCredentials_SupportsBasicUnescapeAndPost()
    {
        var basicCtx = new DefaultHttpContext();
        var rawBasic = Convert.ToBase64String(Encoding.UTF8.GetBytes("vlt_client_1%2B2:vlt_sec_a%2Fb+c"));
        basicCtx.Request.Headers["Authorization"] = $"Basic {rawBasic}";
        var emptyForm = new FormCollection(new Dictionary<string, StringValues>());

        var (basicId, basicSecret) = OAuth21Service.ExtractClientCredentials(basicCtx.Request, emptyForm);
        Assert.Equal("vlt_client_1+2", basicId);
        Assert.Equal("vlt_sec_a/b c", basicSecret);

        var postCtx = new DefaultHttpContext();
        var postForm = new FormCollection(new Dictionary<string, StringValues>
        {
            ["client_id"] = "vlt_client_post",
            ["client_secret"] = "vlt_sec_post"
        });
        var (postId, postSecret) = OAuth21Service.ExtractClientCredentials(postCtx.Request, postForm);
        Assert.Equal("vlt_client_post", postId);
        Assert.Equal("vlt_sec_post", postSecret);
    }

    private static JsonDocument ParseToolJson(CallToolResult result)
    {
        var textBlock = Assert.IsType<TextContentBlock>(Assert.Single(result.Content));
        return JsonDocument.Parse(textBlock.Text);
    }
}
