using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VaultraMcp.Abstractions;
using VaultraMcp.Core.Common;
using VaultraMcp.Core.Common.Security;
using VaultraMcp.Core.Data;
using VaultraMcp.Core.Data.Entities;
using VaultraMcp.Core.Features.Memories;
using VaultraMcp.Core.Infrastructure.Audit;
using VaultraMcp.Core.Infrastructure.Auth;
using VaultraMcp.Core.Infrastructure.Events;
using VaultraMcp.Core.Infrastructure.Mirror;
using VaultraMcp.Embeddings.Http;
using VaultraMcp.Providers.Obsidian;
using VaultraMcp.Providers.Sqlite;
using VaultraMcp.Server;
using Xunit;

namespace VaultraMcp.Tests;

public sealed class SecurityHardeningTests
{
    // =========================================================================
    // Blocker #1: Obsidian Symlink / Reparse-Point Escape & Max File Size Guard
    // =========================================================================

    [Fact]
    public async Task ObsidianVaultPathGuard_StoreAndMirror_BlockSymlinkJunctionEscapeAndSkipOversizedFiles()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"vaultra-symlink-sec-{Guid.NewGuid():N}");
        var realVault = Path.Combine(tempRoot, "RealVault");
        var linkedVaultRoot = Path.Combine(tempRoot, "LinkedVaultRoot");
        var outsideDir = Path.Combine(tempRoot, "OutsideSecrets");
        var mirrorDir = Path.Combine(tempRoot, "MirrorRoot");
        var sidecarPath = Path.Combine(tempRoot, "obsidian-sidecar.db");
        var sqlitePath = Path.Combine(tempRoot, "sqlite-store.db");

        Directory.CreateDirectory(Path.Combine(realVault, "Vaultra"));
        Directory.CreateDirectory(outsideDir);
        Directory.CreateDirectory(mirrorDir);

        var vaultJunctionDir = Path.Combine(realVault, "Vaultra", "evil-ns");
        var mirrorJunctionDir = Path.Combine(mirrorDir, "evil-ns");
        var fileSymlinkPath = Path.Combine(realVault, "Vaultra", "linked-secret.md");

        try
        {
            // Seed an external secret markdown file outside the vault
            var externalSecretFile = Path.Combine(outsideDir, "secret.md");
            await File.WriteAllTextAsync(externalSecretFile, "# Outside Secret\n\nShould NEVER be indexed or deleted by Vaultra.");

            // Create real OS directory links (NTFS Junction on Windows works without admin; symlink on Linux/macOS)
            CreateDirectoryLink(linkedVaultRoot, realVault);
            CreateDirectoryLink(vaultJunctionDir, outsideDir);
            CreateDirectoryLink(mirrorJunctionDir, outsideDir);

            // 1. CanonicalizeRoot resolves operator-configured symlinked vault root to real target
            var canonicalFromLink = VaultPathGuard.CanonicalizeRoot(linkedVaultRoot);
            var canonicalReal = VaultPathGuard.CanonicalizeRoot(realVault);
            Assert.Equal(canonicalReal, canonicalFromLink, ignoreCase: OperatingSystem.IsWindows());

            // Normal child inside canonicalized root is allowed
            var safeChild = VaultPathGuard.ResolveSafeChildPath(canonicalFromLink, "Vaultra/legit-note.md");
            Assert.StartsWith(canonicalReal, safeChild, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

            // 2. Reparse point / junction inside vault is rejected by IsReparsePoint, EnsureNoSymlinkEscape, and ResolveSafeChildPath
            Assert.True(VaultPathGuard.IsReparsePoint(vaultJunctionDir));
            Assert.Throws<InvalidOperationException>(() =>
                VaultPathGuard.EnsureNoSymlinkEscape(canonicalReal, Path.Combine(vaultJunctionDir, "escape.md")));
            Assert.Throws<InvalidOperationException>(() =>
                VaultPathGuard.ResolveSafeChildPath(canonicalReal, "Vaultra/evil-ns/escape.md"));

            // Also test file symlink if the host OS/user privilege permits creating file symlinks
            TryCreateFileSymbolicLink(fileSymlinkPath, externalSecretFile);

            // 3. Seed an oversized (> 2 MiB) markdown file and a valid markdown file in both vault and mirror
            var oversizedVaultFile = Path.Combine(realVault, "Vaultra", "huge-note.md");
            await File.WriteAllTextAsync(oversizedVaultFile, "# Huge\n\n" + new string('A', (int)VaultPathGuard.MaxMarkdownFileBytes + 2048));

            var normalVaultFile = Path.Combine(realVault, "Vaultra", "normal-note.md");
            await File.WriteAllTextAsync(normalVaultFile, "# Normal Note\n\nIndexed cleanly during sync.");

            var oversizedMirrorFile = Path.Combine(mirrorDir, "huge-human-note.md");
            await File.WriteAllTextAsync(oversizedMirrorFile, "# Huge Mirror Note\n\n" + new string('B', (int)VaultPathGuard.MaxMarkdownFileBytes + 2048));

            // 4. ObsidianMemoryStore Mode A: SyncVaultAsync skips junction dir, file symlink, and oversized file; Upsert rejects junction namespace
            var opts = new VaultraOptions();
            opts.Storage.Provider = VaultraConstants.StorageProviders.Obsidian;
            opts.Storage.DefaultNamespace = "default";
            opts.Storage.Obsidian.VaultPath = linkedVaultRoot; // symlinked root itself MUST work!
            opts.Storage.Obsidian.MemorySubfolder = "Vaultra";
            opts.Storage.Obsidian.SidecarIndexPath = sidecarPath;
            opts.Storage.Obsidian.WatchFileChanges = false;
            opts.Storage.Sqlite.DbPath = sqlitePath;
            opts.Mirror.Obsidian.Enabled = true;
            opts.Mirror.Obsidian.TargetPath = mirrorDir;
            opts.Mirror.Obsidian.DeleteRemovedFiles = true;

            using var obsidianStore = new ObsidianMemoryStore(
                Options.Create(opts),
                new NoneEmbeddingProvider(),
                NullLogger<ObsidianMemoryStore>.Instance);

            await obsidianStore.SyncVaultAsync();
            var browsed = await obsidianStore.BrowseAsync(new MemoryBrowseRequest("default", Limit: 50));
            Assert.Single(browsed.Records);
            Assert.Contains("Indexed cleanly during sync", browsed.Records[0].Document);
            Assert.DoesNotContain(browsed.Records, r => r.Document.Contains("Outside Secret", StringComparison.Ordinal));
            Assert.DoesNotContain(browsed.Records, r => r.SourcePath?.Contains("huge-note.md", StringComparison.OrdinalIgnoreCase) == true);

            // Writing into symlinked namespace directory MUST throw InvalidOperationException and NOT write outside
            var badRec = new MemoryRecord(
                Id: "escape-id-1",
                Namespace: "evil-ns",
                Score: null,
                Document: "Attempted escape write.",
                Category: "note",
                RepoName: "vaultra",
                Subdir: ".",
                Tags: [],
                TopicKey: "escape",
                Links: [],
                GitTreeHash: null,
                BlueprintFingerprint: null,
                StoredAt: 1_735_100_000,
                StoredBy: "test");

            await Assert.ThrowsAsync<InvalidOperationException>(() => obsidianStore.UpsertAsync("evil-ns", badRec, vector: null));
            Assert.Single(Directory.GetFiles(outsideDir, "*.md")); // only original secret.md

            // 5. ObsidianMemoryMirror Mode B: rejects junction namespace on write/delete & skips oversized file cleanly during FullSync
            using var sqliteStore = new SqliteMemoryStore(Options.Create(opts), NullLogger<SqliteMemoryStore>.Instance);
            using var mirror = new ObsidianMemoryMirror(Options.Create(opts), NullLogger<ObsidianMemoryMirror>.Instance);

            await Assert.ThrowsAsync<InvalidOperationException>(() => mirror.OnStoredAsync("evil-ns", badRec));
            await Assert.ThrowsAsync<InvalidOperationException>(() => mirror.OnDeletedAsync("evil-ns", "escape-id-1"));
            Assert.True(File.Exists(externalSecretFile));
            Assert.Single(Directory.GetFiles(outsideDir, "*.md"));

            var legitRec = badRec with { Id = "legit-mirror-1", Namespace = "default", Document = "Safe mirrored record." };
            await sqliteStore.UpsertAsync("default", legitRec, vector: null);
            var mirrorSummary = await mirror.FullSyncAsync(sqliteStore, "default");
            Assert.Equal(1, mirrorSummary.SyncedCount);
            Assert.True(File.Exists(oversizedMirrorFile)); // oversized human file skipped & preserved
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            TryDeleteLinkSafe(fileSymlinkPath);
            TryDeleteDirectoryLinkSafe(vaultJunctionDir);
            TryDeleteDirectoryLinkSafe(mirrorJunctionDir);
            TryDeleteDirectoryLinkSafe(linkedVaultRoot);
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    // =========================================================================
    // Blocker #2: Outbound Named HttpClients Disable Auto-Redirect
    // =========================================================================

    [Fact]
    public async Task NamedOutboundHttpClients_DisableAutoRedirect_AndNeverForwardApiKeys()
    {
        var capturedRequests = new List<(string RequestLine, string RawHeaders)>();
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        using var serverCts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var serverTask = Task.Run(async () =>
        {
            try
            {
                while (!serverCts.Token.IsCancellationRequested)
                {
                    using var tcp = await listener.AcceptTcpClientAsync(serverCts.Token);
                    await using var stream = tcp.GetStream();
                    var buffer = new byte[4096];
                    var read = await stream.ReadAsync(buffer, serverCts.Token);
                    var raw = Encoding.ASCII.GetString(buffer, 0, read);
                    var firstLine = raw.Split("\r\n", StringSplitOptions.None)[0];
                    lock (capturedRequests)
                    {
                        capturedRequests.Add((firstLine, raw));
                    }

                    var response = firstLine.StartsWith("GET /start ", StringComparison.Ordinal)
                        ? $"HTTP/1.1 302 Found\r\nLocation: http://127.0.0.1:{port}/redirected-leak\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"
                        : "HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\nok";
                    var respBytes = Encoding.ASCII.GetBytes(response);
                    await stream.WriteAsync(respBytes, serverCts.Token);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (SocketException)
            {
            }
        });

        try
        {
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Vaultra:Storage:Qdrant:Url"] = $"http://127.0.0.1:{port}",
                    ["Vaultra:Storage:Qdrant:ApiKey"] = string.Concat("qdrant_test_", "secret_header_value"),
                    ["Vaultra:Embedding:Provider"] = "none"
                })
                .Build();

            var services = new ServiceCollection();
            services.AddLogging();
            services.AddVaultraCoreServices(config);
            await using var sp = services.BuildServiceProvider();
            var httpFactory = sp.GetRequiredService<IHttpClientFactory>();

            string[] clientNames =
            [
                ServiceCollectionExtensions.QdrantHttpClientName,
                ServiceCollectionExtensions.OllamaHttpClientName,
                ServiceCollectionExtensions.OpenAiHttpClientName,
                ServiceCollectionExtensions.GeminiHttpClientName
            ];

            foreach (var name in clientNames)
            {
                using var client = httpFactory.CreateClient(name);
                using var req = new HttpRequestMessage(HttpMethod.Get, $"http://127.0.0.1:{port}/start");
                req.Headers.TryAddWithoutValidation("x-goog-api-key", string.Concat("AIza", "TestRedirectHeader00000000000000000"));
                using var resp = await client.SendAsync(req);

                Assert.Equal(HttpStatusCode.Found, resp.StatusCode);
            }

            lock (capturedRequests)
            {
                Assert.Equal(4, capturedRequests.Count);
                Assert.DoesNotContain(capturedRequests, r => r.RequestLine.Contains("/redirected-leak", StringComparison.Ordinal));
            }
        }
        finally
        {
            await serverCts.CancelAsync();
            listener.Stop();
            await serverTask;
        }
    }

    // =========================================================================
    // Blocker #3: SSE /admin/api/events Revocation, Expiry & Concurrency Cap
    // =========================================================================

    [Fact]
    public async Task SseAdminEvents_DisconnectsImmediatelyOnLogout_AndEnforcesPerSessionCap429()
    {
        using var factory = new VaultraTestWebAppFactory();
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });

        // Login via same-origin POST
        var loginResp = await HttpServerAndOAuth21Tests.SendSameOriginJsonAsync(
            client,
            HttpMethod.Post,
            "/admin/api/auth/login",
            new { passphrase = VaultraTestWebAppFactory.TestPassphrase });
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        Assert.Contains("no-store", loginResp.Headers.CacheControl?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);

        // 1. Open SSE stream, verify connected, then logout -> stream MUST close cleanly!
        using (var sseCts = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
        {
            using var sseReq = new HttpRequestMessage(HttpMethod.Get, "/admin/api/events");
            using var sseResp = await client.SendAsync(sseReq, HttpCompletionOption.ResponseHeadersRead, sseCts.Token);
            Assert.Equal(HttpStatusCode.OK, sseResp.StatusCode);

            await using var sseStream = await sseResp.Content.ReadAsStreamAsync(sseCts.Token);
            using var reader = new StreamReader(sseStream);
            Assert.Contains("retry:", await reader.ReadLineAsync(sseCts.Token));
            Assert.Equal("event: connected", await reader.ReadLineAsync(sseCts.Token));
            _ = await reader.ReadLineAsync(sseCts.Token); // data line
            _ = await reader.ReadLineAsync(sseCts.Token); // blank separator

            // Logout revokes the session and disconnects all active SSE subscribers for that session
            var logoutResp = await HttpServerAndOAuth21Tests.SendSameOriginAsync(client, HttpMethod.Post, "/admin/api/auth/logout");
            Assert.Equal(HttpStatusCode.OK, logoutResp.StatusCode);
            Assert.Contains("no-store", logoutResp.Headers.CacheControl?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);

            // Stream must reach EOF promptly without hanging
            var eofLine = await reader.ReadLineAsync(sseCts.Token);
            Assert.Null(eofLine);
        }

        // 2. Re-login and verify per-session cap (8 concurrent streams allowed, 9th returns 429 JSON before SSE headers)
        var login2 = await HttpServerAndOAuth21Tests.SendSameOriginJsonAsync(
            client,
            HttpMethod.Post,
            "/admin/api/auth/login",
            new { passphrase = VaultraTestWebAppFactory.TestPassphrase });
        Assert.Equal(HttpStatusCode.OK, login2.StatusCode);

        var openStreams = new List<(CancellationTokenSource Cts, HttpResponseMessage Resp, Stream Stream, StreamReader Reader)>();
        try
        {
            for (var i = 0; i < SseEventHub.MaxSubscribersPerSession; i++)
            {
                var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                var resp = await client.SendAsync(new HttpRequestMessage(HttpMethod.Get, "/admin/api/events"), HttpCompletionOption.ResponseHeadersRead, cts.Token);
                Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
                Assert.Equal("text/event-stream", resp.Content.Headers.ContentType?.MediaType);
                var stream = await resp.Content.ReadAsStreamAsync(cts.Token);
                var reader = new StreamReader(stream);
                Assert.Contains("retry:", await reader.ReadLineAsync(cts.Token));
                Assert.Equal("event: connected", await reader.ReadLineAsync(cts.Token));
                openStreams.Add((cts, resp, stream, reader));
            }

            // 9th stream for same session MUST return 429 with JSON body (NOT text/event-stream!)
            using var overflowResp = await client.GetAsync("/admin/api/events");
            Assert.Equal(HttpStatusCode.TooManyRequests, overflowResp.StatusCode);
            Assert.Equal("application/json", overflowResp.Content.Headers.ContentType?.MediaType);
            var overflowJson = await overflowResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("too_many_streams", overflowJson.GetProperty("error").GetString());
            Assert.Equal("Maximum concurrent event streams reached.", overflowJson.GetProperty("message").GetString());
        }
        finally
        {
            foreach (var entry in openStreams)
            {
                await entry.Cts.CancelAsync();
                entry.Reader.Dispose();
                await entry.Stream.DisposeAsync();
                entry.Resp.Dispose();
                entry.Cts.Dispose();
            }
        }
    }

    [Fact]
    public async Task SseEventHub_EnforcesExpiryPeriodicReverifyAndGlobalSubscriberCap()
    {
        // 1. Expiry closes stream on keepalive tick
        var fastHub = new SseEventHub(TimeSpan.FromMilliseconds(25));
        using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3)))
        {
            var ctx = new DefaultHttpContext();
            ctx.Response.Body = new MemoryStream();
            await fastHub.StreamToResponseAsync(
                ctx,
                sessionId: "sess-exp",
                expiresUtc: DateTime.UtcNow.AddMilliseconds(40),
                verifySessionActiveAsync: null,
                ct: cts.Token);
            Assert.Equal(0, fastHub.SubscriberCount);
        }

        // 2. Periodic DB re-verify (every 4th tick) closes stream when session is revoked out-of-band
        using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3)))
        {
            var verifyCalls = 0;
            var ctx = new DefaultHttpContext();
            ctx.Response.Body = new MemoryStream();
            await fastHub.StreamToResponseAsync(
                ctx,
                sessionId: "sess-revoked-db",
                expiresUtc: DateTime.UtcNow.AddHours(1),
                verifySessionActiveAsync: _ =>
                {
                    verifyCalls++;
                    return Task.FromResult(false);
                },
                ct: cts.Token);
            Assert.Equal(1, verifyCalls);
            Assert.Equal(0, fastHub.SubscriberCount);
        }

        // 3. Global subscriber cap (32 across 4 distinct sessions) returns 429 on 33rd subscriber
        var capHub = new SseEventHub(TimeSpan.FromSeconds(30));
        using var allCts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var activeTasks = new List<Task>();
        for (var i = 0; i < SseEventHub.MaxTotalSubscribers; i++)
        {
            var ctx = new DefaultHttpContext();
            ctx.Response.Body = new MemoryStream();
            var sessionId = $"sess-{i / SseEventHub.MaxSubscribersPerSession}";
            activeTasks.Add(capHub.StreamToResponseAsync(ctx, sessionId, DateTime.UtcNow.AddHours(1), null, allCts.Token));
        }

        // Wait briefly until all 32 are registered
        var deadline = DateTime.UtcNow.AddSeconds(2);
        while (capHub.SubscriberCount < SseEventHub.MaxTotalSubscribers && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }

        Assert.Equal(SseEventHub.MaxTotalSubscribers, capHub.SubscriberCount);

        var ctx33 = new DefaultHttpContext();
        ctx33.Response.Body = new MemoryStream();
        await capHub.StreamToResponseAsync(ctx33, "sess-extra", DateTime.UtcNow.AddHours(1), null, CancellationToken.None);
        Assert.Equal(StatusCodes.Status429TooManyRequests, ctx33.Response.StatusCode);
        ctx33.Response.Body.Position = 0;
        var body33 = await new StreamReader(ctx33.Response.Body).ReadToEndAsync();
        Assert.Contains("too_many_streams", body33);

        await allCts.CancelAsync();
        await Task.WhenAll(activeTasks);
        Assert.Equal(0, capHub.SubscriberCount);
    }

    // =========================================================================
    // Blocker #4 & #5: /mcp Bearer Rate Limit, Failure Audit & Origin Guard
    // =========================================================================

    [Fact]
    public async Task McpEndpoint_RateLimitsInvalidBearerTokensLogsSanitizedAuditAndEnforcesOrigin()
    {
        using var factory = new VaultraTestWebAppFactory();
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });

        // Create a valid PAT first
        var loginResp = await HttpServerAndOAuth21Tests.SendSameOriginJsonAsync(
            client,
            HttpMethod.Post,
            "/admin/api/auth/login",
            new { passphrase = VaultraTestWebAppFactory.TestPassphrase });
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);

        var patResp = await HttpServerAndOAuth21Tests.SendSameOriginJsonAsync(
            client,
            HttpMethod.Post,
            "/admin/api/tokens/pat",
            new { label = "Origin & RateLimit Test PAT", expiresInDays = 30 });
        Assert.Equal(HttpStatusCode.Created, patResp.StatusCode);
        var validPat = (await patResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("plaintextToken").GetString()!;

        // 1. /mcp Origin validation: disallowed Origin and Origin: null return 403 even with valid PAT
        foreach (var badOrigin in new[] { "https://evil.example", "null" })
        {
            using var badOriginReq = CreateMcpStatusRequest(validPat);
            badOriginReq.Headers.TryAddWithoutValidation("Origin", badOrigin);
            var badOriginResp = await client.SendAsync(badOriginReq);
            Assert.Equal(HttpStatusCode.Forbidden, badOriginResp.StatusCode);
            var badJson = await badOriginResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("forbidden_origin", badJson.GetProperty("error").GetString());
            Assert.Equal("Origin not allowed for MCP endpoint.", badJson.GetProperty("message").GetString());
        }

        // 2. /mcp allows matching PublicBaseUrl Origin AND allows absent Origin (CLI/desktop clients)
        using (var allowedOriginReq = CreateMcpStatusRequest(validPat))
        {
            allowedOriginReq.Headers.Add("Origin", VaultraTestWebAppFactory.PublicOrigin);
            var okOriginResp = await client.SendAsync(allowedOriginReq);
            Assert.Equal(HttpStatusCode.OK, okOriginResp.StatusCode);
        }

        // Valid Bearer tokens NEVER get rate-limited even over >20 consecutive calls
        for (var i = 0; i < McpBearerAuthenticationHandler.MaxAuthFailuresPerWindow + 3; i++)
        {
            using var validReq = CreateMcpStatusRequest(validPat);
            var okResp = await client.SendAsync(validReq);
            Assert.Equal(HttpStatusCode.OK, okResp.StatusCode);
        }

        // 3. Invalid Bearer token spraying: 20 failures return 401, 21st returns 429 + Retry-After: 60
        var invalidTokenSuffix = "invalid_spray_000000000000";
        var invalidToken = string.Concat("vlt_live_", invalidTokenSuffix);

        for (var i = 0; i < McpBearerAuthenticationHandler.MaxAuthFailuresPerWindow; i++)
        {
            using var badReq = CreateMcpStatusRequest(invalidToken);
            var resp = await client.SendAsync(badReq);
            Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
        }

        using var rateLimitedReq = CreateMcpStatusRequest(invalidToken);
        var blockedResp = await client.SendAsync(rateLimitedReq);
        Assert.Equal(HttpStatusCode.TooManyRequests, blockedResp.StatusCode);
        Assert.Equal("60", blockedResp.Headers.GetValues("Retry-After").Single());
        var rateJson = await blockedResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("rate_limited", rateJson.GetProperty("error").GetString());
        Assert.Equal("Too many failed authentication attempts.", rateJson.GetProperty("message").GetString());

        // 4. Audit log contains max 1 sanitized mcp_auth_failed entry for this IP (zero token substring)
        var dbFactory = factory.Services.GetRequiredService<IDbContextFactory<ControlPlaneDbContext>>();
        await using var db = await dbFactory.CreateDbContextAsync();
        var authFailLogs = await db.AuditLogs
            .AsNoTracking()
            .Where(a => a.Action == "mcp_auth_failed")
            .ToListAsync();

        Assert.Single(authFailLogs);
        Assert.Equal(VaultraConstants.AuditOutcomes.Denied, authFailLogs[0].Outcome);
        Assert.DoesNotContain(invalidTokenSuffix, authFailLogs[0].Detail, StringComparison.Ordinal);
        Assert.DoesNotContain("vlt_live_", authFailLogs[0].Detail, StringComparison.Ordinal);
    }

    // =========================================================================
    // Blocker #5: Fail-Closed IsSameOriginRequest & Spoofed Host Protection
    // =========================================================================

    [Fact]
    public async Task IsSameOriginRequest_FailsClosedOnMissingHeadersAndRejectsSpoofedHost()
    {
        var prodOptions = new VaultraOptions
        {
            PublicBaseUrl = "https://vaultra.example.test",
            TrustProxyHeaders = false
        };

        // 1. Missing ALL origin headers (no Origin, no Referer, no Sec-Fetch-Site) -> FALSE (fail-closed)
        var noHeadersCtx = CreateHttpContext("https", "vaultra.example.test", IPAddress.Loopback);
        Assert.False(HttpRequestContextHelper.IsSameOriginRequest(noHeadersCtx, prodOptions));

        // 2. Only Sec-Fetch-Site: none (no Origin, no Referer) -> FALSE
        var fetchNoneOnlyCtx = CreateHttpContext("https", "vaultra.example.test", IPAddress.Loopback);
        fetchNoneOnlyCtx.Request.Headers["Sec-Fetch-Site"] = "none";
        Assert.False(HttpRequestContextHelper.IsSameOriginRequest(fetchNoneOnlyCtx, prodOptions));

        // 3. Sec-Fetch-Site: same-origin -> TRUE
        var fetchSameOriginCtx = CreateHttpContext("https", "vaultra.example.test", IPAddress.Loopback);
        fetchSameOriginCtx.Request.Headers["Sec-Fetch-Site"] = "same-origin";
        Assert.True(HttpRequestContextHelper.IsSameOriginRequest(fetchSameOriginCtx, prodOptions));

        // 4. Matching Origin == PublicBaseUrl -> TRUE
        var matchingOriginCtx = CreateHttpContext("https", "vaultra.example.test", IPAddress.Parse("203.0.113.5"));
        matchingOriginCtx.Request.Headers["Origin"] = "https://vaultra.example.test";
        Assert.True(HttpRequestContextHelper.IsSameOriginRequest(matchingOriginCtx, prodOptions));

        // 5. Spoofed Host + matching spoofed Origin when PublicBaseUrl is non-loopback -> FALSE!
        var spoofedHostCtx = CreateHttpContext("https", "evil.attacker", IPAddress.Parse("203.0.113.5"));
        spoofedHostCtx.Request.Headers["Origin"] = "https://evil.attacker";
        Assert.False(HttpRequestContextHelper.IsSameOriginRequest(spoofedHostCtx, prodOptions));

        // Even from loopback peer, non-loopback spoofed Host must NOT be trusted when PublicBaseUrl is non-loopback
        var spoofedLoopbackPeerCtx = CreateHttpContext("https", "evil.attacker", IPAddress.Loopback);
        spoofedLoopbackPeerCtx.Request.Headers["Origin"] = "https://evil.attacker";
        Assert.False(HttpRequestContextHelper.IsSameOriginRequest(spoofedLoopbackPeerCtx, prodOptions));

        // 6. Direct loopback peer with loopback Host + loopback Origin -> TRUE (local operator access)
        var localAdminCtx = CreateHttpContext("http", "127.0.0.1:8100", IPAddress.Loopback);
        localAdminCtx.Request.Headers["Origin"] = "http://127.0.0.1:8100";
        Assert.True(HttpRequestContextHelper.IsSameOriginRequest(localAdminCtx, prodOptions));

        // 7. Non-loopback peer claiming loopback Host + loopback Origin -> FALSE
        var nonLoopbackPeerLocalHostCtx = CreateHttpContext("http", "127.0.0.1:8100", IPAddress.Parse("203.0.113.5"));
        nonLoopbackPeerLocalHostCtx.Request.Headers["Origin"] = "http://127.0.0.1:8100";
        Assert.False(HttpRequestContextHelper.IsSameOriginRequest(nonLoopbackPeerLocalHostCtx, prodOptions));

        // 7b. Spoofed non-loopback Host header MUST ALSO be rejected even when PublicBaseUrl is default loopback
        var defaultLoopbackOptions = new VaultraOptions { PublicBaseUrl = "http://127.0.0.1:8100" };
        var spoofedHostOnLoopbackDefaultCtx = CreateHttpContext("http", "evil.attacker:8100", IPAddress.Loopback);
        spoofedHostOnLoopbackDefaultCtx.Request.Headers["Origin"] = "http://evil.attacker:8100";
        Assert.False(HttpRequestContextHelper.IsSameOriginRequest(spoofedHostOnLoopbackDefaultCtx, defaultLoopbackOptions));

        // While localhost loopback access under default loopback PublicBaseUrl still works for direct loopback peers
        var localhostOnLoopbackDefaultCtx = CreateHttpContext("http", "localhost:8100", IPAddress.Loopback);
        localhostOnLoopbackDefaultCtx.Request.Headers["Origin"] = "http://localhost:8100";
        Assert.True(HttpRequestContextHelper.IsSameOriginRequest(localhostOnLoopbackDefaultCtx, defaultLoopbackOptions));

        // 8. Live HTTP integration: POST /admin/api/auth/login without origin headers returns 403 Forbidden
        using var factory = new VaultraTestWebAppFactory();
        var client = factory.CreateClient();
        var noOriginLogin = await client.PostAsJsonAsync("/admin/api/auth/login", new { passphrase = VaultraTestWebAppFactory.TestPassphrase });
        Assert.Equal(HttpStatusCode.Forbidden, noOriginLogin.StatusCode);
    }

    // =========================================================================
    // Blocker #6: Narrow Option A OAuth Redirect Patterns & Canonicalized Storage
    // =========================================================================

    [Fact]
    public async Task OAuth21_OptionADefaultsRejectGoogleUserContentAndStoreCanonicalizedRedirectUri()
    {
        var defaultPatterns = new AuthOptions().AllowedRedirectUriPatterns;
        Assert.DoesNotContain(defaultPatterns, p => p.Contains("googleusercontent.com", StringComparison.OrdinalIgnoreCase));
        Assert.False(RedirectUriValidator.IsAllowed("https://evil.googleusercontent.com/cb", defaultPatterns, out _));
        Assert.True(RedirectUriValidator.IsAllowed("https://gemini.google.com/oauth/cb", defaultPatterns, out _));
        Assert.True(RedirectUriValidator.IsAllowed("http://127.0.0.1:8787/cb", defaultPatterns, out _));
        Assert.True(RedirectUriValidator.IsAllowed("http://localhost:3000/cb", defaultPatterns, out _));
        Assert.True(RedirectUriValidator.IsAllowed("http://[::1]:8787/cb", defaultPatterns, out _));

        using var factory = new VaultraTestWebAppFactory();
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        const string challenge = "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM";

        // 1. googleusercontent.com is rejected with 400 under Option A defaults
        var evilAuthUrl =
            $"/oauth/authorize?response_type=code&client_id={Uri.EscapeDataString(VaultraTestWebAppFactory.TestClientId)}" +
            $"&redirect_uri={Uri.EscapeDataString("https://evil.googleusercontent.com/cb")}&code_challenge={challenge}&code_challenge_method=S256";
        var evilResp = await client.GetAsync(evilAuthUrl);
        Assert.Equal(HttpStatusCode.BadRequest, evilResp.StatusCode);

        // 2. Non-canonical uppercase/default-port redirect URI is canonicalized to AbsoluteUri in DB
        const string rawRedirect = "HTTPS://GEMINI.GOOGLE.COM:443/app/oauth/callback";
        var okAuthUrl =
            $"/oauth/authorize?response_type=code&client_id={Uri.EscapeDataString(VaultraTestWebAppFactory.TestClientId)}" +
            $"&redirect_uri={Uri.EscapeDataString(rawRedirect)}&code_challenge={challenge}&code_challenge_method=S256&state=canon";
        var okResp = await client.GetAsync(okAuthUrl);
        Assert.Equal(HttpStatusCode.OK, okResp.StatusCode);

        var consentCsp = okResp.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Contains("base-uri 'self'", consentCsp);
        Assert.Contains("form-action 'self';", consentCsp);
        Assert.DoesNotContain("*", consentCsp);

        var dbFactory = factory.Services.GetRequiredService<IDbContextFactory<ControlPlaneDbContext>>();
        await using var db = await dbFactory.CreateDbContextAsync();
        var storedConsent = await db.OAuthConsentRequests.AsNoTracking().SingleAsync();
        Assert.Equal("https://gemini.google.com/app/oauth/callback", storedConsent.RedirectUri);
    }

    [Fact]
    public void VaultraOptionsBinder_ReplacesDefaultListsInsteadOfAppending_AndSupportsEmptyFailClosedArrays()
    {
        // 1. Higher-precedence 1-element override must replace lower-precedence 4-element defaults without index bleed or append
        var layeredConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Vaultra:Auth:AllowedRedirectUriPatterns:0"] = "https://*.google.com/*",
                ["Vaultra:Auth:AllowedRedirectUriPatterns:1"] = "http://127.0.0.1:*/*",
                ["Vaultra:Auth:AllowedRedirectUriPatterns:2"] = "http://localhost:*/*",
                ["Vaultra:Auth:AllowedRedirectUriPatterns:3"] = "http://[::1]:*/*",
                ["Vaultra:Auth:AcceptedPatPrefixes:0"] = "vlt_live_",
                ["Vaultra:Storage:AllowedCategories:0"] = "blueprint",
                ["Vaultra:Storage:AllowedCategories:1"] = "decision"
            })
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Vaultra:Auth:AllowedRedirectUriPatterns:0"] = "https://custom-client.example/oauth/cb",
                ["Vaultra:Auth:AcceptedPatPrefixes:0"] = "custom_pat_",
                ["Vaultra:Storage:AllowedCategories:0"] = "note"
            })
            .Build();

        var overridden = VaultraOptionsBinder.Bind(layeredConfig);
        Assert.Equal(["https://custom-client.example/oauth/cb"], overridden.Auth.AllowedRedirectUriPatterns);
        Assert.Equal(["custom_pat_"], overridden.Auth.AcceptedPatPrefixes);
        Assert.Equal(["note"], overridden.Storage.AllowedCategories);

        // 2. Explicit empty JSON array [] resolves to empty fail-closed list (does not retain Option A defaults)
        const string emptyArrayJson = """
        {
          "Vaultra": {
            "Auth": {
              "AllowedRedirectUriPatterns": []
            }
          }
        }
        """;
        using var emptyStream = new MemoryStream(Encoding.UTF8.GetBytes(emptyArrayJson));
        var emptyConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Vaultra:Auth:AllowedRedirectUriPatterns:0"] = "https://*.google.com/*"
            })
            .AddJsonStream(emptyStream)
            .Build();

        var failClosed = VaultraOptionsBinder.Bind(emptyConfig);
        Assert.Empty(failClosed.Auth.AllowedRedirectUriPatterns);
        Assert.False(RedirectUriValidator.IsAllowed("https://gemini.google.com/cb", failClosed.Auth.AllowedRedirectUriPatterns, out _));

        // 3. Omitted key or JSON null preserves Option A defaults
        const string nullArrayJson = """
        {
          "Vaultra": {
            "Auth": {
              "AllowedRedirectUriPatterns": null
            }
          }
        }
        """;
        using var nullStream = new MemoryStream(Encoding.UTF8.GetBytes(nullArrayJson));
        var nullConfig = new ConfigurationBuilder()
            .AddJsonStream(nullStream)
            .Build();

        var preserved = VaultraOptionsBinder.Bind(nullConfig);
        Assert.Equal(4, preserved.Auth.AllowedRedirectUriPatterns.Count);
        Assert.Contains("https://*.google.com/*", preserved.Auth.AllowedRedirectUriPatterns);

        // 4. CSP form-action origin sanitizer accepts canonical origins only
        Assert.True(VaultraMcp.Server.Endpoints.OAuthEndpoints.IsSafeCspOrigin("https://gemini.google.com"));
        Assert.True(VaultraMcp.Server.Endpoints.OAuthEndpoints.IsSafeCspOrigin("http://127.0.0.1:8787"));
        Assert.True(VaultraMcp.Server.Endpoints.OAuthEndpoints.IsSafeCspOrigin("http://[::1]:8787"));
        Assert.False(VaultraMcp.Server.Endpoints.OAuthEndpoints.IsSafeCspOrigin("https://*.google.com"));
        Assert.False(VaultraMcp.Server.Endpoints.OAuthEndpoints.IsSafeCspOrigin("https://gemini.google.com/path"));
        Assert.False(VaultraMcp.Server.Endpoints.OAuthEndpoints.IsSafeCspOrigin("https://gemini.google.com; script-src 'unsafe-inline'"));
        Assert.False(VaultraMcp.Server.Endpoints.OAuthEndpoints.IsSafeCspOrigin("javascript:alert(1)"));
    }

    // =========================================================================
    // Addon L1: Input Bounds & Expanded SecretGuard (incl. RepoName/Subdir/Namespace)
    // =========================================================================

    [Fact]
    public async Task AddonL1_ValidatorsEnforceInputBoundsAndSecretGuardDetectsNewProvidersAndMetadata()
    {
        var opts = Options.Create(new VaultraOptions());
        var storeValidator = new StoreMemoryCommandValidator(opts);
        var listValidator = new ListAdminMemoriesQueryValidator();

        // 1. Namespace bounds & safe regex
        Assert.False((await storeValidator.ValidateAsync(new StoreMemoryCommand(new string('a', 129), "body", "note"))).IsValid);
        Assert.False((await storeValidator.ValidateAsync(new StoreMemoryCommand("bad/namespace", "body", "note"))).IsValid);
        Assert.False((await storeValidator.ValidateAsync(new StoreMemoryCommand("foo..bar", "body", "note"))).IsValid);
        Assert.True((await storeValidator.ValidateAsync(new StoreMemoryCommand("valid_ns-1.0", "body", "note"))).IsValid);

        // 2. Tags bounds (max 50 items, each <= 64 chars)
        var tooManyTags = Enumerable.Range(0, 51).Select(i => $"tag-{i}").ToArray();
        Assert.False((await storeValidator.ValidateAsync(new StoreMemoryCommand("default", "body", "note", Tags: tooManyTags))).IsValid);
        Assert.False((await storeValidator.ValidateAsync(new StoreMemoryCommand("default", "body", "note", Tags: [new string('t', 65)]))).IsValid);

        // 3. Links bounds (max 100 items, each <= 256 chars)
        var tooManyLinks = Enumerable.Range(0, 101).Select(i => $"Note-{i}").ToArray();
        Assert.False((await storeValidator.ValidateAsync(new StoreMemoryCommand("default", "body", "note", Links: tooManyLinks))).IsValid);
        Assert.False((await storeValidator.ValidateAsync(new StoreMemoryCommand("default", "body", "note", Links: [new string('L', 257)]))).IsValid);

        // 4. ListAdminMemoriesQuery.Query capped at 4000 chars
        Assert.False((await listValidator.ValidateAsync(new ListAdminMemoriesQuery("default", new string('q', 4001), null, null))).IsValid);
        Assert.True((await listValidator.ValidateAsync(new ListAdminMemoriesQuery("default", new string('q', 4000), null, null))).IsValid);

        // 5. Expanded SecretGuard patterns (all synthetic fixtures constructed via string.Concat for gitleaks cleanliness)
        (string Payload, string ExpectedRule)[] blockedCases =
        [
            (string.Concat("stripe=", "sk", "_live_", "AbCdEf0123456789GhIjKlMn"), "stripe_key"),
            (string.Concat("stripe=", "rk", "_live_", "AbCdEf0123456789GhIjKlMn"), "stripe_key"),
            (string.Concat("slack ", "xox", "b-1234567890-abcdef123456"), "slack_token"),
            (string.Concat("slack ", "xox", "p-1234567890-abcdef123456"), "slack_token"),
            (string.Concat("hf ", "hf", "_", "AbCdEfGhIjKlMnOpQrStUvWxYz01234567"), "huggingface_token"),
            (string.Concat("npm ", "npm", "_", "AbCdEfGhIjKlMnOpQrStUvWxYz01234567"), "npm_token"),
            (string.Concat("jwt ", "eyJ", "hbGciOiJIUzI1NiJ9.", "eyJ", "zdWIiOiIxMjM0NTY3ODkwIn0.", "SflKxwRJSMeKKF2QT4fwpMeJf36POk6yJV_adQssw5c"), "raw_jwt"),
            (string.Concat("db ", "https://", "dbuser", ":", "MySup3rP4ss", "@db.example.com/app"), "url_credentials")
        ];

        foreach (var (payload, expectedRule) in blockedCases)
        {
            var res = SecretGuard.Scan(payload);
            Assert.True(res.IsBlocked, $"Expected SecretGuard to block rule '{expectedRule}'.");
            Assert.Equal(expectedRule, res.RuleName);
        }

        // Custom Auth.TokenPrefix detection without false positives on docs
        var customPrefixes = new[] { "acme_pat_" };
        Assert.False(SecretGuard.Scan("Configure Auth.TokenPrefix to acme_pat_ in vaultra.json", customPrefixes).IsBlocked);
        var customHit = SecretGuard.Scan(string.Concat("token ", "acme_pat_", "AbCdEf1234567890"), customPrefixes);
        Assert.True(customHit.IsBlocked);
        Assert.Equal("custom_token_prefix", customHit.RuleName);

        // Zero false positives on normal URLs, emails, and identifiers
        Assert.False(SecretGuard.Scan("See http://127.0.0.1:8100/mcp or https://vaultra.example.com/docs and contact admin@example.com").IsBlocked);
        Assert.False(SecretGuard.Scan("Use npm_config_registry, hf_hub_cache, and sk_live_ prefix docs safely.").IsBlocked);

        // 6. StoreMemoryHandler scans RepoName, Subdir, and Namespace for secrets!
        var tempDir = Path.Combine(Path.GetTempPath(), $"vaultra-l1-handler-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var handlerOpts = new VaultraOptions
            {
                ControlPlaneSqlitePath = Path.Combine(tempDir, "control.db")
            };
            handlerOpts.Storage.Sqlite.DbPath = Path.Combine(tempDir, "store.db");
            handlerOpts.Embedding.Provider = VaultraConstants.EmbeddingProviders.None;
            handlerOpts.Auth.TokenPrefix = "acme_pat_";

            using var sqliteStore = new SqliteMemoryStore(Options.Create(handlerOpts), NullLogger<SqliteMemoryStore>.Instance);
            var handler = new StoreMemoryHandler(
                sqliteStore,
                new NoneEmbeddingProvider(),
                new NullMemoryMirror(),
                new NoOpAuditService(),
                new SseEventHub(),
                Options.Create(handlerOpts),
                NullLogger<StoreMemoryHandler>.Instance);

            var secretVal = string.Concat("acme_pat_", "AbCdEf1234567890");
            var repoBlocked = await handler.HandleAsync(new StoreMemoryCommand("default", "Clean body", "note", RepoName: secretVal), CancellationToken.None);
            Assert.False(repoBlocked.IsSuccess);
            Assert.Equal(VaultraConstants.ErrorCodes.SecretBlocked, repoBlocked.Error!.Code);

            var subdirBlocked = await handler.HandleAsync(new StoreMemoryCommand("default", "Clean body", "note", Subdir: secretVal), CancellationToken.None);
            Assert.False(subdirBlocked.IsSuccess);
            Assert.Equal(VaultraConstants.ErrorCodes.SecretBlocked, subdirBlocked.Error!.Code);

            var nsBlocked = await handler.HandleAsync(new StoreMemoryCommand(secretVal, "Clean body", "note"), CancellationToken.None);
            Assert.False(nsBlocked.IsSuccess);
            Assert.Equal(VaultraConstants.ErrorCodes.SecretBlocked, nsBlocked.Error!.Code);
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

    // =========================================================================
    // Addon L2: ControlPlaneCleanupService Pruning
    // =========================================================================

    [Fact]
    public async Task ControlPlaneCleanupService_PrunesExpiredRowsAndEnforcesAuditCapWhileKeepingActiveRows()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"vaultra-cleanup-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var controlDbPath = Path.Combine(tempDir, "control.db");

        try
        {
            var opts = new VaultraOptions
            {
                ControlPlaneSqlitePath = controlDbPath,
                AuditLogRetentionDays = 30,
                AuditLogMaxRows = 100
            };

            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton(Options.Create(opts));
            services.AddSingleton<SqlitePragmaConnectionInterceptor>();
            services.AddDbContextFactory<ControlPlaneDbContext>((sp, dbOpts) =>
            {
                dbOpts.UseSqlite($"Data Source={controlDbPath};Mode=ReadWriteCreate")
                    .AddInterceptors(sp.GetRequiredService<SqlitePragmaConnectionInterceptor>());
            });
            services.AddSingleton<DbFirstSchemaInitializer>();
            services.AddSingleton<ControlPlaneCleanupService>();

            await using var sp = services.BuildServiceProvider();
            var init = sp.GetRequiredService<DbFirstSchemaInitializer>();
            var bootstrap = await init.InitializeAsync();

            var dbFactory = sp.GetRequiredService<IDbContextFactory<ControlPlaneDbContext>>();
            var now = DateTime.UtcNow;

            await using (var db = await dbFactory.CreateDbContextAsync())
            {
                // OAuth consent requests: 1 expired > 24h (prune) + 1 active (keep)
                db.OAuthConsentRequests.AddRange(
                    new OAuthConsentRequestEntity
                    {
                        Id = "req_expired",
                        ClientId = bootstrap.ClientId,
                        RedirectUri = "https://gemini.google.com/cb",
                        CodeChallenge = "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM",
                        CreatedUtc = now.AddHours(-30),
                        ExpiresUtc = now.AddHours(-25),
                        Status = "expired"
                    },
                    new OAuthConsentRequestEntity
                    {
                        Id = "req_active",
                        ClientId = bootstrap.ClientId,
                        RedirectUri = "https://gemini.google.com/cb",
                        CodeChallenge = "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM",
                        CreatedUtc = now,
                        ExpiresUtc = now.AddMinutes(5),
                        Status = "pending"
                    });
                await db.SaveChangesAsync();

                // OAuth auth codes: 1 expired > 24h (prune) + 1 active (keep)
                db.OAuthAuthCodes.AddRange(
                    new OAuthAuthCodeEntity
                    {
                        CodeHash = CryptoTokenHelper.Sha256Hex("expired-code"),
                        ConsentRequestId = "req_expired",
                        ClientId = bootstrap.ClientId,
                        RedirectUri = "https://gemini.google.com/cb",
                        CodeChallenge = "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM",
                        CreatedUtc = now.AddHours(-30),
                        ExpiresUtc = now.AddHours(-25)
                    },
                    new OAuthAuthCodeEntity
                    {
                        CodeHash = CryptoTokenHelper.Sha256Hex("active-code"),
                        ConsentRequestId = "req_active",
                        ClientId = bootstrap.ClientId,
                        RedirectUri = "https://gemini.google.com/cb",
                        CodeChallenge = "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM",
                        CreatedUtc = now,
                        ExpiresUtc = now.AddMinutes(5)
                    });

                // Admin sessions: 1 expired > 7d (prune), 1 revoked > 7d (prune), 1 active (keep)
                db.AdminSessions.AddRange(
                    new AdminSessionEntity
                    {
                        Id = "sess_old_expired",
                        SessionTokenHash = CryptoTokenHelper.Sha256Hex("old-exp"),
                        CreatedUtc = now.AddDays(-10),
                        ExpiresUtc = now.AddDays(-8)
                    },
                    new AdminSessionEntity
                    {
                        Id = "sess_old_revoked",
                        SessionTokenHash = CryptoTokenHelper.Sha256Hex("old-rev"),
                        CreatedUtc = now.AddDays(-10),
                        ExpiresUtc = now.AddDays(1),
                        RevokedUtc = now.AddDays(-8)
                    },
                    new AdminSessionEntity
                    {
                        Id = "sess_active",
                        SessionTokenHash = CryptoTokenHelper.Sha256Hex("active-sess"),
                        CreatedUtc = now,
                        ExpiresUtc = now.AddHours(12)
                    });

                // Audit logs: 2 older than 30d (prune by age) + 105 recent rows (prune 5 oldest by 100 max-rows cap)
                db.AuditLogs.Add(new McpAuditLogEntity
                {
                    Id = "aud_old_1",
                    TimestampUtc = now.AddDays(-45),
                    ClientLabel = "Old",
                    Category = VaultraConstants.AuditCategories.Admin,
                    Action = "old_action",
                    Outcome = VaultraConstants.AuditOutcomes.Success,
                    Detail = "Old row 1"
                });
                db.AuditLogs.Add(new McpAuditLogEntity
                {
                    Id = "aud_old_2",
                    TimestampUtc = now.AddDays(-35),
                    ClientLabel = "Old",
                    Category = VaultraConstants.AuditCategories.Admin,
                    Action = "old_action",
                    Outcome = VaultraConstants.AuditOutcomes.Success,
                    Detail = "Old row 2"
                });

                for (var i = 0; i < 105; i++)
                {
                    db.AuditLogs.Add(new McpAuditLogEntity
                    {
                        Id = $"aud_recent_{i:D3}",
                        TimestampUtc = now.AddMinutes(-200 + i),
                        ClientLabel = "Recent",
                        Category = VaultraConstants.AuditCategories.McpTools,
                        Action = "memory_search",
                        Outcome = VaultraConstants.AuditOutcomes.Success,
                        Detail = $"Recent row {i}"
                    });
                }

                await db.SaveChangesAsync();
            }

            var cleanup = sp.GetRequiredService<ControlPlaneCleanupService>();
            var result = await cleanup.RunCleanupOnceAsync();

            Assert.Equal(1, result.DeletedAuthCodes);
            Assert.Equal(1, result.DeletedConsentRequests);
            Assert.Equal(2, result.DeletedAdminSessions);
            Assert.Equal(7, result.DeletedAuditLogs); // 2 by age + 5 by max-rows cap

            await using var verifyDb = await dbFactory.CreateDbContextAsync();
            Assert.Equal(["req_active"], await verifyDb.OAuthConsentRequests.Select(c => c.Id).ToListAsync());
            Assert.Single(await verifyDb.OAuthAuthCodes.ToListAsync());
            Assert.Equal(["sess_active"], await verifyDb.AdminSessions.Select(s => s.Id).ToListAsync());
            Assert.Equal(100, await verifyDb.AuditLogs.CountAsync());
            Assert.DoesNotContain(await verifyDb.AuditLogs.Select(a => a.Id).ToListAsync(), id => id is "aud_old_1" or "aud_old_2" or "aud_recent_000");
            Assert.Contains("aud_recent_104", await verifyDb.AuditLogs.Select(a => a.Id).ToListAsync());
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

    // =========================================================================
    // Helpers
    // =========================================================================

    private static HttpRequestMessage CreateMcpStatusRequest(string bearerToken)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, "/mcp")
        {
            Content = JsonContent.Create(new
            {
                jsonrpc = "2.0",
                id = Random.Shared.Next(10, 99999),
                method = "tools/call",
                @params = new { name = "memory_status", arguments = new { } }
            })
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        return req;
    }

    private static DefaultHttpContext CreateHttpContext(string scheme, string host, IPAddress remoteIp)
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Scheme = scheme;
        ctx.Request.Host = new HostString(host);
        ctx.Connection.RemoteIpAddress = remoteIp;
        ctx.Items[VaultraConstants.DirectPeerIsLoopbackItemKey] = IPAddress.IsLoopback(remoteIp);
        ctx.Items[VaultraConstants.DirectPeerRemoteIpItemKey] = remoteIp;
        return ctx;
    }

    private static void CreateDirectoryLink(string linkPath, string targetPath)
    {
        if (OperatingSystem.IsWindows())
        {
            var psi = new ProcessStartInfo
            {
                FileName = "cmd.exe",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            psi.ArgumentList.Add("/c");
            psi.ArgumentList.Add("mklink");
            psi.ArgumentList.Add("/J");
            psi.ArgumentList.Add(linkPath);
            psi.ArgumentList.Add(targetPath);

            using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start mklink.");
            proc.WaitForExit(10_000);
            if (proc.ExitCode != 0)
            {
                throw new InvalidOperationException($"mklink /J failed with exit code {proc.ExitCode}.");
            }
        }
        else
        {
            Directory.CreateSymbolicLink(linkPath, targetPath);
        }
    }

    private static void TryCreateFileSymbolicLink(string linkPath, string targetPath)
    {
        try
        {
            File.CreateSymbolicLink(linkPath, targetPath);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            // Non-elevated Windows hosts without Developer Mode disallow file symlinks; directory junction checks still run unconditionally.
        }
    }

    private static void TryDeleteDirectoryLinkSafe(string linkPath)
    {
        try
        {
            if (Directory.Exists(linkPath))
            {
                Directory.Delete(linkPath, recursive: false);
            }
        }
        catch
        {
        }
    }

    private static void TryDeleteLinkSafe(string linkPath)
    {
        try
        {
            if (File.Exists(linkPath))
            {
                File.Delete(linkPath);
            }
        }
        catch
        {
        }
    }

    [Fact]
    public void ServerJson_OfficialMcpRegistryManifest_MeetsSchemaAndVersionParity()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        string? serverJsonPath = null;
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "server.json");
            if (File.Exists(candidate))
            {
                serverJsonPath = candidate;
                break;
            }
            dir = dir.Parent;
        }

        Assert.NotNull(serverJsonPath);
        using var doc = JsonDocument.Parse(File.ReadAllText(serverJsonPath!));
        var root = doc.RootElement;

        var description = root.GetProperty("description").GetString();
        Assert.False(string.IsNullOrWhiteSpace(description));
        Assert.True(description!.Length <= 100, $"server.json description exceeds 100-char MCP Registry limit ({description.Length} chars).");

        var version = root.GetProperty("version").GetString();
        Assert.Equal(VaultraVersion.Current, version);

        var packages = root.GetProperty("packages");
        Assert.True(packages.GetArrayLength() >= 1);
        var ociIdentifier = packages[0].GetProperty("identifier").GetString();
        Assert.Equal($"ghcr.io/kevinap29/vaultra:{VaultraVersion.Current}", ociIdentifier);
    }

    private sealed class NoOpAuditService : IAuditService
    {
        public Task RecordAsync(
            string clientLabel,
            string category,
            string action,
            string outcome,
            long latencyMs,
            string detail,
            string? requestId = null,
            string? sourceIp = null,
            CancellationToken ct = default) => Task.CompletedTask;
    }
}
