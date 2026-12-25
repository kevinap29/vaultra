<script lang="ts">
	import { APP_VERSION } from '#lib/constants.ts';
	import { formatSemVerTag } from '#lib/format.ts';
	import VaultraLogo from './VaultraLogo.svelte';

	interface Props {
		loading: boolean;
		errorMessage: string | null;
		theme: 'dark' | 'light';
		appVersion?: string;
		onToggleTheme: () => void;
		onSubmit: (passphrase: string) => Promise<void>;
	}

	let {
		loading,
		errorMessage,
		theme,
		appVersion = APP_VERSION,
		onToggleTheme,
		onSubmit
	}: Props = $props();
	let passphrase = $state('');
	let localError = $state<string | null>(null);

	const displayedError = $derived(localError ?? errorMessage);
	const versionTag = $derived(formatSemVerTag(appVersion, APP_VERSION));

	async function handleSubmit(event: SubmitEvent) {
		event.preventDefault();
		localError = null;
		if (loading) return;
		if (!passphrase.trim()) {
			localError = 'Owner passphrase is required.';
			return;
		}
		await onSubmit(passphrase);
		passphrase = '';
	}
</script>

<div
	class="min-h-screen w-screen flex items-center justify-center p-4 bg-[#fafafa] dark:bg-[#09090b] text-zinc-900 dark:text-[#f4f4f5]"
>
	<div
		class="w-full max-w-md rounded-2xl bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] shadow-2xl p-6 space-y-5"
	>
		<div class="flex items-start justify-between gap-3">
			<div class="flex items-center gap-3">
				<div
					class="w-12 h-12 rounded-xl bg-indigo-500/10 border border-indigo-500/30 flex items-center justify-center shrink-0"
				>
					<VaultraLogo size={30} />
				</div>
				<div>
					<div class="flex items-center gap-2">
						<h1 class="text-base font-semibold tracking-tight text-zinc-900 dark:text-zinc-100">
							Vaultra MCP
						</h1>
						<span
							class="text-[10px] font-mono tabular-nums px-1.5 py-0.5 rounded bg-indigo-500/10 text-indigo-600 dark:text-indigo-300 border border-indigo-500/20"
						>
							{versionTag}
						</span>
					</div>
					<p class="text-xs text-zinc-500 dark:text-zinc-400 mt-0.5">
						Pluggable, Local-First Memory Vault for AI Agents.
					</p>
				</div>
			</div>

			<button
				type="button"
				onclick={onToggleTheme}
				aria-label="Toggle dark or light theme"
				title="Toggle dark or light theme"
				class="p-2 rounded-lg border border-zinc-200 dark:border-[#27272a] text-zinc-600 dark:text-zinc-300 hover:bg-zinc-100 dark:hover:bg-[#27272a] focus:outline-none focus:ring-2 focus:ring-indigo-500 transition-colors"
			>
				{#if theme === 'dark'}
					<svg
						class="w-4 h-4"
						viewBox="0 0 24 24"
						fill="none"
						stroke="currentColor"
						stroke-width="2"
						stroke-linecap="round"
						stroke-linejoin="round"
						aria-hidden="true"
					>
						<circle cx="12" cy="12" r="4" />
						<path
							d="M12 2v2M12 20v2m-7.07-17.07 1.41 1.41m11.32 11.32 1.41 1.41M2 12h2m16 0h2m-4.66-7.07 1.41-1.41M6.34 17.66l-1.41 1.41"
						/>
					</svg>
				{:else}
					<svg
						class="w-4 h-4"
						viewBox="0 0 24 24"
						fill="none"
						stroke="currentColor"
						stroke-width="2"
						stroke-linecap="round"
						stroke-linejoin="round"
						aria-hidden="true"
					>
						<path d="M12 3a6 6 0 0 0 9 9 9 9 0 1 1-9-9Z" />
					</svg>
				{/if}
			</button>
		</div>

		<div
			class="p-3 rounded-xl bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a] text-xs space-y-1"
		>
			<div class="flex items-center justify-between gap-2">
				<span class="text-zinc-500 dark:text-zinc-400">Operator Gateway</span>
				<span class="font-mono text-indigo-600 dark:text-indigo-300 font-medium">
					OAuth 2.1 + PAT
				</span>
			</div>
			<div class="flex items-center justify-between gap-2">
				<span class="text-zinc-500 dark:text-zinc-400">Session Security</span>
				<span class="font-mono text-zinc-700 dark:text-zinc-300">
					HttpOnly · SameSite=Strict
				</span>
			</div>
			<div class="flex items-center justify-between gap-2">
				<span class="text-zinc-500 dark:text-zinc-400">Server Version</span>
				<span class="font-mono tabular-nums text-zinc-700 dark:text-zinc-300">
					{versionTag}
				</span>
			</div>
		</div>

		<form class="space-y-4" onsubmit={handleSubmit}>
			{#if displayedError}
				<div
					role="alert"
					class="px-3.5 py-2.5 rounded-lg bg-rose-500/10 border border-rose-500/30 text-xs text-rose-700 dark:text-rose-400"
				>
					{displayedError}
				</div>
			{/if}

			<div>
				<label
					for="login-passphrase"
					class="block text-xs font-medium text-zinc-700 dark:text-zinc-300 mb-1.5"
				>
					Owner Passphrase
				</label>
				<input
					id="login-passphrase"
					type="password"
					bind:value={passphrase}
					required
					autocomplete="current-password"
					disabled={loading}
					placeholder="Enter operator passphrase..."
					class="w-full px-3.5 py-2.5 rounded-lg text-sm font-mono bg-zinc-50 dark:bg-[#09090b] border border-zinc-300 dark:border-[#27272a] text-zinc-900 dark:text-zinc-100 placeholder:text-zinc-400 focus:outline-none focus:ring-2 focus:ring-indigo-500 disabled:opacity-60"
				/>
			</div>

			<button
				type="submit"
				disabled={loading || !passphrase.trim()}
				class="w-full py-2.5 px-4 rounded-lg text-xs font-semibold bg-indigo-600 hover:bg-indigo-500 text-white shadow-sm shadow-indigo-500/20 transition-colors focus:outline-none focus:ring-2 focus:ring-indigo-400 disabled:opacity-50"
			>
				{loading ? 'Unlocking Vault Console...' : 'Unlock Vault Console'}
			</button>

			<p class="text-[11px] font-mono text-center text-zinc-500 dark:text-zinc-400">
				Protected by Same-Origin CSRF check &amp; Rate Limiting
			</p>
		</form>
	</div>
</div>
