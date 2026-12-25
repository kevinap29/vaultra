using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VaultraMcp.Abstractions;
using VaultraMcp.Core.Common;

namespace VaultraMcp.Embeddings.Http;

/// <summary>
/// Google Gemini API embedding provider calling <c>POST /v1beta/models/{model}:embedContent</c>.
/// Maps <see cref="EmbeddingPurpose.Document"/> to <c>RETRIEVAL_DOCUMENT</c> and
/// <see cref="EmbeddingPurpose.Query"/> to <c>RETRIEVAL_QUERY</c>, supports optional
/// <c>outputDimensionality</c>, and authenticates strictly via the <c>x-goog-api-key</c> HTTP header
/// (never via URL query string).
/// </summary>
public sealed class GeminiEmbeddingProvider(
    HttpClient httpClient,
    IOptions<VaultraOptions> options,
    ILogger<GeminiEmbeddingProvider> logger) : IEmbeddingProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly GeminiEmbeddingOptions _options = options.Value.Embedding.Gemini;
    private volatile int _observedDimensions;
    private volatile string? _lastError;

    public string ProviderId => VaultraConstants.EmbeddingProviders.Gemini;

    public EmbeddingStatusDto GetStatus()
    {
        var hasKey = !string.IsNullOrWhiteSpace(_options.ApiKey);
        var hasModel = !string.IsNullOrWhiteSpace(_options.Model);
        var dims = _observedDimensions > 0
            ? _observedDimensions
            : _options.OutputDimensionality ?? _options.Dimensions;

        return new EmbeddingStatusDto(
            ProviderId: ProviderId,
            ModelName: _options.Model,
            Dimensions: dims,
            IsReady: hasKey && hasModel,
            Mode: "http-gemini",
            Detail: _options.BaseUrl,
            ErrorMessage: !hasKey
                ? "Gemini API key is not configured."
                : !hasModel
                    ? "Gemini embedding model is not configured."
                    : _lastError);
    }

    public async Task<float[]?> EmbedAsync(string text, EmbeddingPurpose purpose, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("Input text for embedding cannot be empty.", nameof(text));
        }

        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            _lastError = "Gemini API key is not configured.";
            throw new InvalidOperationException(_lastError);
        }

        var modelId = NormalizeModelId(_options.Model);
        var requestUri = OllamaEmbeddingProvider.BuildEndpointUri(
            _options.BaseUrl,
            $"/v1beta/models/{Uri.EscapeDataString(modelId)}:embedContent");

        var taskType = purpose == EmbeddingPurpose.Query
            ? "RETRIEVAL_QUERY"
            : "RETRIEVAL_DOCUMENT";

        var body = new Dictionary<string, object?>
        {
            ["model"] = $"models/{modelId}",
            ["content"] = new
            {
                parts = new[]
                {
                    new { text }
                }
            },
            ["taskType"] = taskType
        };

        if (_options.OutputDimensionality is > 0)
        {
            body["outputDimensionality"] = _options.OutputDimensionality.Value;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, requestUri)
        {
            Content = JsonContent.Create(body, options: JsonOptions)
        };
        // Security: pass API key strictly via header — never query string — to avoid URL/proxy log leakage.
        request.Headers.TryAddWithoutValidation("x-goog-api-key", _options.ApiKey.Trim());

        try
        {
            using var resp = await httpClient.SendAsync(request, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                _lastError = $"Gemini API returned HTTP {(int)resp.StatusCode}.";
                throw new InvalidOperationException(_lastError);
            }

            using var doc = await JsonDocument.ParseAsync(
                await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false),
                cancellationToken: ct).ConfigureAwait(false);

            float[]? vector = null;
            if (doc.RootElement.TryGetProperty("embedding", out var embedObj) &&
                embedObj.TryGetProperty("values", out var valuesEl))
            {
                vector = OllamaEmbeddingProvider.ReadFloatArray(valuesEl);
            }

            if (vector is null || vector.Length == 0)
            {
                _lastError = "Gemini API returned an empty embedding vector.";
                throw new InvalidOperationException(_lastError);
            }

            _observedDimensions = vector.Length;
            _lastError = null;
            return vector;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Gemini embedding request failed for model {Model}.", modelId);
            _lastError ??= "Gemini embedding request failed.";
            if (ex is InvalidOperationException)
            {
                throw;
            }

            throw new InvalidOperationException("Gemini embedding request failed.", ex);
        }
    }

    private static string NormalizeModelId(string? rawModel)
    {
        var trimmed = (rawModel ?? "gemini-embedding-001").Trim();
        return trimmed.StartsWith("models/", StringComparison.OrdinalIgnoreCase)
            ? trimmed["models/".Length..]
            : trimmed;
    }
}
