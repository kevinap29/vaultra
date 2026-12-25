<script lang="ts">
	import { parseInlineCode } from '#lib/changelog.ts';
	import { QUICK_START_STEPS } from '#lib/constants.ts';
	import { docHref } from '#lib/paths.ts';
	import { appState } from '#lib/state.svelte.ts';
	import { CONTAINER, INLINE_CODE, SECTION, SECTION_KICKER, SECTION_TITLE } from '#lib/ui/styles.ts';

	let t = $derived(appState.t);
	let lang = $derived(appState.lang);
	let installGuideHref = $derived(docHref(lang, 'installation-update'));
</script>

<section class={SECTION}>
	<div class={CONTAINER}>
		<div class="mb-8 flex flex-wrap items-end justify-between gap-4">
			<div>
				<span class={SECTION_KICKER}>{t.qsKicker}</span>
				<h2 class={SECTION_TITLE}>{t.qsTitle}</h2>
			</div>
			<a
				href={installGuideHref}
				class="text-sm font-semibold text-indigo-600 hover:underline dark:text-vaultra-soft"
			>
				{t.qsReadDocs}
			</a>
		</div>

		<div class="grid grid-cols-1 gap-4 md:grid-cols-3">
			{#each QUICK_START_STEPS as item (item.step)}
				<div
					class="flex flex-col justify-between rounded-xl border border-zinc-200 bg-white p-5 dark:border-zinc-800 dark:bg-obsidian-surface"
				>
					<div>
						<span class="font-mono text-xs font-bold text-indigo-600 dark:text-vaultra-soft">
							STEP {item.step}
						</span>
						<h3 class="mt-1.5 text-base font-bold text-zinc-950 dark:text-zinc-100">
							{lang === 'en' ? item.titleEn : item.titleId}
						</h3>
						<p class="mt-1.5 text-xs leading-relaxed text-zinc-600 dark:text-zinc-400">
							{#each parseInlineCode(lang === 'en' ? item.descEn : item.descId) as part, idx (idx)}
								{#if part.isCode}
									<code class={INLINE_CODE}>{part.text}</code>
								{:else}
									{part.text}
								{/if}
							{/each}
						</p>
					</div>

					<div
						class="mt-4 flex items-center justify-between gap-2 rounded-lg border border-zinc-200 bg-zinc-50 px-3 py-2 dark:border-zinc-800 dark:bg-obsidian-code"
					>
						<code class="truncate font-mono text-xs text-indigo-700 dark:text-vaultra-soft">
							{item.cmd}
						</code>
						<button
							type="button"
							class="shrink-0 cursor-pointer rounded border border-zinc-300 bg-white px-2 py-0.5 text-[11px] font-semibold text-zinc-700 transition-colors hover:border-indigo-500 hover:text-indigo-600 dark:border-zinc-700 dark:bg-obsidian-surface dark:text-zinc-300 dark:hover:border-vaultra-soft dark:hover:text-vaultra-soft"
							aria-label={`Copy command ${item.cmd}`}
							onclick={() => appState.copyText(item.cmd)}
						>
							{t.copyLabel}
						</button>
					</div>
				</div>
			{/each}
		</div>
	</div>
</section>
