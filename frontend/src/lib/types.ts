export type MemorySortMode = 'newest' | 'oldest' | 'score_desc' | 'repo_asc';
export type MemorySearchMode = 'auto' | 'hybrid' | 'semantic' | 'lexical';
export type AuditSortMode = 'newest' | 'oldest' | 'latency_desc' | 'latency_asc';
export type ClientSnippetTab =
	| 'claudeDesktopStdio'
	| 'cursorStdio'
	| 'cursorHttp'
	| 'antigravityPat'
	| 'geminiWebOAuthSummary'
	| 'dockerCompose';

export interface AuthMeDto {
	authenticated: boolean;
	expiresUtc: string | null;
	appVersion?: string;
}

export interface EmbeddingStatusDto {
	providerId: string;
	modelName: string;
	dimensions: number;
	isReady: boolean;
	mode: string;
	detail: string | null;
	errorMessage: string | null;
}

export interface MemoryStoreCapabilitiesDto {
	supportsVectorSearch: boolean;
	supportsFullTextSearch: boolean;
	supportsHybridSearch: boolean;
	supportsMultipleNamespaces: boolean;
	supportsMarkdownSource: boolean;
	supportsLinks: boolean;
	requiresUuidIds: boolean;
	legacyQdrantFlatCompatible: boolean;
}

export interface MemoryNamespaceInfoDto {
	name: string;
	mode: 'full' | 'browse_only' | string;
	count: number;
	vectorSize: number | null;
	vectorDistance: string | null;
	vectorName: string | null;
	status: string;
	providerId: string;
	badge: string | null;
}

export interface MirrorStatusDto {
	enabled: boolean;
	mirrorId: string;
	targetPath: string | null;
	preset: string | null;
	lastSyncUtc: string | null;
	syncedCount: number;
	lastError: string | null;
}

export interface MirrorSyncSummaryDto {
	syncedCount: number;
	deletedCount: number;
	skippedCount: number;
	durationMs: number;
	syncedUtc: string;
}

export interface PendingConsentDto {
	id: string;
	clientId: string;
	clientName: string;
	scope: string;
	redirectUri: string;
	codeChallengePreview: string;
	pkceMethod: string;
	createdUtc: string;
	expiresUtc: string;
}

export interface AuditLogItemDto {
	id: string;
	timestampUtc: string;
	clientLabel: string;
	category: string;
	action: string;
	outcome: string;
	latencyMs: number;
	detail: string;
}

export interface CategoryCountDto {
	category: string;
	count: number;
}

export interface RepoCountDto {
	repoName: string;
	count: number;
}

export interface ToolTraffic24hDto {
	searchCount: number;
	storeCount: number;
	forgetCount: number;
	deniedCount: number;
	avgLatencyMs: number;
	errorRatePct: number;
}

export interface OverviewDto {
	appVersion?: string;
	storageProvider: string;
	storageHealthy: boolean;
	storageMessage: string;
	storageCapabilities: MemoryStoreCapabilitiesDto;
	primaryNamespace: string;
	totalMemoriesAllNamespaces: number;
	primaryNamespaceCount: number;
	namespaces: MemoryNamespaceInfoDto[];
	workingSetMb: number;
	managedHeapMb: number;
	memoryLimitMb: number;
	sqliteControlPlaneHealthy: boolean;
	embedding: EmbeddingStatusDto;
	mirror: MirrorStatusDto;
	activeOAuthTokens: number;
	activePatTokens: number;
	mcpCalls24h: number;
	allowRemoteDelete: boolean;
	allowedCategories: string[];
	pendingApprovals: PendingConsentDto[];
	recentActivity: AuditLogItemDto[];
	categoryDistribution: CategoryCountDto[];
	topRepos: RepoCountDto[];
	toolTraffic24h: ToolTraffic24hDto;
}

export interface MemorySearchHitDto {
	pointId: string;
	score: number | null;
	document: string;
	category: string | null;
	repoName: string | null;
	subdir: string | null;
	tags: string[];
	topicKey: string | null;
	links: string[];
	storedAt: number | null;
	storedBy: string | null;
	sourcePath: string | null;
	markdownPreview: string | null;
	rawPayload?: Record<string, unknown> | null;
}

export interface MemorySearchResponseDto {
	namespace: string;
	collection: string;
	provider: string;
	mode: 'full' | 'browse_only' | string;
	searchMode: string;
	hits: MemorySearchHitDto[];
	nextOffset: string | null;
}

export interface MemoryStoreRequest {
	namespace: string;
	collection: string;
	content: string;
	category: string;
	repoName?: string;
	subdir?: string;
	tags?: string[];
	topicKey?: string;
	links?: string[];
}

export interface StoreMemoryDraft {
	mode: 'create' | 'upsert' | 'clone';
	content: string;
	category: string;
	repoName: string;
	subdir: string;
	tags: string[];
	topicKey: string;
	links: string[];
}

export interface MemoryStoreResponseDto {
	status: string;
	pointId: string;
	namespace: string;
	collection: string;
	provider: string;
	category: string;
	repoName: string;
	subdir: string;
	tags: string[];
	topicKey: string | null;
	links: string[];
	storedAt: number;
	storedBy: string;
}

export interface MemoryForgetResponseDto {
	status: string;
	pointId: string;
	documentPreview?: string | null;
	category?: string | null;
	repoName?: string | null;
	storedAt?: number | null;
	message: string;
}

export interface StorageProviderSummaryDto {
	providerId: string;
	displayName: string;
	profile: string | null;
	defaultNamespace: string;
	healthy: boolean;
	message: string;
	detail: string | null;
	capabilities: MemoryStoreCapabilitiesDto;
}

export interface EmbeddingPresetDto {
	id: string;
	providerId: string;
	modelName: string;
	dimensions: number;
	description: string;
}

export interface ProvidersSummaryDto {
	appVersion?: string;
	storage: StorageProviderSummaryDto;
	embedding: EmbeddingStatusDto;
	mirror: MirrorStatusDto;
	allowedCategories: string[];
	strictCategories: boolean;
	allowRemoteDelete: boolean;
	acceptedPatPrefixes: string[];
	embeddingPresets: EmbeddingPresetDto[];
}

export interface ClientSnippetsDto {
	publicOrigin: string;
	mcpUrl: string;
	claudeDesktopStdio: string;
	cursorStdio: string;
	cursorHttp: string;
	antigravityPat: string;
	geminiWebOAuthSummary: string;
	dockerCompose: string;
}

export interface OAuthConnectorDto {
	mcpUrl: string;
	publicOrigin: string;
	clientId: string;
	clientName: string;
	clientSecretFingerprint: string;
	hasPreviousSecret: boolean;
	previousSecretExpiresUtc: string | null;
	allowRemoteDelete: boolean;
	tokenPrefix: string;
	acceptedPatPrefixes: string[];
	pendingRequests: PendingConsentDto[];
}

export interface RotateSecretResultDto {
	clientId: string;
	newClientSecret: string;
	newFingerprint: string;
	mode: string;
	previousSecretExpiresUtc: string | null;
}

export interface TokenListItemDto {
	id: string;
	familyOrTokenId: string;
	clientLabel: string;
	type: 'OAuth 2.1' | 'Static PAT' | string;
	scope: string;
	fingerprint: string;
	createdUtc: string;
	expiresUtc: string | null;
	lastUsedUtc: string | null;
	status: 'Active' | 'Revoked' | 'Expired' | string;
}

export interface CreatePatResultDto {
	id: string;
	label: string;
	plaintextToken: string;
	fingerprint: string;
	scope: string;
	createdUtc: string;
	expiresUtc: string | null;
}

export interface ApiErrorPayload {
	errorCode?: string;
	message?: string;
	validationErrors?: Record<string, string[]>;
}

export interface ToastItem {
	id: string;
	tone: 'success' | 'error' | 'info' | 'warning';
	message: string;
}
