---
slug: mcp-tools
group: reference
title: MCP Tools Reference
lead: Complete parameter schemas, validation rules, search mode resolution, JSON payloads, and error codes for memory_search, memory_store, memory_forget, and memory_status.
keywords:
  - mcp tools
  - memory_search
  - memory_store
  - memory_forget
  - memory_status
  - error codes
  - uuidv5
headings:
  - id: tools-overview
    text: Tools Overview & Error Envelope
    level: 2
  - id: memory-search
    text: memory_search
    level: 2
  - id: search-mode-resolution
    text: Search Mode Resolution & Fallback
    level: 3
  - id: memory-store
    text: memory_store
    level: 2
  - id: deduplication-and-validation
    text: Deterministic UUIDv5 & Validation Bounds
    level: 3
  - id: memory-forget
    text: memory_forget
    level: 2
  - id: memory-status
    text: memory_status
    level: 2
  - id: error-codes-reference
    text: Standard Error Codes
    level: 2
---

## Tools Overview & Error Envelope {#tools-overview}

Vaultra MCP exposes **4 focused MCP tools** across both `--stdio` and Streamable HTTP (`/mcp`) transports:

| Tool | Role | Mutates State | Key Guardrail |
| :--- | :--- | :---: | :--- |
| `memory_search` | Hybrid RRF, semantic vector, or lexical FTS5 recall | No | Graceful FTS5 fallback when embeddings are unavailable |
| `memory_store` | Store or deterministically upsert memory via UUIDv5 | Yes | 15-rule **SecretGuard** before embedding or storage |
| `memory_forget` | 4-layer guarded single-record deletion | Yes | `allow_remote_delete = true` + two-step `confirm = true` |
| `memory_status` | Read-only provider, embedding & capability discovery | No | Safe for agents to call at session start |

When any tool returns an error (`isError: true`), the JSON payload uses a consistent sanitized envelope (zero raw stack traces or exception internals):

```json
{
  "errorCode": "SECRET_BLOCKED",
  "message": "Secret-Guard rejected content matching sensitive credential rule 'github_token'. Remove raw keys/tokens before storing memory.",
  "validationErrors": null
}
```

## memory_search {#memory-search}

Searches memories using Hybrid RRF, semantic vector similarity, or lexical full-text BM25 matching.

**Parameters:**

| Parameter | Type | Default | Constraints & Description |
| :--- | :--- | :--- | :--- |
| `query` | `string` *(required)* | — | Search query text (1..4,000 characters). |
| `category` | `string` | `"any"` | Filter category (`blueprint`, `decision`, `pattern`, `note`, `reference`, custom, or `"any"`). |
| `repo_name` | `string` | `""` | Optional repository filter; empty string searches all repositories. |
| `include_global` | `boolean` | `true` | Include `"global"` memories alongside `repo_name` matches. |
| `limit` | `integer` | `5` | Maximum hits returned (`1..20`). |
| `min_score` | `number` | `0.72` | Minimum similarity threshold (`0.0..1.0`). |
| `namespace` | `string` | `""` | Target namespace/collection (defaults to active primary namespace). |
| `search_mode` | `string` | `"auto"` | One of `auto`, `hybrid`, `semantic`, or `lexical`. |

**Example Call:**

```json
{
  "query": "SQLite WAL pragma and cgroup memory limit",
  "category": "decision",
  "repo_name": "vaultra",
  "include_global": true,
  "limit": 5,
  "min_score": 0.65,
  "search_mode": "auto"
}
```

**Example Response:**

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

### Search Mode Resolution & Fallback {#search-mode-resolution}

| Requested Mode | Active Store Supports Hybrid + Embedding Ready | Embedding Unavailable / `none` (SQLite or Obsidian) | Embedding Unavailable / `none` (Qdrant) |
| :--- | :--- | :--- | :--- |
| `auto` | `hybrid` (or `semantic` on Qdrant) | Falls back to `lexical` (FTS5) | `EMBEDDING_UNAVAILABLE` |
| `hybrid` | `hybrid` | Falls back to `lexical` (FTS5) | `EMBEDDING_UNAVAILABLE` |
| `semantic` | `semantic` | `EMBEDDING_UNAVAILABLE` (strict) | `EMBEDDING_UNAVAILABLE` |
| `lexical` | `lexical` (FTS5) | `lexical` (FTS5) | `VALIDATION_FAILED` (Qdrant has no FTS5) |

## memory_store {#memory-store}

Stores a new memory or deterministically updates an existing record via RFC 4122 UUIDv5. Runs **SecretGuard** across all fields before embedding or persisting, then triggers the optional **One-Way Obsidian Mirror** and broadcasts a `memory_changed` SSE event.

**Parameters:**

| Parameter | Type | Default | Constraints & Description |
| :--- | :--- | :--- | :--- |
| `content` | `string` *(required)* | — | Memory text to store (`1..32,000` characters). Must not contain secrets. |
| `category` | `string` *(required)* | — | Category label (`1..64` chars; checked against `AllowedCategories` if `StrictCategories = true`). |
| `repo_name` | `string` | `"global"` | Repository identifier (`<= 128` chars). |
| `subdir` | `string` | `"."` | Relative subdirectory inside the repository (`<= 256` chars). |
| `tags` | `string[]` | `null` | Up to **50** tags, each `<= 64` chars (case-insensitive deduplicated). |
| `topic_key` | `string` | `""` | Stable slug (`<= 128` chars) for deterministic upsert deduplication. |
| `links` | `string[]` | `null` | Up to **100** related note titles/links, each `<= 256` chars (strips `[[...]]` / aliases automatically). |
| `namespace` | `string` | `""` | Target namespace (`<= 128` chars, `[A-Za-z0-9._-]+`, no `..`). |

**Example Call:**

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

**Example Response:**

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

### Deterministic UUIDv5 & Validation Bounds {#deduplication-and-validation}

- Providing a stable `topic_key` (for example `"auth-cookie-policy"`) guarantees that calling `memory_store` again with updated text produces the **same `point_id`** and updates the existing memory cleanly instead of creating duplicates.
- Writing to a `browse_only` namespace (such as secondary Qdrant collections under `legacy-qdrant-flat`) is rejected with `NAMESPACE_BROWSE_ONLY`.

## memory_forget {#memory-forget}

Performs 4-layer guarded single-record deletion by `point_id`.

**Parameters:**

| Parameter | Type | Default | Constraints & Description |
| :--- | :--- | :--- | :--- |
| `point_id` | `string` *(required)* | — | Target memory ID (`<= 256` chars, UUID required if `RequiresUuidIds = true`). |
| `confirm` | `boolean` | `false` | `false` returns a safe preview; `true` permanently deletes the record. |
| `namespace` | `string` | `""` | Target namespace (defaults to primary namespace). |

**Step 1 — Preview (`confirm: false`):**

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

**Step 2 — Permanent Delete (`confirm: true`):**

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

> **Warning:** If `allow_remote_delete` is `OFF` (the default) and the caller is not an explicitly allowed `--stdio` session (`Vaultra.AllowStdioDelete = true`), both preview and delete return `REMOTE_DELETE_DISABLED`.

## memory_status {#memory-status}

Read-only capability discovery tool with no required parameters. AI agents can invoke `memory_status` at session start to inspect available search modes, default namespace, and allowed categories before storing or querying.

**Example Response:**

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

## Standard Error Codes {#error-codes-reference}

| Error Code | Typical HTTP Status | Meaning |
| :--- | :---: | :--- |
| `VALIDATION_FAILED` | `400` | Invalid parameter length, bad `search_mode`, or disallowed category |
| `SECRET_BLOCKED` | `400` | SecretGuard matched a credential rule or hit regex timeout |
| `NAMESPACE_BROWSE_ONLY` | `400` | Attempted write to a read-only secondary namespace |
| `UNAUTHORIZED` | `401` | Missing, expired, or invalid Bearer token / admin session |
| `REMOTE_DELETE_DISABLED` | `403` | `memory_forget` blocked because `allow_remote_delete` is `OFF` |
| `FORBIDDEN` | `403` | Cross-origin state-changing request rejected by CSRF guard |
| `NOT_FOUND` | `404` | Target memory ID or OAuth client was not found |
| `RATE_LIMITED` | `429` | Per-IP login or `/mcp` Bearer failure limit exceeded |
| `STORAGE_ERROR` | `502` | Primary storage backend returned an error |
| `MIRROR_ERROR` | `502` | Manual mirror full sync failed |
| `EMBEDDING_UNAVAILABLE` | `503` | Embedding model missing, `none` on Qdrant, or upstream HTTP error |
