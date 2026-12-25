<script lang="ts">
	import { EXTERNAL_LINKS } from '#lib/constants.ts';
	import { appState } from '#lib/state.svelte.ts';

	let dialogEl: HTMLDialogElement | undefined = $state();

	$effect(() => {
		if (!dialogEl) return;
		if (appState.supportOpen && !dialogEl.open) {
			dialogEl.showModal();
		} else if (!appState.supportOpen && dialogEl.open) {
			dialogEl.close();
		}
	});

	function handleClose() {
		appState.supportOpen = false;
	}

	function handleBackdropClick(e: MouseEvent) {
		if (e.target === dialogEl) {
			appState.supportOpen = false;
		}
	}
</script>

<dialog
	bind:this={dialogEl}
	class="m-auto w-[min(448px,calc(100vw-24px))] rounded-2xl border border-zinc-300 bg-white p-0 text-zinc-900 shadow-2xl dark:border-zinc-700 dark:bg-obsidian-surface dark:text-zinc-100"
	aria-labelledby="support-modal-title"
	onclose={handleClose}
	onclick={handleBackdropClick}
>
	<div
		class="flex items-center justify-between gap-3 border-b border-zinc-200 px-4 py-3.5 dark:border-zinc-800"
	>
		<strong id="support-modal-title" class="text-sm font-bold text-zinc-950 dark:text-zinc-100">
			{appState.t.supModalTitle}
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
			{appState.t.supModalDesc}
		</p>
		<div class="flex flex-col gap-2.5">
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
						aria-hidden="true"
					>
						<path
							d="M10 2v2M14 2v2M16 8a1 1 0 0 1 1 1v8a4 4 0 0 1-4 4H7a4 4 0 0 1-4-4V9a1 1 0 0 1 1-1h14a4 4 0 1 1 0 8h-1"
						/>
					</svg>
					<span>{appState.t.supModalKofi}</span>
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
						aria-hidden="true"
					>
						<path
							d="M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z"
						/>
					</svg>
					<span>{appState.t.supModalTrakteer}</span>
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
	</div>
</dialog>
