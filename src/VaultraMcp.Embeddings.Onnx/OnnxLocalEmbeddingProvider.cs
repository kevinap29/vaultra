using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using Microsoft.ML.Tokenizers;
using VaultraMcp.Abstractions;
using VaultraMcp.Core.Common;

namespace VaultraMcp.Embeddings.Onnx;

/// <summary>
/// Local offline ONNX INT8 embedding provider (default <c>BAAI/bge-small-en-v1.5</c>, 384d,
/// CLS pooling index 0 + L2 norm) preserving RAM-bounded single-threaded execution,
/// <see cref="SemaphoreSlim"/> serialization, and Linux glibc <c>malloc_trim(0)</c> heap release.
/// </summary>
public sealed class OnnxLocalEmbeddingProvider : IEmbeddingProvider, IDisposable
{
    internal const int NativeHeapTrimMinSequenceLength = 128;

    private readonly OnnxEmbeddingOptions _options;
    private readonly ILogger<OnnxLocalEmbeddingProvider> _logger;
    private readonly SemaphoreSlim _inferenceLock = new(1, 1);
    private readonly Lock _initLock = new();

    private InferenceSession? _session;
    private BertTokenizer? _tokenizer;
    private bool _expectsTokenTypeIds;
    private string _outputName = "last_hidden_state";
    private volatile bool _initialized;
    private string? _initError;
    private volatile bool _disposed;

    public OnnxLocalEmbeddingProvider(
        IOptions<VaultraOptions> options,
        ILogger<OnnxLocalEmbeddingProvider> logger)
    {
        _options = options.Value.Embedding.Onnx;
        _logger = logger;
    }

    public string ProviderId => VaultraConstants.EmbeddingProviders.Onnx;

    public EmbeddingStatusDto GetStatus()
    {
        EnsureInitialized();
        var modelPath = ResolveModelPath();
        return new EmbeddingStatusDto(
            ProviderId: ProviderId,
            ModelName: _options.ModelName,
            Dimensions: _options.Dimensions,
            IsReady: _session is not null && _tokenizer is not null,
            Mode: "local-onnx",
            Detail: modelPath,
            ErrorMessage: _initError);
    }

    public async Task<float[]?> EmbedAsync(string text, EmbeddingPurpose purpose, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("Input text for embedding cannot be empty.", nameof(text));
        }

        EnsureInitialized();
        if (_session is null || _tokenizer is null)
        {
            throw new InvalidOperationException(
                _initError ?? $"ONNX model '{_options.ModelName}' is not loaded. Run 'vaultra-mcp download-model' to provision model files.");
        }

        var preparedText = ApplyPurposePrefix(text, purpose, _options);

        await _inferenceLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            ct.ThrowIfCancellationRequested();
            return RunInferenceLocked(preparedText);
        }
        finally
        {
            _inferenceLock.Release();
        }
    }

    internal static string ApplyPurposePrefix(string text, EmbeddingPurpose purpose, OnnxEmbeddingOptions options)
    {
        var prefix = purpose == EmbeddingPurpose.Query
            ? options.QueryPrefix
            : options.DocumentPrefix;

        return string.IsNullOrEmpty(prefix) ? text : prefix + text;
    }

    private float[] RunInferenceLocked(string text)
    {
        var maxLen = Math.Clamp(_options.MaxSequenceLength, 16, 512);
        var encoded = _tokenizer!.EncodeToIds(text);

        var seqLen = Math.Min(encoded.Count, maxLen);
        if (seqLen == 0)
        {
            return new float[_options.Dimensions];
        }

        var inputIds = new long[seqLen];
        var attentionMask = new long[seqLen];
        for (var i = 0; i < seqLen; i++)
        {
            inputIds[i] = encoded[i];
            attentionMask[i] = 1L;
        }

        if (encoded.Count > maxLen && seqLen >= 2)
        {
            inputIds[seqLen - 1] = _tokenizer.SeparatorTokenId;
        }

        var dims = new[] { 1, seqLen };
        var inputs = new List<NamedOnnxValue>(3)
        {
            NamedOnnxValue.CreateFromTensor("input_ids", new DenseTensor<long>(inputIds, dims)),
            NamedOnnxValue.CreateFromTensor("attention_mask", new DenseTensor<long>(attentionMask, dims))
        };

        if (_expectsTokenTypeIds)
        {
            var tokenTypeIds = new long[seqLen];
            inputs.Add(NamedOnnxValue.CreateFromTensor("token_type_ids", new DenseTensor<long>(tokenTypeIds, dims)));
        }

        try
        {
            using var results = _session!.Run(inputs);
            var outputValue = results.FirstOrDefault(r => string.Equals(r.Name, _outputName, StringComparison.Ordinal))
                ?? results.First();
            var tensor = outputValue.AsTensor<float>();

            var hiddenSize = _options.Dimensions;
            if (tensor.Rank == 3)
            {
                var clsVector = new float[hiddenSize];
                for (var d = 0; d < hiddenSize; d++)
                {
                    clsVector[d] = tensor[0, 0, d];
                }

                return L2Normalize(clsVector);
            }

            if (tensor.Rank == 2)
            {
                var clsVector = new float[hiddenSize];
                for (var d = 0; d < hiddenSize; d++)
                {
                    clsVector[d] = tensor[0, d];
                }

                return L2Normalize(clsVector);
            }

            var flat = tensor.ToArray();
            return ClsPoolAndNormalize(flat, hiddenSize);
        }
        finally
        {
            if (ShouldTrimNativeHeap(seqLen))
            {
                TryTrimLinuxNativeHeap();
            }
        }
    }

    internal static bool ShouldTrimNativeHeap(int sequenceLength) =>
        sequenceLength >= NativeHeapTrimMinSequenceLength;

    /// <summary>
    /// Prompts glibc on Linux to return freed native ONNX activation heap pages back to the OS
    /// after larger sequence inferences. Safe no-op on Windows, macOS, and non-glibc Linux (musl).
    /// </summary>
    internal static bool TryTrimLinuxNativeHeap()
    {
        if (!OperatingSystem.IsLinux())
        {
            return false;
        }

        try
        {
            return LinuxMallocTrim(0) != 0;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return false;
        }
    }

    [DllImport("libc", EntryPoint = "malloc_trim", ExactSpelling = true)]
    private static extern int LinuxMallocTrim(nuint pad);

    public static float[] ClsPoolAndNormalize(ReadOnlySpan<float> flattenedHiddenState, int hiddenSize)
    {
        if (hiddenSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(hiddenSize));
        }

        if (flattenedHiddenState.Length < hiddenSize)
        {
            throw new ArgumentException(
                $"Hidden state length ({flattenedHiddenState.Length}) is smaller than hiddenSize ({hiddenSize}).",
                nameof(flattenedHiddenState));
        }

        var cls = flattenedHiddenState[..hiddenSize].ToArray();
        return L2Normalize(cls);
    }

    public static float[] L2Normalize(float[] vector)
    {
        double sumSquares = 0;
        for (var i = 0; i < vector.Length; i++)
        {
            sumSquares += (double)vector[i] * vector[i];
        }

        var norm = Math.Sqrt(sumSquares);
        if (norm < 1e-12)
        {
            return vector;
        }

        for (var i = 0; i < vector.Length; i++)
        {
            vector[i] = (float)(vector[i] / norm);
        }

        return vector;
    }

    private void EnsureInitialized()
    {
        if (_initialized)
        {
            return;
        }

        string? loadedModelPath = null;
        int intraOpThreads = 0;
        int interOpThreads = 0;
        bool cpuMemArena = false;
        bool memoryPattern = false;
        bool hasTokenTypeIds = false;

        lock (_initLock)
        {
            if (_initialized)
            {
                return;
            }

            InferenceSession? session = null;
            try
            {
                var modelPath = ResolveModelPath();
                var vocabPath = ResolveVocabPath();

                if (!File.Exists(modelPath))
                {
                    _initError = $"ONNX model file not found at '{modelPath}'.";
                    _logger.LogWarning("ONNX embedding model not found at {ModelPath}; semantic search will remain inactive until provisioned.", modelPath);
                    _initialized = true;
                    return;
                }

                if (!File.Exists(vocabPath))
                {
                    _initError = $"Tokenizer vocab file not found at '{vocabPath}'.";
                    _logger.LogWarning("BERT vocab file not found at {VocabPath}.", vocabPath);
                    _initialized = true;
                    return;
                }

                // Create BertTokenizer BEFORE InferenceSession so native session leaks cannot happen on vocab errors.
                var tokenizer = BertTokenizer.Create(vocabPath, new BertOptions
                {
                    LowerCaseBeforeTokenization = true
                });

                using var sessionOptions = CreateSessionOptions(_options);
                session = new InferenceSession(modelPath, sessionOptions);

                hasTokenTypeIds = session.InputMetadata.ContainsKey("token_type_ids");
                _expectsTokenTypeIds = hasTokenTypeIds;
                _outputName = session.OutputMetadata.ContainsKey("last_hidden_state")
                    ? "last_hidden_state"
                    : session.OutputMetadata.Keys.First();

                intraOpThreads = sessionOptions.IntraOpNumThreads;
                interOpThreads = sessionOptions.InterOpNumThreads;
                cpuMemArena = sessionOptions.EnableCpuMemArena;
                memoryPattern = sessionOptions.EnableMemoryPattern;
                loadedModelPath = modelPath;

                _session = session;
                session = null;
                _tokenizer = tokenizer;
                _initError = null;
                _initialized = true;
            }
            catch (Exception ex)
            {
                session?.Dispose();
                _session = null;
                _tokenizer = null;
                _initError = "Failed to initialize ONNX embedding engine. Check server logs for details.";
                _logger.LogError(ex, "Failed to initialize ONNX embedding engine.");
                _initialized = true;
                return;
            }
        }

        if (loadedModelPath is not null)
        {
            _logger.LogInformation(
                "Loaded ONNX embedding model {ModelName} from {ModelPath} (threads: intra={Intra}, inter={Inter}, cpuMemArena={CpuMemArena}, memoryPattern={MemoryPattern}, tokenTypeIds={HasTokenTypeIds}).",
                _options.ModelName,
                loadedModelPath,
                intraOpThreads,
                interOpThreads,
                cpuMemArena,
                memoryPattern,
                hasTokenTypeIds);
        }
    }

    internal static SessionOptions CreateSessionOptions(OnnxEmbeddingOptions options)
    {
        return new SessionOptions
        {
            IntraOpNumThreads = Math.Max(1, options.IntraOpNumThreads),
            InterOpNumThreads = Math.Max(1, options.InterOpNumThreads),
            ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
            EnableMemoryPattern = false,
            EnableCpuMemArena = false
        };
    }

    private string ResolveModelPath() => ResolveModelPath(_options.ModelDir, _options.ModelFileName);

    public static string ResolveModelPath(string modelDir, string? configuredFileName)
    {
        var dir = Path.GetFullPath(modelDir);
        string?[] candidates =
        [
            configuredFileName,
            "model_optimized.onnx",
            "model_quantized.onnx",
            "model.onnx"
        ];

        string? preferred = null;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                continue;
            }

            var trimmed = candidate.Trim();
            if (!seen.Add(trimmed))
            {
                continue;
            }

            var fullPath = Path.Combine(dir, trimmed);
            preferred ??= fullPath;
            if (File.Exists(fullPath))
            {
                return fullPath;
            }
        }

        return preferred ?? Path.Combine(dir, "model_optimized.onnx");
    }

    private string ResolveVocabPath()
    {
        var dir = Path.GetFullPath(_options.ModelDir);
        return Path.Combine(dir, _options.VocabFileName);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _session?.Dispose();
        _inferenceLock.Dispose();
    }
}
