<script lang="ts">
	import { untrack } from 'svelte';
	import {
		DEBOUNCE_MS,
		DEFAULT_ALLOWED_CATEGORIES,
		MEMORY_SORT_OPTIONS,
		NAMESPACE_MODE_FULL,
		SEARCH_MODE_OPTIONS
	} from '#lib/constants.ts';
	import {
		categoryBadgeClasses,
		dedupeStrings,
		deriveMemoryHeadline,
		formatUnixEpoch,
		formatUnixEpochRelative,
		namespaceModeLabel
	} from '#lib/format.ts';
	import type {
		MemoryNamespaceInfoDto,
		MemorySearchHitDto,
		MemorySearchMode,
		MemorySortMode,
		MemoryStoreCapabilitiesDto
	} from '#lib/types.ts';
	import MemoryInspector from './MemoryInspector.svelte';
	import NamespacePicker from './NamespacePicker.svelte';
	import RepoFilterDropdown from './RepoFilterDropdown.svelte';

	interface Props {
		storageProvider: string;
		storageCapabilities: MemoryStoreCapabilitiesDto | null;
		allowedCategories: string[];
		knownRepos: string[];
		namespaces: MemoryNamespaceInfoDto[];
		selectedNamespace: string;
		mode: string;
		searchMode: MemorySearchMode;
		activeSearchModeLabel: string;
		hits: MemorySearchHitDto[];
		nextOffset: string | null;
		loading: boolean;
		error: string | null;
		query: string;
		category: string;
		repoName: string;
		sort: MemorySortMode;
		selectedMemory: MemorySearchHitDto | null;
		deletingMemory: boolean;
		focusSearchTick: number;
		onFocusSearchConsumed?: () => void;
		onSelectNamespace: (name: string) => void;
		onFilterChange: (filters: {
			query: string;
			searchMode?: MemorySearchMode;
			category: string;
			repoName: string;
			sort?: MemorySortMode;
			explicitSort?: boolean;
		}) => void;
		onLoadMore: () => void;
		onSelectMemory: (hit: MemorySearchHitDto) => void;
		onOpenStoreModal: () => void;
		onEditOrClone: (hit: MemorySearchHitDto, editMode: 'upsert' | 'clone') => void;
		onDeleteMemory: (pointId: string) => Promise<void>;
		onCopyId: (id: string) => void;
		onRetry: () => void;
	}

	let {
		storageProvider,
		storageCapabilities,
		allowedCategories,
		knownRepos,
		namespaces,
		selectedNamespace,
		mode,
		searchMode,
		activeSearchModeLabel,
		hits,
		nextOffset,
		loading,
		error,
		query,
		category,
		repoName,
		sort,
		selectedMemory,
		deletingMemory,
		focusSearchTick,
		onFocusSearchConsumed,
		onSelectNamespace,
		onFilterChange,
		onLoadMore,
		onSelectMemory,
		onOpenStoreModal,
		onEditOrClone,
		onDeleteMemory,
		onCopyId,
		onRetry
	}: Props = $props();

	let localQuery = $derived(query);
	let mobileInspectorOpen = $state(false);
	let searchInputEl = $state<HTMLInputElement | null>(null);
	let debounceTimer: ReturnType<typeof setTimeout> | undefined;

	const isFullMode = $derived(mode === NAMESPACE_MODE_FULL);
	const hasActiveFilters = $derived(
		Boolean(localQuery.trim() || repoName.trim() || category !== 'All')
	);

	const filterCategories = $derived.by(() => {
		const cats =
			allowedCategories.length > 0 ? allowedCategories : [...DEFAULT_ALLOWED_CATEGORIES];
		return ['All', ...dedupeStrings(cats)];
	});

	const availableSearchModes = $derived.by(() => {
		return SEARCH_MODE_OPTIONS.filter((opt) => {
			if (opt.value === 'auto') return true;
			if (!storageCapabilities) return true;
			if (opt.value === 'hybrid') return isFullMode && storageCapabilities.supportsHybridSearch;
			if (opt.value === 'semantic') return isFullMode && storageCapabilities.supportsVectorSearch;
			if (opt.value === 'lexical') return storageCapabilities.supportsFullTextSearch;
			return true;
		});
	});

	const repoSuggestions = $derived.by(() => {
		const fromHits = hits.map((h) => h.repoName ?? '').filter(Boolean);
		return dedupeStrings([...knownRepos, ...fromHits]);
	});

	const displayedHits = $derived(
		hits.map((hit) => ({
			hit,
			headline: deriveMemoryHeadline(hit),
			uniqueTags: dedupeStrings(hit.tags)
		}))
	);

	function clearDebounce() {
		if (debounceTimer !== undefined) {
			clearTimeout(debounceTimer);
			debounceTimer = undefined;
		}
	}

	$effect(() => {
		return () => clearDebounce();
	});

	$effect(() => {
		if (focusSearchTick > 0) {
			untrack(() => onFocusSearchConsumed?.());
			queueMicrotask(() => {
				searchInputEl?.focus();
				searchInputEl?.select();
			});
		}
	});

	// Keyboard Up/Down navigation across memory list
	$effect(() => {
		function onKeyDown(e: KeyboardEvent) {
			if (e.key !== 'ArrowDown' && e.key !== 'ArrowUp') return;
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
			if (document.querySelector('[role="dialog"][aria-modal="true"]')) return;
			if (hits.length === 0) return;

			e.preventDefault();
			const currentIdx = selectedMemory
				? hits.findIndex((h) => h.pointId === selectedMemory.pointId)
				: -1;
			let nextIdx = 0;
			if (e.key === 'ArrowDown') {
				nextIdx = currentIdx < 0 ? 0 : Math.min(hits.length - 1, currentIdx + 1);
			} else {
				nextIdx = currentIdx <= 0 ? 0 : currentIdx - 1;
			}
			const nextHit = hits[nextIdx];
			if (nextHit) {
				onSelectMemory(nextHit);
			}
		}

		document.addEventListener('keydown', onKeyDown);
		return () => document.removeEventListener('keydown', onKeyDown);
	});

	function handleQueryInput(e: Event & { currentTarget: HTMLInputElement }) {
		const nextQuery = e.currentTarget.value;
		localQuery = nextQuery;
		clearDebounce();
		debounceTimer = setTimeout(() => {
			debounceTimer = undefined;
			onFilterChange({ query: nextQuery, searchMode, category, repoName });
		}, DEBOUNCE_MS);
	}

	function handleSearchModeChange(nextMode: MemorySearchMode) {
		clearDebounce();
		onFilterChange({ query: localQuery, searchMode: nextMode, category, repoName });
	}

	function handleCategoryChange(e: Event & { currentTarget: HTMLSelectElement }) {
		clearDebounce();
		onFilterChange({
			query: localQuery,
			searchMode,
			category: e.currentTarget.value,
			repoName
		});
	}

	function handleRepoSelect(nextRepo: string) {
		clearDebounce();
		onFilterChange({
			query: localQuery,
			searchMode,
			category,
			repoName: nextRepo
		});
	}

	function handleSortChange(e: Event & { currentTarget: HTMLSelectElement }) {
		clearDebounce();
		onFilterChange({
			query: localQuery,
			searchMode,
			category,
			repoName,
			sort: e.currentTarget.value as MemorySortMode,
			explicitSort: true
		});
	}

	function resetFilters() {
		clearDebounce();
		localQuery = '';
		onFilterChange({
			query: '',
			searchMode: 'auto',
			category: 'All',
			repoName: '',
			sort: 'newest',
			explicitSort: false
		});
	}

	function handleNavigateLink(linkTarget: string) {
		const lower = linkTarget.trim().toLowerCase();
		const exact = hits.find(
			(h) =>
				(h.topicKey ?? '').toLowerCase() === lower ||
				deriveMemoryHeadline(h).toLowerCase() === lower
		);
		if (exact) {
			onSelectMemory(exact);
			return;
		}
		clearDebounce();
		localQuery = linkTarget;
		onFilterChange({
			query: linkTarget,
			searchMode,
			category: 'All',
			repoName: ''
		});
	}

	function handleCardClick(hit: MemorySearchHitDto) {
		onSelectMemory(hit);
		if (typeof window !== 'undefined' && window.innerWidth < 1024) {
			mobileInspectorOpen = true;
		}
	}
</script>

<div class="h-full flex flex-col gap-3 min-h-0">
	<!-- 1. Namespace / Collection / Vault Picker Strip -->
	<div
		class="flex flex-wrap items-center justify-between gap-2 p-2.5 rounded-xl bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] shrink-0"
	>
		<div class="flex flex-wrap items-center gap-2 min-w-0">
			<NamespacePicker
				{namespaces}
				selected={selectedNamespace}
				{storageProvider}
				onSelect={onSelectNamespace}
			/>

			{#if namespaces.length > 1 && namespaces.length <= 4}
				<div class="hidden xl:flex items-center gap-1.5">
					{#each namespaces as ns, idx (`${ns.name}:${idx}`)}
						<button
							type="button"
							onclick={() => onSelectNamespace(ns.name)}
							class="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-lg text-xs font-mono border transition-colors {selectedNamespace ===
							ns.name
								? 'bg-indigo-500/15 text-indigo-700 dark:text-indigo-300 border-indigo-500/35 font-semibold'
								: 'bg-zinc-50 dark:bg-[#09090b] text-zinc-600 dark:text-zinc-400 border-zinc-200 dark:border-[#27272a] hover:text-zinc-900 dark:hover:text-zinc-100'}"
						>
							<span>{ns.name}</span>
							<span class="text-[10px] opacity-75">[{namespaceModeLabel(ns.mode, ns.badge)}]</span>
						</button>
					{/each}
				</div>
			{/if}
		</div>

		<button
			type="button"
			disabled={!isFullMode}
			onclick={onOpenStoreModal}
			title={isFullMode
				? 'Store a new memory (Shortcut: N)'
				: 'Store is disabled on browse_only namespaces'}
			class="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg text-xs font-semibold bg-indigo-600 hover:bg-indigo-500 text-white transition-colors focus:outline-none focus:ring-2 focus:ring-indigo-400 disabled:opacity-40 disabled:cursor-not-allowed shrink-0"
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
		</button>
	</div>

	<!-- 2. Search + Search Mode + Category + Searchable Repo + Sort Bar -->
	<div
		class="p-2.5 rounded-xl bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] space-y-2 shrink-0"
	>
		<div class="flex flex-wrap items-center gap-2">
			<div class="relative flex-1 min-w-[210px]">
				<span class="absolute left-2.5 top-1/2 -translate-y-1/2 text-zinc-400 pointer-events-none">
					<svg
						class="w-3.5 h-3.5"
						viewBox="0 0 24 24"
						fill="none"
						stroke="currentColor"
						stroke-width="2"
						aria-hidden="true"
					>
						<circle cx="11" cy="11" r="8" />
						<path d="m21 21-4.3-4.3" />
					</svg>
				</span>
				<input
					bind:this={searchInputEl}
					id="explorer-search-input"
					type="search"
					value={localQuery}
					oninput={handleQueryInput}
					placeholder="Search memories, [[wikilinks]], topic_key, or tags... (Press /)"
					aria-label="Search memories"
					class="w-full h-8 pl-8 pr-3 rounded-lg text-xs bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a] text-zinc-900 dark:text-zinc-100 placeholder:text-zinc-400 focus:outline-none focus:ring-2 focus:ring-indigo-500"
				/>
			</div>

			<!-- Provider-aware Search Mode Toggle -->
			<div
				class="flex items-center gap-0.5 p-0.5 rounded-lg bg-zinc-100 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a]"
				role="group"
				aria-label="Search Mode"
			>
				{#each availableSearchModes as opt (opt.value)}
					<button
						type="button"
						onclick={() => handleSearchModeChange(opt.value)}
						class="px-2 py-1 rounded text-[11px] font-medium transition-colors {searchMode ===
						opt.value
							? 'bg-indigo-600 text-white'
							: 'text-zinc-600 dark:text-zinc-400 hover:text-zinc-900 dark:hover:text-zinc-100'}"
					>
						{opt.label}
					</button>
				{/each}
			</div>

			<!-- Category Filter -->
			<select
				aria-label="Filter by category"
				value={category}
				onchange={handleCategoryChange}
				class="h-8 px-2.5 rounded-lg text-xs bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a] text-zinc-800 dark:text-zinc-200 focus:outline-none focus:ring-2 focus:ring-indigo-500"
			>
				{#each filterCategories as cat, idx (`${cat}:${idx}`)}
					<option value={cat}>{cat === 'All' ? 'Category: All' : cat}</option>
				{/each}
			</select>

			<!-- Custom Searchable Repo Dropdown -->
			<RepoFilterDropdown
				repos={repoSuggestions}
				selected={repoName}
				onSelect={handleRepoSelect}
			/>

			<!-- Sort Selector -->
			<select
				aria-label="Sort memories"
				value={sort}
				onchange={handleSortChange}
				class="h-8 px-2.5 rounded-lg text-xs bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a] text-zinc-800 dark:text-zinc-200 focus:outline-none focus:ring-2 focus:ring-indigo-500"
			>
				{#each MEMORY_SORT_OPTIONS as opt (opt.value)}
					<option value={opt.value}>{opt.label}</option>
				{/each}
			</select>

			{#if hasActiveFilters}
				<button
					type="button"
					onclick={resetFilters}
					class="px-2 py-1 rounded-lg text-[11px] font-medium text-indigo-600 dark:text-indigo-400 hover:underline"
				>
					Reset
				</button>
			{/if}
		</div>

		{#if !isFullMode}
			<div
				class="px-3 py-1.5 rounded-lg bg-amber-500/10 border border-amber-500/30 text-[11px] text-amber-800 dark:text-amber-300"
			>
				<span class="font-semibold">Browse Only:</span>
				<span class="font-mono">{selectedNamespace}</span> uses an external schema. Semantic writes
				are disabled; inspection, filtering, and guarded point deletion remain available.
			</div>
		{/if}
	</div>

	<!-- 3. Split-Pane Master-Detail (5 cols List / 7 cols Inspector) -->
	<div class="flex-1 min-h-0 grid grid-cols-1 lg:grid-cols-12 gap-3">
		<!-- Left List Pane -->
		<div
			class="lg:col-span-5 min-h-0 rounded-2xl bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] flex flex-col overflow-hidden"
		>
			<div
				class="px-3.5 py-2.5 border-b border-zinc-200 dark:border-[#27272a] flex items-center justify-between gap-2 text-[11px] font-mono text-zinc-500 dark:text-zinc-400 shrink-0"
			>
				<span class="tabular-nums">
					{hits.length} memor{hits.length === 1 ? 'y' : 'ies'} · {(
						activeSearchModeLabel || searchMode
					).toUpperCase()}
				</span>
				<span class="truncate">{selectedNamespace}</span>
			</div>

			<div class="flex-1 min-h-0 overflow-y-auto divide-y divide-zinc-100 dark:divide-[#27272a]">
				{#if error}
					<div class="p-5 flex items-center justify-between gap-3 bg-rose-500/10">
						<p class="text-xs text-rose-700 dark:text-rose-400">{error}</p>
						<button
							type="button"
							onclick={onRetry}
							class="px-3 py-1.5 rounded-lg text-xs font-medium bg-rose-500/20 text-rose-700 dark:text-rose-300 shrink-0"
						>
							Retry
						</button>
					</div>
				{:else if loading && hits.length === 0}
					<div class="p-3.5 space-y-3 animate-pulse">
						{#each [1, 2, 3, 4] as idx (idx)}
							<div class="space-y-2 pb-3 border-b border-zinc-100 dark:border-[#27272a]">
								<div class="h-3.5 w-32 rounded bg-zinc-200 dark:bg-[#27272a]"></div>
								<div class="h-3 w-full rounded bg-zinc-200 dark:bg-[#27272a]"></div>
								<div class="h-3 w-2/3 rounded bg-zinc-200 dark:bg-[#27272a]"></div>
							</div>
						{/each}
					</div>
				{:else if hits.length === 0}
					<div class="p-8 text-center text-xs text-zinc-500 dark:text-zinc-400 space-y-2.5">
						<p>No memories match the current filter.</p>
						{#if hasActiveFilters}
							<button
								type="button"
								onclick={resetFilters}
								class="px-3 py-1 rounded-lg text-xs font-medium bg-indigo-500/15 text-indigo-600 dark:text-indigo-300 hover:bg-indigo-500/25"
							>
								Reset Filters
							</button>
						{:else if isFullMode}
							<button
								type="button"
								onclick={onOpenStoreModal}
								class="px-3 py-1 rounded-lg text-xs font-semibold bg-indigo-600 hover:bg-indigo-500 text-white"
							>
								+ Store First Memory
							</button>
						{/if}
					</div>
				{:else}
					{#each displayedHits as { hit, headline, uniqueTags }, index (`${hit.pointId}:${index}`)}
						<button
							type="button"
							aria-current={selectedMemory?.pointId === hit.pointId ? 'true' : undefined}
							onclick={() => handleCardClick(hit)}
							class="w-full text-left p-3.5 transition-colors focus:outline-none focus:ring-2 focus:ring-inset focus:ring-indigo-500 {selectedMemory?.pointId ===
							hit.pointId
								? 'bg-indigo-500/10 border-l-2 border-l-indigo-500'
								: 'hover:bg-zinc-50 dark:hover:bg-[#09090b]/60'}"
						>
							<div class="flex items-center justify-between gap-2 mb-1">
								<div class="flex items-center gap-1.5 min-w-0">
									{#if hit.category}
										<span class={categoryBadgeClasses(hit.category)}>{hit.category}</span>
									{/if}
									{#if hit.topicKey}
										<span
											class="text-[10px] font-mono text-zinc-500 dark:text-zinc-400 truncate max-w-[140px]"
										>
											{hit.topicKey}
										</span>
									{/if}
								</div>
								{#if hit.score != null}
									<span
										class="text-[10px] font-mono text-emerald-600 dark:text-emerald-400 tabular-nums shrink-0"
									>
										score {(hit.score * 100).toFixed(0)}%
									</span>
								{/if}
							</div>

							<p class="text-xs font-semibold text-zinc-900 dark:text-zinc-100 truncate">
								{headline}
							</p>
							<p class="text-[11px] text-zinc-500 dark:text-zinc-400 line-clamp-2 mt-0.5 break-words">
								{hit.document}
							</p>

							{#if uniqueTags.length > 0}
								<div class="flex flex-wrap gap-1 mt-1.5">
									{#each uniqueTags.slice(0, 3) as tag, tIdx (`${tag}:${tIdx}`)}
										<span
											class="px-1.5 py-0.2 rounded text-[10px] font-mono bg-zinc-100 dark:bg-[#27272a] text-zinc-600 dark:text-zinc-400"
										>
											#{tag}
										</span>
									{/each}
									{#if uniqueTags.length > 3}
										<span class="text-[10px] font-mono text-zinc-400">
											+{uniqueTags.length - 3}
										</span>
									{/if}
								</div>
							{/if}

							<div
								class="flex items-center justify-between gap-2 mt-2 text-[10px] font-mono text-zinc-400 dark:text-zinc-500"
							>
								<span class="truncate">{hit.repoName ?? 'global'}</span>
								<span class="shrink-0 tabular-nums" title={formatUnixEpoch(hit.storedAt)}>
									{formatUnixEpochRelative(hit.storedAt)}
								</span>
							</div>
						</button>
					{/each}

					{#if nextOffset}
						<div class="p-3 flex justify-center">
							<button
								type="button"
								disabled={loading}
								onclick={onLoadMore}
								class="px-4 py-1.5 rounded-lg text-xs font-medium border border-zinc-200 dark:border-[#27272a] bg-zinc-50 dark:bg-[#09090b] hover:border-indigo-500/40 text-zinc-700 dark:text-zinc-200 disabled:opacity-50"
							>
								{loading ? 'Loading...' : 'Load More'}
							</button>
						</div>
					{/if}
				{/if}
			</div>
		</div>

		<!-- Right Persistent Live Inspector (Desktop lg+) -->
		<div class="hidden lg:block lg:col-span-7 min-h-0">
			<MemoryInspector
				namespace={selectedNamespace}
				{mode}
				memory={selectedMemory}
				deleting={deletingMemory}
				{onCopyId}
				{onEditOrClone}
				onDelete={onDeleteMemory}
				onNavigateLink={handleNavigateLink}
			/>
		</div>
	</div>
</div>

<!-- Mobile / Tablet Slide-Over Inspector -->
{#if mobileInspectorOpen && selectedMemory}
	<div
		class="fixed inset-0 z-50 lg:hidden flex justify-end"
		role="dialog"
		aria-modal="true"
		aria-label="Memory Inspector"
	>
		<button
			type="button"
			tabindex="-1"
			aria-label="Close inspector backdrop"
			onclick={() => (mobileInspectorOpen = false)}
			class="fixed inset-0 bg-black/60 backdrop-blur-xs cursor-default"
		></button>
		<div class="relative z-10 w-full max-w-lg h-full p-2">
			<MemoryInspector
				namespace={selectedNamespace}
				{mode}
				memory={selectedMemory}
				deleting={deletingMemory}
				showCloseButton={true}
				onClose={() => (mobileInspectorOpen = false)}
				{onCopyId}
				onEditOrClone={(mem, editMode) => {
					mobileInspectorOpen = false;
					onEditOrClone(mem, editMode);
				}}
				onDelete={async (id) => {
					await onDeleteMemory(id);
					mobileInspectorOpen = false;
				}}
				onNavigateLink={(lnk) => {
					mobileInspectorOpen = false;
					handleNavigateLink(lnk);
				}}
			/>
		</div>
	</div>
{/if}
