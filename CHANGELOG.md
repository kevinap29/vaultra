# Changelog

All notable changes to **Vaultra MCP** will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Planned (v1.1 Roadmap)
- PostgreSQL (`pgvector`) storage provider (`VaultraMcp.Providers.PgVector`)
- Chroma REST storage provider (`VaultraMcp.Providers.Chroma`)
- Voyage AI & Cohere embedding adapters
- Optional Notion & Knowledge Graph backend plugins

## [1.0.0] - 2026-12-25

### Added
- **Modular Plugin Architecture (`VaultraMcp.Abstractions`):** Public zero-framework contracts (`IMemoryStore`, `IMemoryMirror`, `IEmbeddingProvider` with `EmbeddingPurpose.Document | Query`, `MemoryStoreCapabilities`).
- **Pluggable Storage Providers (`IMemoryStore`):**
  - **`sqlite`** *(Default — Zero Dependency)*: SQLite WAL + FTS5 BM25 + float32 BLOB cosine vector + Hybrid Reciprocal Rank Fusion (RRF) + `memory_links` (`db/migrations/002_init_sqlite_store.sql`).
  - **`qdrant`**: Qdrant REST backend supporting `standard` and **`legacy-qdrant-flat`** (`agent_hub_memory` unnamed 384d Cosine, RFC 4122 UUIDv5 dedup, secondary `browse_only` collections).
  - **`obsidian`** *(Mode A — Primary Store)*: Markdown `.md` files with YAML frontmatter and `[[wikilinks]]` as source of truth, backed by an incremental SHA-256 SQLite sidecar index (`db/migrations/003_init_obsidian_sidecar.sql`), `FileSystemWatcher`, and `VaultPathGuard`.
- **Optional One-Way Mirror (`IMemoryMirror`):**
  - **`obsidian`** *(Mode B — One-Way Projection)* sharing `MarkdownMemoryCodec` with `IDisposable` locking and strict managed-frontmatter protection (`id:` + `stored_by:`/`stored_at:`) so human Zettelkasten/Templater notes are never pruned.
- **Pluggable Embedding Providers (`IEmbeddingProvider`):**
  - **`none`** (lexical FTS5 instant start), **`onnx`** (local INT8 `BAAI/bge-small-en-v1.5`, `EnableCpuMemArena=false`, `EnableMemoryPattern=false`, `SemaphoreSlim(1,1)`, Linux `libc!malloc_trim(0)`), **`ollama`** (`/api/embed`), **`openai`** (OpenAI-compatible `/embeddings`), and **`gemini`** (`embedContent` with `RETRIEVAL_DOCUMENT`/`RETRIEVAL_QUERY` and `x-goog-api-key` header).
- **Dual MCP Transport & Friendly CLI (`vaultra-mcp`):**
  - Stateless Streamable HTTP (`/mcp`) + local **`--stdio`** transport (all logs strictly routed to `stderr`).
  - CLI subcommands: `init`, `hash-passphrase`, `doctor`, `download-model` (HTTPS + pinned SHA-256), `mirror-sync`, and `--version`.
  - 4 MCP Tools: `memory_search`, `memory_store`, `memory_forget`, `memory_status`.
- **Security & Built-in OAuth 2.1:**
  - OAuth 2.1 Authorization Code + PKCE (`S256`), Dual RFC 9728 + RFC 8414 discovery, `client_secret_basic` (`Uri.UnescapeDataString`) & `client_secret_post`, rotating refresh token families (`BEGIN IMMEDIATE`), Static Bearer PAT (`vlt_live_*` + configurable `AcceptedPatPrefixes` e.g. `cmm_live_*`).
  - `SecretGuard` scanning `Content`, `TopicKey`, `Tags`, and `Links` before embed/upsert; 4-layer guarded `memory_forget`; `DirectPeerLoopbackMiddleware`; dynamic SHA-256 CSP in `SecurityHeadersMiddleware`; `Referrer-Policy: same-origin` on `GET /oauth/authorize`; `SameSite=Strict` + `IsSameOriginRequest`; zero raw `ex.Message` leaks.
- **Operator Dashboard (`frontend/` — SvelteKit 3.7 / Svelte 5.63 / Tailwind v4):**
  - **Vaultra MCP** identity with **Constellation V (`V3`)** logo, Obsidian Zinc + Indigo + Archival Amber palette, dark/light mode, live version display, SSE `/admin/api/events`, and 5 tabs (`Overview`, `Explorer`, `Providers & Setup` with 6-client snippet generator, `Auth & Connectors`, `Audit Log`).
- **Open-Source Packaging & Bilingual Docs:**
  - 3-stage `deploy/Dockerfile`, `deploy/docker-compose.yml` (`sqlite` / `qdrant` / `ollama` profiles), `deploy/systemd/vaultra-mcp.service`, SHA-pinned `.github/workflows/{ci,release}.yml`, Apache-2.0 License, bilingual `README.md` / `README.id.md`, and step-by-step `docs/INSTALLATION.md` / `docs/INSTALLATION.id.md`.

[Unreleased]: https://github.com/kevinap29/vaultra-mcp/compare/v1.0.0...HEAD
[1.0.0]: https://github.com/kevinap29/vaultra-mcp/releases/tag/v1.0.0
