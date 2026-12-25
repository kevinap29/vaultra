<script lang="ts">
	import { untrack } from 'svelte';
	import { adminApi, ApiError } from '#lib/api.ts';
	import {
		APP_VERSION,
		DEFAULT_ALLOWED_CATEGORIES,
		DEFAULT_PRIMARY_NAMESPACE,
		NAMESPACE_MODE_FULL,
		NAV_TABS,
		SSE_EVENTS,
		THEME_STORAGE_KEY,
		type NavTab
	} from '#lib/constants.ts';
	import {
		badgeClasses,
		dedupeStrings,
		embeddingProviderLabel,
		embeddingProviderTone,
		formatSemVerTag,
		storageProviderLabel,
		storageProviderTone
	} from '#lib/format.ts';
	import type {
		AuditLogItemDto,
		AuditSortMode,
		AuthMeDto,
		ClientSnippetsDto,
		MemoryNamespaceInfoDto,
		MemorySearchHitDto,
		MemorySearchMode,
		MemorySortMode,
		MemoryStoreRequest,
		MirrorSyncSummaryDto,
		OAuthConnectorDto,
		OverviewDto,
		ProvidersSummaryDto,
		StoreMemoryDraft,
		ToastItem,
		TokenListItemDto
	} from '#lib/types.ts';
	import AuditTab from './AuditTab.svelte';
	import AuthTab from './AuthTab.svelte';
	import ExplorerTab from './ExplorerTab.svelte';
	import LoginGate from './LoginGate.svelte';
	import OverviewTab from './OverviewTab.svelte';
	import ProvidersTab from './ProvidersTab.svelte';
	import StoreMemoryModal from './StoreMemoryModal.svelte';
	import VaultraLogo from './VaultraLogo.svelte';

	function readInitialTheme(): 'dark' | 'light' {
		if (typeof localStorage === 'undefined') return 'dark';
		const saved = localStorage.getItem(THEME_STORAGE_KEY);
		return saved === 'light' || saved === 'dark' ? saved : 'dark';
	}

	let authChecked = $state(false);
	let authenticated = $state(false);
	let authMe = $state<AuthMeDto | null>(null);
	let loginLoading = $state(false);
	let loginError = $state<string | null>(null);

	let theme = $state<'dark' | 'light'>(readInitialTheme());
	let activeTab = $state<NavTab>('overview');
	let mobileSidebarOpen = $state(false);
	let sseConnected = $state(false);
	let toasts = $state<ToastItem[]>([]);

	// Overview state
	let overview = $state<OverviewDto | null>(null);
	let overviewLoading = $state(false);
	let overviewError = $state<string | null>(null);
	let busyConsentId = $state<string | null>(null);
	let dismissedPendingId = $state<string | null>(null);

	// Explorer state
	let namespaces = $state<MemoryNamespaceInfoDto[]>([]);
	let selectedNamespace = $state(DEFAULT_PRIMARY_NAMESPACE);
	let selectedMode = $state<string>(NAMESPACE_MODE_FULL);
	let memSearchMode = $state<MemorySearchMode>('auto');
	let activeSearchModeLabel = $state<string>('auto');
	let memoryHits = $state<MemorySearchHitDto[]>([]);
	let memoryNextOffset = $state<string | null>(null);
	let memoriesLoading = $state(false);
	let memoriesError = $state<string | null>(null);
	let memQuery = $state('');
	let memCategory = $state('All');
	let memRepo = $state('');
	let memSort = $state<MemorySortMode>('newest');
	let memExplicitSort = $state(false);
	let selectedMemory = $state<MemorySearchHitDto | null>(null);
	let deletingMemory = $state(false);
	let storeModalOpen = $state(false);
	let storeDraft = $state<StoreMemoryDraft | null>(null);
	let storingMemory = $state(false);
	let focusSearchTick = $state(0);

	// Providers & Setup state
	let providers = $state<ProvidersSummaryDto | null>(null);
	let snippets = $state<ClientSnippetsDto | null>(null);
	let providersLoading = $state(false);
	let providersError = $state<string | null>(null);
	let syncingMirror = $state(false);
	let lastMirrorSyncSummary = $state<MirrorSyncSummaryDto | null>(null);
	let togglingRemoteDelete = $state(false);

	// Auth & Connectors state
	let connector = $state<OAuthConnectorDto | null>(null);
	let tokens = $state<TokenListItemDto[]>([]);
	let oauthLoading = $state(false);
	let oauthError = $state<string | null>(null);
	let openPatTick = $state(0);

	// Audit state
	let auditLogs = $state<AuditLogItemDto[]>([]);
	let auditLoading = $state(false);
	let auditError = $state<string | null>(null);
	let auditQuery = $state('');
	let auditCategory = $state('All');
	let auditSort = $state<AuditSortMode>('newest');

	// Derived selectors
	const pendingApprovals = $derived(overview?.pendingApprovals ?? []);
	const pendingCount = $derived(pendingApprovals.length);
	const firstPending = $derived(pendingApprovals[0] ?? null);
	const showConsentBanner = $derived(
		firstPending !== null && dismissedPendingId !== firstPending.id
	);
	const storageProvider = $derived(
		overview?.storageProvider ?? providers?.storage.providerId ?? 'sqlite'
	);
	const embeddingStatus = $derived(overview?.embedding ?? providers?.embedding ?? null);
	const allowedCategories = $derived.by(() => {
		const raw =
			overview?.allowedCategories ?? providers?.allowedCategories ?? [...DEFAULT_ALLOWED_CATEGORIES];
		return raw.length > 0 ? dedupeStrings(raw) : [...DEFAULT_ALLOWED_CATEGORIES];
	});
	const knownRepos = $derived(
		dedupeStrings((overview?.topRepos ?? []).map((r) => r.repoName))
	);
	const totalMemoriesCount = $derived(overview?.totalMemoriesAllNamespaces ?? 0);
	const displayVersion = $derived(
		formatSemVerTag(
			overview?.appVersion ?? providers?.appVersion ?? authMe?.appVersion,
			APP_VERSION
		)
	);

	const mirrorSidebarState = $derived.by(() => {
		if (syncingMirror) return { label: 'Syncing...', tone: 'amber' as const };
		if (storageProvider.toLowerCase() === 'obsidian') {
			return { label: 'Primary SoT', tone: 'violet' as const };
		}
		if (!overview?.mirror.enabled) return { label: 'Disabled', tone: 'zinc' as const };
		if (overview.mirror.lastError) return { label: 'Error', tone: 'rose' as const };
		return { label: 'Synced', tone: 'violet' as const };
	});

	const embeddingSummaryText = $derived.by(() => {
		if (!embeddingStatus) return 'Initializing';
		const label = embeddingProviderLabel(embeddingStatus.providerId);
		return embeddingStatus.dimensions > 0
			? `${label} (${embeddingStatus.dimensions}d)`
			: `${label} (FTS)`;
	});

	function pushToast(message: string, tone: ToastItem['tone'] = 'info') {
		const id = `${Date.now()}-${Math.random().toString(36).slice(2, 7)}`;
		toasts = [...toasts, { id, tone, message }];
		setTimeout(() => {
			toasts = toasts.filter((t) => t.id !== id);
		}, 3800);
	}

	async function copyToClipboard(text: string, label: string) {
		try {
			await navigator.clipboard.writeText(text);
			pushToast(label, 'success');
		} catch {
			pushToast('Clipboard access denied by browser.', 'error');
		}
	}

	function handleAuthError(err: unknown): boolean {
		if (err instanceof ApiError && err.status === 401) {
			authenticated = false;
			pushToast('Admin session expired. Please sign in again.', 'warning');
			return true;
		}
		return false;
	}

	function toggleTheme() {
		theme = theme === 'dark' ? 'light' : 'dark';
	}

	// Theme DOM + localStorage sync
	$effect(() => {
		const root = document.documentElement;
		if (theme === 'dark') {
			root.classList.add('dark');
		} else {
			root.classList.remove('dark');
		}
		if (typeof localStorage !== 'undefined') {
			localStorage.setItem(THEME_STORAGE_KEY, theme);
		}
	});

	// Initial session check
	$effect(() => {
		let active = true;
		adminApi
			.getAuthMe()
			.then((res) => {
				if (!active) return;
				authMe = res;
				authenticated = res.authenticated;
				authChecked = true;
			})
			.catch(() => {
				if (!active) return;
				authenticated = false;
				authChecked = true;
			});
		return () => {
			active = false;
		};
	});

	// Global keyboard shortcuts ('/' search, 'N' store, 'Esc' close sidebar)
	$effect(() => {
		if (!authenticated) return;

		function onGlobalKey(e: KeyboardEvent) {
			if (e.key === 'Escape') {
				if (mobileSidebarOpen) {
					mobileSidebarOpen = false;
				}
				return;
			}
			if (e.metaKey || e.ctrlKey || e.altKey) return;
			const target = e.target as HTMLElement | null;
			if (
				target &&
				(target.tagName === 'INPUT' ||
					target.tagName === 'TEXTAREA' ||
					target.tagName === 'SELECT' ||
					target.isContentEditable)
			) {
				return;
			}
			if (storeModalOpen || document.querySelector('[role="dialog"][aria-modal="true"]')) return;

			if (e.key === '/') {
				e.preventDefault();
				activeTab = 'explorer';
				mobileSidebarOpen = false;
				focusSearchTick += 1;
			} else if (e.key === 'n' || e.key === 'N') {
				e.preventDefault();
				openNewStoreModal();
			}
		}

		document.addEventListener('keydown', onGlobalKey);
		return () => document.removeEventListener('keydown', onGlobalKey);
	});

	// Data loaders
	async function loadOverview(silent = false) {
		if (!silent) overviewLoading = true;
		overviewError = null;
		try {
			const data = await adminApi.getOverview();
			overview = data;
			if (data.namespaces.length > 0) {
				namespaces = data.namespaces;
				const current = data.namespaces.find((ns) => ns.name === selectedNamespace);
				if (current) {
					selectedMode = current.mode;
				} else if (data.primaryNamespace) {
					selectedNamespace = data.primaryNamespace;
					const primary = data.namespaces.find((ns) => ns.name === data.primaryNamespace);
					if (primary) selectedMode = primary.mode;
				}
			} else if (data.primaryNamespace && selectedNamespace === DEFAULT_PRIMARY_NAMESPACE) {
				selectedNamespace = data.primaryNamespace;
			}
		} catch (err) {
			if (!handleAuthError(err)) {
				overviewError = err instanceof Error ? err.message : 'Failed to fetch overview.';
			}
		} finally {
			overviewLoading = false;
		}
	}

	async function loadNamespaces() {
		try {
			const list = await adminApi.getNamespaces();
			namespaces = list;
			const match = list.find((ns) => ns.name === selectedNamespace) ?? list[0];
			if (match) {
				selectedNamespace = match.name;
				selectedMode = match.mode;
			}
		} catch (err) {
			handleAuthError(err);
		}
	}

	async function loadMemories(append = false, silent = false) {
		if (!silent) memoriesLoading = true;
		memoriesError = null;
		try {
			const res = await adminApi.getMemories({
				namespace: selectedNamespace,
				q: memQuery,
				searchMode: memSearchMode,
				category: memCategory,
				repoName: memRepo,
				sort: memSort,
				limit: 30,
				offset: append ? memoryNextOffset : null
			});
			selectedMode = res.mode;
			activeSearchModeLabel = res.searchMode || memSearchMode;
			memoryNextOffset = res.nextOffset;

			const merged = new Map<string, MemorySearchHitDto>();
			if (append) {
				for (const item of memoryHits) merged.set(item.pointId, item);
			}
			for (const item of res.hits) merged.set(item.pointId, item);
			memoryHits = Array.from(merged.values());

			if (selectedMemory) {
				const updated = memoryHits.find((h) => h.pointId === selectedMemory?.pointId);
				selectedMemory = updated ?? memoryHits[0] ?? null;
			} else if (memoryHits.length > 0) {
				selectedMemory = memoryHits[0];
			}
		} catch (err) {
			if (!handleAuthError(err)) {
				memoriesError = err instanceof Error ? err.message : 'Failed to load memories.';
			}
		} finally {
			memoriesLoading = false;
		}
	}

	async function loadProvidersAndSnippets(silent = false) {
		if (!silent) providersLoading = true;
		providersError = null;
		try {
			const [provData, snipData] = await Promise.all([
				adminApi.getProviders(),
				adminApi.getSetupSnippets()
			]);
			providers = provData;
			snippets = snipData;
		} catch (err) {
			if (!handleAuthError(err)) {
				providersError =
					err instanceof Error ? err.message : 'Failed to load providers configuration.';
			}
		} finally {
			providersLoading = false;
		}
	}

	async function loadOAuthAndTokens(silent = false) {
		if (!silent) oauthLoading = true;
		oauthError = null;
		try {
			const [conn, tokList] = await Promise.all([
				adminApi.getOAuthConnector(),
				adminApi.getTokens()
			]);
			connector = conn;
			tokens = tokList;
		} catch (err) {
			if (!handleAuthError(err)) {
				oauthError = err instanceof Error ? err.message : 'Failed to load OAuth state.';
			}
		} finally {
			oauthLoading = false;
		}
	}

	async function loadAuditLogs(silent = false) {
		if (!silent) auditLoading = true;
		auditError = null;
		try {
			auditLogs = await adminApi.getAuditLogs({
				q: auditQuery,
				category: auditCategory,
				sort: auditSort,
				limit: 80
			});
		} catch (err) {
			if (!handleAuthError(err)) {
				auditError = err instanceof Error ? err.message : 'Failed to load audit logs.';
			}
		} finally {
			auditLoading = false;
		}
	}

	async function refreshAll(silent = false) {
		await loadOverview(silent);
		await Promise.all([
			loadMemories(false, silent),
			loadProvidersAndSnippets(silent),
			loadOAuthAndTokens(silent),
			loadAuditLogs(silent)
		]);
	}

	// SSE subscription + visibility silent refresh (untrack initial refresh!)
	$effect(() => {
		if (!authenticated) {
			sseConnected = false;
			return;
		}

		untrack(() => {
			void refreshAll(false);
		});

		const es = new EventSource('/admin/api/events', { withCredentials: true });
		es.onopen = () => {
			sseConnected = true;
		};
		es.onerror = () => {
			sseConnected = false;
		};

		const handleEvent = (ev: Event) => {
			const type = ev.type;
			if (type === 'connected') {
				sseConnected = true;
				return;
			}
			if (type === 'memory_changed') {
				void loadOverview(true);
				void loadMemories(false, true);
			} else if (type === 'mirror_synced') {
				void loadOverview(true);
				void loadProvidersAndSnippets(true);
			} else if (type === 'oauth_consent_pending' || type === 'oauth_consent_resolved') {
				void loadOverview(true);
				void loadOAuthAndTokens(true);
				if (type === 'oauth_consent_pending') {
					dismissedPendingId = null;
					pushToast('New OAuth 2.1 consent request awaiting approval.', 'warning');
				}
			} else if (type === 'tokens_changed' || type === 'settings_changed') {
				void loadOverview(true);
				void loadProvidersAndSnippets(true);
				void loadOAuthAndTokens(true);
			} else if (type === 'audit_entry') {
				if (activeTab === 'audit') void loadAuditLogs(true);
				if (activeTab === 'overview') void loadOverview(true);
			}
		};

		for (const name of SSE_EVENTS) {
			es.addEventListener(name, handleEvent);
		}

		const handleVisibility = () => {
			if (document.visibilityState === 'visible') {
				void loadOverview(true);
				if (activeTab === 'explorer') void loadMemories(false, true);
				if (activeTab === 'providers') void loadProvidersAndSnippets(true);
				if (activeTab === 'auth') void loadOAuthAndTokens(true);
				if (activeTab === 'audit') void loadAuditLogs(true);
			}
		};
		document.addEventListener('visibilitychange', handleVisibility);

		return () => {
			for (const name of SSE_EVENTS) {
				es.removeEventListener(name, handleEvent);
			}
			es.close();
			sseConnected = false;
			document.removeEventListener('visibilitychange', handleVisibility);
		};
	});

	// Actions
	function openNewStoreModal() {
		if (selectedMode !== NAMESPACE_MODE_FULL) {
			selectedNamespace = overview?.primaryNamespace ?? DEFAULT_PRIMARY_NAMESPACE;
			selectedMode = NAMESPACE_MODE_FULL;
		}
		storeDraft = {
			mode: 'create',
			content: '',
			category: allowedCategories.includes('decision')
				? 'decision'
				: (allowedCategories[0] ?? 'decision'),
			repoName: memRepo.trim() || 'global',
			subdir: '.',
			tags: [],
			topicKey: '',
			links: []
		};
		storeModalOpen = true;
	}

	function openEditOrCloneModal(hit: MemorySearchHitDto, editMode: 'upsert' | 'clone') {
		storeDraft = {
			mode: editMode,
			content: hit.document,
			category: hit.category ?? allowedCategories[0] ?? 'decision',
			repoName: hit.repoName ?? 'global',
			subdir: hit.subdir ?? '.',
			tags: hit.tags ?? [],
			topicKey: editMode === 'clone' && hit.topicKey ? `${hit.topicKey}-copy` : (hit.topicKey ?? ''),
			links: hit.links ?? []
		};
		storeModalOpen = true;
	}

	function handleSelectNamespace(name: string) {
		selectedNamespace = name;
		const ns = namespaces.find((n) => n.name === name);
		if (ns) selectedMode = ns.mode;
		memoryNextOffset = null;
		selectedMemory = null;
		if (selectedMode !== NAMESPACE_MODE_FULL) {
			if (memSort === 'score_desc') {
				memSort = 'newest';
				memExplicitSort = false;
			}
			if (memSearchMode === 'hybrid' || memSearchMode === 'semantic') {
				memSearchMode = 'auto';
			}
		}
		void loadMemories(false, false);
	}

	function handleExplorerFilterChange(f: {
		query: string;
		searchMode?: MemorySearchMode;
		category: string;
		repoName: string;
		sort?: MemorySortMode;
		explicitSort?: boolean;
	}) {
		const hadQuery = memQuery.trim().length > 0;
		const hasQuery = f.query.trim().length > 0;

		memQuery = f.query;
		if (f.searchMode) memSearchMode = f.searchMode;
		memCategory = f.category;
		memRepo = f.repoName;

		if (f.explicitSort && f.sort) {
			memSort = f.sort;
			memExplicitSort = true;
		} else if (f.sort && f.explicitSort === false) {
			memSort = f.sort;
			memExplicitSort = false;
		} else if (!memExplicitSort) {
			if (!hadQuery && hasQuery && selectedMode === NAMESPACE_MODE_FULL) {
				memSort = 'score_desc';
			} else if (hadQuery && !hasQuery) {
				memSort = 'newest';
			}
		}

		memoryNextOffset = null;
		void loadMemories(false, false);
	}

	async function handleLogin(passphrase: string) {
		loginLoading = true;
		loginError = null;
		try {
			const res = await adminApi.login(passphrase);
			authMe = res;
			authenticated = res.authenticated;
			pushToast('Vault Console unlocked.', 'success');
		} catch (err) {
			loginError = err instanceof Error ? err.message : 'Login failed.';
		} finally {
			loginLoading = false;
		}
	}

	async function handleLogout() {
		try {
			await adminApi.logout();
		} finally {
			authenticated = false;
			authMe = authMe ? { ...authMe, authenticated: false, expiresUtc: null } : null;
			overview = null;
			namespaces = [];
			memoryHits = [];
			selectedMemory = null;
			providers = null;
			snippets = null;
			connector = null;
			tokens = [];
			auditLogs = [];
			pushToast('Signed out.', 'info');
		}
	}

	async function handleConsentDecision(reqId: string, approve: boolean) {
		busyConsentId = reqId;
		try {
			if (approve) {
				await adminApi.approveConsent(reqId, 'Approved in Vaultra Operator Console');
				pushToast(`Approved OAuth 2.1 request ${reqId}.`, 'success');
			} else {
				await adminApi.denyConsent(reqId, 'Denied in Vaultra Operator Console');
				pushToast(`Denied OAuth 2.1 request ${reqId}.`, 'warning');
			}
			await Promise.all([loadOverview(true), loadOAuthAndTokens(true)]);
		} catch (err) {
			if (!handleAuthError(err)) {
				pushToast(err instanceof Error ? err.message : 'Consent action failed.', 'error');
			}
		} finally {
			busyConsentId = null;
		}
	}

	async function handleStoreMemory(payload: MemoryStoreRequest) {
		storingMemory = true;
		try {
			const res = await adminApi.storeMemory(payload);
			pushToast(`Persisted memory ${res.pointId.slice(0, 8)}… in ${res.namespace}.`, 'success');
			await Promise.all([loadOverview(true), loadMemories(false, true)]);
		} finally {
			storingMemory = false;
		}
	}

	async function handleDeleteMemory(pointId: string) {
		deletingMemory = true;
		try {
			await adminApi.deleteMemory(pointId, selectedNamespace);
			if (selectedMemory?.pointId === pointId) {
				selectedMemory = null;
			}
			pushToast(`Deleted memory ${pointId.slice(0, 8)}… from ${selectedNamespace}.`, 'warning');
			await Promise.all([loadOverview(true), loadMemories(false, true)]);
		} catch (err) {
			if (!handleAuthError(err)) {
				pushToast(err instanceof Error ? err.message : 'Delete failed.', 'error');
			}
		} finally {
			deletingMemory = false;
		}
	}

	async function handleSyncMirror() {
		if (syncingMirror) return;
		syncingMirror = true;
		try {
			const summary = await adminApi.syncMirror(selectedNamespace);
			lastMirrorSyncSummary = summary;
			pushToast(
				`Mirrored ${summary.syncedCount} Markdown note(s) in ${summary.durationMs}ms.`,
				'success'
			);
			await Promise.all([loadOverview(true), loadProvidersAndSnippets(true)]);
		} catch (err) {
			if (!handleAuthError(err)) {
				pushToast(err instanceof Error ? err.message : 'Mirror sync failed.', 'error');
			}
		} finally {
			syncingMirror = false;
		}
	}

	async function handleToggleRemoteDelete(enabled: boolean) {
		if (togglingRemoteDelete) return;
		togglingRemoteDelete = true;
		try {
			await adminApi.setRemoteDelete(enabled);
			pushToast(
				enabled
					? 'Warning: AllowRemoteDelete enabled for remote MCP clients.'
					: 'AllowRemoteDelete locked OFF (Safe Mode).',
				enabled ? 'warning' : 'success'
			);
			await Promise.all([
				loadOverview(true),
				loadProvidersAndSnippets(true),
				loadOAuthAndTokens(true)
			]);
		} catch (err) {
			if (!handleAuthError(err)) {
				pushToast(err instanceof Error ? err.message : 'Failed to update setting.', 'error');
			}
		} finally {
			togglingRemoteDelete = false;
		}
	}

	async function handleRotateSecret(mode: 'grace_10m' | 'revoke_now') {
		try {
			const res = await adminApi.rotateOAuthSecret(mode);
			pushToast(
				mode === 'grace_10m'
					? 'Rotated OAuth secret with 10m dual-valid grace window.'
					: 'Previous OAuth secret revoked immediately; new secret issued.',
				mode === 'grace_10m' ? 'success' : 'warning'
			);
			await loadOAuthAndTokens(true);
			return res;
		} catch (err) {
			if (!handleAuthError(err)) {
				pushToast(err instanceof Error ? err.message : 'Failed to rotate client secret.', 'error');
			}
			throw err;
		}
	}

	async function handleCreatePat(label: string, expiresInDays: number | null) {
		try {
			const res = await adminApi.createPat(label, expiresInDays);
			pushToast(`Generated PAT "${res.label}".`, 'success');
			await Promise.all([loadOverview(true), loadOAuthAndTokens(true)]);
			return res;
		} catch (err) {
			if (!handleAuthError(err)) {
				pushToast(err instanceof Error ? err.message : 'Failed to create PAT.', 'error');
			}
			throw err;
		}
	}

	async function handleRevokeToken(id: string) {
		try {
			await adminApi.revokeToken(id);
			pushToast('Token revoked.', 'warning');
			await Promise.all([loadOverview(true), loadOAuthAndTokens(true)]);
		} catch (err) {
			if (!handleAuthError(err)) {
				pushToast(err instanceof Error ? err.message : 'Failed to revoke token.', 'error');
			}
		}
	}

	function selectTab(tab: NavTab) {
		activeTab = tab;
		mobileSidebarOpen = false;
	}
</script>

{#if !authChecked}
	<div
		class="min-h-screen w-screen flex items-center justify-center bg-[#fafafa] dark:bg-[#09090b]"
	>
		<div class="flex items-center gap-3 text-xs font-mono text-zinc-500 dark:text-zinc-400">
			<VaultraLogo size={24} />
			<span>Connecting to Vaultra MCP...</span>
		</div>
	</div>
{:else if !authenticated}
	<LoginGate
		loading={loginLoading}
		errorMessage={loginError}
		{theme}
		appVersion={displayVersion}
		onToggleTheme={toggleTheme}
		onSubmit={handleLogin}
	/>
{:else}
	<!-- LOCKED 100vh OPERATOR CONSOLE SHELL -->
	<div
		class="h-screen w-screen flex flex-col overflow-hidden bg-[#fafafa] dark:bg-[#09090b] text-zinc-900 dark:text-[#f4f4f5]"
	>
		<!-- 1. TOP HEADER (48px) -->
		<header
			class="h-12 shrink-0 px-3 sm:px-4 bg-white/95 dark:bg-[#09090b]/95 backdrop-blur border-b border-zinc-200 dark:border-[#27272a] flex items-center justify-between gap-2 z-30"
		>
			<!-- Left: Mobile Sidebar Toggle + Approved V3 Logo + Wordmark + Live Stack Pill -->
			<div class="flex items-center gap-2.5 min-w-0">
				<button
					type="button"
					onclick={() => (mobileSidebarOpen = !mobileSidebarOpen)}
					aria-label="Toggle navigation sidebar"
					class="lg:hidden p-1.5 rounded-lg border border-zinc-200 dark:border-[#27272a] text-zinc-600 dark:text-zinc-300 hover:bg-zinc-100 dark:hover:bg-[#18181b] focus:outline-none focus:ring-2 focus:ring-indigo-500"
				>
					<svg
						class="w-4 h-4"
						viewBox="0 0 24 24"
						fill="none"
						stroke="currentColor"
						stroke-width="2"
						stroke-linecap="round"
						stroke-linejoin="round"
						aria-hidden="true"
					>
						<line x1="3" y1="6" x2="21" y2="6" />
						<line x1="3" y1="12" x2="21" y2="12" />
						<line x1="3" y1="18" x2="21" y2="18" />
					</svg>
				</button>

				<button
					type="button"
					onclick={() => selectTab('overview')}
					class="flex items-center gap-2 group focus:outline-none focus:ring-2 focus:ring-indigo-500 rounded-lg px-1 py-0.5 min-w-0"
				>
					<span
						class="w-7 h-7 rounded-lg bg-indigo-500/10 border border-indigo-500/30 flex items-center justify-center shrink-0 group-hover:border-indigo-400 transition-colors"
					>
						<VaultraLogo size={20} />
					</span>
					<span class="flex items-baseline gap-1.5 min-w-0">
						<span class="text-sm font-semibold tracking-tight text-zinc-900 dark:text-zinc-100 truncate">
							Vaultra MCP
						</span>
						<span
							class="hidden sm:inline text-[10px] font-mono tabular-nums px-1.5 py-0.5 rounded bg-indigo-500/10 text-indigo-600 dark:text-indigo-300 border border-indigo-500/20"
						>
							{displayVersion}
						</span>
					</span>
				</button>

				<!-- Live Storage & Embedding Stack Pill -->
				{#if overview}
					<div
						class="hidden md:flex items-center gap-1.5 ml-1 pl-2.5 border-l border-zinc-200 dark:border-[#27272a]"
					>
						<span class={badgeClasses(storageProviderTone(overview.storageProvider))}>
							<span
								class="w-1.5 h-1.5 rounded-full {overview.storageHealthy
									? 'bg-emerald-500'
									: 'bg-rose-500'}"
							></span>
							<span>{storageProviderLabel(overview.storageProvider)}</span>
						</span>
						<span class={badgeClasses(embeddingProviderTone(overview.embedding.providerId))}>
							{embeddingProviderLabel(overview.embedding.providerId)}
							{#if overview.embedding.dimensions > 0}
								· {overview.embedding.dimensions}d
							{/if}
						</span>
					</div>
				{/if}
			</div>

			<!-- Right: Refresh + Theme Toggle + SSE Pill + Logout -->
			<div class="flex items-center gap-1.5 sm:gap-2 shrink-0">
				<button
					type="button"
					onclick={() => refreshAll(false)}
					aria-label="Refresh vault telemetry"
					title="Refresh all panels"
					class="p-1.5 rounded-lg border border-zinc-200 dark:border-[#27272a] bg-zinc-50 dark:bg-[#18181b] text-zinc-600 dark:text-zinc-300 hover:bg-zinc-100 dark:hover:bg-[#27272a] transition-colors focus:outline-none focus:ring-2 focus:ring-indigo-500"
				>
					<svg
						class="w-3.5 h-3.5"
						viewBox="0 0 24 24"
						fill="none"
						stroke="currentColor"
						stroke-width="2"
						stroke-linecap="round"
						stroke-linejoin="round"
						aria-hidden="true"
					>
						<path d="M21 12a9 9 0 1 1-9-9c2.52 0 4.93 1 6.74 2.74L21 8" />
						<path d="M21 3v5h-5" />
					</svg>
				</button>

				<button
					type="button"
					onclick={toggleTheme}
					aria-label="Toggle dark or light theme"
					class="inline-flex items-center gap-1 px-2 py-1 rounded-lg text-xs font-medium border border-zinc-200 dark:border-[#27272a] bg-zinc-50 dark:bg-[#18181b] text-zinc-700 dark:text-[#f4f4f5] hover:bg-zinc-100 dark:hover:bg-[#27272a] transition-colors focus:outline-none focus:ring-2 focus:ring-indigo-500"
				>
					{#if theme === 'dark'}
						<svg
							class="w-3.5 h-3.5"
							viewBox="0 0 24 24"
							fill="none"
							stroke="currentColor"
							stroke-width="2"
							aria-hidden="true"
						>
							<path d="M12 3a6 6 0 0 0 9 9 9 9 0 1 1-9-9Z" />
						</svg>
						<span class="hidden sm:inline">Dark</span>
					{:else}
						<svg
							class="w-3.5 h-3.5"
							viewBox="0 0 24 24"
							fill="none"
							stroke="currentColor"
							stroke-width="2"
							aria-hidden="true"
						>
							<circle cx="12" cy="12" r="4" />
							<path
								d="M12 2v2M12 20v2m-7.07-17.07 1.41 1.41m11.32 11.32 1.41 1.41M2 12h2m16 0h2m-4.66-7.07 1.41-1.41M6.34 17.66l-1.41 1.41"
							/>
						</svg>
						<span class="hidden sm:inline">Light</span>
					{/if}
				</button>

				<div
					class="hidden sm:inline-flex items-center gap-1.5 px-2 py-1 rounded-full text-[11px] font-mono border {sseConnected
						? 'bg-emerald-500/10 border-emerald-500/25 text-emerald-700 dark:text-emerald-400'
						: 'bg-amber-500/10 border-amber-500/25 text-amber-700 dark:text-amber-400'}"
				>
					<span
						class="w-1.5 h-1.5 rounded-full {sseConnected
							? 'bg-emerald-500 animate-pulse-soft'
							: 'bg-amber-500'}"
					></span>
					<span>{sseConnected ? 'Live' : 'Syncing'}</span>
				</div>

				<button
					type="button"
					onclick={handleLogout}
					class="px-2.5 py-1 rounded-lg text-xs font-medium border border-zinc-200 dark:border-[#27272a] bg-zinc-50 dark:bg-[#18181b] text-zinc-600 dark:text-zinc-300 hover:text-rose-600 dark:hover:text-rose-400 hover:border-rose-500/40 transition-colors focus:outline-none focus:ring-2 focus:ring-indigo-500"
				>
					Sign Out
				</button>
			</div>
		</header>

		<!-- 2. PERSISTENT OAUTH 2.1 CONSENT BANNER -->
		{#if showConsentBanner && firstPending}
			<div
				role="status"
				class="shrink-0 px-4 py-1.5 bg-amber-500/10 border-b border-amber-500/30 flex flex-wrap items-center justify-between gap-2 text-xs"
			>
				<div class="flex items-center gap-2 min-w-0">
					<span class="w-2 h-2 rounded-full bg-amber-500 animate-pulse-soft shrink-0"></span>
					<span class="font-semibold text-amber-800 dark:text-amber-300 shrink-0">
						OAuth 2.1 Consent Pending ({pendingCount}):
					</span>
					<span class="font-mono text-amber-900 dark:text-amber-200 truncate">
						{firstPending.clientName} · scope {firstPending.scope} · PKCE {firstPending.pkceMethod}
					</span>
				</div>
				<div class="flex items-center gap-1.5 shrink-0">
					<button
						type="button"
						disabled={busyConsentId === firstPending.id}
						onclick={() => handleConsentDecision(firstPending.id, true)}
						class="px-2.5 py-0.5 rounded text-[11px] font-semibold bg-emerald-600 hover:bg-emerald-500 text-white disabled:opacity-50 transition-colors focus:outline-none focus:ring-2 focus:ring-emerald-400"
					>
						Approve
					</button>
					<button
						type="button"
						disabled={busyConsentId === firstPending.id}
						onclick={() => handleConsentDecision(firstPending.id, false)}
						class="px-2.5 py-0.5 rounded text-[11px] font-semibold bg-rose-600 hover:bg-rose-500 text-white disabled:opacity-50 transition-colors focus:outline-none focus:ring-2 focus:ring-rose-400"
					>
						Deny
					</button>
					<button
						type="button"
						onclick={() => selectTab('auth')}
						class="px-2 py-0.5 rounded text-[11px] font-medium text-amber-800 dark:text-amber-200 hover:underline focus:outline-none focus:ring-2 focus:ring-amber-400"
					>
						Details
					</button>
					<button
						type="button"
						onclick={() => (dismissedPendingId = firstPending.id)}
						aria-label="Dismiss consent banner"
						class="p-0.5 rounded text-amber-700 dark:text-amber-300 hover:bg-amber-500/20 focus:outline-none focus:ring-2 focus:ring-amber-400"
					>
						<svg
							class="w-3.5 h-3.5"
							viewBox="0 0 24 24"
							fill="none"
							stroke="currentColor"
							stroke-width="2"
							aria-hidden="true"
						>
							<path d="M18 6 6 18M6 6l12 12" />
						</svg>
					</button>
				</div>
			</div>
		{/if}

		<!-- 3. MAIN WORKSPACE SHELL -->
		<div class="flex-1 flex min-h-0 overflow-hidden relative">
			{#if mobileSidebarOpen}
				<button
					type="button"
					aria-label="Close navigation sidebar"
					onclick={() => (mobileSidebarOpen = false)}
					class="fixed inset-0 top-12 bg-black/50 z-30 lg:hidden cursor-default"
				></button>
			{/if}

			<!-- Left Sidebar (224px / w-56) -->
			<aside
				class="fixed lg:static inset-y-0 top-12 lg:top-0 left-0 z-40 w-56 shrink-0 bg-white dark:bg-[#111114] border-r border-zinc-200 dark:border-[#27272a] flex flex-col justify-between transform transition-transform duration-150 {mobileSidebarOpen
					? 'translate-x-0'
					: '-translate-x-full'} lg:translate-x-0"
			>
				<div class="flex-1 overflow-y-auto p-2.5 space-y-4">
					<nav aria-label="Main Navigation" class="space-y-1">
						<p
							class="px-2.5 pt-1 pb-1 text-[10px] font-semibold uppercase tracking-wider text-zinc-400 dark:text-zinc-500"
						>
							Operator Console
						</p>
						{#each NAV_TABS as tab (tab.id)}
							<button
								type="button"
								onclick={() => selectTab(tab.id)}
								class="w-full flex items-center justify-between gap-2 px-2.5 py-2 rounded-lg text-xs font-medium transition-colors focus:outline-none focus:ring-2 focus:ring-indigo-500 border {activeTab ===
								tab.id
									? 'bg-indigo-500/15 text-indigo-700 dark:text-indigo-300 border-indigo-500/30'
									: 'text-zinc-600 dark:text-zinc-400 hover:bg-zinc-100 dark:hover:bg-[#18181b] hover:text-zinc-900 dark:hover:text-zinc-100 border-transparent'}"
							>
								<span class="flex items-center gap-2 min-w-0">
									{#if tab.id === 'overview'}
										<svg
											class="w-3.5 h-3.5 shrink-0"
											viewBox="0 0 24 24"
											fill="none"
											stroke="currentColor"
											stroke-width="2"
											aria-hidden="true"
										>
											<rect width="7" height="9" x="3" y="3" rx="1" />
											<rect width="7" height="5" x="14" y="3" rx="1" />
											<rect width="7" height="9" x="14" y="12" rx="1" />
											<rect width="7" height="5" x="3" y="16" rx="1" />
										</svg>
									{:else if tab.id === 'explorer'}
										<svg
											class="w-3.5 h-3.5 shrink-0"
											viewBox="0 0 24 24"
											fill="none"
											stroke="currentColor"
											stroke-width="2"
											aria-hidden="true"
										>
											<circle cx="11" cy="11" r="8" />
											<path d="m21 21-4.3-4.3" />
										</svg>
									{:else if tab.id === 'providers'}
										<svg
											class="w-3.5 h-3.5 shrink-0"
											viewBox="0 0 24 24"
											fill="none"
											stroke="currentColor"
											stroke-width="2"
											aria-hidden="true"
										>
											<path
												d="M12 2v6M12 18v4m-7.07-17.07 4.24 4.24m5.66 5.66 4.24 4.24M2 12h6m8 0h6M4.93 19.07l4.24-4.24m5.66-5.66 4.24-4.24"
											/>
											<circle cx="12" cy="12" r="3" />
										</svg>
									{:else if tab.id === 'auth'}
										<svg
											class="w-3.5 h-3.5 shrink-0"
											viewBox="0 0 24 24"
											fill="none"
											stroke="currentColor"
											stroke-width="2"
											aria-hidden="true"
										>
											<path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10" />
											<path d="m9 12 2 2 4-4" />
										</svg>
									{:else}
										<svg
											class="w-3.5 h-3.5 shrink-0"
											viewBox="0 0 24 24"
											fill="none"
											stroke="currentColor"
											stroke-width="2"
											aria-hidden="true"
										>
											<path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z" />
											<path d="M14 2v6h6M16 13H8M16 17H8M10 9H8" />
										</svg>
									{/if}
									<span class="truncate">{tab.label}</span>
								</span>

								{#if tab.id === 'explorer'}
									<span
										class="px-1.5 py-0.5 rounded text-[10px] font-mono tabular-nums bg-zinc-100 dark:bg-[#27272a] text-zinc-600 dark:text-zinc-300"
									>
										{totalMemoriesCount}
									</span>
								{:else if tab.pill}
									<span
										class="px-1.5 py-0.5 rounded text-[9px] font-mono font-semibold bg-amber-500/15 text-amber-700 dark:text-amber-300 border border-amber-500/30"
									>
										{tab.pill}
									</span>
								{:else if tab.id === 'auth' && pendingCount > 0}
									<span
										class="w-2 h-2 rounded-full bg-amber-500 animate-pulse-soft shrink-0"
										title="{pendingCount} pending OAuth consent request(s)"
									></span>
								{/if}
							</button>
						{/each}
					</nav>
				</div>

				<!-- Sidebar Footer: Transport + Mirror + Store CTA -->
				<div
					class="p-3 border-t border-zinc-200 dark:border-[#27272a] space-y-2.5 bg-zinc-50/70 dark:bg-[#09090b]/50"
				>
					<div
						class="p-2.5 rounded-lg bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] space-y-1.5"
					>
						<div class="flex items-center justify-between gap-1">
							<span class="text-[10px] font-semibold uppercase tracking-wider text-zinc-400 dark:text-zinc-500">
								Transport
							</span>
							<span class="inline-flex items-center gap-1 text-[10px] font-mono text-emerald-600 dark:text-emerald-400">
								<span class="w-1.5 h-1.5 rounded-full bg-emerald-500"></span>
								<span>Dual</span>
							</span>
						</div>
						<p class="text-[11px] font-mono text-zinc-700 dark:text-zinc-200 truncate">
							HTTP /mcp · --stdio ready
						</p>
						<div
							class="pt-1 border-t border-zinc-100 dark:border-[#27272a] flex items-center justify-between gap-1"
						>
							<span class="text-[10px] text-zinc-500 dark:text-zinc-400 truncate">
								Obsidian Mirror
							</span>
							<span class={badgeClasses(mirrorSidebarState.tone)}>
								{mirrorSidebarState.label}
							</span>
						</div>
					</div>

					<button
						type="button"
						onclick={openNewStoreModal}
						class="w-full inline-flex items-center justify-center gap-1.5 px-3 py-2 rounded-lg text-xs font-semibold bg-indigo-600 hover:bg-indigo-500 text-white shadow-sm shadow-indigo-500/20 transition-colors focus:outline-none focus:ring-2 focus:ring-indigo-400"
					>
						<svg
							class="w-3.5 h-3.5"
							viewBox="0 0 24 24"
							fill="none"
							stroke="currentColor"
							stroke-width="2"
							aria-hidden="true"
						>
							<path d="M12 5v14M5 12h14" />
						</svg>
						<span>Store Memory</span>
						<kbd class="ml-1 px-1 py-0.2 rounded text-[10px] font-mono bg-indigo-700/80 text-indigo-100">
							N
						</kbd>
					</button>
				</div>
			</aside>

			<!-- Main Viewport -->
			<main
				class="flex-1 min-w-0 min-h-0 p-4 sm:p-5 bg-[#fafafa] dark:bg-[#09090b] {activeTab ===
				'explorer'
					? 'overflow-hidden flex flex-col'
					: 'overflow-y-auto'}"
			>
				<div
					class="max-w-[1440px] w-full mx-auto {activeTab === 'explorer'
						? 'flex-1 min-h-0 flex flex-col'
						: ''}"
				>
					{#if activeTab === 'overview'}
						<OverviewTab
							{overview}
							loading={overviewLoading}
							error={overviewError}
							{sseConnected}
							onRetry={() => loadOverview(false)}
							onNavigate={selectTab}
							onExploreNamespace={(name) => {
								selectTab('explorer');
								handleSelectNamespace(name);
							}}
							onFilterExplorer={(f) => {
								const primary = overview?.primaryNamespace ?? DEFAULT_PRIMARY_NAMESPACE;
								selectedNamespace = primary;
								selectedMode = NAMESPACE_MODE_FULL;
								memQuery = '';
								memCategory = f.category ?? 'All';
								memRepo = f.repoName ?? '';
								memSort = 'newest';
								memExplicitSort = false;
								memoryNextOffset = null;
								selectTab('explorer');
								void loadMemories(false, false);
							}}
						/>
					{:else if activeTab === 'explorer'}
						<ExplorerTab
							{storageProvider}
							storageCapabilities={overview?.storageCapabilities ??
								providers?.storage.capabilities ??
								null}
							{allowedCategories}
							{knownRepos}
							{namespaces}
							{selectedNamespace}
							mode={selectedMode}
							searchMode={memSearchMode}
							{activeSearchModeLabel}
							hits={memoryHits}
							nextOffset={memoryNextOffset}
							loading={memoriesLoading}
							error={memoriesError}
							query={memQuery}
							category={memCategory}
							repoName={memRepo}
							sort={memSort}
							{selectedMemory}
							{deletingMemory}
							{focusSearchTick}
							onFocusSearchConsumed={() => (focusSearchTick = 0)}
							onSelectNamespace={handleSelectNamespace}
							onFilterChange={handleExplorerFilterChange}
							onLoadMore={() => loadMemories(true, false)}
							onSelectMemory={(hit) => (selectedMemory = hit)}
							onOpenStoreModal={openNewStoreModal}
							onEditOrClone={openEditOrCloneModal}
							onDeleteMemory={handleDeleteMemory}
							onCopyId={(id) => copyToClipboard(id, 'Memory ID copied')}
							onRetry={() => {
								void loadNamespaces();
								void loadMemories(false, false);
							}}
						/>
					{:else if activeTab === 'providers'}
						<ProvidersTab
							{providers}
							{snippets}
							appVersion={displayVersion}
							loading={providersLoading}
							error={providersError}
							{syncingMirror}
							{lastMirrorSyncSummary}
							{togglingRemoteDelete}
							onSyncMirror={handleSyncMirror}
							onToggleRemoteDelete={handleToggleRemoteDelete}
							onCopy={copyToClipboard}
							onRetry={() => loadProvidersAndSnippets(false)}
						/>
					{:else if activeTab === 'auth'}
						<AuthTab
							{connector}
							{tokens}
							loading={oauthLoading}
							error={oauthError}
							{busyConsentId}
							{openPatTick}
							onPatTriggerConsumed={() => (openPatTick = 0)}
							onCopy={copyToClipboard}
							onRotateSecret={handleRotateSecret}
							onCreatePat={handleCreatePat}
							onRevokeToken={handleRevokeToken}
							onApproveConsent={(id) => handleConsentDecision(id, true)}
							onDenyConsent={(id) => handleConsentDecision(id, false)}
							onRetry={() => loadOAuthAndTokens(false)}
						/>
					{:else}
						<AuditTab
							{overview}
							logs={auditLogs}
							loading={auditLoading}
							error={auditError}
							query={auditQuery}
							category={auditCategory}
							sort={auditSort}
							onFilterChange={(f) => {
								auditQuery = f.query;
								auditCategory = f.category;
								auditSort = f.sort;
								void loadAuditLogs(false);
							}}
							onExportSuccess={(count) =>
								pushToast(`Exported ${count} audit record(s) to JSONL.`, 'success')}
							onRetry={() => loadAuditLogs(false)}
						/>
					{/if}
				</div>
			</main>
		</div>

		<!-- 4. COMPACT BOTTOM STATUS BAR (28px) -->
		<footer
			class="h-7 shrink-0 px-3 sm:px-4 border-t border-zinc-200 dark:border-[#27272a] bg-white dark:bg-[#09090b] flex items-center justify-between gap-3 text-[11px] font-mono text-zinc-500 dark:text-zinc-400 tabular-nums"
		>
			<div class="flex items-center gap-2 min-w-0 truncate">
				<span class="text-zinc-700 dark:text-zinc-300 font-medium">Vaultra {displayVersion}</span>
				<span class="text-zinc-300 dark:text-zinc-700">|</span>
				<span>Store: {storageProviderLabel(storageProvider)}</span>
				<span class="text-zinc-300 dark:text-zinc-700">|</span>
				<span>Embed: {embeddingSummaryText}</span>
				<span class="text-zinc-300 dark:text-zinc-700 hidden sm:inline">|</span>
				<span class="hidden sm:inline">
					Mirror: {mirrorSidebarState.label}{#if overview?.mirror.enabled}
						({overview.mirror.syncedCount}){/if}
				</span>
				{#if overview}
					<span class="text-zinc-300 dark:text-zinc-700 hidden md:inline">|</span>
					<span class="hidden md:inline">
						RAM: {overview.workingSetMb} / {overview.memoryLimitMb} MB
					</span>
				{/if}
			</div>

			<div class="flex items-center gap-3 shrink-0">
				<span class="hidden md:inline text-zinc-400 dark:text-zinc-500">
					/ Search · N Store · Esc Close
				</span>
				<span
					class="inline-flex items-center gap-1.5 {sseConnected
						? 'text-emerald-600 dark:text-emerald-400'
						: 'text-amber-500'}"
				>
					<span
						class="w-1.5 h-1.5 rounded-full {sseConnected ? 'bg-emerald-500' : 'bg-amber-500'}"
					></span>
					<span>SSE: {sseConnected ? 'Connected' : 'Reconnecting'}</span>
				</span>
			</div>
		</footer>
	</div>

	<StoreMemoryModal
		open={storeModalOpen}
		namespace={selectedNamespace}
		storageProvider={storageProviderLabel(storageProvider)}
		embeddingSummary={embeddingSummaryText}
		{allowedCategories}
		supportsLinks={overview?.storageCapabilities.supportsLinks ?? true}
		saving={storingMemory}
		draft={storeDraft}
		onClose={() => (storeModalOpen = false)}
		onSubmit={handleStoreMemory}
	/>
{/if}

<!-- TOAST STACK -->
{#if toasts.length > 0}
	<div
		aria-live="polite"
		aria-atomic="true"
		class="fixed bottom-10 right-4 z-[60] flex flex-col gap-2 max-w-sm w-[calc(100%-2rem)] pointer-events-none"
	>
		{#each toasts as toast (toast.id)}
			<div
				class="pointer-events-auto px-3.5 py-2.5 rounded-xl border text-xs shadow-lg backdrop-blur flex items-center justify-between gap-2 {toast.tone ===
				'success'
					? 'bg-emerald-950/95 border-emerald-500/40 text-emerald-100'
					: toast.tone === 'error'
						? 'bg-rose-950/95 border-rose-500/40 text-rose-100'
						: toast.tone === 'warning'
							? 'bg-amber-950/95 border-amber-500/40 text-amber-100'
							: 'bg-zinc-900/95 border-zinc-700 text-zinc-100'}"
			>
				<span>{toast.message}</span>
			</div>
		{/each}
	</div>
{/if}
