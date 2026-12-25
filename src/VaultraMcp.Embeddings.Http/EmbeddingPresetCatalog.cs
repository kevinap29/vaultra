using VaultraMcp.Abstractions;
using VaultraMcp.Core.Common;

namespace VaultraMcp.Embeddings.Http;

/// <summary>
/// Built-in friendly embedding presets exposed in the Operator Dashboard and CLI <c>init</c>/<c>doctor</c>.
/// </summary>
public static class EmbeddingPresetCatalog
{
    public static IReadOnlyList<EmbeddingPresetInfo> Presets { get; } =
    [
        new(
            Id: "bge-small-en-v1.5",
            ProviderId: VaultraConstants.EmbeddingProviders.Onnx,
            ModelName: "BAAI/bge-small-en-v1.5",
            Dimensions: 384,
            Description: "Offline INT8 local ONNX embeddings (384d CLS + L2 norm, zero API cost, legacy Qdrant compatible)."),
        new(
            Id: "nomic-embed-text",
            ProviderId: VaultraConstants.EmbeddingProviders.Ollama,
            ModelName: "nomic-embed-text",
            Dimensions: 768,
            Description: "Local Ollama embeddings via POST /api/embed (768d, high quality local inference)."),
        new(
            Id: "gemini-embedding-001",
            ProviderId: VaultraConstants.EmbeddingProviders.Gemini,
            ModelName: "gemini-embedding-001",
            Dimensions: 768,
            Description: "Google Gemini API embedContent with asymmetric RETRIEVAL_DOCUMENT / RETRIEVAL_QUERY task types."),
        new(
            Id: "text-embedding-3-small",
            ProviderId: VaultraConstants.EmbeddingProviders.OpenAi,
            ModelName: "text-embedding-3-small",
            Dimensions: 1536,
            Description: "OpenAI-compatible /embeddings endpoint (OpenAI, OpenRouter, LM Studio, vLLM, LiteLLM)."),
        new(
            Id: "none",
            ProviderId: VaultraConstants.EmbeddingProviders.None,
            ModelName: "none",
            Dimensions: 0,
            Description: "Lexical-only FTS5/BM25 search with zero embedding memory or external API dependencies.")
    ];

    public static bool TryGetPreset(string? id, out EmbeddingPresetInfo? preset)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            preset = null;
            return false;
        }

        preset = Presets.FirstOrDefault(p => string.Equals(p.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));
        return preset is not null;
    }

    public static void ApplyPresetIfSpecified(EmbeddingOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!TryGetPreset(options.Preset, out var preset) || preset is null)
        {
            return;
        }

        options.Provider = preset.ProviderId;
        switch (preset.ProviderId)
        {
            case VaultraConstants.EmbeddingProviders.Onnx:
                options.Onnx.ModelName = preset.ModelName;
                options.Onnx.Dimensions = preset.Dimensions;
                break;
            case VaultraConstants.EmbeddingProviders.Ollama:
                options.Ollama.Model = preset.ModelName;
                options.Ollama.Dimensions = preset.Dimensions;
                break;
            case VaultraConstants.EmbeddingProviders.OpenAi:
                options.OpenAi.Model = preset.ModelName;
                options.OpenAi.Dimensions = preset.Dimensions;
                break;
            case VaultraConstants.EmbeddingProviders.Gemini:
                options.Gemini.Model = preset.ModelName;
                options.Gemini.Dimensions = preset.Dimensions;
                break;
        }
    }
}
