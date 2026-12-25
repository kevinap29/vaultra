## Summary

<!-- Briefly describe what this PR changes and why. -->

## Type of Change

- [ ] Bug fix (non-breaking change fixing an issue)
- [ ] New feature or provider plugin (`IMemoryStore` / `IMemoryMirror` / `IEmbeddingProvider`)
- [ ] Security hardening or OAuth 2.1 / SecretGuard fix
- [ ] Documentation or website update (`docs/`, `README*.md`, `website/`)
- [ ] CI / build / dependency update

## Related Issue

<!-- Reference the related issue if applicable, e.g. Closes #123 -->

## Verification Checklist

- [ ] `dotnet build VaultraMcp.slnx` succeeds cleanly
- [ ] `dotnet test VaultraMcp.slnx --no-build` passes with zero failures
- [ ] `npm --prefix frontend run check && npm --prefix frontend run build` succeeds
- [ ] `npm --prefix website run check && npm --prefix website run build` succeeds
- [ ] Schema changes (if any) use DB-first SQL migrations in `db/migrations/*.sql` only (no EF Core Code-First migrations)
- [ ] Zero raw `ex.Message` leaks, plaintext tokens, or secret bypasses introduced (`SecretGuard` & log redaction preserved)
- [ ] User-facing docs (`docs/`, `README*.md`, `website/`, `CHANGELOG.md`) updated if applicable
