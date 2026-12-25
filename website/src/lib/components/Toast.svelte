<script lang="ts">
	import { appState } from '#lib/state.svelte.ts';
</script>

{#if appState.toastMessage}
	<div
		class="pointer-events-none fixed right-5 bottom-5 z-50 inline-flex items-center gap-2 rounded-lg border border-emerald-500/30 bg-zinc-900 px-3.5 py-2 text-xs font-semibold text-emerald-300 shadow-lg dark:bg-obsidian-elevated"
		role="status"
		aria-live="polite"
	>
		<svg
			width="14"
			height="14"
			viewBox="0 0 24 24"
			fill="none"
			stroke="currentColor"
			stroke-width="2.5"
			aria-hidden="true"
		>
			<polyline points="20 6 9 17 4 12" />
		</svg>
		<span>{appState.toastMessage}</span>
	</div>
{/if}
