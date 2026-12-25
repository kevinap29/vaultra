---
slug: mcp-tools
group: reference
title: Referensi Tool MCP
lead: Skema parameter lengkap, aturan validasi, resolusi mode pencarian, contoh payload JSON, dan daftar kode error untuk memory_search, memory_store, memory_forget, dan memory_status.
keywords:
  - tool mcp
  - memory_search
  - memory_store
  - memory_forget
  - memory_status
  - kode error
  - uuidv5
headings:
  - id: tools-overview
    text: Ringkasan Tool & Format Error
    level: 2
  - id: memory-search
    text: memory_search
    level: 2
  - id: search-mode-resolution
    text: Resolusi Mode Pencarian & Fallback
    level: 3
  - id: memory-store
    text: memory_store
    level: 2
  - id: deduplication-and-validation
    text: Deduplikasi UUIDv5 Deterministik & Batas Validasi
    level: 3
  - id: memory-forget
    text: memory_forget
    level: 2
  - id: memory-status
    text: memory_status
    level: 2
  - id: error-codes-reference
    text: Daftar Kode Error Standar
    level: 2
---

## Ringkasan Tool & Format Error {#tools-overview}

Vaultra MCP menyediakan **4 tool MCP terfokus** yang konsisten pada transport `--stdio` maupun Streamable HTTP (`/mcp`):

| Tool | Peran | Mengubah Data | Guardrail Utama |
| :--- | :--- | :---: | :--- |
| `memory_search` | Pencarian Hybrid RRF, semantik vektor, atau lexical FTS5 | Tidak | Fallback mulus ke FTS5 bila embedding tidak tersedia |
| `memory_store` | Simpan atau upsert memori deterministik berbasis UUIDv5 | Ya | **SecretGuard** 15 aturan sebelum embed atau simpan |
| `memory_forget` | Penghapusan satu catatan terjaga 4 lapis | Ya | `allow_remote_delete = true` + konfirmasi 2 tahap `confirm = true` |
| `memory_status` | Discovery read-only untuk storage, embedding & kapabilitas | Tidak | Aman dipanggil agent pada awal sesi |

Ketika tool gagal (`isError: true`), respons JSON selalu memakai format tersanitasi tanpa membocorkan stack trace atau exception mentah:

```json
{
  "errorCode": "SECRET_BLOCKED",
  "message": "Secret-Guard rejected content matching sensitive credential rule 'github_token'. Remove raw keys/tokens before storing memory.",
  "validationErrors": null
}
```

## memory_search {#memory-search}

Mencari memori memakai Hybrid RRF, kemiripan vektor semantik, atau pencarian teks penuh BM25.

**Parameter:**

| Parameter | Tipe | Default | Batasan & Deskripsi |
| :--- | :--- | :--- | :--- |
| `query` | `string` *(wajib)* | — | Teks pencarian (1..4.000 karakter). |
| `category` | `string` | `"any"` | Filter kategori (`blueprint`, `decision`, `pattern`, `note`, `reference`, kustom, atau `"any"`). |
| `repo_name` | `string` | `""` | Filter nama repositori; string kosong mencari seluruh repositori. |
| `include_global` | `boolean` | `true` | Sertakan memori `"global"` bersama hasil `repo_name`. |
| `limit` | `integer` | `5` | Jumlah hasil maksimum (`1..20`). |
| `min_score` | `number` | `0.72` | Ambang skor kemiripan minimum (`0.0..1.0`). |
| `namespace` | `string` | `""` | Namespace/collection tujuan (default ke namespace utama aktif). |
| `search_mode` | `string` | `"auto"` | Salah satu dari `auto`, `hybrid`, `semantic`, atau `lexical`. |

**Contoh Permintaan:**

```json
{
  "query": "SQLite WAL pragma dan batas memori cgroup",
  "category": "decision",
  "repo_name": "vaultra",
  "include_global": true,
  "limit": 5,
  "min_score": 0.65,
  "search_mode": "auto"
}
```

**Contoh Respons:**

```json
{
  "collection": "default",
  "namespace": "default",
  "provider": "sqlite",
  "search_mode": "hybrid",
  "hits": [
    {
      "point_id": "6d9b3c4e-2a7d-5c11-9f31-42c6b0f91a20",
      "score": 0.914,
      "document": "All SQLite databases run in WAL mode with busy_timeout=5000ms and strict DB-First migrations.",
      "category": "decision",
      "repo_name": "vaultra",
      "tags": ["sqlite", "persistence"],
      "topic_key": "storage-wal-mode",
      "links": ["architecture-overview"],
      "stored_at": 1766678400,
      "stored_by": "pat"
    }
  ]
}
```

### Resolusi Mode Pencarian & Fallback {#search-mode-resolution}

| Mode Diminta | Store Mendukung Hybrid + Embedding Siap | Embedding Tidak Siap / `none` (SQLite atau Obsidian) | Embedding Tidak Siap / `none` (Qdrant) |
| :--- | :--- | :--- | :--- |
| `auto` | `hybrid` (atau `semantic` di Qdrant) | Turun ke `lexical` (FTS5) | `EMBEDDING_UNAVAILABLE` |
| `hybrid` | `hybrid` | Turun ke `lexical` (FTS5) | `EMBEDDING_UNAVAILABLE` |
| `semantic` | `semantic` | `EMBEDDING_UNAVAILABLE` (ketat) | `EMBEDDING_UNAVAILABLE` |
| `lexical` | `lexical` (FTS5) | `lexical` (FTS5) | `VALIDATION_FAILED` (Qdrant tanpa FTS5) |

## memory_store {#memory-store}

Menyimpan memori baru atau memperbarui catatan lama secara deterministik memakai RFC 4122 UUIDv5. Menjalankan **SecretGuard** pada seluruh field sebelum embed atau tulis, lalu memicu **Obsidian One-Way Mirror** opsional dan mengirim event SSE `memory_changed`.

**Parameter:**

| Parameter | Tipe | Default | Batasan & Deskripsi |
| :--- | :--- | :--- | :--- |
| `content` | `string` *(wajib)* | — | Teks memori (`1..32.000` karakter). Tidak boleh memuat secret mentah. |
| `category` | `string` *(wajib)* | — | Kategori (`1..64` karakter; divalidasi terhadap `AllowedCategories` bila `StrictCategories = true`). |
| `repo_name` | `string` | `"global"` | Nama repositori (`<= 128` karakter). |
| `subdir` | `string` | `"."` | Subdirektori relatif di dalam repo (`<= 256` karakter). |
| `tags` | `string[]` | `null` | Maksimal **50** tag, masing-masing `<= 64` karakter (dideduplikasi *case-insensitive*). |
| `topic_key` | `string` | `""` | Slug stabil (`<= 128` karakter) untuk deduplikasi upsert deterministik. |
| `links` | `string[]` | `null` | Maksimal **100** judul/link catatan terkait, masing-masing `<= 256` karakter (otomatis membersihkan `[[...]]` / alias). |
| `namespace` | `string` | `""` | Namespace tujuan (`<= 128` karakter, pola `[A-Za-z0-9._-]+`, tanpa `..`). |

**Contoh Permintaan:**

```json
{
  "content": "Always run DirectPeerLoopbackMiddleware before UseForwardedHeaders so client IP resolution cannot be spoofed.",
  "category": "pattern",
  "repo_name": "vaultra",
  "subdir": "src/VaultraMcp.Server",
  "tags": ["security", "reverse-proxy"],
  "topic_key": "direct-peer-loopback-order",
  "links": ["security-oauth", "reverse-proxy-config"]
}
```

**Contoh Respons:**

```json
{
  "status": "stored",
  "point_id": "2c8a71b0-6d54-51a8-9b7a-832d9c210f44",
  "collection": "default",
  "namespace": "default",
  "provider": "sqlite",
  "metadata": {
    "category": "pattern",
    "repo_name": "vaultra",
    "subdir": "src/VaultraMcp.Server",
    "tags": ["security", "reverse-proxy"],
    "topic_key": "direct-peer-loopback-order",
    "links": ["security-oauth", "reverse-proxy-config"],
    "stored_at": 1766678512,
    "stored_by": "pat"
  }
}
```

### Deduplikasi UUIDv5 Deterministik & Batas Validasi {#deduplication-and-validation}

- Memberikan `topic_key` stabil (misalnya `"auth-cookie-policy"`) memastikan pemanggilan `memory_store` berikutnya dengan isi terbaru menghasilkan **`point_id` yang sama** dan menimpa catatan lama dengan rapi tanpa duplikasi.
- Menulis ke namespace `browse_only` (seperti collection sekunder di bawah `legacy-qdrant-flat`) ditolak dengan kode `NAMESPACE_BROWSE_ONLY`.

## memory_forget {#memory-forget}

Menghapus satu catatan berdasarkan `point_id` dengan pengaman 4 lapis.

**Parameter:**

| Parameter | Tipe | Default | Batasan & Deskripsi |
| :--- | :--- | :--- | :--- |
| `point_id` | `string` *(wajib)* | — | ID memori target (`<= 256` karakter, wajib UUID jika `RequiresUuidIds = true`). |
| `confirm` | `boolean` | `false` | `false` mengembalikan pratinjau aman; `true` menghapus permanen. |
| `namespace` | `string` | `""` | Namespace target (default ke namespace utama). |

**Tahap 1 — Pratinjau (`confirm: false`):**

```json
{
  "point_id": "2c8a71b0-6d54-51a8-9b7a-832d9c210f44",
  "confirm": false
}
```

```json
{
  "status": "confirmation_required",
  "point_id": "2c8a71b0-6d54-51a8-9b7a-832d9c210f44",
  "document_preview": "Always run DirectPeerLoopbackMiddleware before UseForwardedHeaders so client IP resolution cannot be spoofed.",
  "category": "pattern",
  "repo_name": "vaultra",
  "stored_at": 1766678512,
  "message": "Preview only. Re-call memory_forget with confirm=true to permanently delete this memory."
}
```

**Tahap 2 — Hapus Permanen (`confirm: true`):**

```json
{
  "status": "deleted",
  "point_id": "2c8a71b0-6d54-51a8-9b7a-832d9c210f44",
  "document_preview": null,
  "category": null,
  "repo_name": null,
  "stored_at": null,
  "message": "Memory permanently deleted."
}
```

> **Peringatan:** Jika `allow_remote_delete` masih `OFF` (default) dan pemanggil bukan sesi `--stdio` yang diizinkan (`Vaultra.AllowStdioDelete = true`), baik tahap pratinjau maupun hapus langsung mengembalikan `REMOTE_DELETE_DISABLED`.

## memory_status {#memory-status}

Tool discovery read-only tanpa parameter wajib. AI agent dapat memanggil `memory_status` di awal sesi untuk mengetahui mode pencarian, namespace default, dan kategori yang diizinkan sebelum menyimpan atau mencari memori.

**Contoh Respons:**

```json
{
  "version": "1.0.0",
  "provider": "sqlite",
  "embedding_provider": "onnx",
  "embedding_model": "BAAI/bge-small-en-v1.5",
  "search_modes": ["auto", "hybrid", "semantic", "lexical"],
  "default_namespace": "default",
  "allowed_categories": ["blueprint", "decision", "pattern", "note", "reference"],
  "mirror_enabled": true,
  "capabilities": {
    "supportsVectorSearch": true,
    "supportsFullTextSearch": true,
    "supportsHybridSearch": true,
    "supportsMultipleNamespaces": true,
    "supportsMarkdownSource": false,
    "supportsLinks": true,
    "requiresUuidIds": false,
    "legacyQdrantFlatCompatible": false
  }
}
```

## Daftar Kode Error Standar {#error-codes-reference}

| Kode Error | Status HTTP Umum | Arti |
| :--- | :---: | :--- |
| `VALIDATION_FAILED` | `400` | Panjang parameter tidak valid, `search_mode` salah, atau kategori ditolak |
| `SECRET_BLOCKED` | `400` | SecretGuard mendeteksi kredensial mentah atau mencapai batas waktu regex |
| `NAMESPACE_BROWSE_ONLY` | `400` | Upaya penulisan ke namespace sekunder yang bersifat baca saja |
| `UNAUTHORIZED` | `401` | Bearer token atau cookie sesi admin hilang, kedaluwarsa, atau tidak sah |
| `REMOTE_DELETE_DISABLED` | `403` | `memory_forget` diblokir karena `allow_remote_delete` masih `OFF` |
| `FORBIDDEN` | `403` | Permintaan mutasi lintas-origin ditolak oleh penjaga CSRF |
| `NOT_FOUND` | `404` | ID memori target atau klien OAuth tidak ditemukan |
| `RATE_LIMITED` | `429` | Batas kegagalan login atau Bearer `/mcp` per IP terlampaui |
| `STORAGE_ERROR` | `502` | Backend penyimpanan utama mengembalikan galat |
| `MIRROR_ERROR` | `502` | Sinkronisasi penuh mirror gagal |
| `EMBEDDING_UNAVAILABLE` | `503` | Model embedding belum tersedia, `none` pada Qdrant, atau galat HTTP upstream |
