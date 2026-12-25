using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VaultraMcp.Abstractions;
using VaultraMcp.Core.Common;

namespace VaultraMcp.Embeddings.Http;

/// <summary>
/// Ollama embedding provider calling <c>POST /api/embed</c> and parsing <c>embeddings[0]</c>.
/// </summary>
public sealed class OllamaEmbeddingProvider(
    HttpClient httpClient,
    IOptions<VaultraOptions> options,
    ILogger<OllamaEmbeddingProvider> logger) : IEmbeddingProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly OllamaEmbeddingOptions _options = options.Value.Embedding.Ollama;
    private volatile int _observedDimensions;
    private volatile string? _lastError;

    public string ProviderId => VaultraConstants.EmbeddingProviders.Ollama;

    public EmbeddingStatusDto GetStatus()
    {
        var configured = !string.IsNullOrWhiteSpace(_options.BaseUrl) && !string.IsNullOrWhiteSpace(_options.Model);
        var dims = _observedDimensions > 0 ? _observedDimensions : _options.Dimensions;
        return new EmbeddingStatusDto(
            ProviderId: ProviderId,
            ModelName: _options.Model,
            Dimensions: dims,
            IsReady: configured,
            Mode: "http-ollama",
            Detail: _options.BaseUrl,
            ErrorMessage: configured ? _lastError : "Ollama BaseUrl or Model is not configured.");
    }

    public async Task<float[]?> EmbedAsync(string text, EmbeddingPurpose purpose, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("Input text for embedding cannot be empty.", nameof(text));
        }

        var prefix = purpose == EmbeddingPurpose.Query ? _options.QueryPrefix : _options.DocumentPrefix;
        var prepared = string.IsNullOrEmpty(prefix) ? text : prefix + text;

        var requestUri = BuildEndpointUri(_options.BaseUrl, "/api/embed");
        var body = new
        {
            model = _options.Model,
            input = prepared
        };

        try
        {
            using var resp = await httpClient.PostAsJsonAsync(requestUri, body, JsonOptions, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                _lastError = $"Ollama returned HTTP {(int)resp.StatusCode}.";
                throw new InvalidOperationException(_lastError);
            }

            using var doc = await JsonDocument.ParseAsync(
                await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false),
                cancellationToken: ct).ConfigureAwait(false);

            float[]? vector = null;
            if (doc.RootElement.TryGetProperty("embeddings", out var embeddingsEl) &&
                embeddingsEl.ValueKind == JsonValueKind.Array &&
                embeddingsEl.GetArrayLength() > 0)
            {
                vector = ReadFloatArray(embeddingsEl[0]);
            }
            else if (doc.RootElement.TryGetProperty("embedding", out var singleEl) &&
                     singleEl.ValueKind == JsonValueKind.Array)
            {
                vector = ReadFloatArray(singleEl);
            }

            if (vector is null || vector.Length == 0)
            {
                _lastError = "Ollama returned an empty embedding vector.";
                throw new InvalidOperationException(_lastError);
            }

            _observedDimensions = vector.Length;
            _lastError = null;
            return vector;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Ollama embedding request failed for model {Model}.", _options.Model);
            _lastError ??= "Ollama embedding request failed.";
            if (ex is InvalidOperationException)
            {
                throw;
            }

            throw new InvalidOperationException("Ollama embedding request failed.", ex);
        }
    }

    internal static Uri BuildEndpointUri(string baseUrl, string relativePath)
    {
        var normalizedBase = string.IsNullOrWhiteSpace(baseUrl)
            ? "http://127.0.0.1:11434"
            : baseUrl.Trim().TrimEnd('/');
        return new Uri($"{normalizedBase}/{relativePath.TrimStart('/')}", UriKind.Absolute);
    }

    internal static float[] ReadFloatArray(JsonElement arrayEl)
    {
        if (arrayEl.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var list = new float[arrayEl.GetArrayLength()];
        var i = 0;
        foreach (var item in arrayEl.EnumerateArray())
        {
            list[i++] = item.GetSingle();
        }

        return list;
    }
}
