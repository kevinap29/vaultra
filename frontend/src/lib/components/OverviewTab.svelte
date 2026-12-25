<script lang="ts">
	import type { NavTab } from '#lib/constants.ts';
	import {
		badgeClasses,
		capabilityBadges,
		embeddingProviderLabel,
		embeddingProviderTone,
		formatRelativeTime,
		formatUtcTimestamp,
		namespaceEntityLabel,
		namespaceModeLabel,
		namespaceModeTone,
		outcomeBadgeClasses,
		storageProviderLabel,
		storageProviderTone
	} from '#lib/format.ts';
	import type { OverviewDto } from '#lib/types.ts';

	interface Props {
		overview: OverviewDto | null;
		loading: boolean;
		error: string | null;
		sseConnected: boolean;
		onRetry: () => void;
		onNavigate: (tab: NavTab) => void;
		onExploreNamespace: (namespaceName: string) => void;
		onFilterExplorer: (filters: { category?: string; repoName?: string }) => void;
	}

	let {
		overview,
		loading,
		error,
		sseConnected,
		onRetry,
		onNavigate,
		onExploreNamespace,
		onFilterExplorer
	}: Props = $props();

	const ramPct = $derived.by(() => {
		if (!overview || overview.memoryLimitMb <= 0) return 0;
		return Math.min(100, Math.round((overview.workingSetMb / overview.memoryLimitMb) * 100));
	});

	const capabilities = $derived(
		capabilityBadges(overview?.storageCapabilities, overview?.embedding.dimensions)
	);

	const nsEntity = $derived(namespaceEntityLabel(overview?.storageProvider));

	const categoryRows = $derived.by(() => {
		const list = [...(overview?.categoryDistribution ?? [])].sort((a, b) => b.count - a.count);
		const total = list.reduce((acc, item) => acc + item.count, 0);
		return list.map((item) => ({
			category: item.category,
			count: item.count,
			pct: total > 0 ? Math.round((item.count / total) * 100) : 0
		}));
	});

	const topRepoRows = $derived([...(overview?.topRepos ?? [])].sort((a, b) => b.count - a.count));

	const trafficBars = $derived.by(() => {
		const t = overview?.toolTraffic24h;
		if (!t) return [];
		const items = [
			{
				id: 'search',
				label: 'memory_search',
				short: 'search',
				count: t.searchCount,
				barClass: 'bg-indigo-500/90 group-hover:bg-indigo-400',
				textClass: 'text-indigo-600 dark:text-indigo-400'
			},
			{
				id: 'store',
				label: 'memory_store',
				short: 'store',
				count: t.storeCount,
				barClass: 'bg-amber-500/90 group-hover:bg-amber-400',
				textClass: 'text-amber-600 dark:text-amber-400'
			},
			{
				id: 'forget',
				label: 'memory_forget',
				short: 'forget',
				count: t.forgetCount,
				barClass: 'bg-sky-500/90 group-hover:bg-sky-400',
				textClass: 'text-sky-600 dark:text-sky-400'
			},
			{
				id: 'denied',
				label: 'denied / error',
				short: 'denied',
				count: t.deniedCount,
				barClass: 'bg-rose-500/90 group-hover:bg-rose-400',
				textClass: 'text-rose-600 dark:text-rose-400'
			}
		];
		const max = Math.max(1, ...items.map((i) => i.count));
		return items.map((item) => ({
			...item,
			heightPx: item.count === 0 ? 6 : Math.max(14, Math.round((item.count / max) * 116))
		}));
	});

	const mirrorPipeline = $derived.by(() => {
		if (!overview) {
			return { title: 'Unavailable', sub: '—', badge: 'Off', tone: 'zinc' as const };
		}
		if (overview.storageProvider.toLowerCase() === 'obsidian') {
			return {
				title: 'Markdown Vault Primary SoT',
				sub: `${overview.totalMemoriesAllNamespaces.toLocaleString()} notes · Sidecar index`,
				badge: 'Obsidian SoT',
				tone: 'violet' as const
			};
		}
		if (overview.mirror.enabled) {
			return {
				title: overview.mirror.lastError ? 'Mirror Sync Warning' : 'One-Way Mirror Active',
				sub: `${overview.mirror.syncedCount.toLocaleString()} notes · ${formatRelativeTime(overview.mirror.lastSyncUtc)}`,
				badge: overview.mirror.lastError ? 'Attention' : 'Obsidian',
				tone: overview.mirror.lastError ? ('amber' as const) : ('violet' as const)
			};
		}
		return {
			title: 'One-Way Mirror Disabled',
			sub: 'Enable Mirror.Obsidian for .md export',
			badge: 'Optional',
			tone: 'zinc' as const
		};
	});
</script>

<div class="space-y-4">
	{#if error && !overview}
		<div
			class="rounded-2xl border border-rose-500/35 bg-rose-500/10 p-6 text-center space-y-3"
		>
			<h3 class="text-sm font-semibold text-rose-700 dark:text-rose-300">
				Failed to load Vault Telemetry
			</h3>
			<p class="text-xs font-mono text-rose-600 dark:text-rose-200/80 max-w-lg mx-auto">
				{error}
			</p>
			<button
				type="button"
				onclick={onRetry}
				class="px-4 py-1.5 rounded-lg text-xs font-semibold bg-rose-600 hover:bg-rose-500 text-white transition-colors"
			>
				Retry Health Probe
			</button>
		</div>
	{:else if loading && !overview}
		<div class="space-y-4 py-2">
			<div class="h-32 rounded-2xl bg-zinc-200/70 dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] animate-pulse"></div>
			<div class="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-3">
				{#each [1, 2, 3, 4] as idx (idx)}
					<div
						class="h-24 rounded-2xl bg-zinc-200/70 dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] animate-pulse"
					></div>
				{/each}
			</div>
			<div class="h-56 rounded-2xl bg-zinc-200/70 dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] animate-pulse"></div>
		</div>
	{:else if overview}
		<!-- ROW 1: ACTIVE VAULT PIPELINE STRIP -->
		<section
			aria-label="Active Vault Pipeline"
			class="p-4 rounded-2xl bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] space-y-3"
		>
			<div class="flex flex-wrap items-center justify-between gap-2">
				<div class="flex items-center gap-2">
					<h2 class="text-xs font-semibold tracking-tight text-zinc-900 dark:text-zinc-100">
						Active Vault Pipeline
					</h2>
					<span class="text-[11px] font-mono text-zinc-500 dark:text-zinc-400">
						· Pluggable Adapter Chain
					</span>
				</div>
				<div class="flex flex-wrap items-center gap-1.5">
					{#each capabilities as cap, idx (`${cap.label}:${idx}`)}
						<span class={badgeClasses(cap.tone)}>{cap.label}</span>
					{/each}
				</div>
			</div>

			<div class="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-4 gap-2.5">
				<!-- Node 1: Transport -->
				<div
					class="p-3 rounded-xl bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a] flex flex-col justify-between gap-1.5"
				>
					<div class="flex items-center justify-between gap-2">
						<span class="text-[10px] font-mono uppercase tracking-wider text-zinc-500 dark:text-zinc-400">
							1. Transport
						</span>
						<span class={badgeClasses(sseConnected ? 'indigo' : 'amber')}>
							{sseConnected ? 'Active' : 'Syncing'}
						</span>
					</div>
					<p class="text-xs font-semibold text-zinc-900 dark:text-zinc-100 truncate">
						Streamable HTTP + --stdio
					</p>
					<p class="text-[11px] font-mono text-zinc-500 dark:text-zinc-400 truncate">
						OAuth 2.1 + PAT · {overview.allowRemoteDelete ? 'Remote Del: ON' : 'Remote Del: OFF'}
					</p>
				</div>

				<!-- Node 2: Storage Provider -->
				<div
					class="p-3 rounded-xl bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a] flex flex-col justify-between gap-1.5"
				>
					<div class="flex items-center justify-between gap-2">
						<span class="text-[10px] font-mono uppercase tracking-wider text-zinc-500 dark:text-zinc-400">
							2. Storage Provider
						</span>
						<span
							class={badgeClasses(
								overview.storageHealthy ? storageProviderTone(overview.storageProvider) : 'rose'
							)}
						>
							{storageProviderLabel(overview.storageProvider)}
						</span>
					</div>
					<p class="text-xs font-semibold text-zinc-900 dark:text-zinc-100 truncate">
						{overview.storageMessage || `${storageProviderLabel(overview.storageProvider)} Store`}
					</p>
					<p class="text-[11px] font-mono text-zinc-500 dark:text-zinc-400 truncate">
						{overview.namespaces.length} active {nsEntity.toLowerCase()}{overview.namespaces
							.length === 1
							? ''
							: 's'} · primary: {overview.primaryNamespace}
					</p>
				</div>

				<!-- Node 3: Embedding Engine -->
				<div
					class="p-3 rounded-xl bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a] flex flex-col justify-between gap-1.5"
				>
					<div class="flex items-center justify-between gap-2">
						<span class="text-[10px] font-mono uppercase tracking-wider text-zinc-500 dark:text-zinc-400">
							3. Embedding Engine
						</span>
						<span
							class={badgeClasses(
								overview.embedding.isReady
									? embeddingProviderTone(overview.embedding.providerId)
									: 'rose'
							)}
						>
							{embeddingProviderLabel(overview.embedding.providerId)}
						</span>
					</div>
					<p class="text-xs font-semibold text-zinc-900 dark:text-zinc-100 truncate">
						{overview.embedding.modelName}
					</p>
					<p class="text-[11px] font-mono text-zinc-500 dark:text-zinc-400 truncate">
						{overview.embedding.dimensions > 0 ? `${overview.embedding.dimensions}d` : '0d FTS'} ·
						{overview.embedding.isReady
							? overview.embedding.mode || 'Ready'
							: (overview.embedding.errorMessage ?? 'Unavailable')}
					</p>
				</div>

				<!-- Node 4: Obsidian Mirror -->
				<div
					class="p-3 rounded-xl bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a] flex flex-col justify-between gap-1.5"
				>
					<div class="flex items-center justify-between gap-2">
						<span class="text-[10px] font-mono uppercase tracking-wider text-zinc-500 dark:text-zinc-400">
							4. Obsidian Mirror
						</span>
						<span class={badgeClasses(mirrorPipeline.tone)}>{mirrorPipeline.badge}</span>
					</div>
					<p class="text-xs font-semibold text-zinc-900 dark:text-zinc-100 truncate">
						{mirrorPipeline.title}
					</p>
					<p class="text-[11px] font-mono text-zinc-500 dark:text-zinc-400 truncate">
						{mirrorPipeline.sub}
					</p>
				</div>
			</div>
		</section>

		<!-- ROW 2: 4 KPI CARDS -->
		<section
			aria-label="Key Performance Indicators"
			class="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-3"
		>
			<div
				class="p-4 rounded-2xl bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] space-y-1.5"
			>
				<p class="text-[11px] font-medium text-zinc-500 dark:text-zinc-400">Total Memories</p>
				<p
					class="text-2xl font-semibold tracking-tight font-mono tabular-nums text-indigo-600 dark:text-indigo-400"
				>
					{overview.totalMemoriesAllNamespaces.toLocaleString()}
				</p>
				<p class="text-[11px] font-mono text-zinc-500 dark:text-zinc-400 truncate">
					{overview.primaryNamespaceCount.toLocaleString()} in primary ({overview.primaryNamespace})
				</p>
			</div>

			<div
				class="p-4 rounded-2xl bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] space-y-1.5"
			>
				<p class="text-[11px] font-medium text-zinc-500 dark:text-zinc-400">24h MCP Traffic</p>
				<p
					class="text-2xl font-semibold tracking-tight font-mono tabular-nums text-emerald-600 dark:text-emerald-400"
				>
					{overview.mcpCalls24h.toLocaleString()}
				</p>
				<p class="text-[11px] font-mono text-zinc-500 dark:text-zinc-400 truncate tabular-nums">
					{overview.toolTraffic24h.searchCount} search · {overview.toolTraffic24h.storeCount} store
					· {overview.toolTraffic24h.forgetCount} forget
				</p>
			</div>

			<div
				class="p-4 rounded-2xl bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] space-y-1.5"
			>
				<div class="flex items-center justify-between gap-2">
					<p class="text-[11px] font-medium text-zinc-500 dark:text-zinc-400">
						Avg Tool Latency
					</p>
					<span class="text-[11px] font-mono text-zinc-500 dark:text-zinc-400 tabular-nums">
						Err {overview.toolTraffic24h.errorRatePct}%
					</span>
				</div>
				<p
					class="text-2xl font-semibold tracking-tight font-mono tabular-nums text-amber-600 dark:text-amber-400"
				>
					{overview.toolTraffic24h.avgLatencyMs} ms
				</p>
				<p class="text-[11px] font-mono text-zinc-500 dark:text-zinc-400 truncate tabular-nums">
					OAuth: {overview.activeOAuthTokens} · PAT: {overview.activePatTokens} active
				</p>
			</div>

			<div
				class="p-4 rounded-2xl bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] space-y-2"
			>
				<div class="flex items-center justify-between">
					<p class="text-[11px] font-medium text-zinc-500 dark:text-zinc-400">
						Memory Footprint (cgroup)
					</p>
					<span class="text-[11px] font-mono text-zinc-600 dark:text-zinc-300 tabular-nums">
						{ramPct}%
					</span>
				</div>
				<p
					class="text-2xl font-semibold tracking-tight font-mono tabular-nums text-zinc-900 dark:text-zinc-100"
				>
					{overview.workingSetMb} MB
				</p>
				<div class="h-2 w-full rounded-full bg-zinc-200 dark:bg-[#27272a] overflow-hidden">
					<div
						class="h-full rounded-full bg-gradient-to-r from-indigo-500 to-amber-500 transition-all duration-300"
						style="width: {ramPct}%"
					></div>
				</div>
				<p class="text-[11px] font-mono text-zinc-500 dark:text-zinc-400 truncate tabular-nums">
					Limit: {overview.memoryLimitMb} MB · Heap: {overview.managedHeapMb} MB · Control DB {overview.sqliteControlPlaneHealthy
						? 'OK'
						: 'ERR'}
				</p>
			</div>
		</section>

		<!-- ROW 3: 24H TOOL TRAFFIC + CATEGORY DISTRIBUTION + TOP REPOS -->
		<section class="grid grid-cols-1 lg:grid-cols-4 gap-3">
			<!-- 24h MCP Tool Traffic -->
			<div
				class="lg:col-span-2 p-4 rounded-2xl bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] flex flex-col justify-between gap-3"
			>
				<div class="flex flex-wrap items-center justify-between gap-2">
					<div>
						<h3 class="text-xs font-semibold text-zinc-900 dark:text-zinc-100">
							24h MCP Tool Traffic
						</h3>
						<p class="text-[11px] text-zinc-500 dark:text-zinc-400">
							Live breakdown across search, store, forget, and denied/error invocations
						</p>
					</div>
					<div class="flex items-center gap-3 text-[11px] font-mono">
						<span class="flex items-center gap-1.5 text-zinc-600 dark:text-zinc-300">
							<span class="w-2 h-2 rounded-xs bg-indigo-500"></span>
							<span>search</span>
						</span>
						<span class="flex items-center gap-1.5 text-zinc-600 dark:text-zinc-300">
							<span class="w-2 h-2 rounded-xs bg-amber-500"></span>
							<span>store</span>
						</span>
						<span class="flex items-center gap-1.5 text-zinc-600 dark:text-zinc-300">
							<span class="w-2 h-2 rounded-xs bg-rose-500"></span>
							<span>denied</span>
						</span>
					</div>
				</div>

				<div class="h-44 flex items-end justify-around gap-4 pt-4 pb-1 px-2">
					{#each trafficBars as bar (bar.id)}
						<div
							class="flex-1 max-w-[92px] flex flex-col items-center gap-1.5 group cursor-default"
							title="{bar.label}: {bar.count.toLocaleString()} calls"
						>
							<span class="text-xs font-mono font-semibold tabular-nums {bar.textClass}">
								{bar.count.toLocaleString()}
							</span>
							<div
								class="w-full max-w-[36px] rounded-t-md transition-all {bar.barClass}"
								style="height: {bar.heightPx}px"
							></div>
							<span class="text-[10px] font-mono text-zinc-500 dark:text-zinc-400">
								{bar.short}
							</span>
						</div>
					{/each}
				</div>
			</div>

			<!-- Category Distribution -->
			<div
				class="p-4 rounded-2xl bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] space-y-3"
			>
				<div class="flex items-center justify-between gap-2">
					<h3 class="text-xs font-semibold text-zinc-900 dark:text-zinc-100">
						Category Distribution
					</h3>
					<span class="text-[10px] font-mono text-zinc-400 dark:text-zinc-500">
						Click to filter
					</span>
				</div>
				{#if categoryRows.length === 0}
					<p class="text-xs text-zinc-500 dark:text-zinc-400 py-4 text-center">
						No categorized memories yet.
					</p>
				{:else}
					<div class="space-y-2.5">
						{#each categoryRows as row, idx (`${row.category}:${idx}`)}
							<button
								type="button"
								onclick={() => onFilterExplorer({ category: row.category })}
								class="w-full text-left group focus:outline-none focus:ring-2 focus:ring-indigo-500 rounded"
							>
								<div class="flex items-center justify-between text-xs mb-1">
									<span
										class="font-mono text-zinc-700 dark:text-zinc-300 group-hover:text-indigo-500 transition-colors"
									>
										{row.category}
									</span>
									<span class="font-mono text-zinc-500 dark:text-zinc-400 tabular-nums">
										{row.count} ({row.pct}%)
									</span>
								</div>
								<div
									class="h-1.5 rounded-full bg-zinc-100 dark:bg-[#27272a] overflow-hidden"
								>
									<div
										class="h-full rounded-full bg-indigo-500 group-hover:bg-indigo-400 transition-all"
										style="width: {row.pct}%"
									></div>
								</div>
							</button>
						{/each}
					</div>
				{/if}
			</div>

			<!-- Top Repos & Vault Folders -->
			<div
				class="p-4 rounded-2xl bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] space-y-3"
			>
				<h3 class="text-xs font-semibold text-zinc-900 dark:text-zinc-100">
					Top Repos &amp; Vault Folders
				</h3>
				{#if topRepoRows.length === 0}
					<p class="text-xs text-zinc-500 dark:text-zinc-400 py-4 text-center">
						No repositories indexed yet.
					</p>
				{:else}
					<div class="space-y-2">
						{#each topRepoRows as repo, idx (`${repo.repoName}:${idx}`)}
							<button
								type="button"
								onclick={() => onFilterExplorer({ repoName: repo.repoName })}
								class="w-full flex items-center justify-between gap-2 px-2.5 py-2 rounded-lg bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a] hover:border-indigo-500/40 transition-colors text-left"
							>
								<span class="text-xs font-mono text-zinc-800 dark:text-zinc-200 truncate">
									{repo.repoName}
								</span>
								<span class={badgeClasses('amber')}>{repo.count} hits</span>
							</button>
						{/each}
					</div>
				{/if}
			</div>
		</section>

		<!-- ROW 4: NAMESPACES TABLE + RECENT ACTIVITY -->
		<section class="grid grid-cols-1 xl:grid-cols-12 gap-3">
			<div
				class="xl:col-span-7 rounded-2xl bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] overflow-hidden flex flex-col"
			>
				<div
					class="px-4 py-3 border-b border-zinc-200 dark:border-[#27272a] flex items-center justify-between gap-2"
				>
					<div>
						<h3 class="text-xs font-semibold text-zinc-900 dark:text-zinc-100">
							Active {nsEntity}s
						</h3>
						<p class="text-[11px] text-zinc-500 dark:text-zinc-400">
							Provider-discovered {nsEntity.toLowerCase()}s with read/write mode and vector telemetry
						</p>
					</div>
					<span class={badgeClasses(overview.storageHealthy ? 'emerald' : 'rose')}>
						{overview.storageHealthy ? 'Healthy' : 'Degraded'}
					</span>
				</div>

				{#if overview.namespaces.length === 0}
					<div class="p-6 text-center text-xs text-zinc-500 dark:text-zinc-400">
						No {nsEntity.toLowerCase()}s discovered yet.
					</div>
				{:else}
					<div class="overflow-x-auto">
						<table class="w-full text-left border-collapse">
							<thead
								class="bg-zinc-50 dark:bg-[#09090b] border-b border-zinc-200 dark:border-[#27272a] text-[10px] font-mono uppercase tracking-wider text-zinc-500 dark:text-zinc-400"
							>
								<tr>
									<th class="px-4 py-2">{nsEntity}</th>
									<th class="px-3 py-2">Mode</th>
									<th class="px-3 py-2">Vector</th>
									<th class="px-3 py-2 text-right">Records</th>
									<th class="px-4 py-2 text-right">Action</th>
								</tr>
							</thead>
							<tbody class="divide-y divide-zinc-100 dark:divide-[#27272a] text-xs">
								{#each overview.namespaces as ns, idx (`${ns.name}:${idx}`)}
									<tr class="hover:bg-zinc-50 dark:hover:bg-[#09090b]/50 transition-colors">
										<td class="px-4 py-2.5 font-mono font-medium text-zinc-900 dark:text-zinc-100 whitespace-nowrap">
											{ns.name}
										</td>
										<td class="px-3 py-2.5 whitespace-nowrap">
											<span class={badgeClasses(namespaceModeTone(ns.mode, ns.badge))}>
												{namespaceModeLabel(ns.mode, ns.badge)}
											</span>
										</td>
										<td class="px-3 py-2.5 font-mono text-[11px] text-zinc-500 dark:text-zinc-400 whitespace-nowrap">
											{ns.vectorSize ? `${ns.vectorSize}d ${ns.vectorDistance ?? ''}` : 'Lexical / FTS'}
										</td>
										<td class="px-3 py-2.5 text-right font-mono tabular-nums font-medium">
											{ns.count.toLocaleString()}
										</td>
										<td class="px-4 py-2.5 text-right whitespace-nowrap">
											<button
												type="button"
												onclick={() => onExploreNamespace(ns.name)}
												class="px-2.5 py-1 rounded-lg text-[11px] font-medium bg-indigo-500/10 hover:bg-indigo-500/20 text-indigo-700 dark:text-indigo-300 border border-indigo-500/25 transition-colors"
											>
												Explore →
											</button>
										</td>
									</tr>
								{/each}
							</tbody>
						</table>
					</div>
				{/if}
			</div>

			<div
				class="xl:col-span-5 rounded-2xl bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] overflow-hidden flex flex-col"
			>
				<div
					class="px-4 py-3 border-b border-zinc-200 dark:border-[#27272a] flex items-center justify-between gap-2"
				>
					<div>
						<h3 class="text-xs font-semibold text-zinc-900 dark:text-zinc-100">
							Recent Activity
						</h3>
						<p class="text-[11px] text-zinc-500 dark:text-zinc-400">
							Sanitized MCP, OAuth, mirror, and operator events
						</p>
					</div>
					<button
						type="button"
						onclick={() => onNavigate('audit')}
						class="text-xs font-medium text-indigo-600 dark:text-indigo-400 hover:underline shrink-0"
					>
						View all →
					</button>
				</div>

				{#if overview.recentActivity.length === 0}
					<div class="p-6 text-center text-xs text-zinc-500 dark:text-zinc-400">
						No recent activity recorded yet.
					</div>
				{:else}
					<ul class="divide-y divide-zinc-100 dark:divide-[#27272a] flex-1">
						{#each overview.recentActivity as item (item.id)}
							<li class="px-4 py-2.5 flex items-center justify-between gap-3 text-xs">
								<div class="min-w-0">
									<div class="flex items-center gap-1.5 min-w-0">
										<span class={outcomeBadgeClasses(item.outcome)}>{item.outcome}</span>
										<span class="font-mono font-medium text-zinc-900 dark:text-zinc-100 truncate">
											{item.action}
										</span>
										<span class="text-[11px] text-zinc-500 dark:text-zinc-400 truncate">
											· {item.clientLabel}
										</span>
									</div>
									<p class="text-[11px] font-mono text-zinc-500 dark:text-zinc-400 truncate mt-0.5">
										{item.detail}
									</p>
								</div>
								<div class="text-right shrink-0 font-mono text-[10px] text-zinc-500 tabular-nums">
									<p title={formatUtcTimestamp(item.timestampUtc)}>
										{formatRelativeTime(item.timestampUtc)}
									</p>
									<p>{item.latencyMs}ms</p>
								</div>
							</li>
						{/each}
					</ul>
				{/if}
			</div>
		</section>
	{/if}
</div>
