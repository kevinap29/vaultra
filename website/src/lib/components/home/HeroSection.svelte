<script lang="ts">
	import {
		DEFAULT_DOC_SLUG,
		INSTALL_SNIPPETS,
		type InstallTabId
	} from '#lib/constants.ts';
	import { changelogHref, demoHref, docHref } from '#lib/paths.ts';
	import { appState } from '#lib/state.svelte.ts';
	import { CONTAINER, HERO_GLOW } from '#lib/ui/styles.ts';

	let installTab = $state<InstallTabId>('win');

	let activeSnippet = $derived(
		INSTALL_SNIPPETS.find((item) => item.id === installTab) ?? INSTALL_SNIPPETS[0]
	);
	let t = $derived(appState.t);
	let quickStartUrl = $derived(docHref(appState.lang, DEFAULT_DOC_SLUG));
</script>

<div class="{HERO_GLOW} py-10 sm:py-14 lg:py-16">
	<div
		class="{CONTAINER} grid grid-cols-1 items-center gap-10 lg:grid-cols-[minmax(0,1.08fr)_minmax(0,0.92fr)] lg:gap-12"
	>
		<div class="min-w-0">
			<div class="mb-4 flex flex-wrap items-center gap-2">
				<span
					class="inline-flex items-center gap-1.5 rounded-full border border-indigo-500/30 bg-indigo-500/10 px-2.5 py-0.5 text-[11px] font-semibold text-indigo-700 dark:text-vaultra-soft"
				>
					Apache-2.0
				</span>
				<span
					class="inline-flex items-center gap-1.5 rounded-full border border-zinc-300 bg-white px-2.5 py-0.5 font-mono text-[11px] font-semibold text-zinc-700 dark:border-zinc-700 dark:bg-obsidian-surface dark:text-zinc-300"
				>
					.NET 10
				</span>
				<span
					class="inline-flex items-center gap-1.5 rounded-full border border-emerald-500/30 bg-emerald-500/10 px-2.5 py-0.5 text-[11px] font-semibold text-emerald-700 dark:text-emerald-400"
				>
					Zero-Dep SQLite
				</span>
				<span
					class="inline-flex items-center gap-1.5 rounded-full border border-amber-500/30 bg-amber-500/10 px-2.5 py-0.5 font-mono text-[11px] font-semibold text-amber-700 tabular-nums dark:text-vaultra-amber"
				>
					{t.heroBadgeTests}
				</span>
			</div>

			<h1
				class="text-[clamp(28px,5vw,48px)] leading-[1.12] font-extrabold tracking-[-0.03em] text-zinc-950 dark:text-zinc-100"
			>
				{t.heroTitlePre}<span class="text-indigo-600 dark:text-vaultra-soft"
					>{t.heroTitleAccent}</span
				>
			</h1>
			<p class="mt-4 max-w-[580px] text-base leading-relaxed text-zinc-600 dark:text-zinc-400">
				{t.heroSub}
			</p>

			<!-- Interactive Install / Run Snippet Box -->
			<div
				class="mt-6 overflow-hidden rounded-xl border border-zinc-300 bg-white shadow-sm dark:border-zinc-700 dark:bg-obsidian-surface"
			>
				<div
					class="flex flex-wrap items-center justify-between gap-2 border-b border-zinc-200 bg-zinc-100 px-3 py-2 dark:border-zinc-800 dark:bg-obsidian-elevated"
				>
					<div class="inline-flex flex-wrap items-center gap-1" role="tablist" aria-label="Install and Run Modes">
						{#each INSTALL_SNIPPETS as tab (tab.id)}
							<button
								type="button"
								role="tab"
								aria-selected={installTab === tab.id}
								class="cursor-pointer rounded-md px-2.5 py-1 text-xs font-semibold transition-colors {installTab ===
								tab.id
									? 'bg-white text-zinc-950 shadow-xs dark:bg-obsidian-surface dark:text-zinc-100'
									: 'bg-transparent text-zinc-500 hover:text-zinc-900 dark:text-zinc-400 dark:hover:text-zinc-100'}"
								onclick={() => (installTab = tab.id)}
							>
								{tab.label}
							</button>
						{/each}
					</div>
					<span
						class="rounded-full border border-emerald-500/30 bg-emerald-500/10 px-2 py-0.5 font-mono text-[10px] font-semibold text-emerald-700 dark:text-emerald-400"
					>
						{activeSnippet.badge}
					</span>
				</div>
				<div class="flex items-center justify-between gap-3 bg-zinc-50 px-3.5 py-3 dark:bg-obsidian-code">
					<code
						class="min-w-0 flex-1 overflow-x-auto font-mono text-[12.5px] whitespace-nowrap text-indigo-700 dark:text-vaultra-soft"
					>
						{activeSnippet.cmd}
					</code>
					<button
						type="button"
						class="shrink-0 cursor-pointer rounded-md border border-zinc-300 bg-white px-2.5 py-1 text-xs font-semibold text-zinc-700 transition-colors hover:border-indigo-500 hover:text-indigo-600 dark:border-zinc-700 dark:bg-obsidian-surface dark:text-zinc-200 dark:hover:border-vaultra-soft dark:hover:text-vaultra-soft"
						aria-label="Copy install command"
						onclick={() => appState.copyText(activeSnippet.cmd)}
					>
						{t.copyLabel}
					</button>
				</div>
			</div>

			<div class="mt-6 flex flex-wrap items-center gap-3">
				<a
					href={quickStartUrl}
					class="inline-flex items-center gap-2 rounded-lg bg-indigo-600 px-4 py-2.5 text-sm font-semibold text-white shadow-sm transition-colors hover:bg-indigo-500 dark:bg-vaultra-indigo dark:hover:bg-indigo-500"
				>
					<span>{t.ctaGetStarted}</span>
					<svg
						width="15"
						height="15"
						viewBox="0 0 24 24"
						fill="none"
						stroke="currentColor"
						stroke-width="2"
						stroke-linecap="round"
						stroke-linejoin="round"
						aria-hidden="true"
					>
						<path d="M5 12h14" />
						<path d="m12 5 7 7-7 7" />
					</svg>
				</a>
				<a
					href={demoHref()}
					class="inline-flex items-center gap-2 rounded-lg border border-zinc-300 bg-white px-4 py-2.5 text-sm font-semibold text-zinc-800 transition-colors hover:border-zinc-400 hover:bg-zinc-50 dark:border-zinc-700 dark:bg-obsidian-surface dark:text-zinc-100 dark:hover:border-zinc-600 dark:hover:bg-obsidian-elevated"
				>
					<span>{t.ctaLiveDemo}</span>
				</a>
				<a
					href={changelogHref()}
					class="inline-flex items-center gap-1.5 rounded-lg px-3 py-2.5 text-sm font-semibold text-zinc-600 transition-colors hover:text-indigo-600 dark:text-zinc-400 dark:hover:text-vaultra-soft"
				>
					<span>{t.ctaChangelog}</span>
				</a>
			</div>
		</div>

		<!-- Hero Right Preview Card: Hybrid RRF Memory Pipeline Preview -->
		<div
			class="min-w-0 overflow-hidden rounded-2xl border border-zinc-300 bg-white shadow-md dark:border-zinc-700 dark:bg-obsidian-surface"
		>
			<div
				class="flex flex-wrap items-center justify-between gap-2 border-b border-zinc-200 bg-zinc-100 px-3.5 py-2.5 dark:border-zinc-800 dark:bg-obsidian-elevated"
			>
				<div class="flex items-center gap-1.5">
					<span class="h-2.5 w-2.5 rounded-full bg-rose-400"></span>
					<span class="h-2.5 w-2.5 rounded-full bg-amber-400"></span>
					<span class="h-2.5 w-2.5 rounded-full bg-emerald-400"></span>
					<span class="ml-1.5 font-mono text-xs text-zinc-600 dark:text-zinc-400">
						127.0.0.1:8100 — /mcp
					</span>
				</div>
				<span
					class="rounded-full border border-emerald-500/30 bg-emerald-500/10 px-2.5 py-0.5 font-mono text-[11px] font-semibold text-emerald-700 dark:text-emerald-400"
				>
					SecretGuard Clean
				</span>
			</div>
			<div class="space-y-3 p-4">
				<div class="flex flex-wrap items-center justify-between gap-2">
					<div>
						<div class="font-mono text-[13px] font-bold text-zinc-900 dark:text-zinc-100">
							memory_search
						</div>
						<div class="font-mono text-[11.5px] text-zinc-500 dark:text-zinc-400">
							sqlite (FTS5 + bge-small-en-v1.5 INT8 RRF)
						</div>
					</div>
					<span
						class="rounded-full border border-indigo-500/30 bg-indigo-500/10 px-2.5 py-0.5 font-mono text-[11px] font-semibold text-indigo-700 dark:text-vaultra-soft"
					>
						PKCE S256
					</span>
				</div>
				<div
					class="overflow-x-auto rounded-lg border border-zinc-200 bg-zinc-50 p-3 font-mono text-[11.5px] leading-relaxed dark:border-zinc-800 dark:bg-obsidian-code"
				>
					<div class="text-zinc-500">// Query: "oauth pkce redirect uri canonicalization"</div>
					<div class="mt-1 text-indigo-700 dark:text-vaultra-soft">
						[0.941 RRF] id: mem_8f2a9c · kind: decision
					</div>
					<div class="text-zinc-700 dark:text-zinc-300">
						&nbsp;&nbsp;Narrowed Option A AllowedRedirectUriPatterns
					</div>
					<div class="text-zinc-700 dark:text-zinc-300">
						&nbsp;&nbsp;with canonicalized redirect URI persistence.
					</div>
					<div class="mt-2 text-amber-700 dark:text-vaultra-amber">
						[0.884 RRF] id: mem_3d14e0 · kind: architecture
					</div>
					<div class="text-zinc-700 dark:text-zinc-300">
						&nbsp;&nbsp;Dual RFC 9728 + RFC 8414 metadata discovery
					</div>
					<div class="text-zinc-700 dark:text-zinc-300">
						&nbsp;&nbsp;on stateless Streamable HTTP /mcp endpoint.
					</div>
				</div>
				<div
					class="flex flex-wrap items-center justify-between gap-2 pt-1 text-[11.5px] text-zinc-500 dark:text-zinc-400"
				>
					<span class="font-mono">RAM: ~186 MB · SQLite WAL</span>
					<span class="font-mono text-emerald-700 dark:text-emerald-400">12.4 ms local lookup</span>
				</div>
			</div>
		</div>
	</div>
</div>
