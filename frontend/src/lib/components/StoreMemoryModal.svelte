<script lang="ts">
	import { untrack } from 'svelte';
	import { DEFAULT_ALLOWED_CATEGORIES } from '#lib/constants.ts';
	import { dedupeStrings, scanForSecrets } from '#lib/format.ts';
	import type { MemoryStoreRequest, StoreMemoryDraft } from '#lib/types.ts';

	interface Props {
		open: boolean;
		namespace: string;
		storageProvider: string;
		embeddingSummary: string;
		allowedCategories: string[];
		supportsLinks: boolean;
		saving: boolean;
		draft?: StoreMemoryDraft | null;
		onClose: () => void;
		onSubmit: (payload: MemoryStoreRequest) => Promise<void>;
	}

	let {
		open,
		namespace,
		storageProvider,
		embeddingSummary,
		allowedCategories,
		supportsLinks,
		saving,
		draft = null,
		onClose,
		onSubmit
	}: Props = $props();

	let content = $state('');
	let category = $state<string>('decision');
	let repoName = $state('global');
	let subdir = $state('.');
	let tagsInput = $state('');
	let linksInput = $state('');
	let topicKey = $state('');
	let submitError = $state<string | null>(null);

	const categoryChoices = $derived.by(() => {
		const base =
			allowedCategories.length > 0 ? allowedCategories : [...DEFAULT_ALLOWED_CATEGORIES];
		return dedupeStrings(base);
	});

	const secretCheck = $derived(
		scanForSecrets(
			`${content}\n${tagsInput}\n${topicKey}\n${linksInput}\n${repoName}\n${subdir}\n${namespace}`
		)
	);

	const modalSubtitle = $derived.by(() => {
		if (draft?.mode === 'upsert') return 'Upsert Existing Memory';
		if (draft?.mode === 'clone') return 'Clone Memory Template';
		return 'New Vault Memory';
	});

	const modalTitle = $derived.by(() => {
		if (draft?.mode === 'upsert') return 'Edit / Upsert Memory';
		if (draft?.mode === 'clone') return 'Clone / Store as New Memory';
		return 'Store Memory';
	});

	$effect(() => {
		if (!open) {
			submitError = null;
			return;
		}

		untrack(() => {
			const fallbackCat = categoryChoices[0] ?? 'decision';
			if (draft) {
				content = draft.content;
				category = categoryChoices.includes(draft.category) ? draft.category : fallbackCat;
				repoName = draft.repoName || 'global';
				subdir = draft.subdir || '.';
				tagsInput = dedupeStrings(draft.tags).join(', ');
				linksInput = dedupeStrings(draft.links).join(', ');
				topicKey = draft.topicKey;
			} else {
				content = '';
				category = categoryChoices.includes('decision') ? 'decision' : fallbackCat;
				repoName = 'global';
				subdir = '.';
				tagsInput = '';
				linksInput = '';
				topicKey = '';
			}
		});

		function onKey(e: KeyboardEvent) {
			if (e.key === 'Escape' && !saving) onClose();
		}
		document.addEventListener('keydown', onKey);
		return () => document.removeEventListener('keydown', onKey);
	});

	async function handleSubmit(e: SubmitEvent) {
		e.preventDefault();
		submitError = null;
		if (saving || !content.trim() || secretCheck.blocked) return;

		const tags = dedupeStrings(tagsInput.split(','));
		const links = dedupeStrings(linksInput.split(','));

		try {
			await onSubmit({
				namespace,
				collection: namespace,
				content: content.trim(),
				category,
				repoName: repoName.trim() || 'global',
				subdir: subdir.trim() || '.',
				tags,
				topicKey: topicKey.trim() || undefined,
				links
			});
			content = '';
			tagsInput = '';
			linksInput = '';
			topicKey = '';
			onClose();
		} catch (err) {
			submitError = err instanceof Error ? err.message : 'Failed to store memory.';
		}
	}
</script>

{#if open}
	<div
		class="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/70 backdrop-blur-sm"
		role="dialog"
		aria-modal="true"
		aria-labelledby="store-modal-title"
	>
		<button
			type="button"
			tabindex="-1"
			aria-label="Close modal backdrop"
			disabled={saving}
			onclick={onClose}
			class="fixed inset-0 w-full h-full cursor-default"
		></button>
		<div
			class="relative z-10 w-full max-w-xl rounded-2xl bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] shadow-2xl overflow-hidden flex flex-col max-h-[90vh]"
		>
			<div
				class="px-5 py-3.5 border-b border-zinc-200 dark:border-[#27272a] flex items-center justify-between gap-3"
			>
				<div class="min-w-0">
					<p class="text-[10px] font-mono uppercase tracking-wider text-indigo-600 dark:text-indigo-400">
						{modalSubtitle}
					</p>
					<h3
						id="store-modal-title"
						class="text-sm font-semibold tracking-tight text-zinc-900 dark:text-zinc-100 truncate"
					>
						{modalTitle}
					</h3>
					<p class="text-[11px] font-mono text-zinc-500 dark:text-zinc-400 truncate mt-0.5">
						Target: <span class="text-indigo-600 dark:text-indigo-300">{namespace}</span>
						· {storageProvider} · {embeddingSummary}
					</p>
				</div>
				<button
					type="button"
					disabled={saving}
					onclick={onClose}
					aria-label="Close store memory modal"
					class="p-1.5 rounded-lg text-zinc-500 dark:text-zinc-400 hover:bg-zinc-100 dark:hover:bg-[#27272a] focus:outline-none focus:ring-2 focus:ring-indigo-500 disabled:opacity-50"
				>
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
						<path d="M18 6 6 18" />
						<path d="m6 6 12 12" />
					</svg>
				</button>
			</div>

			<form class="p-5 space-y-3.5 overflow-y-auto" onsubmit={handleSubmit}>
				{#if draft?.mode === 'upsert'}
					<div
						class="px-3 py-2 rounded-xl bg-indigo-500/10 border border-indigo-500/30 text-[11px] text-indigo-800 dark:text-indigo-300"
					>
						Deterministic UUIDv5 upsert: keeping the same category, repo, subdir, and topic key
						updates the existing memory record in place.
					</div>
				{:else if draft?.mode === 'clone'}
					<div
						class="px-3 py-2 rounded-xl bg-sky-500/10 border border-sky-500/30 text-[11px] text-sky-800 dark:text-sky-300"
					>
						Cloning creates a new memory record. Assign a distinct
						<code class="font-mono">topic_key</code> to avoid overwriting the original entry.
					</div>
				{/if}

				{#if submitError}
					<div
						role="alert"
						class="px-3.5 py-2.5 rounded-xl bg-rose-500/10 border border-rose-500/30 text-xs text-rose-700 dark:text-rose-400"
					>
						{submitError}
					</div>
				{/if}

				{#if secretCheck.blocked}
					<div
						role="alert"
						class="p-2.5 rounded-xl bg-rose-500/15 border border-rose-500/40 text-xs text-rose-700 dark:text-rose-300 flex items-start gap-2"
					>
						<svg
							class="w-4 h-4 shrink-0 mt-0.5 text-rose-500"
							viewBox="0 0 24 24"
							fill="none"
							stroke="currentColor"
							stroke-width="2"
							stroke-linecap="round"
							stroke-linejoin="round"
							aria-hidden="true"
						>
							<path
								d="m21.73 18-8-14a2 2 0 0 0-3.48 0l-8 14A2 2 0 0 0 4 21h16a2 2 0 0 0 1.73-3Z"
							/>
							<path d="M12 9v4" />
							<path d="M12 17h.01" />
						</svg>
						<span>{secretCheck.message}</span>
					</div>
				{/if}

				<div class="grid grid-cols-1 sm:grid-cols-3 gap-2.5">
					<div class="space-y-1">
						<label
							for="mem-category"
							class="block text-[11px] font-medium text-zinc-600 dark:text-zinc-300"
						>
							Category
						</label>
						<select
							id="mem-category"
							bind:value={category}
							class="w-full px-3 py-1.5 text-xs rounded-lg bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a] text-zinc-900 dark:text-zinc-100 focus:outline-none focus:ring-2 focus:ring-indigo-500"
						>
							{#each categoryChoices as cat, idx (`${cat}:${idx}`)}
								<option value={cat}>{cat}</option>
							{/each}
						</select>
					</div>

					<div class="space-y-1">
						<label
							for="mem-repo"
							class="block text-[11px] font-medium text-zinc-600 dark:text-zinc-300"
						>
							Repo / Vault Source
						</label>
						<input
							id="mem-repo"
							type="text"
							bind:value={repoName}
							placeholder="global"
							class="w-full px-3 py-1.5 text-xs font-mono rounded-lg bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a] text-zinc-900 dark:text-zinc-100 focus:outline-none focus:ring-2 focus:ring-indigo-500"
						/>
					</div>

					<div class="space-y-1">
						<label
							for="mem-subdir"
							class="block text-[11px] font-medium text-zinc-600 dark:text-zinc-300"
						>
							Subdir
						</label>
						<input
							id="mem-subdir"
							type="text"
							bind:value={subdir}
							placeholder="."
							class="w-full px-3 py-1.5 text-xs font-mono rounded-lg bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a] text-zinc-900 dark:text-zinc-100 focus:outline-none focus:ring-2 focus:ring-indigo-500"
						/>
					</div>
				</div>

				<div class="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
					<div class="space-y-1">
						<label
							for="mem-topic"
							class="block text-[11px] font-medium text-zinc-600 dark:text-zinc-300"
						>
							Topic Key <span class="text-zinc-400 font-normal">(optional upsert key)</span>
						</label>
						<input
							id="mem-topic"
							type="text"
							bind:value={topicKey}
							placeholder="e.g. sqlite-wal-tuning"
							class="w-full px-3 py-1.5 text-xs font-mono rounded-lg bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a] text-zinc-900 dark:text-zinc-100 focus:outline-none focus:ring-2 focus:ring-indigo-500"
						/>
					</div>

					<div class="space-y-1">
						<label
							for="mem-tags"
							class="block text-[11px] font-medium text-zinc-600 dark:text-zinc-300"
						>
							Tags (comma-separated)
						</label>
						<input
							id="mem-tags"
							type="text"
							bind:value={tagsInput}
							placeholder="local-first, rrf, sqlite"
							class="w-full px-3 py-1.5 text-xs font-mono rounded-lg bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a] text-zinc-900 dark:text-zinc-100 focus:outline-none focus:ring-2 focus:ring-indigo-500"
						/>
					</div>
				</div>

				<div class="space-y-1">
					<label
						for="mem-links"
						class="block text-[11px] font-medium text-zinc-600 dark:text-zinc-300"
					>
						[[Wikilinks]]
						<span class="text-zinc-400 font-normal">
							({supportsLinks ? 'comma-separated topic keys or titles' : 'saved in metadata'})
						</span>
					</label>
					<input
						id="mem-links"
						type="text"
						bind:value={linksInput}
						placeholder="hybrid-rrf-ranking, obsidian-mirror-contract"
						class="w-full px-3 py-1.5 text-xs font-mono rounded-lg bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a] text-zinc-900 dark:text-zinc-100 focus:outline-none focus:ring-2 focus:ring-indigo-500"
					/>
				</div>

				<div class="space-y-1">
					<label
						for="mem-content"
						class="block text-[11px] font-medium text-zinc-600 dark:text-zinc-300"
					>
						Content (Markdown)
					</label>
					<textarea
						id="mem-content"
						rows="6"
						required
						bind:value={content}
						placeholder="Write factual architectural context, decisions, patterns, or debugging findings..."
						class="w-full px-3 py-2 text-xs leading-relaxed rounded-lg bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a] text-zinc-900 dark:text-zinc-100 focus:outline-none focus:ring-2 focus:ring-indigo-500"
					></textarea>
					<p class="text-[11px] text-zinc-500 dark:text-zinc-400">
						SecretGuard validates both client-side and server-side before embedding or disk write.
					</p>
				</div>

				<div
					class="flex items-center justify-end gap-2 pt-3 border-t border-zinc-200 dark:border-[#27272a]"
				>
					<button
						type="button"
						disabled={saving}
						onclick={onClose}
						class="px-3 py-1.5 rounded-lg text-xs font-medium border border-zinc-200 dark:border-[#27272a] text-zinc-700 dark:text-zinc-300 hover:bg-zinc-100 dark:hover:bg-[#27272a] disabled:opacity-50"
					>
						Cancel
					</button>
					<button
						type="submit"
						disabled={saving || !content.trim() || secretCheck.blocked}
						class="px-4 py-1.5 rounded-lg text-xs font-semibold bg-indigo-600 hover:bg-indigo-500 text-white shadow-sm shadow-indigo-500/20 disabled:opacity-40 transition-colors"
					>
						{saving
							? 'Persisting...'
							: draft?.mode === 'upsert'
								? 'Upsert Memory'
								: 'Persist Memory'}
					</button>
				</div>
			</form>
		</div>
	</div>
{/if}
