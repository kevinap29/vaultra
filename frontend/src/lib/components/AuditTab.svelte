<script lang="ts">
	import {
		AUDIT_FILTER_CATEGORIES,
		AUDIT_SORT_OPTIONS,
		DEBOUNCE_MS
	} from '#lib/constants.ts';
	import {
		badgeClasses,
		embeddingProviderLabel,
		formatTimeShort,
		formatUtcTimestamp,
		outcomeBadgeClasses,
		storageProviderLabel
	} from '#lib/format.ts';
	import type { AuditLogItemDto, AuditSortMode, OverviewDto } from '#lib/types.ts';

	interface Props {
		overview: OverviewDto | null;
		logs: AuditLogItemDto[];
		loading: boolean;
		error: string | null;
		query: string;
		category: string;
		sort: AuditSortMode;
		onFilterChange: (filters: {
			query: string;
			category: string;
			sort: AuditSortMode;
		}) => void;
		onExportSuccess?: (count: number) => void;
		onRetry: () => void;
	}

	let {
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
	}: Props = $props();

	let localQuery = $derived(query);
	let expandedId = $state<string | null>(null);
	let debounceTimer: ReturnType<typeof setTimeout> | undefined;

	function clearDebounce() {
		if (debounceTimer !== undefined) {
			clearTimeout(debounceTimer);
			debounceTimer = undefined;
		}
	}

	$effect(() => {
		return () => clearDebounce();
	});

	function handleQueryInput(e: Event & { currentTarget: HTMLInputElement }) {
		const nextQuery = e.currentTarget.value;
		localQuery = nextQuery;
		clearDebounce();
		debounceTimer = setTimeout(() => {
			debounceTimer = undefined;
			onFilterChange({ query: nextQuery, category, sort });
		}, DEBOUNCE_MS);
	}

	function selectCategory(cat: string) {
		clearDebounce();
		onFilterChange({ query: localQuery, category: cat, sort });
	}

	function handleSortChange(e: Event & { currentTarget: HTMLSelectElement }) {
		clearDebounce();
		onFilterChange({
			query: localQuery,
			category,
			sort: e.currentTarget.value as AuditSortMode
		});
	}

	function toggleExpand(id: string) {
		expandedId = expandedId === id ? null : id;
	}

	function exportJsonl() {
		if (logs.length === 0) return;
		const lines = logs.map((entry) => JSON.stringify(entry)).join('\n');
		const blob = new Blob([lines + '\n'], { type: 'application/x-ndjson;charset=utf-8' });
		const url = URL.createObjectURL(blob);
		const a = document.createElement('a');
		a.href = url;
		a.download = `vaultra-mcp-audit-${new Date().toISOString().slice(0, 10)}.jsonl`;
		document.body.appendChild(a);
		a.click();
		a.remove();
		URL.revokeObjectURL(url);
		onExportSuccess?.(logs.length);
	}
</script>

<div class="space-y-3">
	{#if overview}
		<section class="grid grid-cols-1 md:grid-cols-3 gap-3" aria-label="Subsystem Diagnostics">
			<div
				class="p-3.5 rounded-2xl bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] space-y-1"
			>
				<p class="text-[10px] font-mono uppercase tracking-wider text-zinc-500 dark:text-zinc-400">
					Storage Adapter ({storageProviderLabel(overview.storageProvider)})
				</p>
				<p
					class="text-sm font-mono font-semibold {overview.storageHealthy
						? 'text-emerald-600 dark:text-emerald-400'
						: 'text-rose-500'}"
				>
					{overview.storageHealthy ? 'Healthy' : 'Degraded'}
				</p>
				<p class="text-[11px] font-mono text-zinc-500 dark:text-zinc-400 truncate">
					{overview.storageMessage}
				</p>
			</div>

			<div
				class="p-3.5 rounded-2xl bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] space-y-1"
			>
				<p class="text-[10px] font-mono uppercase tracking-wider text-zinc-500 dark:text-zinc-400">
					Embedding Engine ({embeddingProviderLabel(overview.embedding.providerId)})
				</p>
				<p
					class="text-sm font-mono font-semibold truncate {overview.embedding.isReady
						? 'text-emerald-600 dark:text-emerald-400'
						: 'text-amber-500'}"
				>
					{overview.embedding.modelName}
				</p>
				<p class="text-[11px] font-mono text-zinc-500 dark:text-zinc-400 truncate">
					{overview.embedding.isReady
						? `${overview.embedding.dimensions > 0 ? `${overview.embedding.dimensions}d` : 'Lexical FTS'} · ${overview.embedding.mode || 'Ready'}`
						: (overview.embedding.errorMessage ?? 'Provider unavailable')}
				</p>
			</div>

			<div
				class="p-3.5 rounded-2xl bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] space-y-1"
			>
				<p class="text-[10px] font-mono uppercase tracking-wider text-zinc-500 dark:text-zinc-400">
					Host Runtime &amp; Control DB
				</p>
				<p class="text-sm font-mono font-semibold tabular-nums">
					{overview.workingSetMb} MB RSS · {overview.managedHeapMb} MB Heap
				</p>
				<p class="text-[11px] font-mono text-zinc-500 dark:text-zinc-400">
					Cap: {overview.memoryLimitMb} MB · Control SQLite WAL {overview.sqliteControlPlaneHealthy
						? 'OK'
						: 'ERR'}
				</p>
			</div>
		</section>
	{/if}

	<!-- Dark Monospace Audit Terminal -->
	<section
		class="rounded-2xl bg-zinc-950 border border-zinc-800 text-zinc-100 overflow-hidden shadow-sm"
		aria-label="Audit Trail Terminal"
	>
		<!-- Terminal Toolbar -->
		<div class="p-3.5 bg-zinc-900/80 border-b border-zinc-800 space-y-2.5">
			<div class="flex flex-wrap items-center justify-between gap-2.5">
				<div class="flex flex-wrap items-center gap-1" role="group" aria-label="Filter audit category">
					{#each AUDIT_FILTER_CATEGORIES as cat (cat)}
						<button
							type="button"
							onclick={() => selectCategory(cat)}
							class="px-2.5 py-1 rounded-lg text-xs font-medium transition-colors {category === cat
								? 'bg-indigo-600 text-white'
								: 'bg-zinc-900 text-zinc-400 hover:text-zinc-200 border border-zinc-800'}"
						>
							{cat}
						</button>
					{/each}
				</div>

				<div class="flex flex-wrap items-center gap-2">
					<div class="relative">
						<input
							type="search"
							value={localQuery}
							oninput={handleQueryInput}
							placeholder="Filter audit stream..."
							aria-label="Filter audit logs"
							class="h-8 w-48 sm:w-56 px-2.5 rounded-lg text-xs font-mono bg-zinc-950 border border-zinc-800 text-zinc-100 placeholder:text-zinc-500 focus:outline-none focus:ring-2 focus:ring-indigo-500"
						/>
					</div>

					<select
						aria-label="Sort audit logs"
						value={sort}
						onchange={handleSortChange}
						class="h-8 px-2.5 text-[11px] font-medium rounded-lg bg-zinc-950 border border-zinc-800 text-zinc-200 focus:outline-none focus:ring-2 focus:ring-indigo-500"
					>
						{#each AUDIT_SORT_OPTIONS as opt (opt.value)}
							<option value={opt.value}>{opt.label}</option>
						{/each}
					</select>

					<button
						type="button"
						disabled={logs.length === 0}
						onclick={exportJsonl}
						class="h-8 inline-flex items-center gap-1.5 px-3 rounded-lg text-xs font-semibold border border-zinc-700 bg-zinc-900 hover:bg-zinc-800 text-zinc-200 disabled:opacity-40 transition-colors"
					>
						<svg
							class="w-3.5 h-3.5"
							viewBox="0 0 24 24"
							fill="none"
							stroke="currentColor"
							stroke-width="2"
							aria-hidden="true"
						>
							<path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4" />
							<path d="m7 10 5 5 5-5" />
							<path d="M12 15V3" />
						</svg>
						<span>Export JSONL</span>
					</button>
				</div>
			</div>

			<div class="flex items-center justify-between text-[11px] font-mono text-zinc-500 tabular-nums">
				<span>Click any event row to expand structured details</span>
				<span>{logs.length} event{logs.length === 1 ? '' : 's'}</span>
			</div>
		</div>

		<!-- Terminal Rows -->
		{#if error}
			<div class="p-5 flex items-center justify-between gap-4 bg-rose-950/30">
				<p class="text-xs font-mono text-rose-400">{error}</p>
				<button
					type="button"
					onclick={onRetry}
					class="px-3 py-1.5 rounded-lg text-xs font-medium bg-rose-500/20 text-rose-300"
				>
					Retry
				</button>
			</div>
		{:else if loading && logs.length === 0}
			<div class="p-6 space-y-2 animate-pulse">
				{#each [1, 2, 3, 4, 5] as idx (idx)}
					<div class="h-6 w-full rounded bg-zinc-900"></div>
				{/each}
			</div>
		{:else if logs.length === 0}
			<div class="p-8 text-center text-xs font-mono text-zinc-500">
				No audit entries match the current filter.
			</div>
		{:else}
			<div class="divide-y divide-zinc-900 max-h-[540px] overflow-y-auto">
				{#each logs as entry (entry.id)}
					<div>
						<button
							type="button"
							aria-expanded={expandedId === entry.id}
							onclick={() => toggleExpand(entry.id)}
							class="w-full px-3.5 py-2 text-left font-mono text-[11px] flex items-center gap-2.5 hover:bg-zinc-900/90 transition-colors focus:outline-none focus:bg-zinc-900"
						>
							<span
								class="text-zinc-500 shrink-0 tabular-nums w-16"
								title={formatUtcTimestamp(entry.timestampUtc)}
							>
								{formatTimeShort(entry.timestampUtc)}
							</span>
							<span class={outcomeBadgeClasses(entry.outcome)}>{entry.outcome}</span>
							<span class="hidden sm:inline-flex shrink-0">
								<span class={badgeClasses('zinc')}>{entry.category}</span>
							</span>
							<span class="text-indigo-300 font-semibold shrink-0">{entry.action}</span>
							<span class="text-zinc-400 shrink-0 truncate max-w-[140px]">
								{entry.clientLabel}
							</span>
							<span class="text-zinc-300 truncate flex-1 min-w-0">{entry.detail}</span>
							<span class="text-zinc-500 shrink-0 tabular-nums">{entry.latencyMs}ms</span>
						</button>

						{#if expandedId === entry.id}
							<div
								class="px-4 py-3 bg-zinc-900/70 border-t border-zinc-800/80 space-y-2 text-xs font-mono"
							>
								<div class="grid grid-cols-1 sm:grid-cols-3 gap-2 text-[11px]">
									<div>
										<span class="text-zinc-500">Event ID:</span>
										<span class="text-zinc-200 ml-1">{entry.id}</span>
									</div>
									<div>
										<span class="text-zinc-500">Timestamp:</span>
										<span class="text-zinc-200 ml-1 tabular-nums">
											{formatUtcTimestamp(entry.timestampUtc)}
										</span>
									</div>
									<div>
										<span class="text-zinc-500">Latency:</span>
										<span class="text-zinc-200 ml-1 tabular-nums">{entry.latencyMs} ms</span>
									</div>
								</div>
								<div
									class="p-2.5 rounded-lg bg-zinc-950 border border-zinc-800 text-zinc-200 whitespace-pre-wrap break-words text-[11px]"
								>
									{entry.detail}
								</div>
							</div>
						{/if}
					</div>
				{/each}
			</div>
		{/if}
	</section>
</div>
