namespace VaultraMcp.Core.Common;

public sealed class VaultraOptions
{
    public const string SectionName = "Vaultra";

    public string Mode { get; set; } = "http";
    public string PublicBaseUrl { get; set; } = "http://127.0.0.1:8100";
    public string ListenHost { get; set; } = "127.0.0.1";
    public int ListenPort { get; set; } = 8100;
    public bool TrustProxyHeaders { get; set; } = false;
    public bool TrustCloudflareHeaders { get; set; } = false;
    public bool AllowStdioDelete { get; set; } = false;
    public string ControlPlaneSqlitePath { get; set; } = "data/vaultra-control.db";
    public int AuditLogRetentionDays { get; set; } = 30;
    public int AuditLogMaxRows { get; set; } = 100_000;

    public StorageOptions Storage { get; set; } = new();
    public MirrorOptions Mirror { get; set; } = new();
    public EmbeddingOptions Embedding { get; set; } = new();
    public AuthOptions Auth { get; set; } = new();

    public string GetNormalizedPublicOrigin()
    {
        var raw = string.IsNullOrWhiteSpace(PublicBaseUrl)
            ? $"http://{ListenHost}:{ListenPort}"
            : PublicBaseUrl.Trim().TrimEnd('/');

        if (Uri.TryCreate(raw, UriKind.Absolute, out var uri))
        {
            return uri.GetLeftPart(UriPartial.Authority).TrimEnd('/');
        }

        return raw;
    }

    public string GetPublicMcpUrl() => $"{GetNormalizedPublicOrigin()}/mcp";
}

public sealed class StorageOptions
{
    public string Provider { get; set; } = VaultraConstants.StorageProviders.Sqlite;
    public string DefaultNamespace { get; set; } = VaultraConstants.DefaultNamespace;
    public List<string> AllowedCategories { get; set; } =
    [
        VaultraConstants.MemoryCategories.Blueprint,
        VaultraConstants.MemoryCategories.Decision,
        VaultraConstants.MemoryCategories.Pattern,
        VaultraConstants.MemoryCategories.Note,
        VaultraConstants.MemoryCategories.Reference
    ];
    public bool StrictCategories { get; set; } = false;

    public SqliteStorageOptions Sqlite { get; set; } = new();
    public QdrantStorageOptions Qdrant { get; set; } = new();
    public ObsidianStorageOptions Obsidian { get; set; } = new();

    public string GetNormalizedProvider() =>
        string.IsNullOrWhiteSpace(Provider)
            ? VaultraConstants.StorageProviders.Sqlite
            : Provider.Trim().ToLowerInvariant();

    public string GetEffectiveDefaultNamespace()
    {
        if (string.Equals(GetNormalizedProvider(), VaultraConstants.StorageProviders.Qdrant, StringComparison.Ordinal))
        {
            if (!string.IsNullOrWhiteSpace(Qdrant.PrimaryCollection))
            {
                return Qdrant.PrimaryCollection.Trim();
            }

            if (Qdrant.IsLegacyFlatProfile())
            {
                return VaultraConstants.LegacyQdrantPrimaryCollection;
            }
        }

        return string.IsNullOrWhiteSpace(DefaultNamespace)
            ? VaultraConstants.DefaultNamespace
            : DefaultNamespace.Trim();
    }

    public IReadOnlyList<string> GetEffectiveAllowedCategories()
    {
        if (string.Equals(GetNormalizedProvider(), VaultraConstants.StorageProviders.Qdrant, StringComparison.Ordinal) &&
            Qdrant.IsLegacyFlatProfile())
        {
            return VaultraConstants.MemoryCategories.LegacyQdrantAllowed;
        }

        var normalized = (AllowedCategories ?? [])
            .Select(c => c?.Trim().ToLowerInvariant())
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return normalized.Length > 0
            ? normalized
            : VaultraConstants.MemoryCategories.DefaultAllowed;
    }

    public bool IsCategoryStrict() =>
        StrictCategories ||
        (string.Equals(GetNormalizedProvider(), VaultraConstants.StorageProviders.Qdrant, StringComparison.Ordinal) &&
         Qdrant.IsLegacyFlatProfile());
}

public sealed class SqliteStorageOptions
{
    public string DbPath { get; set; } = "data/vaultra-store.db";
    public double HybridVectorWeight { get; set; } = 0.65;
    public double HybridLexicalWeight { get; set; } = 0.35;
}

public sealed class QdrantStorageOptions
{
    public string Url { get; set; } = "http://127.0.0.1:6333";
    public string ApiKey { get; set; } = string.Empty;
    public string PrimaryCollection { get; set; } = string.Empty;
    public string Profile { get; set; } = VaultraConstants.QdrantProfiles.Standard;
    public int VectorDimensions { get; set; } = VaultraConstants.DefaultEmbeddingDimensions;
    public string VectorDistance { get; set; } = VaultraConstants.DefaultVectorDistance;
    public int TimeoutSeconds { get; set; } = 30;

    public bool IsLegacyFlatProfile() =>
        string.Equals(Profile?.Trim(), VaultraConstants.QdrantProfiles.LegacyQdrantFlat, StringComparison.OrdinalIgnoreCase);

    public string GetNormalizedProfile() =>
        IsLegacyFlatProfile()
            ? VaultraConstants.QdrantProfiles.LegacyQdrantFlat
            : VaultraConstants.QdrantProfiles.Standard;
}

public sealed class ObsidianStorageOptions
{
    public string VaultPath { get; set; } = string.Empty;
    public string MemorySubfolder { get; set; } = "Vaultra";
    public string SidecarIndexPath { get; set; } = "data/obsidian-sidecar.db";
    public bool WatchFileChanges { get; set; } = true;
    public string Preset { get; set; } = "obsidian";
    public bool IncludeWikilinks { get; set; } = true;
}

public sealed class MirrorOptions
{
    public ObsidianMirrorOptions Obsidian { get; set; } = new();
}

public sealed class ObsidianMirrorOptions
{
    public bool Enabled { get; set; } = false;
    public string TargetPath { get; set; } = string.Empty;
    public string Preset { get; set; } = "obsidian";
    public bool IncludeWikilinks { get; set; } = true;
    public bool DeleteRemovedFiles { get; set; } = true;
}

public sealed class EmbeddingOptions
{
    public string Provider { get; set; } = VaultraConstants.EmbeddingProviders.Onnx;
    public string Preset { get; set; } = string.Empty;

    public OnnxEmbeddingOptions Onnx { get; set; } = new();
    public OllamaEmbeddingOptions Ollama { get; set; } = new();
    public OpenAiEmbeddingOptions OpenAi { get; set; } = new();
    public GeminiEmbeddingOptions Gemini { get; set; } = new();

    public string GetNormalizedProvider() =>
        string.IsNullOrWhiteSpace(Provider)
            ? VaultraConstants.EmbeddingProviders.Onnx
            : Provider.Trim().ToLowerInvariant();
}

public sealed class OnnxEmbeddingOptions
{
    public string ModelName { get; set; } = VaultraConstants.DefaultEmbeddingModelName;
    public string ModelDir { get; set; } = "models/bge-small-en-v1.5-onnx-q";
    public string ModelFileName { get; set; } = "model_optimized.onnx";
    public string VocabFileName { get; set; } = "vocab.txt";
    public int Dimensions { get; set; } = VaultraConstants.DefaultEmbeddingDimensions;
    public int MaxSequenceLength { get; set; } = 512;
    public int IntraOpNumThreads { get; set; } = 1;
    public int InterOpNumThreads { get; set; } = 1;
    public string QueryPrefix { get; set; } = string.Empty;
    public string DocumentPrefix { get; set; } = string.Empty;
}

public sealed class OllamaEmbeddingOptions
{
    public string BaseUrl { get; set; } = "http://127.0.0.1:11434";
    public string Model { get; set; } = "nomic-embed-text";
    public int Dimensions { get; set; } = 768;
    public int TimeoutSeconds { get; set; } = 30;
    public string QueryPrefix { get; set; } = string.Empty;
    public string DocumentPrefix { get; set; } = string.Empty;
}

public sealed class OpenAiEmbeddingOptions
{
    public string BaseUrl { get; set; } = "https://api.openai.com/v1";
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "text-embedding-3-small";
    public int Dimensions { get; set; } = 1536;
    public bool SendDimensionsParameter { get; set; } = false;
    public int TimeoutSeconds { get; set; } = 30;
    public string QueryPrefix { get; set; } = string.Empty;
    public string DocumentPrefix { get; set; } = string.Empty;
}

public sealed class GeminiEmbeddingOptions
{
    public string BaseUrl { get; set; } = "https://generativelanguage.googleapis.com";
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "gemini-embedding-001";
    public int Dimensions { get; set; } = 768;
    public int? OutputDimensionality { get; set; } = null;
    public int TimeoutSeconds { get; set; } = 30;
}

public sealed class AuthOptions
{
    public string TokenPrefix { get; set; } = VaultraConstants.TokenPrefixes.PersonalAccessToken;
    public List<string> AcceptedPatPrefixes { get; set; } = [VaultraConstants.TokenPrefixes.PersonalAccessToken];
    public string OwnerPassphraseHash { get; set; } = string.Empty;
    public string? DevOwnerPassphrase { get; set; }
    public string? BootstrapClientId { get; set; }
    public string? BootstrapClientSecret { get; set; }
    public int AdminSessionHours { get; set; } = 12;
    public int AuthorizationCodeTtlSeconds { get; set; } = 60;
    public int ConsentRequestTtlSeconds { get; set; } = 300;
    public int AccessTokenHours { get; set; } = 24;
    public int RefreshTokenDays { get; set; } = 30;
    public int SecretRotationGraceMinutes { get; set; } = 10;
    public string DefaultClientName { get; set; } = "Vaultra OAuth 2.1 Connector";
    public List<string> AllowedRedirectUriPatterns { get; set; } =
    [
        "https://*.google.com/*",
        "http://127.0.0.1:*/*",
        "http://localhost:*/*",
        "http://[::1]:*/*"
    ];

    public string GetEffectivePatPrefix() =>
        string.IsNullOrWhiteSpace(TokenPrefix)
            ? VaultraConstants.TokenPrefixes.PersonalAccessToken
            : TokenPrefix.Trim();

    public IReadOnlyList<string> GetAcceptedPatPrefixes()
    {
        var list = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        var primary = GetEffectivePatPrefix();
        if (seen.Add(primary))
        {
            list.Add(primary);
        }

        if (AcceptedPatPrefixes is not null)
        {
            foreach (var raw in AcceptedPatPrefixes)
            {
                var trimmed = raw?.Trim();
                if (!string.IsNullOrWhiteSpace(trimmed) && seen.Add(trimmed))
                {
                    list.Add(trimmed);
                }
            }
        }

        return list;
    }
}
