<script lang="ts">
	import { DEBOUNCE_MS, NAMESPACE_MODE_FULL } from '#lib/constants.ts';
	import {
		badgeClasses,
		namespaceEntityLabel,
		namespaceModeLabel,
		namespaceModeTone
	} from '#lib/format.ts';
	import type { MemoryNamespaceInfoDto } from '#lib/types.ts';

	interface Props {
		namespaces: MemoryNamespaceInfoDto[];
		selected: string;
		storageProvider: string;
		disabled?: boolean;
		onSelect: (namespaceName: string) => void;
	}

	let { namespaces, selected, storageProvider, disabled = false, onSelect }: Props = $props();

	let open = $state(false);
	let rawQuery = $state('');
	let debouncedQuery = $state('');
	let activeIndex = $state(0);
	let containerEl = $state<HTMLDivElement | null>(null);
	let inputEl = $state<HTMLInputElement | null>(null);

	const entityLabel = $derived(namespaceEntityLabel(storageProvider));
	const selectedInfo = $derived(namespaces.find((ns) => ns.name === selected) ?? null);

	const filtered = $derived.by(() => {
		const q = debouncedQuery.trim().toLowerCase();
		if (!q) return namespaces;
		return namespaces.filter(
			(ns) =>
				ns.name.toLowerCase().includes(q) ||
				ns.mode.toLowerCase().includes(q) ||
				(ns.badge?.toLowerCase().includes(q) ?? false) ||
				namespaceModeLabel(ns.mode, ns.badge).toLowerCase().includes(q) ||
				(ns.vectorName?.toLowerCase().includes(q) ?? false)
		);
	});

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
		if (disabled) return;
		open = !open;
		if (open) {
			rawQuery = '';
			debouncedQuery = '';
			activeIndex = Math.max(
				0,
				namespaces.findIndex((ns) => ns.name === selected)
			);
		}
	}

	function selectItem(name: string) {
		open = false;
		rawQuery = '';
		debouncedQuery = '';
		if (name !== selected) {
			onSelect(name);
		}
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
			if (target) selectItem(target.name);
		} else if (event.key === 'Escape') {
			event.preventDefault();
			open = false;
		}
	}
</script>

<div bind:this={containerEl} class="relative min-w-[240px]">
	<button
		type="button"
		role="combobox"
		aria-expanded={open}
		aria-haspopup="listbox"
		aria-controls="namespace-picker-listbox"
		aria-label="Select {entityLabel}"
		{disabled}
		onclick={toggleOpen}
		class="w-full h-8 flex items-center justify-between gap-2 px-2.5 rounded-lg text-xs font-mono bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a] hover:border-indigo-500/40 text-zinc-900 dark:text-[#f4f4f5] focus:outline-none focus:ring-2 focus:ring-indigo-500 disabled:opacity-50 transition-colors"
	>
		<span class="flex items-center gap-2 min-w-0">
			<span
				class="w-2 h-2 rounded-full shrink-0 {selectedInfo?.mode === NAMESPACE_MODE_FULL
					? 'bg-indigo-500'
					: 'bg-amber-500'}"
			></span>
			<span class="text-[10px] uppercase tracking-wider text-zinc-400 dark:text-zinc-500 shrink-0">
				{entityLabel}:
			</span>
			<span class="truncate font-semibold">{selected}</span>
		</span>
		<span class="flex items-center gap-1.5 shrink-0">
			{#if selectedInfo}
				<span class={badgeClasses(namespaceModeTone(selectedInfo.mode, selectedInfo.badge))}>
					{namespaceModeLabel(selectedInfo.mode, selectedInfo.badge)}
				</span>
			{/if}
			<svg
				class="w-3.5 h-3.5 text-zinc-400 transition-transform {open ? 'rotate-180' : ''}"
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
		</span>
	</button>

	{#if open}
		<div
			class="absolute left-0 right-0 min-w-[300px] mt-1.5 z-40 rounded-xl bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] shadow-xl overflow-hidden"
		>
			<div class="p-2 border-b border-zinc-200 dark:border-[#27272a]">
				<input
					bind:this={inputEl}
					type="search"
					bind:value={rawQuery}
					onkeydown={handleInputKeydown}
					placeholder="Filter {entityLabel.toLowerCase()}s..."
					aria-label="Filter {entityLabel.toLowerCase()}s"
					class="w-full px-2.5 py-1.5 text-xs font-mono rounded-lg bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a] text-zinc-900 dark:text-[#f4f4f5] placeholder:text-zinc-400 focus:outline-none focus:ring-2 focus:ring-indigo-500"
				/>
			</div>

			<ul
				id="namespace-picker-listbox"
				role="listbox"
				aria-label="Available {entityLabel.toLowerCase()}s"
				class="max-h-60 overflow-y-auto p-1 space-y-0.5"
			>
				{#if filtered.length === 0}
					<li class="px-3 py-4 text-center text-xs text-zinc-500 dark:text-zinc-400">
						No {entityLabel.toLowerCase()}s match "{rawQuery}".
					</li>
				{:else}
					{#each filtered as ns, idx (`${ns.name}:${idx}`)}
						<li role="option" aria-selected={ns.name === selected}>
							<button
								type="button"
								onclick={() => selectItem(ns.name)}
								onmouseenter={() => (activeIndex = idx)}
								class="w-full flex items-center justify-between gap-2 px-2.5 py-2 rounded-lg text-left text-xs transition-colors {idx ===
								activeIndex
									? 'bg-zinc-100 dark:bg-[#27272a]'
									: ''} {ns.name === selected
									? 'text-indigo-700 dark:text-indigo-300'
									: 'text-zinc-800 dark:text-zinc-200'}"
							>
								<div class="min-w-0">
									<p class="font-mono font-medium truncate">{ns.name}</p>
									<p class="text-[10px] font-mono text-zinc-500 dark:text-zinc-400 tabular-nums">
										{ns.count.toLocaleString()} items
										{#if ns.vectorSize}
											· {ns.vectorSize}d {ns.vectorDistance ?? ''}
										{/if}
									</p>
								</div>
								<span class={badgeClasses(namespaceModeTone(ns.mode, ns.badge))}>
									{namespaceModeLabel(ns.mode, ns.badge)}
								</span>
							</button>
						</li>
					{/each}
				{/if}
			</ul>
		</div>
	{/if}
</div>
