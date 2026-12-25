using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.ML.OnnxRuntime;
using VaultraMcp.Abstractions;
using VaultraMcp.Core.Common;
using VaultraMcp.Core.Common.Markdown;
using VaultraMcp.Core.Common.Search;
using VaultraMcp.Embeddings.Http;
using VaultraMcp.Embeddings.Onnx;
using Xunit;

namespace VaultraMcp.Tests;

public sealed class MarkdownAndEmbeddingProviderTests
{
    [Fact]
    public void MarkdownMemoryCodec_RoundTripsFrontmatterTagsWikilinksAndSpecialCharacters()
    {
        var original = new MemoryRecord(
            Id: "886313e1-3b8a-5372-9b90-0c9aee199e5d",
            Namespace: "default",
            Score: null,
            Document: "# Architecture Decision\n\nUse `SQLite WAL` + [[Hybrid RRF|RRF Ranker]] for zero-dep search: \"fast\" & safe.",
            Category: "decision",
            RepoName: "vaultra:core",
            Subdir: "src/Core",
            Tags: ["sqlite:wal", "oauth #2.1", "true"],
            TopicKey: "search:hybrid-rrf",
            Links: ["Hybrid RRF", "Obsidian Sidecar"],
            GitTreeHash: null,
            BlueprintFingerprint: null,
            StoredAt: 1_735_100_000,
            StoredBy: "vaultra");

        var markdown = MarkdownMemoryCodec.Serialize(original, includeWikilinks: true, preset: "obsidian");
        Assert.Contains("---", markdown);
        Assert.Contains("[[Obsidian Sidecar]]", markdown);

        var parsed = MarkdownMemoryCodec.Parse(markdown, defaultNamespace: "default", relativeSourcePath: "Vaultra/test.md");
        Assert.Equal(original.Id, parsed.Id);
        Assert.Equal(original.Namespace, parsed.Namespace);
        Assert.Equal(original.Category, parsed.Category);
        Assert.Equal(original.RepoName, parsed.RepoName);
        Assert.Equal(original.Subdir, parsed.Subdir);
        Assert.Equal(original.TopicKey, parsed.TopicKey);
        Assert.Equal(original.StoredAt, parsed.StoredAt);
        Assert.Equal(original.StoredBy, parsed.StoredBy);
        Assert.Equal(original.Tags, parsed.Tags);
        Assert.Equal(original.Links, parsed.Links);
        Assert.Equal(original.Document, parsed.Document);

        // Re-serializing parsed output must be idempotent (no duplicated links block)
        var reserialized = MarkdownMemoryCodec.Serialize(parsed, includeWikilinks: true, preset: "obsidian");
        Assert.Equal(markdown, reserialized);

        // Plain-markdown preset omits [[wikilinks]] footer
        var plain = MarkdownMemoryCodec.Serialize(original, includeWikilinks: true, preset: "plain-markdown");
        Assert.DoesNotContain("<!-- vaultra:links:start -->", plain);

        // Safe filename generation sanitizes dangerous characters
        var fileName = MarkdownMemoryCodec.BuildSafeFileName(original);
        Assert.EndsWith(".md", fileName, StringComparison.Ordinal);
        Assert.DoesNotContain("..", fileName, StringComparison.Ordinal);
        Assert.DoesNotContain(":", fileName, StringComparison.Ordinal);
        Assert.DoesNotContain("/", fileName, StringComparison.Ordinal);
    }

    [Fact]
    public void HybridRrfRanker_FusesCandidatesComputesCosineEncodesFloatsAndSanitizesFts5()
    {
        float[] vec = [0.6f, -0.8f, 0.0f, 3.14159f];
        var bytes = HybridRrfRanker.FloatArrayToBytes(vec);
        var decoded = HybridRrfRanker.BytesToFloatArray(bytes);
        Assert.Equal(vec, decoded);

        Assert.InRange(HybridRrfRanker.ComputeCosineSimilarity([1f, 0f], [1f, 0f]), 0.9999, 1.0001);
        Assert.InRange(HybridRrfRanker.ComputeCosineSimilarity([1f, 0f], [0f, 1f]), -0.0001, 0.0001);

        var fused = HybridRrfRanker.Fuse(
            vectorHits: [new("doc-a", 0.9), new("doc-b", 0.8)],
            lexicalHits: [new("doc-b", 0.7), new("doc-c", 0.6)],
            vectorWeight: 0.65,
            lexicalWeight: 0.35,
            k: 60,
            limit: 3);

        // doc-b appears in both lists, so it wins rank #1
        Assert.Equal("doc-b", fused[0].Id);
        Assert.True(fused[0].Score > fused[1].Score);

        // FTS5 sanitizer safely quotes UUIDs and strips pure-punctuation queries
        Assert.Equal("\"886313e1-3b8a-5372-9b90-0c9aee199e5d\"", HybridRrfRanker.SanitizeFts5Query("886313e1-3b8a-5372-9b90-0c9aee199e5d"));
        Assert.Equal("\"oauth\" OR \"pkce\"", HybridRrfRanker.SanitizeFts5Query("oauth: *pkce*"));
        Assert.Equal(string.Empty, HybridRrfRanker.SanitizeFts5Query("  --- ::: *** ^ "));
    }

    [Fact]
    public void OnnxLocalEmbeddingProvider_PreservesStabilityOptionsClsPoolingAndNativeTrimGuardrails()
    {
        var opts = new OnnxEmbeddingOptions();
        Assert.Equal("model_optimized.onnx", opts.ModelFileName);
        Assert.Equal(string.Empty, opts.QueryPrefix);
        Assert.Equal(string.Empty, opts.DocumentPrefix);

        using var sessionOptions = OnnxLocalEmbeddingProvider.CreateSessionOptions(opts);
        Assert.False(sessionOptions.EnableCpuMemArena);
        Assert.False(sessionOptions.EnableMemoryPattern);
        Assert.Equal(1, sessionOptions.IntraOpNumThreads);
        Assert.Equal(1, sessionOptions.InterOpNumThreads);
        Assert.Equal(ExecutionMode.ORT_SEQUENTIAL, sessionOptions.ExecutionMode);
        Assert.Equal(GraphOptimizationLevel.ORT_ENABLE_ALL, sessionOptions.GraphOptimizationLevel);

        float[] hiddenState = [3f, 4f, 0f, 0f, 99f, 99f, 99f, 99f];
        var vec = OnnxLocalEmbeddingProvider.ClsPoolAndNormalize(hiddenState, hiddenSize: 4);
        Assert.InRange(vec[0], 0.5999f, 0.6001f);
        Assert.InRange(vec[1], 0.7999f, 0.8001f);

        Assert.False(OnnxLocalEmbeddingProvider.ShouldTrimNativeHeap(127));
        Assert.True(OnnxLocalEmbeddingProvider.ShouldTrimNativeHeap(128));
        if (!OperatingSystem.IsLinux())
        {
            Assert.False(OnnxLocalEmbeddingProvider.TryTrimLinuxNativeHeap());
        }

        var prefixedOpts = new OnnxEmbeddingOptions { QueryPrefix = "query: ", DocumentPrefix = "passage: " };
        Assert.Equal("query: hello", OnnxLocalEmbeddingProvider.ApplyPurposePrefix("hello", EmbeddingPurpose.Query, prefixedOpts));
        Assert.Equal("passage: hello", OnnxLocalEmbeddingProvider.ApplyPurposePrefix("hello", EmbeddingPurpose.Document, prefixedOpts));
    }

    [Fact]
    public async Task AllFourHttpEmbeddingProviders_FormatRequestsParseVectorsAndProtectSecrets()
    {
        // 1. NoneEmbeddingProvider
        var noneProvider = new NoneEmbeddingProvider();
        Assert.Equal("none", noneProvider.ProviderId);
        Assert.True(noneProvider.GetStatus().IsReady);
        Assert.Equal("lexical-only", noneProvider.GetStatus().Mode);
        Assert.Null(await noneProvider.EmbedAsync("anything", EmbeddingPurpose.Query));

        // 2. OllamaEmbeddingProvider
        string? ollamaPath = null;
        string? ollamaBody = null;
        using var ollamaClient = new HttpClient(new DelegateHttpMessageHandler(async (req, ct) =>
        {
            ollamaPath = req.RequestUri!.AbsolutePath;
            ollamaBody = await req.Content!.ReadAsStringAsync(ct);
            return QdrantAndSecurityTests.JsonResponse("""{"embeddings":[[0.1,0.2,0.3]]}""");
        }));

        var ollamaOpts = new VaultraOptions();
        ollamaOpts.Embedding.Provider = "ollama";
        ollamaOpts.Embedding.Ollama.Model = "nomic-embed-text";
        var ollama = new OllamaEmbeddingProvider(ollamaClient, Options.Create(ollamaOpts), NullLogger<OllamaEmbeddingProvider>.Instance);
        var ollamaVec = await ollama.EmbedAsync("hello ollama", EmbeddingPurpose.Document);
        Assert.NotNull(ollamaVec);
        Assert.Equal("/api/embed", ollamaPath);
        Assert.Contains("nomic-embed-text", ollamaBody);
        Assert.Equal([0.1f, 0.2f, 0.3f], ollamaVec);

        // 3. OpenAiCompatibleEmbeddingProvider
        string? openAiPath = null;
        string? openAiAuth = null;
        string? openAiBody = null;
        using var openAiClient = new HttpClient(new DelegateHttpMessageHandler(async (req, ct) =>
        {
            openAiPath = req.RequestUri!.AbsolutePath;
            openAiAuth = req.Headers.Authorization?.ToString();
            openAiBody = await req.Content!.ReadAsStringAsync(ct);
            return QdrantAndSecurityTests.JsonResponse("""{"data":[{"embedding":[0.4,0.5]}]}""");
        }));

        var openAiOpts = new VaultraOptions();
        openAiOpts.Embedding.Provider = "openai";
        openAiOpts.Embedding.OpenAi.BaseUrl = "https://api.openai.com/v1";
        openAiOpts.Embedding.OpenAi.ApiKey = "test-openai-key";
        openAiOpts.Embedding.OpenAi.Model = "text-embedding-3-small";
        openAiOpts.Embedding.OpenAi.Dimensions = 2;
        openAiOpts.Embedding.OpenAi.SendDimensionsParameter = true;

        var openAi = new OpenAiCompatibleEmbeddingProvider(openAiClient, Options.Create(openAiOpts), NullLogger<OpenAiCompatibleEmbeddingProvider>.Instance);
        var openAiVec = await openAi.EmbedAsync("hello openai", EmbeddingPurpose.Query);
        Assert.NotNull(openAiVec);
        Assert.Equal("/v1/embeddings", openAiPath);
        Assert.Equal("Bearer test-openai-key", openAiAuth);
        Assert.Contains("\"dimensions\":2", openAiBody);
        Assert.Equal([0.4f, 0.5f], openAiVec);

        // 4. GeminiEmbeddingProvider (RETRIEVAL_DOCUMENT vs RETRIEVAL_QUERY + x-goog-api-key header, NEVER query string)
        var geminiCalls = new List<(Uri Uri, string? ApiKeyHeader, string Body)>();
        using var geminiClient = new HttpClient(new DelegateHttpMessageHandler(async (req, ct) =>
        {
            var keyHeader = req.Headers.TryGetValues("x-goog-api-key", out var vals) ? vals.FirstOrDefault() : null;
            var body = await req.Content!.ReadAsStringAsync(ct);
            geminiCalls.Add((req.RequestUri!, keyHeader, body));
            return QdrantAndSecurityTests.JsonResponse("""{"embedding":{"values":[0.7,0.8,0.9]}}""");
        }));

        var geminiOpts = new VaultraOptions();
        geminiOpts.Embedding.Provider = "gemini";
        geminiOpts.Embedding.Gemini.ApiKey = "test-gemini-key-header-only";
        geminiOpts.Embedding.Gemini.Model = "gemini-embedding-001";
        geminiOpts.Embedding.Gemini.OutputDimensionality = 768;

        var gemini = new GeminiEmbeddingProvider(geminiClient, Options.Create(geminiOpts), NullLogger<GeminiEmbeddingProvider>.Instance);
        var docVec = await gemini.EmbedAsync("stored doc", EmbeddingPurpose.Document);
        var queryVec = await gemini.EmbedAsync("search query", EmbeddingPurpose.Query);

        Assert.NotNull(docVec);
        Assert.NotNull(queryVec);
        Assert.Equal([0.7f, 0.8f, 0.9f], docVec);
        Assert.Equal([0.7f, 0.8f, 0.9f], queryVec);
        Assert.Equal(2, geminiCalls.Count);

        foreach (var call in geminiCalls)
        {
            Assert.Equal("/v1beta/models/gemini-embedding-001:embedContent", call.Uri.AbsolutePath);
            Assert.True(string.IsNullOrEmpty(call.Uri.Query), "Gemini API key must never appear in URL query string.");
            Assert.Equal("test-gemini-key-header-only", call.ApiKeyHeader);
            Assert.Contains("\"outputDimensionality\":768", call.Body);
        }

        using var docBody = JsonDocument.Parse(geminiCalls[0].Body);
        using var queryBody = JsonDocument.Parse(geminiCalls[1].Body);
        Assert.Equal("RETRIEVAL_DOCUMENT", docBody.RootElement.GetProperty("taskType").GetString());
        Assert.Equal("RETRIEVAL_QUERY", queryBody.RootElement.GetProperty("taskType").GetString());

        // 5. EmbeddingPresetCatalog
        Assert.Equal(5, EmbeddingPresetCatalog.Presets.Count);
        Assert.True(EmbeddingPresetCatalog.TryGetPreset("bge-small-en-v1.5", out var bgePreset));
        Assert.Equal(384, bgePreset!.Dimensions);
        var presetOpts = new EmbeddingOptions { Preset = "gemini-embedding-001" };
        EmbeddingPresetCatalog.ApplyPresetIfSpecified(presetOpts);
        Assert.Equal("gemini", presetOpts.Provider);
        Assert.Equal("gemini-embedding-001", presetOpts.Gemini.Model);
    }
}
