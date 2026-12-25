namespace VaultraMcp.Abstractions;

/// <summary>
/// Distinguishes asymmetric embedding roles for models that differentiate
/// stored documents from retrieval queries (e.g. Gemini RETRIEVAL_DOCUMENT vs RETRIEVAL_QUERY,
/// Nomic/BGE query prefixes).
/// </summary>
public enum EmbeddingPurpose
{
    Document = 0,
    Query = 1
}

public sealed record EmbeddingStatusDto(
    string ProviderId,
    string ModelName,
    int Dimensions,
    bool IsReady,
    string Mode,
    string? Detail = null,
    string? ErrorMessage = null);

public sealed record EmbeddingPresetInfo(
    string Id,
    string ProviderId,
    string ModelName,
    int Dimensions,
    string Description);

public interface IEmbeddingProvider
{
    string ProviderId { get; }

    EmbeddingStatusDto GetStatus();

    /// <summary>
    /// Computes an embedding vector for the given text and purpose.
    /// Returns <see langword="null"/> when running in lexical-only (<c>none</c>) mode.
    /// </summary>
    Task<float[]?> EmbedAsync(string text, EmbeddingPurpose purpose, CancellationToken ct = default);
}
