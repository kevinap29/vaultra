<script lang="ts">
	import { NAMESPACE_MODE_FULL } from '#lib/constants.ts';
	import {
		badgeClasses,
		buildMarkdownPreview,
		categoryBadgeClasses,
		dedupeStrings,
		deriveMemoryHeadline,
		formatUnixEpoch,
		formatUnixEpochRelative
	} from '#lib/format.ts';
	import type { MemorySearchHitDto } from '#lib/types.ts';

	interface Props {
		namespace: string;
		mode: string;
		memory: MemorySearchHitDto | null;
		deleting: boolean;
		showCloseButton?: boolean;
		onClose?: () => void;
		onCopyId: (id: string) => void;
		onEditOrClone: (memory: MemorySearchHitDto, editMode: 'upsert' | 'clone') => void;
		onDelete: (pointId: string) => Promise<void>;
		onNavigateLink: (linkTarget: string) => void;
	}

	let {
		namespace,
		mode,
		memory,
		deleting,
		showCloseButton = false,
		onClose,
		onCopyId,
		onEditOrClone,
		onDelete,
		onNavigateLink
	}: Props = $props();

	let inspectorTab = $state<'rendered' | 'markdown' | 'json'>('rendered');
	let confirmDeleteForId = $state<string | null>(null);

	const isFullMode = $derived(mode === NAMESPACE_MODE_FULL);
	const confirmDelete = $derived(memory !== null && confirmDeleteForId === memory.pointId);
	const uniqueTags = $derived(dedupeStrings(memory?.tags));
	const uniqueLinks = $derived(dedupeStrings(memory?.links));
	const headline = $derived(memory ? deriveMemoryHeadline(memory) : '');

	const canUpsertInPlace = $derived.by(() => {
		if (!memory) return false;
		return (
			Boolean(memory.topicKey && memory.topicKey.trim().length > 0) ||
			(memory.category ?? '').toLowerCase() === 'blueprint'
		);
	});

	const markdownText = $derived.by(() => {
		if (!memory) return '';
		return buildMarkdownPreview(memory, namespace);
	});

	const rawJsonText = $derived.by(() => {
		if (!memory) return '';
		try {
			return JSON.stringify(
				memory.rawPayload ?? {
					pointId: memory.pointId,
					namespace,
					category: memory.category,
					repoName: memory.repoName,
					subdir: memory.subdir,
					topicKey: memory.topicKey,
					tags: uniqueTags,
					links: uniqueLinks,
					score: memory.score,
					storedAt: memory.storedAt,
					storedBy: memory.storedBy,
					sourcePath: memory.sourcePath,
					document: memory.document
				},
				null,
				2
			);
		} catch {
			return '{}';
		}
	});
</script>

{#if !memory}
	<div
		class="h-full min-h-[360px] rounded-2xl bg-white dark:bg-[#18181b] border border-dashed border-zinc-300 dark:border-[#27272a] p-10 flex flex-col items-center justify-center text-center space-y-2"
	>
		<p class="text-sm font-medium text-zinc-700 dark:text-zinc-200">
			Select a memory to inspect
		</p>
		<p class="text-xs text-zinc-500 dark:text-zinc-400 max-w-sm">
			Select a record from the list or press
			<kbd class="px-1.5 py-0.5 rounded bg-zinc-100 dark:bg-[#27272a] font-mono text-[10px]">↑</kbd>
			/
			<kbd class="px-1.5 py-0.5 rounded bg-zinc-100 dark:bg-[#27272a] font-mono text-[10px]">↓</kbd>
			to view Rendered content, Markdown + Frontmatter, Raw JSON, or [[wikilinks]].
		</p>
	</div>
{:else}
	<div
		class="h-full flex flex-col rounded-2xl bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] overflow-hidden"
	>
		<!-- Inspector Top Header + View Tabs -->
		<div
			class="px-4 py-2.5 border-b border-zinc-200 dark:border-[#27272a] flex flex-wrap items-center justify-between gap-2 bg-zinc-50/70 dark:bg-[#09090b]/40 shrink-0"
		>
			<div
				class="flex items-center gap-1 p-0.5 rounded-lg bg-zinc-100 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a]"
				role="tablist"
				aria-label="Inspector view modes"
			>
				{#each [
					{ id: 'rendered', label: 'Rendered' },
					{ id: 'markdown', label: 'Markdown + Frontmatter' },
					{ id: 'json', label: 'Raw JSON' }
				] as tab (tab.id)}
					<button
						type="button"
						role="tab"
						aria-selected={inspectorTab === tab.id}
						onclick={() => (inspectorTab = tab.id as 'rendered' | 'markdown' | 'json')}
						class="px-2.5 py-1 rounded text-[11px] font-medium transition-colors {inspectorTab ===
						tab.id
							? 'bg-indigo-600 text-white'
							: 'text-zinc-600 dark:text-zinc-400 hover:text-zinc-900 dark:hover:text-zinc-100'}"
					>
						{tab.label}
					</button>
				{/each}
			</div>

			<div class="flex items-center gap-2 min-w-0">
				<span
					class="text-[10px] font-mono text-zinc-400 dark:text-zinc-500 truncate max-w-[190px]"
					title={memory.pointId}
				>
					{memory.pointId}
				</span>
				{#if showCloseButton && onClose}
					<button
						type="button"
						onclick={onClose}
						aria-label="Close inspector"
						class="p-1 rounded-lg text-zinc-500 hover:text-zinc-900 dark:hover:text-white hover:bg-zinc-100 dark:hover:bg-[#27272a]"
					>
						<svg
							class="w-4 h-4"
							viewBox="0 0 24 24"
							fill="none"
							stroke="currentColor"
							stroke-width="2"
							aria-hidden="true"
						>
							<path d="M18 6 6 18M6 6l12 12" />
						</svg>
					</button>
				{/if}
			</div>
		</div>

		<!-- Scrollable Inspector Body -->
		<div class="flex-1 min-h-0 overflow-y-auto p-4">
			{#if inspectorTab === 'rendered'}
				<div class="space-y-4">
					<div class="space-y-1.5">
						<div class="flex flex-wrap items-center gap-1.5">
							{#if memory.category}
								<span class={categoryBadgeClasses(memory.category)}>{memory.category}</span>
							{/if}
							{#if memory.topicKey}
								<span class={badgeClasses('amber')}>topic_key: {memory.topicKey}</span>
							{/if}
							{#if memory.storedBy}
								<span class={badgeClasses('zinc')}>{memory.storedBy}</span>
							{/if}
							{#if memory.score != null}
								<span class={badgeClasses('emerald')}>
									score {(memory.score * 100).toFixed(0)}%
								</span>
							{/if}
						</div>

						<h3 class="text-sm font-semibold text-zinc-900 dark:text-zinc-100 pt-1 break-words">
							{headline}
						</h3>
					</div>

					<!-- Metadata Strip -->
					<dl class="grid grid-cols-2 gap-2 text-xs">
						<div
							class="p-2.5 rounded-xl bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a]"
						>
							<dt class="text-[10px] font-mono uppercase tracking-wider text-zinc-400 dark:text-zinc-500">
								Repository / Subdir
							</dt>
							<dd class="font-mono text-xs text-zinc-900 dark:text-zinc-100 truncate mt-0.5">
								{memory.repoName ?? 'global'}{#if memory.subdir && memory.subdir !== '.'}/{memory.subdir}{/if}
							</dd>
						</div>
						<div
							class="p-2.5 rounded-xl bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a]"
						>
							<dt class="text-[10px] font-mono uppercase tracking-wider text-zinc-400 dark:text-zinc-500">
								Stored At
							</dt>
							<dd
								class="font-mono text-xs text-zinc-900 dark:text-zinc-100 truncate mt-0.5 tabular-nums"
								title={formatUnixEpoch(memory.storedAt)}
							>
								{formatUnixEpochRelative(memory.storedAt)}
							</dd>
						</div>
						{#if memory.sourcePath}
							<div
								class="col-span-2 p-2.5 rounded-xl bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a]"
							>
								<dt
									class="text-[10px] font-mono uppercase tracking-wider text-zinc-400 dark:text-zinc-500"
								>
									Source File Path
								</dt>
								<dd class="font-mono text-[11px] text-violet-700 dark:text-violet-300 truncate mt-0.5">
									{memory.sourcePath}
								</dd>
							</div>
						{/if}
					</dl>

					<!-- Document Body -->
					<div
						class="p-3.5 rounded-xl bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a] text-xs leading-relaxed text-zinc-800 dark:text-zinc-200 whitespace-pre-wrap break-words"
					>
						{memory.document}
					</div>

					<!-- Tags -->
					<div class="space-y-1.5">
						<p class="text-[10px] font-mono uppercase tracking-wider text-zinc-400 dark:text-zinc-500">
							Tags ({uniqueTags.length})
						</p>
						{#if uniqueTags.length > 0}
							<div class="flex flex-wrap gap-1.5">
								{#each uniqueTags as tag, idx (`${tag}:${idx}`)}
									<span
										class="px-2 py-0.5 rounded-md text-[11px] font-mono bg-zinc-100 dark:bg-[#27272a] text-zinc-700 dark:text-zinc-300"
									>
										#{tag}
									</span>
								{/each}
							</div>
						{:else}
							<span class="text-[11px] text-zinc-400">No tags</span>
						{/if}
					</div>

					<!-- Clickable [[wikilinks]] -->
					<div class="space-y-1.5">
						<p class="text-[10px] font-mono uppercase tracking-wider text-zinc-400 dark:text-zinc-500">
							Linked Memories ([[wikilinks]])
						</p>
						{#if uniqueLinks.length > 0}
							<div class="flex flex-wrap gap-1.5">
								{#each uniqueLinks as lnk, idx (`${lnk}:${idx}`)}
									<button
										type="button"
										onclick={() => onNavigateLink(lnk)}
										class="px-2.5 py-1 rounded-lg text-[11px] font-mono bg-violet-500/10 hover:bg-violet-500/20 text-violet-700 dark:text-violet-300 border border-violet-500/30 transition-colors focus:outline-none focus:ring-2 focus:ring-violet-500"
									>
										[[{lnk}]]
									</button>
								{/each}
							</div>
						{:else}
							<span class="text-[11px] text-zinc-400">No outgoing links</span>
						{/if}
					</div>
				</div>
			{:else if inspectorTab === 'markdown'}
				<pre
					class="p-3.5 rounded-xl bg-zinc-950 text-zinc-100 border border-zinc-800 text-[11px] font-mono leading-relaxed overflow-x-auto whitespace-pre-wrap break-words"
				>{markdownText}</pre>
			{:else}
				<pre
					class="p-3.5 rounded-xl bg-zinc-950 text-emerald-300 border border-zinc-800 text-[11px] font-mono leading-relaxed overflow-x-auto whitespace-pre-wrap break-words"
				>{rawJsonText}</pre>
			{/if}
		</div>

		<!-- Inspector Footer Actions -->
		<div
			class="px-4 py-2.5 border-t border-zinc-200 dark:border-[#27272a] bg-zinc-50 dark:bg-[#09090b]/60 flex flex-wrap items-center justify-between gap-2 shrink-0"
		>
			<div class="flex flex-wrap items-center gap-1.5">
				{#if isFullMode}
					<button
						type="button"
						onclick={() => onEditOrClone(memory, canUpsertInPlace ? 'upsert' : 'clone')}
						class="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-lg text-xs font-medium border border-zinc-200 dark:border-[#27272a] bg-white dark:bg-[#18181b] hover:bg-zinc-100 dark:hover:bg-[#27272a] text-zinc-800 dark:text-zinc-200 transition-colors"
					>
						<svg
							class="w-3.5 h-3.5"
							viewBox="0 0 24 24"
							fill="none"
							stroke="currentColor"
							stroke-width="2"
							aria-hidden="true"
						>
							<path d="M12 20h9" />
							<path d="M16.5 3.5a2.12 2.12 0 0 1 3 3L7 19l-4 1 1-4Z" />
						</svg>
						<span>{canUpsertInPlace ? 'Edit / Upsert' : 'Edit as New'}</span>
					</button>
					<button
						type="button"
						onclick={() => onEditOrClone(memory, 'clone')}
						class="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-lg text-xs font-medium border border-zinc-200 dark:border-[#27272a] bg-white dark:bg-[#18181b] hover:bg-zinc-100 dark:hover:bg-[#27272a] text-zinc-800 dark:text-zinc-200 transition-colors"
					>
						<svg
							class="w-3.5 h-3.5"
							viewBox="0 0 24 24"
							fill="none"
							stroke="currentColor"
							stroke-width="2"
							aria-hidden="true"
						>
							<rect width="14" height="14" x="8" y="8" rx="2" ry="2" />
							<path d="M4 16c-1.1 0-2-.9-2-2V4c0-1.1.9-2 2-2h10c1.1 0 2 .9 2 2" />
						</svg>
						<span>Clone</span>
					</button>
				{:else}
					<span class={badgeClasses('amber')}>Browse Only</span>
				{/if}

				<button
					type="button"
					onclick={() => onCopyId(memory.pointId)}
					class="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-lg text-xs font-medium border border-zinc-200 dark:border-[#27272a] bg-white dark:bg-[#18181b] hover:bg-zinc-100 dark:hover:bg-[#27272a] text-zinc-800 dark:text-zinc-200 transition-colors"
				>
					Copy ID
				</button>
			</div>

			{#if !confirmDelete}
				<button
					type="button"
					disabled={deleting}
					onclick={() => (confirmDeleteForId = memory.pointId)}
					class="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-lg text-xs font-medium bg-rose-500/10 text-rose-600 dark:text-rose-400 border border-rose-500/30 hover:bg-rose-500/20 disabled:opacity-50 transition-colors"
				>
					<svg
						class="w-3.5 h-3.5"
						viewBox="0 0 24 24"
						fill="none"
						stroke="currentColor"
						stroke-width="2"
						aria-hidden="true"
					>
						<path d="M3 6h18" />
						<path d="M19 6v14c0 1-1 2-2 2H7c-1 0-2-1-2-2V6" />
						<path d="M8 6V4c0-1 1-2 2-2h4c1 0 2 1 2 2v2" />
					</svg>
					<span>Delete</span>
				</button>
			{:else}
				<div class="flex items-center gap-1.5">
					<span class="text-[11px] font-mono text-rose-500">Confirm delete?</span>
					<button
						type="button"
						disabled={deleting}
						onclick={() => onDelete(memory.pointId)}
						class="px-2.5 py-1 rounded-lg text-xs font-semibold bg-rose-600 hover:bg-rose-500 text-white disabled:opacity-50"
					>
						{deleting ? 'Deleting...' : 'Yes, Delete'}
					</button>
					<button
						type="button"
						disabled={deleting}
						onclick={() => (confirmDeleteForId = null)}
						class="px-2 py-1 rounded-lg text-xs border border-zinc-200 dark:border-[#27272a] text-zinc-700 dark:text-zinc-300"
					>
						Cancel
					</button>
				</div>
			{/if}
		</div>
	</div>
{/if}
