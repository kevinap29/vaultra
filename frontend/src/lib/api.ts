import type {
	ApiErrorPayload,
	AuditLogItemDto,
	AuditSortMode,
	AuthMeDto,
	ClientSnippetsDto,
	CreatePatResultDto,
	MemoryForgetResponseDto,
	MemoryNamespaceInfoDto,
	MemorySearchMode,
	MemorySearchResponseDto,
	MemorySortMode,
	MemoryStoreRequest,
	MemoryStoreResponseDto,
	MirrorSyncSummaryDto,
	OAuthConnectorDto,
	OverviewDto,
	ProvidersSummaryDto,
	RotateSecretResultDto,
	TokenListItemDto
} from './types.ts';

export class ApiError extends Error {
	readonly status: number;
	readonly errorCode?: string;
	readonly validationErrors?: Record<string, string[]>;

	constructor(
		status: number,
		message: string,
		errorCode?: string,
		validationErrors?: Record<string, string[]>
	) {
		super(message);
		this.name = 'ApiError';
		this.status = status;
		this.errorCode = errorCode;
		this.validationErrors = validationErrors;
	}
}

async function requestJson<T>(url: string, init?: RequestInit): Promise<T> {
	const headers = new Headers(init?.headers);
	if (init?.body && !headers.has('Content-Type')) {
		headers.set('Content-Type', 'application/json');
	}

	const response = await fetch(url, {
		...init,
		credentials: 'same-origin',
		headers
	});

	if (!response.ok) {
		let message = `Request failed (${response.status})`;
		let errorCode: string | undefined;
		let validationErrors: Record<string, string[]> | undefined;
		try {
			const err = (await response.json()) as ApiErrorPayload;
			if (err.message) message = err.message;
			errorCode = err.errorCode;
			validationErrors = err.validationErrors;
			if (!err.message && err.validationErrors) {
				const firstMsg = Object.values(err.validationErrors).flat()[0];
				if (firstMsg) message = firstMsg;
			}
		} catch {
			// non-JSON response body
		}
		throw new ApiError(response.status, message, errorCode, validationErrors);
	}

	return (await response.json()) as T;
}

export const adminApi = {
	getAuthMe: () => requestJson<AuthMeDto>('/admin/api/auth/me'),

	login: (passphrase: string) =>
		requestJson<AuthMeDto>('/admin/api/auth/login', {
			method: 'POST',
			body: JSON.stringify({ passphrase })
		}),

	logout: () =>
		requestJson<{ authenticated: boolean }>('/admin/api/auth/logout', {
			method: 'POST'
		}),

	getOverview: () => requestJson<OverviewDto>('/admin/api/overview'),

	getNamespaces: () => requestJson<MemoryNamespaceInfoDto[]>('/admin/api/namespaces'),

	getMemories: (params: {
		namespace: string;
		q?: string;
		searchMode?: MemorySearchMode;
		category?: string;
		repoName?: string;
		sort?: MemorySortMode;
		limit?: number;
		offset?: string | null;
	}) => {
		const sp = new URLSearchParams();
		sp.set('namespace', params.namespace);
		sp.set('collection', params.namespace);
		if (params.q?.trim()) sp.set('q', params.q.trim());
		if (params.searchMode) sp.set('searchMode', params.searchMode);
		if (params.category && params.category !== 'All') sp.set('category', params.category);
		if (params.repoName?.trim() && params.repoName.trim() !== 'All') {
			sp.set('repoName', params.repoName.trim());
		}
		if (params.sort) sp.set('sort', params.sort);
		sp.set('limit', String(params.limit ?? 30));
		if (params.offset) sp.set('offset', params.offset);
		return requestJson<MemorySearchResponseDto>(`/admin/api/memories?${sp.toString()}`);
	},

	storeMemory: (payload: MemoryStoreRequest) =>
		requestJson<MemoryStoreResponseDto>('/admin/api/memories', {
			method: 'POST',
			body: JSON.stringify(payload)
		}),

	deleteMemory: (pointId: string, namespace: string) => {
		const sp = new URLSearchParams();
		sp.set('namespace', namespace);
		sp.set('collection', namespace);
		return requestJson<MemoryForgetResponseDto>(
			`/admin/api/memories/${encodeURIComponent(pointId)}?${sp.toString()}`,
			{ method: 'DELETE' }
		);
	},

	getProviders: () => requestJson<ProvidersSummaryDto>('/admin/api/providers'),

	syncMirror: (namespace?: string) =>
		requestJson<MirrorSyncSummaryDto>('/admin/api/providers/mirror/sync', {
			method: 'POST',
			body: JSON.stringify(namespace ? { namespace } : {})
		}),

	getSetupSnippets: () => requestJson<ClientSnippetsDto>('/admin/api/setup/snippets'),

	getOAuthConnector: () => requestJson<OAuthConnectorDto>('/admin/api/oauth/connector'),

	rotateOAuthSecret: (mode: 'grace_10m' | 'revoke_now') =>
		requestJson<RotateSecretResultDto>('/admin/api/oauth/rotate-secret', {
			method: 'POST',
			body: JSON.stringify({ mode })
		}),

	setRemoteDelete: (allowRemoteDelete: boolean) =>
		requestJson<boolean | { allowRemoteDelete: boolean }>('/admin/api/settings/remote-delete', {
			method: 'PUT',
			body: JSON.stringify({ allowRemoteDelete })
		}),

	approveConsent: (reqId: string, reason?: string) =>
		requestJson<{ id: string; status: string }>(
			`/admin/api/oauth/requests/${encodeURIComponent(reqId)}/approve`,
			{
				method: 'POST',
				body: JSON.stringify({ reason })
			}
		),

	denyConsent: (reqId: string, reason?: string) =>
		requestJson<{ id: string; status: string }>(
			`/admin/api/oauth/requests/${encodeURIComponent(reqId)}/deny`,
			{
				method: 'POST',
				body: JSON.stringify({ reason })
			}
		),

	getTokens: () => requestJson<TokenListItemDto[]>('/admin/api/tokens'),

	createPat: (label: string, expiresInDays: number | null) =>
		requestJson<CreatePatResultDto>('/admin/api/tokens/pat', {
			method: 'POST',
			body: JSON.stringify({ label, expiresInDays })
		}),

	revokeToken: (id: string) =>
		requestJson<{ revoked: boolean; id: string }>(`/admin/api/tokens/${encodeURIComponent(id)}`, {
			method: 'DELETE'
		}),

	getAuditLogs: (params: {
		q?: string;
		category?: string;
		sort?: AuditSortMode;
		limit?: number;
	}) => {
		const sp = new URLSearchParams();
		if (params.q?.trim()) sp.set('q', params.q.trim());
		if (params.category && params.category !== 'All') sp.set('category', params.category);
		if (params.sort) sp.set('sort', params.sort);
		sp.set('limit', String(params.limit ?? 80));
		return requestJson<AuditLogItemDto[]>(`/admin/api/audit-logs?${sp.toString()}`);
	}
};
