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
- **Dual MCP Transport & Friendly CLI (`vaultra`):**
  - Stateless Streamable HTTP (`/mcp`) + local **`--stdio`** transport (all logs strictly routed to `stderr`).
  - CLI subcommands: `init`, `hash-passphrase`, `doctor`, `download-model` (HTTPS + pinned SHA-256), `mirror-sync`, `update` (self-updater with fail-closed `SHA256SUMS.txt` verification), and `--version`.
  - One-liner cross-platform CLI installers (`scripts/install.ps1` for Windows and `scripts/install.sh` for Linux/macOS) with fail-closed SHA-256 verification and automatic `db/migrations/*.sql` bundling.
  - 4 MCP Tools: `memory_search`, `memory_store`, `memory_forget`, `memory_status`.
- **Security & Built-in OAuth 2.1:**
  - OAuth 2.1 Authorization Code + PKCE (`S256`), Dual RFC 9728 + RFC 8414 discovery, `client_secret_basic` (`Uri.UnescapeDataString`) & `client_secret_post`, rotating refresh token families (`BEGIN IMMEDIATE`), narrowed Option A `AllowedRedirectUriPatterns` with canonicalized redirect URI persistence, Static Bearer PAT (`vlt_live_*` + configurable `AcceptedPatPrefixes` e.g. `cmm_live_*`), and per-IP rate limiting + sanitized failure auditing on `/mcp` Bearer auth.
  - `SecretGuard` (15 built-in rules + custom `Auth.TokenPrefix`, 1:1 parity across backend & dashboard) scanning `Content`, `TopicKey`, `Tags`, `Links`, `Namespace`, `RepoName`, and `Subdir` before embed/upsert; input validation bounds; 4-layer guarded `memory_forget`; symlink/reparse-point & 2 MiB file-size guards in Obsidian `VaultPathGuard`; `AllowAutoRedirect = false` on all outbound HTTP provider clients; `DirectPeerLoopbackMiddleware` with fail-closed `IsSameOriginRequest` & `/mcp` `Origin` validation; SSE `/admin/api/events` logout revocation, expiry checks & subscriber caps; hourly `ControlPlaneCleanupService`; interactive masked/`--stdin` `hash-passphrase`; dynamic SHA-256 CSP, `Referrer-Policy: same-origin`, `Cache-Control: no-store` on auth endpoints, and zero raw `ex.Message` leaks.
- **Operator Dashboard (`frontend/` — SvelteKit 3.7 / Svelte 5.63 / Tailwind v4):**
  - **Vaultra MCP** identity with **Constellation V (`V3`)** logo, Obsidian Zinc + Indigo + Archival Amber palette, dark/light mode, live version display, SSE `/admin/api/events`, and 5 tabs (`Overview`, `Explorer`, `Providers & Setup` with 6-client snippet generator, `Auth & Connectors`, `Audit Log`).
- **Open-Source Packaging, Docs Website & Bilingual Docs:**
  - Hardened 3-stage `deploy/Dockerfile` (read-only `/app` binaries, writable data/models/vault), `deploy/docker-compose.yml` (`cap_drop: [ALL]`, `no-new-privileges:true`, `sqlite` / `qdrant` / `ollama` profiles), `deploy/systemd/vaultra.service`, SHA-pinned `.github/workflows/{ci,release,pages}.yml` (with Gitleaks secret scanning, NuGet/npm vulnerability checks & GitHub Pages deployment), `.github/FUNDING.yml`, `SECURITY.md`, Apache-2.0 License, bilingual Docs & Changelog Website (`website/`), bilingual `README.md` / `README.id.md`, and step-by-step `docs/INSTALLATION.md` / `docs/INSTALLATION.id.md`.

[Unreleased]: https://github.com/kevinap29/vaultra/compare/v1.0.0...HEAD
[1.0.0]: https://github.com/kevinap29/vaultra/releases/tag/v1.0.0
