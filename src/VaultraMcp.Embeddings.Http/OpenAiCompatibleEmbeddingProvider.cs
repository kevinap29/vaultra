using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VaultraMcp.Abstractions;
using VaultraMcp.Core.Common;

namespace VaultraMcp.Embeddings.Http;

/// <summary>
/// OpenAI-compatible embedding provider calling <c>POST {BaseUrl}/embeddings</c> with optional
/// Bearer auth and optional <c>dimensions</c> parameter (supports OpenAI, OpenRouter, LM Studio,
/// vLLM, LiteLLM, Jina, Together).
/// </summary>
public sealed class OpenAiCompatibleEmbeddingProvider(
    HttpClient httpClient,
    IOptions<VaultraOptions> options,
    ILogger<OpenAiCompatibleEmbeddingProvider> logger) : IEmbeddingProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly OpenAiEmbeddingOptions _options = options.Value.Embedding.OpenAi;
    private volatile int _observedDimensions;
    private volatile string? _lastError;

    public string ProviderId => VaultraConstants.EmbeddingProviders.OpenAi;

    public EmbeddingStatusDto GetStatus()
    {
        var configured = !string.IsNullOrWhiteSpace(_options.BaseUrl) && !string.IsNullOrWhiteSpace(_options.Model);
        var isCloudOpenAi = _options.BaseUrl.Contains("api.openai.com", StringComparison.OrdinalIgnoreCase);
        var missingCloudKey = isCloudOpenAi && string.IsNullOrWhiteSpace(_options.ApiKey);
        var isReady = configured && !missingCloudKey;
        var dims = _observedDimensions > 0 ? _observedDimensions : _options.Dimensions;

        return new EmbeddingStatusDto(
            ProviderId: ProviderId,
            ModelName: _options.Model,
            Dimensions: dims,
            IsReady: isReady,
            Mode: "http-openai",
            Detail: _options.BaseUrl,
            ErrorMessage: missingCloudKey
                ? "OpenAI API key is not configured."
                : configured
                    ? _lastError
                    : "OpenAI-compatible BaseUrl or Model is not configured.");
    }

    public async Task<float[]?> EmbedAsync(string text, EmbeddingPurpose purpose, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("Input text for embedding cannot be empty.", nameof(text));
        }

        var prefix = purpose == EmbeddingPurpose.Query ? _options.QueryPrefix : _options.DocumentPrefix;
        var prepared = string.IsNullOrEmpty(prefix) ? text : prefix + text;

        var requestUri = OllamaEmbeddingProvider.BuildEndpointUri(_options.BaseUrl, "embeddings");
        var body = new Dictionary<string, object?>
        {
            ["model"] = _options.Model,
            ["input"] = prepared
        };

        if (_options.SendDimensionsParameter && _options.Dimensions > 0)
        {
            body["dimensions"] = _options.Dimensions;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, requestUri)
        {
            Content = JsonContent.Create(body, options: JsonOptions)
        };

        if (!string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey.Trim());
        }

        try
        {
            using var resp = await httpClient.SendAsync(request, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                _lastError = $"OpenAI-compatible endpoint returned HTTP {(int)resp.StatusCode}.";
                throw new InvalidOperationException(_lastError);
            }

            using var doc = await JsonDocument.ParseAsync(
                await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false),
                cancellationToken: ct).ConfigureAwait(false);

            float[]? vector = null;
            if (doc.RootElement.TryGetProperty("data", out var dataEl) &&
                dataEl.ValueKind == JsonValueKind.Array &&
                dataEl.GetArrayLength() > 0 &&
                dataEl[0].TryGetProperty("embedding", out var embedEl))
            {
                vector = OllamaEmbeddingProvider.ReadFloatArray(embedEl);
            }

            if (vector is null || vector.Length == 0)
            {
                _lastError = "OpenAI-compatible endpoint returned an empty embedding vector.";
                throw new InvalidOperationException(_lastError);
            }

            _observedDimensions = vector.Length;
            _lastError = null;
            return vector;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "OpenAI-compatible embedding request failed for model {Model}.", _options.Model);
            _lastError ??= "OpenAI-compatible embedding request failed.";
            if (ex is InvalidOperationException)
            {
                throw;
            }

            throw new InvalidOperationException("OpenAI-compatible embedding request failed.", ex);
        }
    }
}
