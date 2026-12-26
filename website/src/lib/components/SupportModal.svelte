<script lang="ts">
	import type { Attachment } from 'svelte/attachments';
	import { EXTERNAL_LINKS } from '#lib/constants.ts';
	import { appState } from '#lib/state.svelte.ts';

	let t = $derived(appState.t);

	const modalDialog: Attachment<HTMLDialogElement> = (el) => {
		if (appState.supportOpen && !el.open) {
			el.showModal();
		} else if (!appState.supportOpen && el.open) {
			el.close();
		}

		return () => {
			if (el.open) {
				el.close();
			}
		};
	};

	function handleClose() {
		appState.supportOpen = false;
	}

	function handleBackdropClick(e: MouseEvent) {
		if (e.target === e.currentTarget) {
			appState.supportOpen = false;
		}
	}
</script>

<dialog
	{@attach modalDialog}
	class="m-auto w-[min(480px,calc(100vw-24px))] rounded-2xl border border-zinc-300 bg-white p-0 text-zinc-900 shadow-2xl dark:border-zinc-700 dark:bg-obsidian-surface dark:text-zinc-100"
	aria-labelledby="support-modal-title"
	onclose={handleClose}
	onclick={handleBackdropClick}
>
	<div
		class="flex items-center justify-between gap-3 border-b border-zinc-200 px-4 py-3.5 dark:border-zinc-800"
	>
		<strong id="support-modal-title" class="text-sm font-bold text-zinc-950 dark:text-zinc-100">
			{t.supModalTitle}
		</strong>
		<button
			type="button"
			class="inline-flex h-7 w-7 cursor-pointer items-center justify-center rounded-md border border-zinc-300 bg-white text-zinc-600 transition-colors hover:text-zinc-900 dark:border-zinc-700 dark:bg-obsidian-elevated dark:text-zinc-300 dark:hover:text-zinc-100"
			aria-label="Close Support Modal"
			onclick={() => (appState.supportOpen = false)}
		>
			<svg
				width="14"
				height="14"
				viewBox="0 0 24 24"
				fill="none"
				stroke="currentColor"
				stroke-width="2"
				stroke-linecap="round"
				stroke-linejoin="round"
				aria-hidden="true"
			>
				<path d="M18 6 6 18M6 6l12 12" />
			</svg>
		</button>
	</div>
	<div class="p-4 sm:p-5">
		<p class="mb-4 text-sm leading-relaxed text-zinc-600 dark:text-zinc-400">
			{t.supModalDesc}
		</p>
		<div class="flex flex-col gap-2.5">
			<a
				href={EXTERNAL_LINKS.githubSponsors}
				target="_blank"
				rel="noopener noreferrer"
				class="flex w-full items-center justify-between rounded-xl border border-pink-600 bg-pink-600 px-4 py-3 text-sm font-semibold text-white shadow-sm transition-colors hover:border-pink-500 hover:bg-pink-500 dark:border-pink-500 dark:bg-pink-600 dark:hover:border-pink-400 dark:hover:bg-pink-500"
			>
				<span class="flex items-center gap-2.5">
					<svg
						width="16"
						height="16"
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
					<span>{t.supModalGithubSponsors}</span>
				</span>
				<svg
					width="14"
					height="14"
					viewBox="0 0 24 24"
					fill="none"
					stroke="currentColor"
					stroke-width="2"
					stroke-linecap="round"
					stroke-linejoin="round"
					class="shrink-0"
					aria-hidden="true"
				>
					<path d="M7 17 17 7M7 7h10v10" />
				</svg>
			</a>
			<a
				href={EXTERNAL_LINKS.kofi}
				target="_blank"
				rel="noopener noreferrer"
				class="flex w-full items-center justify-between rounded-xl border border-amber-500/40 bg-amber-500/10 px-4 py-3 text-sm font-semibold text-amber-800 transition-colors hover:border-amber-500 hover:bg-amber-500/20 dark:text-vaultra-amber"
			>
				<span class="flex items-center gap-2.5">
					<svg
						width="16"
						height="16"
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
					<span>{t.supModalKofi}</span>
				</span>
				<svg
					width="14"
					height="14"
					viewBox="0 0 24 24"
					fill="none"
					stroke="currentColor"
					stroke-width="2"
					stroke-linecap="round"
					stroke-linejoin="round"
					class="shrink-0"
					aria-hidden="true"
				>
					<path d="M7 17 17 7M7 7h10v10" />
				</svg>
			</a>
			<a
				href={EXTERNAL_LINKS.trakteer}
				target="_blank"
				rel="noopener noreferrer"
				class="flex w-full items-center justify-between rounded-xl border border-rose-500/40 bg-rose-500/10 px-4 py-3 text-sm font-semibold text-rose-700 transition-colors hover:border-rose-500 hover:bg-rose-500/20 dark:text-rose-400"
			>
				<span class="flex items-center gap-2.5">
					<svg
						width="16"
						height="16"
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
					<span>{t.supModalTrakteer}</span>
				</span>
				<svg
					width="14"
					height="14"
					viewBox="0 0 24 24"
					fill="none"
					stroke="currentColor"
					stroke-width="2"
					stroke-linecap="round"
					stroke-linejoin="round"
					class="shrink-0"
					aria-hidden="true"
				>
					<path d="M7 17 17 7M7 7h10v10" />
				</svg>
			</a>
		</div>

		<div class="mt-4 border-t border-zinc-200 pt-3.5 dark:border-zinc-800">
			<p class="text-xs leading-relaxed text-zinc-600 dark:text-zinc-400">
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
</dialog>
