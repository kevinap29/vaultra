<script lang="ts">
	import { DEBOUNCE_MS } from '#lib/constants.ts';
	import { dedupeStrings } from '#lib/format.ts';

	interface Props {
		repos: string[];
		selected: string;
		onSelect: (repoName: string) => void;
	}

	let { repos, selected, onSelect }: Props = $props();

	let open = $state(false);
	let rawQuery = $state('');
	let debouncedQuery = $state('');
	let activeIndex = $state(0);
	let containerEl = $state<HTMLDivElement | null>(null);
	let inputEl = $state<HTMLInputElement | null>(null);

	const allOptions = $derived(['All', ...dedupeStrings(repos)]);

	const filtered = $derived.by(() => {
		const q = debouncedQuery.trim().toLowerCase();
		if (!q) return allOptions;
		return allOptions.filter((r) => r.toLowerCase().includes(q));
	});

	const hasExactCustom = $derived.by(() => {
		const q = rawQuery.trim();
		if (!q) return false;
		return !allOptions.some((r) => r.toLowerCase() === q.toLowerCase());
	});

	const displayLabel = $derived(selected.trim() ? selected : 'All');

	$effect(() => {
		const current = rawQuery;
		const timer = setTimeout(() => {
			debouncedQuery = current;
			activeIndex = 0;
		}, DEBOUNCE_MS);
		return () => clearTimeout(timer);
	});

	$effect(() => {
		if (!open) return;

		function handleClickOutside(event: MouseEvent) {
			if (containerEl && !containerEl.contains(event.target as Node)) {
				open = false;
			}
		}

		function handleKeyDown(event: KeyboardEvent) {
			if (event.key === 'Escape') {
				event.preventDefault();
				open = false;
			}
		}

		document.addEventListener('mousedown', handleClickOutside);
		document.addEventListener('keydown', handleKeyDown);
		queueMicrotask(() => inputEl?.focus());

		return () => {
			document.removeEventListener('mousedown', handleClickOutside);
			document.removeEventListener('keydown', handleKeyDown);
		};
	});

	function toggleOpen() {
		open = !open;
		if (open) {
			rawQuery = '';
			debouncedQuery = '';
			activeIndex = 0;
		}
	}

	function pickRepo(value: string) {
		open = false;
		rawQuery = '';
		debouncedQuery = '';
		onSelect(value === 'All' ? '' : value);
	}

	function handleInputKeydown(event: KeyboardEvent) {
		if (event.key === 'ArrowDown') {
			event.preventDefault();
			if (filtered.length > 0) {
				activeIndex = (activeIndex + 1) % filtered.length;
			}
		} else if (event.key === 'ArrowUp') {
			event.preventDefault();
			if (filtered.length > 0) {
				activeIndex = (activeIndex - 1 + filtered.length) % filtered.length;
			}
		} else if (event.key === 'Enter') {
			event.preventDefault();
			const target = filtered[activeIndex];
			if (target) {
				pickRepo(target);
			} else if (rawQuery.trim()) {
				pickRepo(rawQuery.trim());
			}
		} else if (event.key === 'Escape') {
			event.preventDefault();
			open = false;
		}
	}
</script>

<div bind:this={containerEl} class="relative">
	<button
		type="button"
		role="combobox"
		aria-expanded={open}
		aria-haspopup="listbox"
		aria-controls="repo-filter-listbox"
		aria-label="Filter by repository"
		onclick={toggleOpen}
		class="h-8 inline-flex items-center justify-between gap-2 px-2.5 rounded-lg text-xs font-mono bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a] text-zinc-800 dark:text-zinc-200 hover:border-indigo-500/40 focus:outline-none focus:ring-2 focus:ring-indigo-500 min-w-[148px] max-w-[210px] transition-colors"
	>
		<span class="truncate">Repo: {displayLabel}</span>
		<svg
			class="w-3.5 h-3.5 text-zinc-400 shrink-0 transition-transform {open ? 'rotate-180' : ''}"
			viewBox="0 0 24 24"
			fill="none"
			stroke="currentColor"
			stroke-width="2"
			stroke-linecap="round"
			stroke-linejoin="round"
			aria-hidden="true"
		>
			<path d="m6 9 6 6 6-6" />
		</svg>
	</button>

	{#if open}
		<div
			class="absolute right-0 mt-1.5 w-64 rounded-xl bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] shadow-xl z-40 p-2 space-y-1.5"
		>
			<input
				bind:this={inputEl}
				type="search"
				bind:value={rawQuery}
				onkeydown={handleInputKeydown}
				placeholder="Filter or type repo name..."
				aria-label="Filter repositories"
				class="w-full px-2.5 py-1.5 rounded-lg text-xs font-mono bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a] text-zinc-900 dark:text-zinc-100 placeholder:text-zinc-400 focus:outline-none focus:ring-2 focus:ring-indigo-500"
			/>

			<ul
				id="repo-filter-listbox"
				role="listbox"
				aria-label="Available repositories"
				class="max-h-44 overflow-y-auto space-y-0.5"
			>
				{#if filtered.length > 0}
					{#each filtered as repo, idx (`${repo}:${idx}`)}
						<li role="option" aria-selected={displayLabel === repo}>
							<button
								type="button"
								onclick={() => pickRepo(repo)}
								onmouseenter={() => (activeIndex = idx)}
								class="w-full text-left px-2.5 py-1.5 rounded-lg text-xs font-mono transition-colors truncate {idx ===
								activeIndex
									? 'bg-zinc-100 dark:bg-[#27272a]'
									: ''} {displayLabel === repo
									? 'bg-indigo-500/15 text-indigo-700 dark:text-indigo-300 font-semibold'
									: 'text-zinc-700 dark:text-zinc-300 hover:bg-zinc-100 dark:hover:bg-[#27272a]'}"
							>
								{repo}
							</button>
						</li>
					{/each}
				{:else if !hasExactCustom}
					<li class="px-2 py-2.5 text-[11px] text-zinc-400 text-center">No repos match</li>
				{/if}

				{#if hasExactCustom}
					<li>
						<button
							type="button"
							onclick={() => pickRepo(rawQuery.trim())}
							class="w-full text-left px-2.5 py-1.5 rounded-lg text-xs font-mono bg-indigo-500/10 text-indigo-700 dark:text-indigo-300 hover:bg-indigo-500/20 border border-indigo-500/25 truncate"
						>
							Filter repo "{rawQuery.trim()}"
						</button>
					</li>
				{/if}
			</ul>
		</div>
	{/if}
</div>
