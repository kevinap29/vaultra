<script lang="ts">
	import SeoHead from '#lib/components/SeoHead.svelte';
	import { demoAssetHref } from '#lib/paths.ts';
	import { buildWebApplicationJsonLd } from '#lib/seo.ts';
	import { appState } from '#lib/state.svelte.ts';
	import { CARD_SHADOW, CONTAINER, PILL_EMERALD, PILL_INDIGO } from '#lib/ui/styles.ts';

	const demoJsonLd = buildWebApplicationJsonLd();

	let viewport = $state<'desktop' | 'tablet'>('desktop');
	let demoHtmlUrl = $derived(demoAssetHref());
	let t = $derived(appState.t);
</script>

<SeoHead
	title={t.pageTitleDemo}
	description={t.demoDesc}
	canonicalPath="/demo/"
	lang={appState.lang}
	type="website"
	jsonLd={demoJsonLd}
/>

<section class="py-6 pb-12 sm:py-8 sm:pb-16">
	<div class={CONTAINER}>
		<div
			class="mb-4 flex flex-wrap items-center justify-between gap-3 rounded-xl border border-zinc-200 bg-white p-4 dark:border-zinc-800 dark:bg-obsidian-surface"
		>
			<div class="min-w-0 flex-[1_1_280px]">
				<div class="mb-1 flex flex-wrap items-center gap-2">
					<span class="{PILL_INDIGO} font-mono">{t.demoBadge}</span>
					<span class="font-mono text-xs text-zinc-500 dark:text-zinc-400">demo.html</span>
				</div>
				<h1 class="text-lg font-bold tracking-tight text-zinc-950 sm:text-xl dark:text-zinc-100">
					{t.demoTitle}
				</h1>
				<p class="mt-0.5 text-xs leading-relaxed text-zinc-600 sm:text-[13px] dark:text-zinc-400">
					{t.demoDesc}
				</p>
			</div>

			<div class="flex flex-wrap items-center gap-2">
				<div
					class="inline-flex rounded-md border border-zinc-300 bg-zinc-50 p-0.5 dark:border-zinc-700 dark:bg-obsidian-elevated"
					role="group"
					aria-label="Viewport Switcher"
				>
					<button
						type="button"
						aria-pressed={viewport === 'desktop'}
						class="cursor-pointer rounded px-2.5 py-1 text-xs font-semibold transition-colors {viewport ===
						'desktop'
							? 'bg-indigo-600 text-white'
							: 'text-zinc-600 hover:text-zinc-900 dark:text-zinc-300 dark:hover:text-zinc-100'}"
						onclick={() => (viewport = 'desktop')}
					>
						{t.demoDesktop}
					</button>
					<button
						type="button"
						aria-pressed={viewport === 'tablet'}
						class="cursor-pointer rounded px-2.5 py-1 text-xs font-semibold transition-colors {viewport ===
						'tablet'
							? 'bg-indigo-600 text-white'
							: 'text-zinc-600 hover:text-zinc-900 dark:text-zinc-300 dark:hover:text-zinc-100'}"
						onclick={() => (viewport = 'tablet')}
					>
						{t.demoTablet}
					</button>
				</div>

				<a
					href={demoHtmlUrl}
					target="_blank"
					rel="noopener noreferrer"
					class="inline-flex items-center gap-1.5 rounded-md bg-indigo-600 px-3 py-1.5 text-xs font-semibold text-white transition-colors hover:bg-indigo-500"
				>
					{t.demoFullscreen}
				</a>
			</div>
		</div>

		<div
			class="mx-auto overflow-hidden rounded-2xl border border-zinc-300 bg-white {CARD_SHADOW} transition-all duration-200 dark:border-zinc-700 dark:bg-obsidian-surface"
			style:max-width={viewport === 'tablet' ? '768px' : '100%'}
		>
			<div
				class="flex min-w-0 items-center justify-between gap-2 border-b border-zinc-200 bg-zinc-100 px-3.5 py-2.5 dark:border-zinc-800 dark:bg-obsidian-elevated"
			>
				<div class="flex shrink-0 items-center gap-1.5">
					<span class="h-2.5 w-2.5 rounded-full bg-rose-400"></span>
					<span class="h-2.5 w-2.5 rounded-full bg-amber-400"></span>
					<span class="h-2.5 w-2.5 rounded-full bg-emerald-400"></span>
				</div>
				<div
					class="min-w-0 max-w-[420px] flex-1 truncate rounded-md border border-zinc-200 bg-white px-2.5 py-1 text-center font-mono text-[11.5px] text-zinc-600 dark:border-zinc-800 dark:bg-obsidian-surface dark:text-zinc-400"
				>
					http://127.0.0.1:8100/ — Vaultra MCP Operator Dashboard
				</div>
				<span class="{PILL_EMERALD} shrink-0 font-mono">MOCK MODE</span>
			</div>

			<iframe
				src={demoHtmlUrl}
				title="Vaultra MCP Operator Dashboard Live Demo"
				class="block h-[720px] w-full border-0 bg-obsidian-canvas sm:h-[calc(100vh-165px)] sm:min-h-[720px]"
			></iframe>

			<div
				class="flex flex-wrap items-center justify-between gap-2 border-t border-zinc-200 bg-zinc-100 px-4 py-2.5 text-xs text-zinc-500 dark:border-zinc-800 dark:bg-obsidian-elevated dark:text-zinc-400"
			>
				<span>{t.demoFallbackNote}</span>
				<a
					href={demoHtmlUrl}
					target="_blank"
					rel="noopener noreferrer"
					class="font-mono text-indigo-600 hover:underline dark:text-vaultra-soft"
				>
					demo.html &#8599;
				</a>
			</div>
		</div>
	</div>
</section>
