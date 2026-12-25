# Graph Report - Memoir MCP  (2026-12-25)

## Corpus Check
- 116 files · ~89,079 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 10 file(s) not represented in the graph (top: (none) 5, .toml 1, .props 1)

## Summary
- 1885 nodes · 4808 edges · 91 communities (78 shown, 13 thin omitted)
- Extraction: 91% EXTRACTED · 9% INFERRED · 0% AMBIGUOUS · INFERRED: 419 edges (avg confidence: 0.82)
- Token cost: 0 input · 0 output

## Community Hubs (Navigation)
- DashboardApp State & Shell
- Plugin Contracts & Async Core
- CLI Commands & Server Host
- Markdown Codec & Validation
- Audit Overview & Providers UI
- Control Plane DI & Slices
- HTTP Security & SSE Hub
- Obsidian Store & Path Guard
- Memory Store & Mirror Slices
- Memory Explorer & Inspector UI
- NuGet Solution & Project Graph
- Release Docs & Setup Guides
- GitHub Actions CI Workflow
- Frontend Admin API Client
- Architecture & Migration Docs
- HTTP & Preset Embedding Providers
- Auth Connectors UI & Svelte Shell
- SQLite Store & Hybrid RRF
- Frontend Toolchain & Vite Config
- Control Plane EF Core Entities
- MCP Tools & Mediator Pipeline
- Redirect URI & SecretGuard Rules
- Admin Endpoints & Mediator DTOs
- Admin Audit & Telemetry Slices
- Core Common Namespace Graph
- UTC Converters & Rate Limiting
- Store Memory Modal & Categories
- Result Pattern & Error Contracts
- OAuth Consent Request Entity
- ONNX Local Embedding Engine
- Interactive Dashboard Prototype
- Core Data & Infrastructure Imports
- Qdrant Storage Options
- Admin Auth & Loopback Middleware
- Docker Compose Env Vars
- Login Gate & Vaultra Logo UI
- Namespace Picker Combobox UI
- Memory Mirror Status & Summary
- Server & Memory Feature Imports
- Repo Filter Dropdown UI
- Core Security & Codec Files
- OAuth & Discovery HTTP Endpoints
- Auth & PAT Options Config
- Obsidian One-Way Mirror
- Storage Provider Namespace Imports
- Obsidian Mirror Options
- OAuth Refresh Token Entity
- OAuth 2.1 Core Service
- Vaultra Global Constants
- Embedding Provider Options
- Root Vaultra Options Config
- OAuth Client Entity
- Namespace Listing & Resolution
- MCP Bearer Auth Handler
- OAuth Access Token Entity
- OAuth Auth Code Entity
- Qdrant Health & Mock Tests
- Crypto Token & Bootstrap Helpers
- ONNX Embedding Options
- Personal Access Token Entity
- Docker Vaultra Service Config
- Docker Qdrant Profile Config
- Release Workflow Triggers
- Release Binary Build Matrix
- DB-First SQL Script Runner
- SQLite Pragma Interceptor
- Release Workflow Env Vars
- GitHub Release Publish Job
- Release Workflow Action Inputs
- OpenAI Embedding Options
- Docker Ollama Profile Config
- GHCR Docker Publish Job
- OAuth Token Exchange Flow
- FluentValidation Command Validators
- Docker Log Rotation Config
- Frontend TypeScript Config
- Release Workflow Build Steps
- SQLite Immediate Transaction Scope
- Obsidian Storage Options
- Docker Healthcheck Config
- Constellation V3 SVG Favicon
- Client Snippet Generator Slice
- Admin Token Listing Slice
- MCP Memory Status Slice
- Docker Compose Named Volumes
- ONNX Model Download Script
- SQLite Storage Options
- SvelteKit Static Layout Config

## God Nodes (most connected - your core abstractions)
1. `Result` - 73 edges
2. `VaultraOptions` - 60 edges
3. `ControlPlaneDbContext` - 55 edges
4. `MemoryRecord` - 43 edges
5. `ObsidianMemoryStore` - 42 edges
6. `OAuth21Service` - 38 edges
7. `VaultraMcp.Core.Common` - 37 edges
8. `SqliteMemoryStore` - 35 edges
9. `IMemoryStore` - 33 edges
10. `QdrantMemoryStore` - 32 edges

## Surprising Connections (you probably didn't know these)
- `Vaultra MCP Operator Console HTML Shell` --conceptually_related_to--> `Remote Streamable HTTP (/mcp) & Operator Dashboard`  [INFERRED]
  frontend/src/app.html → README.md
- `VaultraTestWebAppFactory` --references--> `Program`  [EXTRACTED]
  tests/VaultraMcp.Tests/HttpServerAndOAuth21Tests.cs → src/VaultraMcp.Server/Program.cs
- `Vaultra MCP Operator Console HTML Shell` --implements--> `SvelteKit 3 / Svelte 5 Operator Frontend`  [INFERRED]
  frontend/src/app.html → AGENTS.md
- `Option 2: Docker & Docker Compose Deployment` --conceptually_related_to--> `Docker :latest vs Pinned Semver Policy`  [INFERRED]
  docs/INSTALLATION.md → README.md
- `DeterministicTestEmbeddingProvider` --implements--> `IEmbeddingProvider`  [EXTRACTED]
  tests/VaultraMcp.Tests/ObsidianProviderTests.cs → src/VaultraMcp.Abstractions/EmbeddingContracts.cs

## Import Cycles
- None detected.

## Hyperedges (group relationships)
- **Vaultra Multi-Layer Security & Auth Invariants** — agents_oauth_2_1_invariants, agents_static_bearer_pat, agents_http_security_middleware, agents_secret_guard, agents_memory_forget_guard [EXTRACTED 1.00]
- **Zero-Re-Embedding Central Memory MCP Migration Parity** — docs_migration_from_central_memory_legacy_qdrant_flat, docs_migration_from_central_memory_bge_vector_parity, docs_migration_from_central_memory_uuidv5_flat_payload_parity, docs_migration_from_central_memory_cmm_pat_prefix [EXTRACTED 1.00]
- **Pluggable Storage, Mirror, and Embedding Architecture** — docs_providers_imemory_store, docs_providers_imemory_mirror, docs_providers_iembedding_provider [EXTRACTED 1.00]
- **Constellation V3 Minimal Monolith SVG Layer Composition** — frontend_static_favicon_constellation_v3_svg, frontend_static_favicon_obsidian_squircle_canvas, frontend_static_favicon_indigo_v_constellation, frontend_static_favicon_archival_amber_diamond [EXTRACTED 1.00]
- **Vaultra MCP Four Deployment Topologies** — docs_installation_prebuilt_binary, docs_installation_docker_compose, docs_installation_source_build, docs_installation_ubuntu_systemd [EXTRACTED 1.00]
- **Vaultra Pluggable Storage, Mirror, and Embedding Matrix** — readme_sqlite_storage, readme_qdrant_storage, readme_obsidian_primary_store, readme_obsidian_mirror, readme_embedding_providers [EXTRACTED 1.00]
- **Bilingual EN/ID Open-Source Documentation Suite** — readme_vaultra_mcp, readme_id_vaultra_mcp, docs_installation_guide, docs_installation_id_guide, changelog_document [EXTRACTED 1.00]
- **Operator Console 5-Tab Workspace** — _prototypes_vaultra_mcp_dashboard_overview_tab, _prototypes_vaultra_mcp_dashboard_explorer_tab, _prototypes_vaultra_mcp_dashboard_providers_tab, _prototypes_vaultra_mcp_dashboard_auth_tab, _prototypes_vaultra_mcp_dashboard_audit_tab [EXTRACTED 1.00]
- **Constellation V Brand Identity Variants** — _prototypes_vaultra_mcp_dashboard_brand_studio_modal, _prototypes_vaultra_mcp_dashboard_constellation_v1, _prototypes_vaultra_mcp_dashboard_constellation_v2, _prototypes_vaultra_mcp_dashboard_constellation_v3 [EXTRACTED 1.00]
- **Operator Security and Persistence Guardrails** — _prototypes_vaultra_mcp_dashboard_oauth_consent_banner, _prototypes_vaultra_mcp_dashboard_login_gate_overlay, _prototypes_vaultra_mcp_dashboard_secretguard_detector, _prototypes_vaultra_mcp_dashboard_allow_remote_delete_guardrail, _prototypes_vaultra_mcp_dashboard_auth_tab [INFERRED 0.85]

## Communities (91 total, 13 thin omitted)

### Community 0 - "DashboardApp State & Shell"
Cohesion: 0.03
Nodes (87): activeSearchModeLabel, activeTab, auditCategory, auditError, auditLoading, auditLogs, auditQuery, auditSort (+79 more)

### Community 1 - "Plugin Contracts & Async Core"
Cohesion: 0.10
Nodes (6): EmbeddingPurpose, Document, Query, MirrorSyncSummaryDto, OAuthAuthorizeDecisionOutput, OAuthRevokeOutput

### Community 2 - "CLI Commands & Server Host"
Cohesion: 0.07
Nodes (12): VaultraVersion, Current, CliCommands, Program, ServiceCollectionExtensions, StdioHostRunner, HttpServerAndOAuth21Tests, VaultraTestWebAppFactory (+4 more)

### Community 3 - "Markdown Codec & Validation"
Cohesion: 0.08
Nodes (5): MarkdownMemoryCodec, IPipelineBehavior, ValidationBehavior, CryptoTokenHelper, SecretGuard

### Community 4 - "Audit Overview & Providers UI"
Cohesion: 0.06
Nodes (47): clearDebounce(), expandedId, handleQueryInput(), handleSortChange(), localQuery, {
		overview,
		logs,
		loading,
		error,
		query,
		category,
		sort,
		onFilterChange,
		onExportSuccess,
		onRetry
	}, selectCategory(), embeddingSummaryText (+39 more)

### Community 5 - "Control Plane DI & Slices"
Cohesion: 0.11
Nodes (23): IRequestHandler, ControlPlaneDbContext, DbFirstSchemaInitializer, CreatePatHandler, RevokeTokenByIdHandler, SetRemoteDeleteSettingHandler, TriggerMirrorSyncHandler, DeleteAdminMemoryHandler (+15 more)

### Community 6 - "HTTP Security & SSE Hub"
Cohesion: 0.08
Nodes (8): UuidV5Helper, DirectPeerLoopbackMiddleware, HttpRequestContextHelper, SecurityHeadersMiddleware, SseEventHub, SubscriberCount, SseEventMessage, LinuxCgroupMemoryReader

### Community 7 - "Obsidian Store & Path Guard"
Cohesion: 0.10
Nodes (7): RankedCandidate, ObsidianMemoryStore, Capabilities, HasPendingWatcherChanges, ProviderId, VaultPathGuard, ObsidianProviderTests

### Community 8 - "Memory Store & Mirror Slices"
Cohesion: 0.10
Nodes (13): IMemoryStore, Capabilities, ProviderId, MemoryBrowseRequest, MemoryBrowseResult, MemoryRecord, MemorySearchRequest, MemoryStoreCapabilities (+5 more)

### Community 9 - "Memory Explorer & Inspector UI"
Cohesion: 0.06
Nodes (43): availableSearchModes, clearDebounce(), displayedHits, handleCategoryChange(), handleNavigateLink(), handleQueryInput(), handleRepoSelect(), handleSearchModeChange() (+35 more)

### Community 10 - "NuGet Solution & Project Graph"
Cohesion: 0.08
Nodes (31): FluentValidation (11.11.0), FluentValidation.DependencyInjectionExtensions (11.11.0), Microsoft.AspNetCore.Mvc.Testing (10.0.16), Microsoft.EntityFrameworkCore.Sqlite (10.0.16), Microsoft.ML.OnnxRuntime (1.21.0), Microsoft.ML.Tokenizers (1.0.2), Microsoft.NET.Test.Sdk (17.13.0), SQLitePCLRaw.lib.e_sqlite3 (2.1.14) (+23 more)

### Community 11 - "Release Docs & Setup Guides"
Cohesion: 0.10
Nodes (32): Vaultra MCP Changelog, VaultraMcp.Abstractions Plugin Contracts, Open-Source Packaging & CI/CD Workflows, Vaultra MCP v1.0.0 Release, Vaultra MCP v1.1 Planned Roadmap, Connecting Claude Desktop, Cursor & Windsurf, Option 2: Docker & Docker Compose Deployment, Gemini Web Custom MCP Connector (OAuth 2.1 + PKCE) (+24 more)

### Community 12 - "GitHub Actions CI Workflow"
Cohesion: 0.06
Nodes (39): name, needs, runs-on, steps, timeout-minutes, concurrency, cancel-in-progress, group (+31 more)

### Community 13 - "Frontend Admin API Client"
Cohesion: 0.09
Nodes (32): adminApi, ApiError, requestJson(), Props, Props, Props, Props, NavTab (+24 more)

### Community 14 - "Architecture & Migration Docs"
Cohesion: 0.09
Nodes (24): SvelteKit 3 / Svelte 5 Operator Frontend, Static Bearer PAT Authentication, Vaultra MCP Repository Guidelines, .NET 10 VSA Backend Stack, Contributing to Vaultra MCP Guide, Custom Provider Contribution Workflow, BAAI/bge-small-en-v1.5 INT8 Vector Space Parity, Migration Cutover & Parity Verification (+16 more)

### Community 15 - "HTTP & Preset Embedding Providers"
Cohesion: 0.10
Nodes (16): EmbeddingPresetInfo, EmbeddingStatusDto, IEmbeddingProvider, ProviderId, EmbeddingPresetCatalog, Presets, GeminiEmbeddingProvider, ProviderId (+8 more)

### Community 16 - "Auth Connectors UI & Svelte Shell"
Cohesion: 0.07
Nodes (24): svelte@^5.63.0, acceptedPrefixes, activeTokenCount, closePatModal(), closeRotateModal(), {
		connector,
		tokens,
		loading,
		error,
		busyConsentId,
		openPatTick = 0,
		onPatTriggerConsumed,
		onCopy,
		onRotateSecret,
		onCreatePat,
		onRevokeToken,
		onApproveConsent,
		onDenyConsent,
		onRetry
	}, createdPat, creatingPat (+16 more)

### Community 17 - "SQLite Store & Hybrid RRF"
Cohesion: 0.15
Nodes (4): HybridRrfRanker, SqliteMemoryStore, Capabilities, ProviderId

### Community 18 - "Frontend Toolchain & Vite Config"
Cohesion: 0.09
Nodes (29): devDependencies, svelte-check@^4.7.5, @sveltejs/adapter-static@^4.0.2, @sveltejs/kit@^3.7.0, @sveltejs/vite-plugin-svelte@^7.0.0, tailwindcss@^4.1.0, @tailwindcss/vite@^4.1.0, typescript@^6.0.3 (+21 more)

### Community 19 - "Control Plane EF Core Entities"
Cohesion: 0.07
Nodes (27): AdminSessions, AppSettings, AuditLogs, AdminSessionEntity, ClientIp, CreatedUtc, ExpiresUtc, Id (+19 more)

### Community 20 - "MCP Tools & Mediator Pipeline"
Cohesion: 0.14
Nodes (6): IMediator, Mediator, RequestHandlerWrapper, RequestHandlerWrapperImpl, VaultraMcpTools, CoreSlicesAndMcpToolsTests

### Community 21 - "Redirect URI & SecretGuard Rules"
Cohesion: 0.12
Nodes (4): RedirectUriValidator, ParsedPattern, SecretGuardResult, QdrantAndSecurityTests

### Community 22 - "Admin Endpoints & Mediator DTOs"
Cohesion: 0.13
Nodes (12): IRequest, ApiErrorPayload, AuthMeDto, CreatePatCommand, CreatePatResultDto, ResolveOAuthConsentCommand, RevokeTokenByIdCommand, SetRemoteDeleteSettingCommand (+4 more)

### Community 23 - "Admin Audit & Telemetry Slices"
Cohesion: 0.16
Nodes (13): AuditLogItemDto, CategoryCountDto, GetAuditLogsHandler, GetAuditLogsQuery, GetOAuthConnectorHandler, GetOAuthConnectorQuery, GetOverviewHandler, GetOverviewQuery (+5 more)

### Community 24 - "Core Common Namespace Graph"
Cohesion: 0.22
Nodes (6): VaultraMcp.Core.Common.Markdown, VaultraMcp.Embeddings.Onnx, VaultraMcp.Abstractions, VaultraMcp.Embeddings.Http, VaultraMcp.Core.Common.Search, VaultraMcp.Core.Common

### Community 25 - "UTC Converters & Rate Limiting"
Cohesion: 0.13
Nodes (5): NullableUtcIsoDateTimeConverter, UtcIsoDateTimeConverter, AdminLoginResult, IAdminAuthService, IpRateLimiter

### Community 26 - "Store Memory Modal & Categories"
Cohesion: 0.09
Nodes (23): allowedCategories, filterCategories, repoSuggestions, category, categoryChoices, content, handleSubmit(), linksInput (+15 more)

### Community 27 - "Result Pattern & Error Contracts"
Cohesion: 0.12
Nodes (12): AppError, Result, Error, IsSuccess, Value, Unit, ListNamespacesHandler, ListNamespacesQuery (+4 more)

### Community 28 - "OAuth Consent Request Entity"
Cohesion: 0.09
Nodes (18): OAuthConsentRequests, OAuthConsentRequestEntity, ClientId, CodeChallenge, CodeChallengeMethod, CreatedUtc, DecidedUtc, DecisionReason (+10 more)

### Community 29 - "ONNX Local Embedding Engine"
Cohesion: 0.15
Nodes (3): OnnxLocalEmbeddingProvider, ProviderId, MarkdownAndEmbeddingProviderTests

### Community 30 - "Interactive Dashboard Prototype"
Cohesion: 0.17
Nodes (21): Audit Log Tab (Filterable Stream and JSONL Export), Auth and Connectors Tab (OAuth 2.1 PKCE and Bearer PATs), Constellation V Brand and Logo Studio Modal, Vaultra MCP Dashboard Console Shell, Constellation V1 — Classic Apex, Constellation V2 — Orbital Vault, Constellation V3 — Minimal Monolith (Approved Default), Memory Explorer Tab (Split-Pane, Search, Inspector) (+13 more)

### Community 31 - "Core Data & Infrastructure Imports"
Cohesion: 0.17
Nodes (5): VaultraMcp.Core.Data, VaultraMcp.Core.Data.Entities, VaultraMcp.Core.Infrastructure.Audit, VaultraMcp.Core.Infrastructure.Events, MemoryStoreRequest

### Community 32 - "Qdrant Storage Options"
Cohesion: 0.11
Nodes (16): QdrantStorageOptions, ApiKey, PrimaryCollection, Profile, TimeoutSeconds, Url, VectorDimensions, VectorDistance (+8 more)

### Community 33 - "Admin Auth & Loopback Middleware"
Cohesion: 0.11
Nodes (9): VaultraMcp.Core.Features.Admin, VaultraMcp.Core.Infrastructure.Auth, VaultraMcp.Server.Endpoints, AdminLoginRequest, ConsentDecisionRequest, CreatePatRequest, MirrorSyncRequest, RotateSecretRequest (+1 more)

### Community 34 - "Docker Compose Env Vars"
Cohesion: 0.10
Nodes (21): ASPNETCORE_ENVIRONMENT, Vaultra__Auth__OwnerPassphraseHash, Vaultra__ControlPlaneSqlitePath, Vaultra__Embedding__Ollama__BaseUrl, Vaultra__Embedding__Onnx__ModelDir, Vaultra__Embedding__Provider, Vaultra__ListenHost, Vaultra__ListenPort (+13 more)

### Community 35 - "Login Gate & Vaultra Logo UI"
Cohesion: 0.10
Nodes (14): displayedError, {
		loading,
		errorMessage,
		theme,
		appVersion = APP_VERSION,
		onToggleTheme,
		onSubmit
	}, localError, passphrase, Props, versionTag, amber, primary (+6 more)

### Community 36 - "Namespace Picker Combobox UI"
Cohesion: 0.12
Nodes (16): activeIndex, containerEl, debouncedQuery, entityLabel, filtered, handleInputKeydown(), inputEl, { namespaces, selected, storageProvider, disabled = false, onSelect } (+8 more)

### Community 37 - "Memory Mirror Status & Summary"
Cohesion: 0.16
Nodes (11): IMemoryMirror, IsEnabled, MirrorId, MirrorStatusDto, GetProvidersSummaryHandler, GetProvidersSummaryQuery, ProvidersSummaryDto, StorageProviderSummaryDto (+3 more)

### Community 38 - "Server & Memory Feature Imports"
Cohesion: 0.13
Nodes (5): VaultraMcp.Core.Features.Memories, VaultraMcp.Core.Mcp, VaultraMcp.Core.Common.Mediator, VaultraMcp.Core.Infrastructure.Mirror, VaultraMcp.Server

### Community 39 - "Repo Filter Dropdown UI"
Cohesion: 0.11
Nodes (15): activeIndex, allOptions, containerEl, debouncedQuery, displayLabel, filtered, handleInputKeydown(), hasExactCustom (+7 more)

### Community 41 - "OAuth & Discovery HTTP Endpoints"
Cohesion: 0.16
Nodes (5): AdminSessionInfo, OAuthAuthorizeStartInput, OAuthRevokeInput, DiscoveryAndHealthEndpoints, OAuthEndpoints

### Community 42 - "Auth & PAT Options Config"
Cohesion: 0.12
Nodes (15): AuthOptions, AcceptedPatPrefixes, AccessTokenHours, AdminSessionHours, AllowedRedirectUriPatterns, AuthorizationCodeTtlSeconds, BootstrapClientId, BootstrapClientSecret (+7 more)

### Community 43 - "Obsidian One-Way Mirror"
Cohesion: 0.29
Nodes (3): ObsidianMemoryMirror, IsEnabled, MirrorId

### Community 44 - "Storage Provider Namespace Imports"
Cohesion: 0.23
Nodes (5): VaultraMcp.Providers.Obsidian, VaultraMcp.Tests, VaultraMcp.Providers.Qdrant, VaultraMcp.Providers.Sqlite, ObsidianSidecarSchema

### Community 45 - "Obsidian Mirror Options"
Cohesion: 0.13
Nodes (15): MirrorOptions, Obsidian, ObsidianMirrorOptions, DeleteRemovedFiles, Enabled, IncludeWikilinks, Preset, TargetPath (+7 more)

### Community 46 - "OAuth Refresh Token Entity"
Cohesion: 0.12
Nodes (16): OAuthRefreshTokens, OAuthRefreshTokenEntity, ClientId, ClientLabel, CreatedUtc, ExpiresUtc, FamilyId, Id (+8 more)

### Community 47 - "OAuth 2.1 Core Service"
Cohesion: 0.20
Nodes (3): IOAuth21Service, OAuth21Service, OAuthConsentStatusOutput

### Community 48 - "Vaultra Global Constants"
Cohesion: 0.13
Nodes (13): VaultraConstants, AuditCategories, AuditOutcomes, AuditSortModes, EmbeddingProviders, ErrorCodes, MemoryCategories, MemorySortModes (+5 more)

### Community 49 - "Embedding Provider Options"
Cohesion: 0.13
Nodes (14): EmbeddingOptions, Gemini, Ollama, Onnx, OpenAi, Preset, Provider, GeminiEmbeddingOptions (+6 more)

### Community 50 - "Root Vaultra Options Config"
Cohesion: 0.14
Nodes (13): VaultraOptions, AllowStdioDelete, Auth, ControlPlaneSqlitePath, Embedding, ListenHost, ListenPort, Mirror (+5 more)

### Community 51 - "OAuth Client Entity"
Cohesion: 0.13
Nodes (14): OAuthClients, OAuthClientEntity, AllowedScopes, ClientId, ClientName, ClientSecretFingerprint, ClientSecretHash, CreatedUtc (+6 more)

### Community 54 - "OAuth Access Token Entity"
Cohesion: 0.15
Nodes (13): OAuthAccessTokens, OAuthAccessTokenEntity, ClientId, ClientLabel, CreatedUtc, ExpiresUtc, FamilyId, Id (+5 more)

### Community 55 - "OAuth Auth Code Entity"
Cohesion: 0.17
Nodes (12): OAuthAuthCodes, OAuthAuthCodeEntity, ClientId, CodeChallenge, CodeChallengeMethod, CodeHash, ConsentRequestId, ConsumedUtc (+4 more)

### Community 58 - "ONNX Embedding Options"
Cohesion: 0.18
Nodes (11): OnnxEmbeddingOptions, Dimensions, DocumentPrefix, InterOpNumThreads, IntraOpNumThreads, MaxSequenceLength, ModelDir, ModelFileName (+3 more)

### Community 59 - "Personal Access Token Entity"
Cohesion: 0.18
Nodes (11): PersonalAccessTokens, PersonalAccessTokenEntity, CreatedUtc, ExpiresUtc, Id, Label, LastUsedUtc, RevokedUtc (+3 more)

### Community 60 - "Docker Vaultra Service Config"
Cohesion: 0.20
Nodes (10): context, dockerfile, vaultra, build, container_name, image, mem_limit, ports (+2 more)

### Community 61 - "Docker Qdrant Profile Config"
Cohesion: 0.20
Nodes (10): QDRANT__SERVICE__API_KEY, container_name, environment, image, mem_limit, ports, profiles, restart (+2 more)

### Community 62 - "Release Workflow Triggers"
Cohesion: 0.20
Nodes (9): concurrency, cancel-in-progress, group, jobs, name, on, push, workflow_dispatch (+1 more)

### Community 63 - "Release Binary Build Matrix"
Cohesion: 0.20
Nodes (10): name, runs-on, strategy, timeout-minutes, ext, rid, build-binaries, include (+2 more)

### Community 66 - "Release Workflow Env Vars"
Cohesion: 0.22
Nodes (9): EXT, GH_TOKEN, GHCR_TOKEN, REF_NAME, REPO_RAW, RID, SHORT_SHA, TAG_NAME (+1 more)

### Community 67 - "GitHub Release Publish Job"
Cohesion: 0.22
Nodes (9): publish-release, permissions, contents, if, name, needs, permissions, runs-on (+1 more)

### Community 68 - "Release Workflow Action Inputs"
Cohesion: 0.22
Nodes (9): with, cache, cache-dependency-path, global-json-file, merge-multiple, name, node-version, path (+1 more)

### Community 69 - "OpenAI Embedding Options"
Cohesion: 0.22
Nodes (9): OpenAiEmbeddingOptions, ApiKey, BaseUrl, Dimensions, DocumentPrefix, Model, QueryPrefix, SendDimensionsParameter (+1 more)

### Community 70 - "Docker Ollama Profile Config"
Cohesion: 0.25
Nodes (8): container_name, image, mem_limit, ports, profiles, restart, volumes, ollama

### Community 71 - "GHCR Docker Publish Job"
Cohesion: 0.25
Nodes (8): publish-docker, packages, if, name, needs, permissions, runs-on, timeout-minutes

### Community 73 - "FluentValidation Command Validators"
Cohesion: 0.29
Nodes (3): CreatePatCommandValidator, ForgetMemoryCommandValidator, StoreMemoryCommandValidator

### Community 74 - "Docker Log Rotation Config"
Cohesion: 0.38
Nodes (7): driver, options, logging, max-file, max-size, logging, logging

### Community 75 - "Frontend TypeScript Config"
Cohesion: 0.29
Nodes (6): compilerOptions, sourceMap, strict, extends, include, $app/tsconfig

### Community 76 - "Release Workflow Build Steps"
Cohesion: 0.52
Nodes (7): steps, steps, steps, name, run, uses, working-directory

### Community 78 - "Obsidian Storage Options"
Cohesion: 0.29
Nodes (7): ObsidianStorageOptions, IncludeWikilinks, MemorySubfolder, Preset, SidecarIndexPath, VaultPath, WatchFileChanges

### Community 79 - "Docker Healthcheck Config"
Cohesion: 0.33
Nodes (6): interval, retries, start_period, test, timeout, healthcheck

### Community 80 - "Constellation V3 SVG Favicon"
Cohesion: 0.47
Nodes (5): Archival Amber Apex Diamond, Vaultra MCP Constellation V Brand Identity, Vaultra MCP Favicon SVG (Constellation V3 Minimal Monolith), Vaultra Indigo V-Stroke and Ringed Graph Endpoints, Rounded Squircle Obsidian Zinc Canvas and Indigo Frame

### Community 82 - "Client Snippet Generator Slice"
Cohesion: 0.60
Nodes (3): ClientSnippetsDto, GetClientSnippetsHandler, GetClientSnippetsQuery

### Community 83 - "Admin Token Listing Slice"
Cohesion: 0.60
Nodes (3): GetTokensHandler, GetTokensQuery, TokenListItemDto

### Community 84 - "MCP Memory Status Slice"
Cohesion: 0.60
Nodes (3): GetMemoryStatusHandler, GetMemoryStatusQuery, MemoryStatusDto

### Community 85 - "Docker Compose Named Volumes"
Cohesion: 0.40
Nodes (4): services, volumes, ollama_data, qdrant_storage

### Community 87 - "ONNX Model Download Script"
Cohesion: 0.83
Nodes (3): download_file(), download-onnx-model.sh script, usage()

### Community 88 - "SQLite Storage Options"
Cohesion: 0.50
Nodes (4): SqliteStorageOptions, DbPath, HybridLexicalWeight, HybridVectorWeight

## Knowledge Gaps
- **256 isolated node(s):** `$app/tsconfig`, `Document`, `Query`, `ProviderId`, `MirrorId` (+251 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 721 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **13 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `VaultraOptions` connect `Root Vaultra Options Config` to `CLI Commands & Server Host`, `Control Plane DI & Slices`, `HTTP Security & SSE Hub`, `Obsidian Store & Path Guard`, `Memory Store & Mirror Slices`, `HTTP & Preset Embedding Providers`, `SQLite Store & Hybrid RRF`, `MCP Tools & Mediator Pipeline`, `Admin Endpoints & Mediator DTOs`, `Admin Audit & Telemetry Slices`, `Result Pattern & Error Contracts`, `Qdrant Storage Options`, `Memory Mirror Status & Summary`, `Auth & PAT Options Config`, `Obsidian One-Way Mirror`, `Obsidian Mirror Options`, `OAuth 2.1 Core Service`, `Embedding Provider Options`, `MCP Bearer Auth Handler`, `Qdrant Health & Mock Tests`, `Client Snippet Generator Slice`, `MCP Memory Status Slice`?**
  _High betweenness centrality (0.048) - this node is a cross-community bridge._
- **Are the 8 inferred relationships involving `VaultraOptions` (e.g. with `CliCommands.RunInitAsync()` and `MarkdownAndEmbeddingProviderTests.AllFourHttpEmbeddingProviders_FormatRequestsParseVectorsAndProtectSecrets()`) actually correct?**
  _`VaultraOptions` has 8 INFERRED edges - model-reasoned connections that need verification._
- **What connects `$app/tsconfig`, `Document`, `Query` to the rest of the system?**
  _256 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `DashboardApp State & Shell` be split into smaller, more focused modules?**
  _Cohesion score 0.033444816053511704 - nodes in this community are weakly interconnected._
- **Why does `ControlPlaneDbContext` connect `Control Plane DI & Slices` to `Plugin Contracts & Async Core`, `Memory Mirror Status & Summary`, `Result Pattern & Error Contracts`, `OAuth Token Exchange Flow`, `Crypto Token & Bootstrap Helpers`, `OAuth Refresh Token Entity`, `OAuth 2.1 Core Service`, `Control Plane EF Core Entities`, `OAuth Client Entity`, `Admin Audit & Telemetry Slices`, `OAuth Access Token Entity`, `OAuth Auth Code Entity`, `Admin Token Listing Slice`, `UTC Converters & Rate Limiting`, `MCP Bearer Auth Handler`, `Personal Access Token Entity`, `OAuth Consent Request Entity`, `Core Data & Infrastructure Imports`?**
  _High betweenness centrality (0.029) - this node is a cross-community bridge._
- **Should `Plugin Contracts & Async Core` be split into smaller, more focused modules?**
  _Cohesion score 0.09818819403857393 - nodes in this community are weakly interconnected._
- **Why does `OAuth21Service` connect `OAuth 2.1 Core Service` to `Plugin Contracts & Async Core`, `Control Plane DI & Slices`, `OAuth Token Exchange Flow`, `Crypto Token & Bootstrap Helpers`, `SQLite Immediate Transaction Scope`, `Root Vaultra Options Config`, `OAuth Client Entity`, `UTC Converters & Rate Limiting`, `OAuth Consent Request Entity`, `Core Data & Infrastructure Imports`?**
  _High betweenness centrality (0.022) - this node is a cross-community bridge._