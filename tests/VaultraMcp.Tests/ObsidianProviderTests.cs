using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VaultraMcp.Abstractions;
using VaultraMcp.Core.Common;
using VaultraMcp.Core.Common.Security;
using VaultraMcp.Providers.Obsidian;
using VaultraMcp.Providers.Sqlite;
using Xunit;

namespace VaultraMcp.Tests;

public sealed class ObsidianProviderTests
{
    [Fact]
    public void VaultPathGuard_BlocksTraversalAbsoluteUncAndNullBytes()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"vaultra-path-guard-{Guid.NewGuid():N}");
        var canonical = VaultPathGuard.CanonicalizeRoot(tempRoot);

        var ok = VaultPathGuard.ResolveSafeChildPath(canonical, "Vaultra/note.md");
        Assert.StartsWith(canonical, ok, StringComparison.OrdinalIgnoreCase);

        Assert.Throws<UnauthorizedAccessException>(() => VaultPathGuard.ResolveSafeChildPath(canonical, "../outside.md"));
        Assert.Throws<UnauthorizedAccessException>(() => VaultPathGuard.ResolveSafeChildPath(canonical, "Vaultra/../../outside.md"));
        Assert.Throws<UnauthorizedAccessException>(() => VaultPathGuard.ResolveSafeChildPath(canonical, @"\\server\share\evil.md"));
        Assert.Throws<UnauthorizedAccessException>(() => VaultPathGuard.ResolveSafeChildPath(canonical, Path.GetFullPath("C:\\Windows\\system.ini")));
        Assert.Throws<UnauthorizedAccessException>(() => VaultPathGuard.ResolveSafeChildPath(canonical, "bad\0name.md"));
        Assert.Throws<UnauthorizedAccessException>(() => VaultPathGuard.SanitizeNamespaceSegment("../escape"));
    }

    [Fact]
    public async Task ObsidianMemoryStore_ModeA_SupportsWriteExternalEditRenameDeleteAndFtsIntegrity()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"vaultra-obsidian-modea-{Guid.NewGuid():N}");
        var vaultPath = Path.Combine(tempDir, "MyVault");
        var sidecarPath = Path.Combine(tempDir, "obsidian-sidecar.db");
        Directory.CreateDirectory(vaultPath);

        try
        {
            var opts = new VaultraOptions();
            opts.Storage.Provider = VaultraConstants.StorageProviders.Obsidian;
            opts.Storage.DefaultNamespace = "default";
            opts.Storage.Obsidian.VaultPath = vaultPath;
            opts.Storage.Obsidian.MemorySubfolder = "Vaultra";
            opts.Storage.Obsidian.SidecarIndexPath = sidecarPath;
            opts.Storage.Obsidian.WatchFileChanges = false;
            opts.Storage.Obsidian.IncludeWikilinks = true;

            var fakeEmbed = new DeterministicTestEmbeddingProvider();
            using var store = new ObsidianMemoryStore(
                Options.Create(opts),
                fakeEmbed,
                NullLogger<ObsidianMemoryStore>.Instance);

            var health = await store.CheckHealthAsync();
            Assert.True(health.IsHealthy);
            Assert.Contains("WAL", health.Message, StringComparison.OrdinalIgnoreCase);

            var id = UuidV5Helper.ComputeMemoryPointId("decision", "vaultra-mcp", ".", "Obsidian primary note", "obsidian-sot");
            var initialVec = await fakeEmbed.EmbedAsync("Markdown vault source of truth with wikilinks", EmbeddingPurpose.Document);

            await store.UpsertAsync(
                "default",
                new MemoryRecord(
                    Id: id,
                    Namespace: "default",
                    Score: null,
                    Document: "Markdown vault source of truth with wikilinks.",
                    Category: "decision",
                    RepoName: "vaultra-mcp",
                    Subdir: ".",
                    Tags: ["obsidian", "markdown"],
                    TopicKey: "obsidian-sot",
                    Links: ["SqliteSidecar", "HybridRrf"],
                    GitTreeHash: null,
                    BlueprintFingerprint: null,
                    StoredAt: 1_735_100_000,
                    StoredBy: "test"),
                initialVec);

            // 1. Verify .md file written on disk with YAML frontmatter and [[wikilinks]]
            var memoryDir = Path.Combine(vaultPath, "Vaultra");
            var mdFiles = Directory.GetFiles(memoryDir, "*.md");
            Assert.Single(mdFiles);
            var originalFilePath = mdFiles[0];
            var onDisk = await File.ReadAllTextAsync(originalFilePath);
            Assert.Contains($"id: {id}", onDisk);
            Assert.Contains("[[SqliteSidecar]]", onDisk);
            Assert.Contains("[[HybridRrf]]", onDisk);

            // 2. Verify namespace badge
            var namespaces = await store.ListNamespacesAsync();
            Assert.Single(namespaces);
            Assert.Equal("Markdown SoT", namespaces[0].Badge);
            Assert.Equal(1, namespaces[0].Count);

            // 3. External edit on disk -> SearchAsync immediately reflects updated content & re-embeds
            var editedContent = onDisk.Replace(
                "Markdown vault source of truth with wikilinks.",
                "Externally edited vault note featuring incremental reconciliation and quantumsearch.");
            await File.WriteAllTextAsync(originalFilePath, editedContent);

            var queryVec = await fakeEmbed.EmbedAsync("incremental reconciliation quantumsearch", EmbeddingPurpose.Query);
            var searchHits = await store.SearchAsync(new MemorySearchRequest(
                Namespace: "default",
                QueryText: "quantumsearch reconciliation",
                QueryVector: queryVec,
                SearchMode: VaultraConstants.SearchModes.Hybrid,
                Limit: 5,
                MinScore: 0.2f));
            Assert.Single(searchHits);
            Assert.Equal(id, searchHits[0].Id);
            Assert.Contains("quantumsearch", searchHits[0].Document);
            Assert.NotNull(searchHits[0].SourcePath);

            // 4. External rename on disk -> reconciliation deletes old row FIRST, no unique(namespace, memory_id) collision!
            var renamedPath = Path.Combine(memoryDir, "renamed-obsidian-sot.md");
            File.Move(originalFilePath, renamedPath);

            var afterRename = await store.GetByIdAsync("default", id);
            Assert.NotNull(afterRename);
            Assert.Equal("Vaultra/renamed-obsidian-sot.md", afterRename.SourcePath);

            // 5. External delete on disk -> reconciliation removes from sidecar
            var externalNotePath = Path.Combine(memoryDir, "ExternalHumanNote.md");
            await File.WriteAllTextAsync(externalNotePath, "# Human Note\n\nWritten manually in Obsidian with [[VaultraLink]].");
            var browseWithExternal = await store.BrowseAsync(new MemoryBrowseRequest("default", Limit: 10));
            Assert.Equal(2, browseWithExternal.Records.Count);

            File.Delete(externalNotePath);
            var browseAfterExternalDel = await store.BrowseAsync(new MemoryBrowseRequest("default", Limit: 10));
            Assert.Single(browseAfterExternalDel.Records);

            // 6. Store DeleteAsync removes file + sidecar row cleanly
            Assert.True(await store.DeleteAsync("default", id));
            Assert.False(File.Exists(renamedPath));
            Assert.Null(await store.GetByIdAsync("default", id));

            // 7. FTS5 integrity-check must pass cleanly after insert/update/rename/delete
            await using var conn = new SqliteConnection($"Data Source={sidecarPath}");
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "INSERT INTO obsidian_fts(obsidian_fts) VALUES('integrity-check');";
            await cmd.ExecuteNonQueryAsync();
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
    public async Task ObsidianMemoryMirror_ModeB_MirrorsLifecycleAndPreservesUnrelatedHumanNotes()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"vaultra-obsidian-modeb-{Guid.NewGuid():N}");
        var sqlitePath = Path.Combine(tempDir, "vaultra-store.db");
        var mirrorDir = Path.Combine(tempDir, "VaultMirror");
        Directory.CreateDirectory(mirrorDir);

        try
        {
            var opts = new VaultraOptions();
            opts.Storage.Provider = VaultraConstants.StorageProviders.Sqlite;
            opts.Storage.DefaultNamespace = "default";
            opts.Storage.Sqlite.DbPath = sqlitePath;
            opts.Mirror.Obsidian.Enabled = true;
            opts.Mirror.Obsidian.TargetPath = mirrorDir;
            opts.Mirror.Obsidian.Preset = "obsidian";
            opts.Mirror.Obsidian.IncludeWikilinks = true;
            opts.Mirror.Obsidian.DeleteRemovedFiles = true;

            using var sqliteStore = new SqliteMemoryStore(Options.Create(opts), NullLogger<SqliteMemoryStore>.Instance);
            using var mirror = new ObsidianMemoryMirror(Options.Create(opts), NullLogger<ObsidianMemoryMirror>.Instance);
            Assert.True(mirror.IsEnabled);

            // Create TWO unrelated human-authored markdown notes:
            // (a) plain note without frontmatter, and
            // (b) Zettelkasten/Templater note that has frontmatter `id:` WITHOUT `stored_by:`/`stored_at:`.
            var humanNotePath = Path.Combine(mirrorDir, "DailyJournal.md");
            await File.WriteAllTextAsync(humanNotePath, "# Daily Journal\n\nDo not touch my personal note!");

            var zettelNotePath = Path.Combine(mirrorDir, "ZettelkastenNote.md");
            await File.WriteAllTextAsync(zettelNotePath, "---\nid: 202612250001\ntitle: Zettelkasten Idea\n---\n\nHuman note with an id field.");

            Assert.False(ObsidianMemoryMirror.TryExtractManagedFrontmatterId(await File.ReadAllTextAsync(zettelNotePath), out _));

            var id1 = UuidV5Helper.ComputeMemoryPointId("decision", "vaultra", ".", "Rec 1", "rec-one");
            var id2 = UuidV5Helper.ComputeMemoryPointId("pattern", "vaultra", ".", "Rec 2", "rec-two");

            var rec1 = new MemoryRecord(id1, "default", null, "First mirrored memory.", "decision", "vaultra", ".", ["m1"], "rec-one", ["DailyJournal"], null, null, 1_735_100_100, "test");
            var rec2 = new MemoryRecord(id2, "default", null, "Second mirrored memory.", "pattern", "vaultra", ".", ["m2"], "rec-two", [], null, null, 1_735_100_200, "test");

            await sqliteStore.UpsertAsync("default", rec1, null);
            await mirror.OnStoredAsync("default", rec1);
            await sqliteStore.UpsertAsync("default", rec2, null);

            // FullSync writes rec2, skips unchanged rec1, and preserves BOTH human notes
            var sync1 = await mirror.FullSyncAsync(sqliteStore, "default");
            Assert.Equal(1, sync1.SyncedCount);
            Assert.Equal(1, sync1.SkippedCount);
            Assert.Equal(0, sync1.DeletedCount);
            Assert.True(File.Exists(humanNotePath));
            Assert.True(File.Exists(zettelNotePath));
            Assert.Equal(4, Directory.GetFiles(mirrorDir, "*.md").Length);

            // Second FullSync with no changes skips everything
            var sync2 = await mirror.FullSyncAsync(sqliteStore, "default");
            Assert.Equal(0, sync2.SyncedCount);
            Assert.Equal(2, sync2.SkippedCount);
            Assert.Equal(0, sync2.DeletedCount);

            // Delete rec2 in SQLite -> FullSync prunes rec2's managed .md file while preserving BOTH human notes
            await sqliteStore.DeleteAsync("default", id2);
            var sync3 = await mirror.FullSyncAsync(sqliteStore, "default");
            Assert.Equal(0, sync3.SyncedCount);
            Assert.Equal(1, sync3.SkippedCount);
            Assert.Equal(1, sync3.DeletedCount);
            Assert.True(File.Exists(humanNotePath));
            Assert.True(File.Exists(zettelNotePath));
            Assert.Equal(3, Directory.GetFiles(mirrorDir, "*.md").Length);

            // OnDeletedAsync removes rec1's managed .md file while still preserving BOTH human notes
            await mirror.OnDeletedAsync("default", id1);
            Assert.True(File.Exists(humanNotePath));
            Assert.True(File.Exists(zettelNotePath));
            Assert.Equal(2, Directory.GetFiles(mirrorDir, "*.md").Length);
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
}

internal sealed class DeterministicTestEmbeddingProvider : IEmbeddingProvider
{
    public string ProviderId => "test-deterministic";

    public EmbeddingStatusDto GetStatus() => new(
        ProviderId: ProviderId,
        ModelName: "test-32d",
        Dimensions: 32,
        IsReady: true,
        Mode: "test");

    public Task<float[]?> EmbedAsync(string text, EmbeddingPurpose purpose, CancellationToken ct = default)
    {
        var vec = new float[32];
        var words = text.ToLowerInvariant().Split([' ', '\t', '\r', '\n', '.', ',', ':', ';', '/', '-', '_'], StringSplitOptions.RemoveEmptyEntries);
        foreach (var word in words)
        {
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(word));
            var idx = hash[0] % vec.Length;
            vec[idx] += 1f;
        }

        double normSq = 0;
        for (var i = 0; i < vec.Length; i++) normSq += vec[i] * vec[i];
        var norm = Math.Sqrt(normSq);
        if (norm > 1e-12)
        {
            for (var i = 0; i < vec.Length; i++) vec[i] = (float)(vec[i] / norm);
        }

        return Task.FromResult<float[]?>(vec);
    }
}
