---
slug: embedding-providers
group: storage-embeddings
title: "Embedding Providers & Local ONNX"
lead: Configure none, offline INT8 ONNX (bge-small-en-v1.5), Ollama, OpenAI-compatible endpoints, or Google Gemini with asymmetric Document/Query purpose support.
keywords:
  - embeddings
  - onnx
  - bge-small-en-v1.5
  - ollama
  - openai
  - gemini
  - download-model
headings:
  - id: embedding-architecture
    text: Asymmetric Embedding Architecture & Presets
    level: 2
  - id: provider-matrix
    text: Embedding Provider Comparison Matrix
    level: 2
  - id: lexical-none
    text: Lexical-Only Mode (none)
    level: 2
  - id: onnx-local
    text: Offline Local ONNX INT8 (onnx)
    level: 2
  - id: onnx-ram-tuning
    text: Low-RAM Optimization Details
    level: 3
  - id: ollama-provider
    text: Local Ollama (ollama)
    level: 2
  - id: openai-compatible
    text: OpenAI-Compatible APIs (openai)
    level: 2
  - id: gemini-provider
    text: Google Gemini API (gemini)
    level: 2
  - id: switching-models
    text: Dimension Parity & Switching Embedding Models
    level: 2
---

## Asymmetric Embedding Architecture & Presets {#embedding-architecture}

Every embedding backend implements `IEmbeddingProvider.EmbedAsync(string text, EmbeddingPurpose purpose, CancellationToken ct)`. Passing `EmbeddingPurpose.Document` during `memory_store` and `EmbeddingPurpose.Query` during `memory_search` allows asymmetric models (such as Google Gemini and Nomic/BGE instruction-tuned models) to produce higher retrieval precision without manual hacks.

For fast setup, Vaultra includes a built-in **`Preset`** catalog (`Vaultra.Embedding.Preset`). Setting a preset automatically populates the provider, model name, and default vector dimensions:

- `bge-small-en-v1.5` → `onnx` (`BAAI/bge-small-en-v1.5`, 384d)
- `nomic-embed-text` → `ollama` (`nomic-embed-text`, 768d)
- `gemini-embedding-001` → `gemini` (`gemini-embedding-001`, 768d)
- `text-embedding-3-small` → `openai` (`text-embedding-3-small`, 1536d)
- `none` → `none` (0d lexical-only FTS5/BM25)

## Embedding Provider Comparison Matrix {#provider-matrix}

| Provider | Config Value | Default Model | Dimensions | Runs Offline | Asymmetric Purpose Handling |
| :--- | :--- | :--- | :---: | :---: | :--- |
| **None (Lexical)** | `none` | `none` | `0` | Yes | Returns `null` vector (SQLite/Obsidian FTS5 BM25) |
| **ONNX Local INT8** | `onnx` | `BAAI/bge-small-en-v1.5` | `384` | Yes | Optional `QueryPrefix` / `DocumentPrefix` (empty by default for BGE parity) |
| **Ollama** | `ollama` | `nomic-embed-text` | `768` | Yes | Optional `QueryPrefix` / `DocumentPrefix` via `POST /api/embed` |
| **OpenAI-Compatible** | `openai` | `text-embedding-3-small` | `1536` | Local or Cloud | Optional `QueryPrefix` / `DocumentPrefix` + `SendDimensionsParameter` |
| **Google Gemini** | `gemini` | `gemini-embedding-001` | `768` | Cloud | Native `RETRIEVAL_DOCUMENT` / `RETRIEVAL_QUERY` + optional `OutputDimensionality` |

> **Security:** All outbound HTTP embedding clients (`ollama`, `openai`, `gemini`) use pooled `SocketsHttpHandler` instances with `AllowAutoRedirect = false` so API keys are never forwarded across unexpected HTTP redirects.

## Lexical-Only Mode (none) {#lexical-none}

Choose `none` for instant zero-download startup, minimal memory footprint, or pure keyword/exact-identifier recall on **SQLite** or **Obsidian**:

```json
{
  "Vaultra": {
    "Embedding": {
      "Provider": "none",
      "Preset": "none"
    }
  }
}
```

`none` returns `null` vectors and relies on SQLite FTS5 BM25. Do not combine `none` with Qdrant (which requires dense vectors).

## Offline Local ONNX INT8 (onnx) {#onnx-local}

The **`onnx`** provider runs quantized INT8 `BAAI/bge-small-en-v1.5` locally via `Microsoft.ML.OnnxRuntime` with **CLS pooling (index `0`) + L2 normalization**, `MaxSequenceLength = 512`, and zero API costs.

Provision the model files in one command:

```bash
vaultra download-model --preset bge-small-en-v1.5 --dir models/bge-small-en-v1.5-onnx-q
```

`download-model` enforces HTTPS-only URLs and verifies both downloaded files against pinned SHA-256 digests:

- `model_optimized.onnx` (`Qdrant/bge-small-en-v1.5-onnx-q`)
- `vocab.txt` (`BAAI/bge-small-en-v1.5`)

Configuration:

```json
{
  "Vaultra": {
    "Embedding": {
      "Provider": "onnx",
      "Preset": "bge-small-en-v1.5",
      "Onnx": {
        "ModelName": "BAAI/bge-small-en-v1.5",
        "ModelDir": "models/bge-small-en-v1.5-onnx-q",
        "ModelFileName": "model_optimized.onnx",
        "VocabFileName": "vocab.txt",
        "Dimensions": 384,
        "MaxSequenceLength": 512,
        "IntraOpNumThreads": 1,
        "InterOpNumThreads": 1,
        "QueryPrefix": "",
        "DocumentPrefix": ""
      }
    }
  }
}
```

### Low-RAM Optimization Details {#onnx-ram-tuning}

To stay safely inside a 384–448 MB cgroup budget on small VPS instances, `OnnxLocalEmbeddingProvider` applies four explicit memory controls:

1. `EnableCpuMemArena = false` and `EnableMemoryPattern = false` on the ONNX Runtime session options to stop unbounded native arena retention.
2. Serialized inference guarded by `SemaphoreSlim(1, 1)` to prevent concurrent tensor memory spikes.
3. Single-threaded defaults (`IntraOpNumThreads = 1`, `InterOpNumThreads = 1`) for predictable CPU and RAM behavior.
4. Periodic native heap trimming on Linux via P/Invoke `libc!malloc_trim(0)` after inference.

## Local Ollama (ollama) {#ollama-provider}

Connect to a local or LAN Ollama server via `POST {BaseUrl}/api/embed`:

```bash
ollama pull nomic-embed-text
```

```json
{
  "Vaultra": {
    "Embedding": {
      "Provider": "ollama",
      "Preset": "nomic-embed-text",
      "Ollama": {
        "BaseUrl": "http://127.0.0.1:11434",
        "Model": "nomic-embed-text",
        "Dimensions": 768,
        "TimeoutSeconds": 30,
        "QueryPrefix": "search_query: ",
        "DocumentPrefix": "search_document: "
      }
    }
  }
}
```

> **Tip:** For `nomic-embed-text`, setting `QueryPrefix` to `"search_query: "` and `DocumentPrefix` to `"search_document: "` follows Nomic's recommended asymmetric retrieval format.

## OpenAI-Compatible APIs (openai) {#openai-compatible}

The **`openai`** provider targets any standard `POST {BaseUrl}/embeddings` endpoint — including **OpenAI**, **OpenRouter**, **LM Studio**, **vLLM**, **LiteLLM**, **Jina**, and **Together**.

```json
{
  "Vaultra": {
    "Embedding": {
      "Provider": "openai",
      "OpenAi": {
        "BaseUrl": "https://api.openai.com/v1",
        "ApiKey": "<YOUR_OPENAI_API_KEY>",
        "Model": "text-embedding-3-small",
        "Dimensions": 1536,
        "SendDimensionsParameter": false,
        "TimeoutSeconds": 30,
        "QueryPrefix": "",
        "DocumentPrefix": ""
      }
    }
  }
}
```

- Set `SendDimensionsParameter: true` when using Matryoshka-capable models (such as `text-embedding-3-small` with `Dimensions: 512`) that accept a `dimensions` request field.
- Prefer passing secrets via environment variables (`Vaultra__Embedding__OpenAi__ApiKey`) rather than committing them in JSON files.

## Google Gemini API (gemini) {#gemini-provider}

The **`gemini`** provider calls `POST {BaseUrl}/v1beta/models/{Model}:embedContent`, authenticating strictly via the `x-goog-api-key` HTTP header (never in query strings) and automatically mapping `EmbeddingPurpose.Document` to `RETRIEVAL_DOCUMENT` and `EmbeddingPurpose.Query` to `RETRIEVAL_QUERY`.

```json
{
  "Vaultra": {
    "Embedding": {
      "Provider": "gemini",
      "Preset": "gemini-embedding-001",
      "Gemini": {
        "BaseUrl": "https://generativelanguage.googleapis.com",
        "ApiKey": "<YOUR_GEMINI_API_KEY>",
        "Model": "gemini-embedding-001",
        "Dimensions": 768,
        "OutputDimensionality": 768,
        "TimeoutSeconds": 30
      }
    }
  }
}
```

Use `OutputDimensionality` to request truncated Matryoshka vectors (for example `768`) when matching a target Qdrant collection dimension.

## Dimension Parity & Switching Embedding Models {#switching-models}

Cosine similarity requires stored document vectors and query vectors to come from the **same model and dimensionality**.

- **Qdrant:** Ensure `Vaultra.Storage.Qdrant.VectorDimensions` matches your embedding provider's `Dimensions`. Under `legacy-qdrant-flat`, keep `onnx` (`BAAI/bge-small-en-v1.5`, 384d) for 100% vector space parity with `agent_hub_memory`.
- **SQLite:** Existing rows store their vector dimension alongside the float32 BLOB; if you switch from 384d to 768d, re-store or migrate records into a fresh namespace so vector cosine scoring stays consistent across every row.
- **Obsidian (Mode A):** Delete the sidecar file (`data/obsidian-sidecar.db`) and restart Vaultra — the sidecar automatically rebuilds FTS5 and re-embeds all `.md` files from your vault using the new embedding model.
