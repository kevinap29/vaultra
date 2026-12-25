using VaultraMcp.Abstractions;
using VaultraMcp.Core.Common;

namespace VaultraMcp.Embeddings.Http;

/// <summary>
/// Lexical-only embedding provider (<c>none</c>): returns <see langword="null"/> vectors so
/// FTS5/BM25 storage providers run with zero embedding memory or external API dependencies.
/// </summary>
public sealed class NoneEmbeddingProvider : IEmbeddingProvider
{
    public string ProviderId => VaultraConstants.EmbeddingProviders.None;

    public EmbeddingStatusDto GetStatus() => new(
        ProviderId: ProviderId,
        ModelName: "none",
        Dimensions: 0,
        IsReady: true,
        Mode: "lexical-only",
        Detail: "Full-text FTS5/BM25 lexical search only (no embedding model).",
        ErrorMessage: null);

    public Task<float[]?> EmbedAsync(string text, EmbeddingPurpose purpose, CancellationToken ct = default) =>
        Task.FromResult<float[]?>(null);
}
