<script lang="ts">
	import { EXTERNAL_LINKS } from '#lib/constants.ts';
	import { appState } from '#lib/state.svelte.ts';
	import { BTN_KOFI, BTN_TRAKTEER, CONTAINER } from '#lib/ui/styles.ts';

	let t = $derived(appState.t);
</script>

<section class="py-12 sm:py-16">
	<div class={CONTAINER}>
		<div
			class="flex min-w-0 flex-wrap items-center justify-between gap-5 rounded-2xl border border-zinc-300 bg-white px-5 py-6 shadow-sm sm:gap-8 sm:p-8 dark:border-zinc-700 dark:bg-obsidian-surface"
		>
			<div class="min-w-0 max-w-[640px]">
				<span
					class="inline-flex items-center rounded-full border border-indigo-500/30 bg-indigo-500/10 px-2.5 py-0.5 font-mono text-[11px] font-semibold text-indigo-700 dark:text-vaultra-soft"
				>
					{t.supKicker}
				</span>
				<h2 class="mt-2.5 text-2xl font-bold tracking-tight text-zinc-950 dark:text-zinc-100">
					{t.supTitle}
				</h2>
				<p class="mt-2 text-[14.5px] leading-relaxed text-zinc-600 dark:text-zinc-400">
					{t.supDesc}
				</p>
			</div>

			<div class="flex w-full min-w-0 max-w-full flex-col gap-3 sm:w-auto sm:flex-row sm:flex-wrap">
				<a
					href={EXTERNAL_LINKS.kofi}
					target="_blank"
					rel="noopener noreferrer"
					class="{BTN_KOFI} w-full sm:w-auto"
				>
					<svg
						width="15"
						height="15"
						viewBox="0 0 24 24"
						fill="none"
						stroke="currentColor"
						stroke-width="2"
						stroke-linecap="round"
						stroke-linejoin="round"
						class="shrink-0"
						aria-hidden="true"
					>
						<path
							d="M10 2v2M14 2v2M16 8a1 1 0 0 1 1 1v8a4 4 0 0 1-4 4H7a4 4 0 0 1-4-4V9a1 1 0 0 1 1-1h14a4 4 0 1 1 0 8h-1"
						/>
					</svg>
					<span>{t.supKofi}</span>
				</a>
				<a
					href={EXTERNAL_LINKS.trakteer}
					target="_blank"
					rel="noopener noreferrer"
					class="{BTN_TRAKTEER} w-full sm:w-auto"
				>
					<svg
						width="15"
						height="15"
						viewBox="0 0 24 24"
						fill="none"
						stroke="currentColor"
						stroke-width="2"
						stroke-linecap="round"
						stroke-linejoin="round"
						class="shrink-0"
						aria-hidden="true"
					>
						<path
							d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z"
						/>
					</svg>
					<span>{t.supTrakteer}</span>
				</a>
			</div>
		</div>
	</div>
</section>
