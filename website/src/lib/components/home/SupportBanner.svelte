<script lang="ts">
	import { EXTERNAL_LINKS } from '#lib/constants.ts';
	import { appState } from '#lib/state.svelte.ts';
	import { BTN_GITHUB_SPONSORS, BTN_KOFI, BTN_TRAKTEER, CONTAINER } from '#lib/ui/styles.ts';

	let t = $derived(appState.t);
</script>

<section class="py-12 sm:py-16">
	<div class={CONTAINER}>
		<div
			class="flex min-w-0 flex-col gap-5 rounded-2xl border border-zinc-300 bg-white px-5 py-6 shadow-sm sm:gap-6 sm:p-8 dark:border-zinc-700 dark:bg-obsidian-surface"
		>
			<div class="flex min-w-0 flex-wrap items-center justify-between gap-5 sm:gap-8">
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
						href={EXTERNAL_LINKS.githubSponsors}
						target="_blank"
						rel="noopener noreferrer"
						class="{BTN_GITHUB_SPONSORS} w-full sm:w-auto"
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
						<span>{t.supGithubSponsors}</span>
					</a>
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
							<rect x="3" y="8" width="18" height="4" rx="1" />
							<path d="M12 8v13" />
							<path d="M19 12v7a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2v-7" />
							<path
								d="M7.5 8a2.5 2.5 0 0 1 0-5A4.8 8 0 0 1 12 8a4.8 8 0 0 1 4.5-5 2.5 2.5 0 0 1 0 5"
							/>
						</svg>
						<span>{t.supTrakteer}</span>
					</a>
				</div>
			</div>

			<div class="border-t border-zinc-200 pt-4 dark:border-zinc-800">
				<p class="text-xs leading-relaxed text-zinc-600 sm:text-[13px] dark:text-zinc-400">
					<strong class="font-semibold text-zinc-900 dark:text-zinc-200">{t.supCustomTitle}</strong>
					{t.supCustomPrefix}
					<a
						href={EXTERNAL_LINKS.discussions}
						target="_blank"
						rel="noopener noreferrer"
						class="font-medium text-indigo-600 underline decoration-indigo-500/40 underline-offset-2 transition-colors hover:text-indigo-500 hover:decoration-indigo-500 dark:text-vaultra-soft dark:hover:text-indigo-300"
					>{t.supDiscussions}</a>
					{t.supOr}
					<a
						href={EXTERNAL_LINKS.mainapidev}
						target="_blank"
						rel="noopener noreferrer"
						class="font-medium text-indigo-600 underline decoration-indigo-500/40 underline-offset-2 transition-colors hover:text-indigo-500 hover:decoration-indigo-500 dark:text-vaultra-soft dark:hover:text-indigo-300"
					>mainapidev.web.id</a>.
				</p>
			</div>
		</div>
	</div>
</section>
