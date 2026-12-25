<script lang="ts">
	import { getSidebarGroups, type DocHeading, type ResolvedDocPage } from '#lib/docs.ts';
	import { I18N } from '#lib/i18n.ts';
	import { docHref } from '#lib/paths.ts';
	import { appState } from '#lib/state.svelte.ts';
	import { BTN_SM, CONTAINER } from '#lib/ui/styles.ts';

	interface Props {
		doc: ResolvedDocPage;
	}

	let { doc }: Props = $props();

	let mobileSidebarOpen = $state(false);
	let bodyEl: HTMLDivElement | undefined = $state();
	let domHeadings = $state<DocHeading[]>([]);
	let activeHeadingId = $state('');

	let t = $derived(I18N[doc.lang]);
	let sidebarGroups = $derived(getSidebarGroups(doc.lang));
	let tocHeadings = $derived(domHeadings.length > 0 ? domHeadings : doc.meta.headings);

	$effect(() => {
		appState.setLang(doc.lang);
		void doc.slug;
		mobileSidebarOpen = false;
	});

	$effect(() => {
		if (!bodyEl) return;
		void doc.slug;
		void doc.lang;
		void doc.html;
		const copyLabel = t.copyLabel;

		// 1. Collect rendered h2/h3 headings for scroll-spy TOC
		const headingNodes = Array.from(bodyEl.querySelectorAll<HTMLHeadingElement>('h2[id], h3[id]'));
		domHeadings = headingNodes.map((h) => ({
			id: h.id,
			text: (h.textContent ?? '').trim(),
			level: h.tagName.toLowerCase() === 'h3' ? 3 : 2
		}));
		activeHeadingId = headingNodes[0]?.id ?? '';

		// 2. Scroll-spy observer
		let observer: IntersectionObserver | null = null;
		if (headingNodes.length > 0 && typeof IntersectionObserver !== 'undefined') {
			const visibleSet = new Set<string>();
			observer = new IntersectionObserver(
				(entries) => {
					for (const entry of entries) {
						const id = (entry.target as HTMLElement).id;
						if (!id) continue;
						if (entry.isIntersecting) {
							visibleSet.add(id);
						} else {
							visibleSet.delete(id);
						}
					}
					if (visibleSet.size > 0) {
						const firstVisible = headingNodes.find((h) => visibleSet.has(h.id));
						if (firstVisible) {
							activeHeadingId = firstVisible.id;
						}
					} else {
						let lastAbove = headingNodes[0]?.id ?? '';
						for (const h of headingNodes) {
							if (h.getBoundingClientRect().top <= 110) {
								lastAbove = h.id;
							} else {
								break;
							}
						}
						activeHeadingId = lastAbove;
					}
				},
				{
					rootMargin: '-84px 0px -68% 0px',
					threshold: [0, 1]
				}
			);
			for (const h of headingNodes) {
				observer.observe(h);
			}
		}

		// 3. Sync localized label on build-time [data-copy-code] buttons
		const copyBtns = bodyEl.querySelectorAll<HTMLButtonElement>('button[data-copy-code]');
		for (const btn of copyBtns) {
			btn.textContent = copyLabel;
			btn.setAttribute('aria-label', copyLabel);
		}

		// 4. Delegated click handler for all code copy buttons
		const onBodyClick = (event: MouseEvent) => {
			const target = event.target as HTMLElement | null;
			const copyBtn = target?.closest<HTMLButtonElement>('button[data-copy-code]');
			if (!copyBtn) return;
			const block = copyBtn.closest<HTMLElement>('.docs-code-block');
			const pre = block?.querySelector<HTMLElement>('pre');
			const codeText = (pre?.textContent ?? '').trimEnd();
			if (codeText) {
				void appState.copyText(codeText);
			}
		};

		bodyEl.addEventListener('click', onBodyClick);

		return () => {
			observer?.disconnect();
			bodyEl?.removeEventListener('click', onBodyClick);
		};
	});

	function handleWindowKeydown(e: KeyboardEvent) {
		if (e.key === 'Escape' && mobileSidebarOpen) {
			mobileSidebarOpen = false;
		}
	}
</script>

<svelte:window onkeydown={handleWindowKeydown} />

<section>
	<div class="{CONTAINER} py-6 lg:py-8">
		<div
			class="grid grid-cols-1 items-start gap-6 lg:grid-cols-[260px_minmax(0,1fr)_220px] lg:gap-8 [&>*]:min-w-0"
		>
			<!-- Mobile Sidebar Toggle -->
			<div class="flex min-w-0 max-w-full items-center justify-between gap-2.5 lg:hidden">
				<button
					type="button"
					class="{BTN_SM} shrink-0"
					aria-expanded={mobileSidebarOpen}
					onclick={() => (mobileSidebarOpen = !mobileSidebarOpen)}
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
						{#if mobileSidebarOpen}
							<path d="M18 6 6 18M6 6l12 12" />
						{:else}
							<path d="M4 7h16M4 12h16M4 17h16" />
						{/if}
					</svg>
					<span>{t.docsMenuBtn}</span>
				</button>
				<span class="min-w-0 truncate text-right font-mono text-xs text-zinc-500 dark:text-zinc-400">
					{doc.meta.title}
				</span>
			</div>

			<!-- Left Sidebar -->
			<aside
				class="{mobileSidebarOpen
					? 'block rounded-xl border border-zinc-200 bg-white p-4 dark:border-zinc-800 dark:bg-obsidian-surface'
					: 'hidden'} lg:block lg:rounded-none lg:border-0 lg:bg-transparent lg:p-0"
				aria-label="Documentation Sidebar"
			>
				<nav
					class="space-y-5 lg:sticky lg:top-[84px] lg:max-h-[calc(100vh-108px)] lg:overflow-y-auto lg:pr-1"
				>
					{#each sidebarGroups as group (group.id)}
						<div>
							<div
								class="mb-2 font-mono text-[11px] font-semibold tracking-wider text-zinc-500 uppercase"
							>
								{group.label}
							</div>
							<ul class="space-y-1 border-l border-zinc-200 pl-3 dark:border-zinc-800">
								{#each group.items as item (item.slug)}
									<li>
										<a
											href={docHref(doc.lang, item.slug)}
											class="block w-full rounded-md px-2.5 py-1.5 text-left text-[13px] transition-colors {item.slug ===
											doc.slug
												? 'bg-indigo-500/12 font-semibold text-indigo-700 dark:text-vaultra-soft'
												: 'text-zinc-600 hover:bg-zinc-100 hover:text-zinc-900 dark:text-zinc-400 dark:hover:bg-obsidian-elevated dark:hover:text-zinc-100'}"
											aria-current={item.slug === doc.slug ? 'page' : undefined}
											onclick={() => (mobileSidebarOpen = false)}
										>
											{item.title}
										</a>
									</li>
								{/each}
							</ul>
						</div>
					{/each}
				</nav>
			</aside>

			<!-- Center Article -->
			<article
				class="min-w-0 rounded-2xl border border-zinc-200 bg-white p-5 sm:p-8 dark:border-zinc-800 dark:bg-obsidian-surface"
			>
				<div
					class="mb-4 flex flex-wrap items-center gap-2 text-xs font-medium text-zinc-500 dark:text-zinc-400"
				>
					<span class="font-mono text-indigo-600 dark:text-vaultra-soft">{doc.groupLabel}</span>
					<span>/</span>
					<span>{doc.meta.title}</span>
				</div>
				<h1
					class="text-2xl font-extrabold tracking-tight text-zinc-950 sm:text-3xl dark:text-zinc-100"
				>
					{doc.meta.title}
				</h1>
				<p class="mt-2 text-sm leading-relaxed text-zinc-600 dark:text-zinc-400">
					{doc.meta.lead}
				</p>
				<hr class="my-6 border-zinc-200 dark:border-zinc-800" />

				<div class="docs-body" bind:this={bodyEl}>
					<!-- eslint-disable-next-line svelte/no-at-html-tags -->
					{@html doc.html}
				</div>

				<!-- Prev / Next Navigation -->
				<nav
					class="mt-10 grid grid-cols-1 gap-3 border-t border-zinc-200 pt-6 sm:grid-cols-2 dark:border-zinc-800"
					aria-label="Documentation Pagination"
				>
					{#if doc.prev}
						<a
							href={docHref(doc.lang, doc.prev.slug)}
							class="flex flex-col items-start rounded-xl border border-zinc-200 bg-zinc-50 p-3.5 text-left transition-colors hover:border-indigo-500/50 dark:border-zinc-800 dark:bg-obsidian-elevated/50"
						>
							<span class="font-mono text-[11px] text-zinc-500">{t.prevPage}</span>
							<span class="mt-1 text-sm font-semibold text-zinc-900 dark:text-zinc-100">
								{doc.prev.title}
							</span>
						</a>
					{/if}

					{#if doc.next}
						<a
							href={docHref(doc.lang, doc.next.slug)}
							class="flex flex-col items-end rounded-xl border border-zinc-200 bg-zinc-50 p-3.5 text-right transition-colors hover:border-indigo-500/50 dark:border-zinc-800 dark:bg-obsidian-elevated/50 {!doc.prev
								? 'sm:col-start-2'
								: ''}"
						>
							<span class="font-mono text-[11px] text-zinc-500">{t.nextPage}</span>
							<span class="mt-1 text-sm font-semibold text-zinc-900 dark:text-zinc-100">
								{doc.next.title}
							</span>
						</a>
					{/if}
				</nav>
			</article>

			<!-- Right "On This Page" TOC -->
			<aside class="hidden lg:block" aria-label={t.docsTocTitle}>
				<div
					class="sticky top-[84px] max-h-[calc(100vh-108px)] overflow-y-auto border-l border-zinc-200 pl-4 dark:border-zinc-800"
				>
					<div
						class="mb-3 font-mono text-[11px] font-semibold tracking-wider text-zinc-500 uppercase"
					>
						{t.docsTocTitle}
					</div>
					<ul class="space-y-2 text-xs">
						{#each tocHeadings as heading (heading.id)}
							<li>
								<a
									href="#{heading.id}"
									aria-current={activeHeadingId === heading.id ? 'location' : undefined}
									class="block leading-snug transition-colors {heading.level === 3
										? 'pl-3'
										: ''} {activeHeadingId === heading.id
										? 'font-semibold text-indigo-600 dark:text-vaultra-soft'
										: 'text-zinc-600 hover:text-indigo-600 dark:text-zinc-400 dark:hover:text-vaultra-soft'}"
									onclick={() => (activeHeadingId = heading.id)}
								>
									{heading.text}
								</a>
							</li>
						{/each}
					</ul>
				</div>
			</aside>
		</div>
	</div>
</section>
