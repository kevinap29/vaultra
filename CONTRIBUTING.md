# Contributing to Vaultra MCP

Thank you for your interest in contributing to **Vaultra MCP**!

## Development Prerequisites
- `.NET 10 SDK` (`10.0.404`+, pinned via `global.json`)
- `Node.js 22+`

## Architecture Rules
1. **Strict DB-First SQLite:** Schema changes belong in idempotent SQL scripts under `db/migrations/`. Never use EF Core Code-First migrations (`dotnet ef migrations`) or `INSERT OR REPLACE` on FTS5-backed tables (always use `INSERT ... ON CONFLICT ... DO UPDATE`).
2. **Modular Plugin Boundaries:** Keep `VaultraMcp.Abstractions` free of ASP.NET Core / EF Core / HTTP framework dependencies so community providers stay lightweight.
3. **Security & Sanitization Invariants:**
   - Never leak raw `ex.Message` in HTTP, MCP, health, or audit outputs.
   - Never log plaintext tokens, passphrases, or secrets.
   - Keep `SecretGuard` enforced before embedding or storing any memory.
   - Keep dynamic SHA-256 CSP, `SameSite=Strict` cookies, `Referrer-Policy: same-origin` on `GET /oauth/authorize`, and `IsSameOriginRequest` intact.
4. **Frontend Hygiene (`frontend/`):** SvelteKit 3 + Svelte 5 runes (`$state`, `$derived`, `$effect`), Tailwind CSS v4, zero `{@html}` on untrusted data, zero `{@const}`, zero `npm audit` vulnerabilities.

## Local Verification Checklist

Run all checks before opening a pull request:

```powershell
npm --prefix frontend run check
npm --prefix frontend run build
npm --prefix frontend audit
dotnet build VaultraMcp.slnx -c Release
dotnet test VaultraMcp.slnx -c Release --no-build
```

## Adding a New Storage or Embedding Provider
1. Create a new project under `src/VaultraMcp.Providers.<Name>` or `src/VaultraMcp.Embeddings.<Name>` referencing `VaultraMcp.Abstractions`.
2. Implement `IMemoryStore` / `IMemoryMirror` or `IEmbeddingProvider` with accurate `MemoryStoreCapabilities` / `EmbeddingStatusDto`.
3. Wire configuration options in `VaultraOptions.cs` and DI registration in `ServiceCollectionExtensions.cs`.
4. Add xUnit unit & integration tests under `tests/VaultraMcp.Tests/`.
5. Document configuration examples in `docs/PROVIDERS.md`.
