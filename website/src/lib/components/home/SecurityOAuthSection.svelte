<script lang="ts">
	import { SECURITY_CARDS } from '#lib/constants.ts';
	import { appState } from '#lib/state.svelte.ts';
	import { CONTAINER, SECTION, SECTION_TITLE } from '#lib/ui/styles.ts';

	let t = $derived(appState.t);
	let lang = $derived(appState.lang);
</script>

<section class={SECTION}>
	<div class={CONTAINER}>
		<div class="mb-8 max-w-2xl">
			<span class="font-mono text-xs font-semibold tracking-wider text-rose-600 uppercase dark:text-rose-400">
				{t.secKicker}
			</span>
			<h2 class={SECTION_TITLE}>{t.secTitle}</h2>
		</div>

		<div class="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-3">
			{#each SECURITY_CARDS as card (card.titleEn)}
				<div
					class="rounded-xl border border-zinc-200 bg-white p-5 dark:border-zinc-800 dark:bg-obsidian-surface"
				>
					<div class="flex items-center justify-between gap-2">
						<h3 class="text-sm font-bold text-zinc-950 dark:text-zinc-100">
							{lang === 'en' ? card.titleEn : card.titleId}
						</h3>
						<span
							class="shrink-0 rounded-full border border-rose-500/30 bg-rose-500/10 px-2 py-0.5 font-mono text-[10px] font-semibold text-rose-700 dark:text-rose-400"
						>
							{card.badge}
						</span>
					</div>
					<p class="mt-2.5 text-xs leading-relaxed text-zinc-600 dark:text-zinc-400">
						{lang === 'en' ? card.descEn : card.descId}
					</p>
				</div>
			{/each}
		</div>
	</div>
</section>
