---
slug: embedding-providers
group: storage-embeddings
title: "Provider Embedding & ONNX Lokal"
lead: Konfigurasi mode none, ONNX INT8 offline (bge-small-en-v1.5), Ollama lokal, endpoint OpenAI-compatible, atau Google Gemini dengan dukungan asimetris Document dan Query.
keywords:
  - embedding
  - onnx
  - bge-small-en-v1.5
  - ollama
  - openai
  - gemini
  - download-model
headings:
  - id: embedding-architecture
    text: Arsitektur Embedding Asimetris & Preset
    level: 2
  - id: provider-matrix
    text: Matriks Perbandingan Provider Embedding
    level: 2
  - id: lexical-none
    text: Mode Lexical Saja (none)
    level: 2
  - id: onnx-local
    text: ONNX INT8 Lokal Offline (onnx)
    level: 2
  - id: onnx-ram-tuning
    text: Detail Optimasi RAM Rendah
    level: 3
  - id: ollama-provider
    text: Ollama Lokal (ollama)
    level: 2
  - id: openai-compatible
    text: API OpenAI-Compatible (openai)
    level: 2
  - id: gemini-provider
    text: Google Gemini API (gemini)
    level: 2
  - id: switching-models
    text: Konsistensi Dimensi & Mengganti Model Embedding
    level: 2
---

## Arsitektur Embedding Asimetris & Preset {#embedding-architecture}

Setiap backend embedding mengimplementasikan `IEmbeddingProvider.EmbedAsync(string text, EmbeddingPurpose purpose, CancellationToken ct)`. Dengan mengirimkan `EmbeddingPurpose.Document` saat `memory_store` dan `EmbeddingPurpose.Query` saat `memory_search`, model asimetris (seperti Google Gemini dan model Nomic/BGE) menghasilkan presisi pencarian yang lebih tinggi secara alami.

Untuk mempermudah konfigurasi awal, Vaultra menyertakan katalog **`Preset`** (`Vaultra.Embedding.Preset`) yang langsung mengisi provider, nama model, dan dimensi vektor default:

- `bge-small-en-v1.5` → `onnx` (`BAAI/bge-small-en-v1.5`, 384d)
- `nomic-embed-text` → `ollama` (`nomic-embed-text`, 768d)
- `gemini-embedding-001` → `gemini` (`gemini-embedding-001`, 768d)
- `text-embedding-3-small` → `openai` (`text-embedding-3-small`, 1536d)
- `none` → `none` (0d lexical FTS5/BM25 saja)

## Matriks Perbandingan Provider Embedding {#provider-matrix}

| Provider | Nilai Config | Model Default | Dimensi | Jalan Offline | Dukungan Asimetris (`Document` / `Query`) |
| :--- | :--- | :--- | :---: | :---: | :--- |
| **None (Lexical)** | `none` | `none` | `0` | Ya | Mengembalikan vektor `null` (SQLite/Obsidian FTS5 BM25) |
| **ONNX Lokal INT8** | `onnx` | `BAAI/bge-small-en-v1.5` | `384` | Ya | Opsional `QueryPrefix` / `DocumentPrefix` (kosong default demi paritas BGE) |
| **Ollama** | `ollama` | `nomic-embed-text` | `768` | Ya | Opsional `QueryPrefix` / `DocumentPrefix` via `POST /api/embed` |
| **OpenAI-Compatible** | `openai` | `text-embedding-3-small` | `1536` | Lokal / Cloud | Opsional `QueryPrefix` / `DocumentPrefix` + `SendDimensionsParameter` |
| **Google Gemini** | `gemini` | `gemini-embedding-001` | `768` | Cloud | Native `RETRIEVAL_DOCUMENT` / `RETRIEVAL_QUERY` + opsional `OutputDimensionality` |

> **Keamanan:** Seluruh klien HTTP embedding keluar (`ollama`, `openai`, `gemini`) memakai `SocketsHttpHandler` dengan `AllowAutoRedirect = false` agar API key tidak pernah terbawa ke redirect HTTP yang tidak terduga.

## Mode Lexical Saja (none) {#lexical-none}

Pilih `none` untuk start instan tanpa mengunduh model, konsumsi RAM paling minim, atau pencarian kata kunci/nama simbol presisi di **SQLite** maupun **Obsidian**:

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

Mode `none` mengembalikan vektor `null` dan mengandalkan SQLite FTS5 BM25. Jangan kombinasikan `none` dengan Qdrant yang mewajibkan vektor padat.

## ONNX INT8 Lokal Offline (onnx) {#onnx-local}

Provider **`onnx`** menjalankan model terkuantisasi INT8 `BAAI/bge-small-en-v1.5` secara lokal lewat `Microsoft.ML.OnnxRuntime` dengan **CLS pooling (indeks `0`) + normalisasi L2**, `MaxSequenceLength = 512`, dan biaya API nol.

Unduh dan verifikasi model dalam satu perintah:

```bash
vaultra download-model --preset bge-small-en-v1.5 --dir models/bge-small-en-v1.5-onnx-q
```

`download-model` hanya mengizinkan URL HTTPS dan memverifikasi kedua file terhadap digest SHA-256 yang dipin:

- `model_optimized.onnx` (`Qdrant/bge-small-en-v1.5-onnx-q`)
- `vocab.txt` (`BAAI/bge-small-en-v1.5`)

Contoh konfigurasi:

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

### Detail Optimasi RAM Rendah {#onnx-ram-tuning}

Supaya tetap nyaman di dalam batas cgroup 384–448 MB pada VPS kecil, `OnnxLocalEmbeddingProvider` menerapkan empat kontrol memori eksplisit:

1. `EnableCpuMemArena = false` dan `EnableMemoryPattern = false` pada opsi sesi ONNX Runtime guna mencegah retensi memori native tak terbatas.
2. Inferensi terserialisasi menggunakan `SemaphoreSlim(1, 1)` untuk mencegah lonjakan memori tensor bersamaan.
3. Default *single-threaded* (`IntraOpNumThreads = 1`, `InterOpNumThreads = 1`) agar profil CPU dan RAM stabil.
4. Pemangkasan heap native secara berkala di Linux melalui P/Invoke `libc!malloc_trim(0)` setelah inferensi.

## Ollama Lokal (ollama) {#ollama-provider}

Hubungkan Vaultra ke server Ollama lokal atau jaringan LAN lewat `POST {BaseUrl}/api/embed`:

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

> **Tips:** Untuk `nomic-embed-text`, menyetel `QueryPrefix` ke `"search_query: "` dan `DocumentPrefix` ke `"search_document: "` mengikuti format retrieval asimetris resmi dari Nomic.

## API OpenAI-Compatible (openai) {#openai-compatible}

Provider **`openai`** dapat menyambung ke endpoint standar `POST {BaseUrl}/embeddings` mana pun — termasuk **OpenAI**, **OpenRouter**, **LM Studio**, **vLLM**, **LiteLLM**, **Jina**, dan **Together**.

```json
{
  "Vaultra": {
    "Embedding": {
      "Provider": "openai",
      "OpenAi": {
        "BaseUrl": "https://api.openai.com/v1",
        "ApiKey": "<OPENAI_API_KEY_KAMU>",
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

- Aktifkan `SendDimensionsParameter: true` saat memakai model berfitur Matryoshka (seperti `text-embedding-3-small` dengan `Dimensions: 512`) yang mendukung parameter request `dimensions`.
- Utamakan pengiriman API key lewat variabel lingkungan (`Vaultra__Embedding__OpenAi__ApiKey`) dibandingkan menyimpannya di dalam file JSON.

## Google Gemini API (gemini) {#gemini-provider}

Provider **`gemini`** memanggil `POST {BaseUrl}/v1beta/models/{Model}:embedContent`, mengirimkan kredensial ketat melalui header HTTP `x-goog-api-key` (tidak pernah di query string), dan otomatis memetakan `EmbeddingPurpose.Document` ke `RETRIEVAL_DOCUMENT` serta `EmbeddingPurpose.Query` ke `RETRIEVAL_QUERY`.

```json
{
  "Vaultra": {
    "Embedding": {
      "Provider": "gemini",
      "Preset": "gemini-embedding-001",
      "Gemini": {
        "BaseUrl": "https://generativelanguage.googleapis.com",
        "ApiKey": "<GEMINI_API_KEY_KAMU>",
        "Model": "gemini-embedding-001",
        "Dimensions": 768,
        "OutputDimensionality": 768,
        "TimeoutSeconds": 30
      }
    }
  }
}
```

Gunakan `OutputDimensionality` bila ingin memangkas dimensi vektor Matryoshka (misalnya `768`) agar serasi dengan collection Qdrant target.

## Konsistensi Dimensi & Mengganti Model Embedding {#switching-models}

Skor cosine similarity mewajibkan vektor dokumen yang tersimpan dan vektor query berasal dari **model serta dimensi yang sama**.

- **Qdrant:** Pastikan `Vaultra.Storage.Qdrant.VectorDimensions` sesuai dengan `Dimensions` pada provider embedding. Untuk profil `legacy-qdrant-flat`, pertahankan `onnx` (`BAAI/bge-small-en-v1.5`, 384d) demi paritas vektor 100% dengan `agent_hub_memory`.
- **SQLite:** Setiap baris menyimpan dimensi vektornya di samping BLOB float32; bila kamu berpindah dari 384d ke 768d, simpan ulang atau pindahkan catatan ke namespace baru agar skor cosine tetap konsisten.
- **Obsidian (Mode A):** Hapus file indeks sidecar (`data/obsidian-sidecar.db`) lalu mulai ulang Vaultra — sidecar akan membangun ulang FTS5 dan melakukan re-embed seluruh file `.md` dari vault menggunakan model baru secara otomatis.
