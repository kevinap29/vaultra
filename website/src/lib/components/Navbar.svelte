<script lang="ts">
	import { goto } from '$app/navigation';
	import { page } from '$app/state';
	import { APP_VERSION, DEFAULT_DOC_SLUG, EXTERNAL_LINKS, SITE_NAME } from '#lib/constants.ts';
	import { I18N, type Lang } from '#lib/i18n.ts';
	import { changelogHref, demoHref, docHref, homeHref } from '#lib/paths.ts';
	import { appState } from '#lib/state.svelte.ts';
	import { BTN_ICON, CONTAINER, KBD_BADGE } from '#lib/ui/styles.ts';
	import BrandLogo from './BrandLogo.svelte';

	let activeSection = $derived.by<'home' | 'docs' | 'changelog' | 'demo'>(() => {
		const routeId = page.route.id ?? '/';
		if (routeId.startsWith('/changelog')) return 'changelog';
		if (routeId.startsWith('/demo')) return 'demo';
		if (routeId.startsWith('/docs') || routeId.startsWith('/[lang=lang]/docs')) {
			return 'docs';
		}
		return 'home';
	});

	let activeLang = $derived<Lang>(
		page.params.lang === 'en' || page.params.lang === 'id' ? page.params.lang : appState.lang
	);

	let t = $derived(I18N[activeLang]);
	let docsHref = $derived(docHref(activeLang, DEFAULT_DOC_SLUG));

	$effect(() => {
		void page.url.pathname;
		appState.mobileMenuOpen = false;
	});

	function handleWindowKeydown(e: KeyboardEvent) {
		if (e.key === 'Escape' && appState.mobileMenuOpen) {
			appState.mobileMenuOpen = false;
		}
	}

	async function switchLang(nextLang: Lang) {
		appState.setLang(nextLang);

		const routeLang = page.params.lang;
		if (routeLang === 'en' || routeLang === 'id') {
			const slug = page.params.slug ?? DEFAULT_DOC_SLUG;
			const headingId = page.url.hash.replace(/^#/, '') || null;
			await goto(docHref(nextLang, slug, headingId), { reset: false });
		}
	}

	const NAV_TAB_BASE = 'rounded-md px-3 py-1.5 text-[13px] whitespace-nowrap transition-colors';
	const NAV_TAB_ACTIVE = 'bg-indigo-500/15 font-semibold text-indigo-700 dark:text-vaultra-soft';
	const NAV_TAB_IDLE =
		'font-medium text-zinc-600 hover:bg-zinc-100 hover:text-zinc-900 dark:text-zinc-400 dark:hover:bg-obsidian-elevated dark:hover:text-zinc-100';

	const MOBILE_TAB_BASE = 'rounded-lg px-3 py-2 text-left text-sm transition-colors';
	const MOBILE_TAB_ACTIVE = 'bg-indigo-500/15 font-semibold text-indigo-700 dark:text-vaultra-soft';
	const MOBILE_TAB_IDLE =
		'font-medium text-zinc-700 hover:bg-zinc-100 dark:text-zinc-300 dark:hover:bg-obsidian-elevated';

	const SEG_BTN_BASE = 'cursor-pointer rounded px-2 py-1 text-[11px] font-semibold transition-colors';
	const SEG_BTN_ACTIVE = 'bg-indigo-600 text-white';
	const SEG_BTN_IDLE =
		'bg-transparent text-zinc-600 hover:text-zinc-900 dark:text-zinc-400 dark:hover:text-zinc-100';
</script>

<svelte:window onkeydown={handleWindowKeydown} />

<header
	class="sticky top-0 z-40 h-[60px] border-b border-zinc-200 bg-[#fafafa]/90 backdrop-blur-md dark:border-zinc-800 dark:bg-obsidian-canvas/85"
>
	<div class="{CONTAINER} flex h-full items-center justify-between gap-2 sm:gap-4">
		<div class="flex min-w-0 items-center gap-3 sm:gap-5">
			<div class="flex min-w-0 items-center gap-2.5">
				<a
					href={homeHref()}
					class="flex shrink-0 items-center gap-2.5 rounded-md text-left text-[16px] font-bold tracking-[-0.02em] text-zinc-950 dark:text-zinc-100"
					aria-label="Vaultra MCP Home"
				>
					<BrandLogo size={28} />
					<span>{SITE_NAME}</span>
				</a>
				<a
					href={changelogHref()}
					class="hidden items-center gap-1 rounded-full border border-indigo-500/30 bg-indigo-500/10 px-2.5 py-0.5 font-mono text-[11px] font-semibold text-indigo-700 tabular-nums transition-colors hover:border-indigo-400 hover:bg-indigo-500/20 sm:inline-flex dark:text-vaultra-soft"
					aria-label={`View Changelog ${APP_VERSION}`}
				>
					{APP_VERSION}
				</a>
			</div>

			<nav class="hidden items-center gap-1 lg:flex" aria-label="Primary Views">
				<a
					href={homeHref()}
					class="{NAV_TAB_BASE} {activeSection === 'home' ? NAV_TAB_ACTIVE : NAV_TAB_IDLE}"
					aria-current={activeSection === 'home' ? 'page' : undefined}
				>
					{t.navHome}
				</a>
				<a
					href={docsHref}
					class="{NAV_TAB_BASE} {activeSection === 'docs' ? NAV_TAB_ACTIVE : NAV_TAB_IDLE}"
					aria-current={activeSection === 'docs' ? 'page' : undefined}
				>
					{t.navDocs}
				</a>
				<a
					href={changelogHref()}
					class="{NAV_TAB_BASE} {activeSection === 'changelog' ? NAV_TAB_ACTIVE : NAV_TAB_IDLE}"
					aria-current={activeSection === 'changelog' ? 'page' : undefined}
				>
					{t.navChangelog}
				</a>
				<a
					href={demoHref()}
					class="{NAV_TAB_BASE} {activeSection === 'demo' ? NAV_TAB_ACTIVE : NAV_TAB_IDLE}"
					aria-current={activeSection === 'demo' ? 'page' : undefined}
				>
					{t.navDemo}
				</a>
			</nav>
		</div>

		<div class="flex shrink-0 items-center gap-1.5 sm:gap-2">
			<button
				type="button"
				class="inline-flex h-[34px] w-[34px] shrink-0 cursor-pointer items-center justify-center gap-2 rounded-md border border-zinc-300 bg-white px-0 text-xs text-zinc-600 transition-colors hover:border-zinc-400 hover:text-zinc-900 md:w-auto md:px-2.5 dark:border-zinc-700 dark:bg-obsidian-surface dark:text-zinc-400 dark:hover:border-zinc-500 dark:hover:text-zinc-100"
				aria-label="Search Documentation and CLI"
				onclick={() => (appState.searchOpen = true)}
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
					aria-hidden="true"
				>
					<circle cx="11" cy="11" r="7" />
					<path d="m20 20-3.5-3.5" />
				</svg>
				<span class="hidden md:inline">{t.searchBtn}</span>
				<kbd class="{KBD_BADGE} hidden md:inline-flex">Ctrl K</kbd>
			</button>

			<button
				type="button"
				class="hidden h-[34px] cursor-pointer items-center gap-1.5 rounded-md border border-amber-500/35 bg-amber-500/10 px-2.5 text-xs font-semibold text-amber-700 transition-colors hover:border-amber-500 hover:bg-amber-500/20 sm:inline-flex dark:text-vaultra-amber"
				aria-label="Support Vaultra MCP"
				onclick={() => (appState.supportOpen = true)}
			>
				<svg
					width="13"
					height="13"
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
				<span>{t.supportBtn}</span>
			</button>

			<div
				class="inline-flex items-center rounded-md border border-zinc-300 bg-white p-0.5 dark:border-zinc-700 dark:bg-obsidian-surface"
				role="group"
				aria-label="Language Switcher"
			>
				<button
					type="button"
					class="{SEG_BTN_BASE} {activeLang === 'en' ? SEG_BTN_ACTIVE : SEG_BTN_IDLE}"
					aria-pressed={activeLang === 'en'}
					onclick={() => switchLang('en')}
				>
					EN
				</button>
				<button
					type="button"
					class="{SEG_BTN_BASE} {activeLang === 'id' ? SEG_BTN_ACTIVE : SEG_BTN_IDLE}"
					aria-pressed={activeLang === 'id'}
					onclick={() => switchLang('id')}
				>
					ID
				</button>
			</div>

			<button
				type="button"
				class={BTN_ICON}
				aria-label="Toggle Dark and Light Mode"
				title="Toggle Theme"
				onclick={() => appState.toggleTheme()}
			>
				{#if appState.theme === 'dark'}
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
						<circle cx="12" cy="12" r="4" />
						<path
							d="M12 2v2M12 20v2M4.93 4.93l1.41 1.41M17.66 17.66l1.41 1.41M2 12h2M20 12h2M6.34 17.66l-1.41 1.41M19.07 4.93l-1.41 1.41"
						/>
					</svg>
				{:else}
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
						<path d="M12 3a6 6 0 0 0 9 9 9 9 0 1 1-9-9Z" />
					</svg>
				{/if}
			</button>

			<a
				href={EXTERNAL_LINKS.github}
				target="_blank"
				rel="noopener noreferrer"
				class="hidden h-[34px] w-[34px] shrink-0 items-center justify-center rounded-md border border-zinc-300 bg-white text-zinc-600 transition-colors hover:border-zinc-400 hover:text-zinc-900 sm:inline-flex dark:border-zinc-700 dark:bg-obsidian-surface dark:text-zinc-400 dark:hover:border-zinc-500 dark:hover:text-zinc-100"
				aria-label="Vaultra MCP on GitHub"
			>
				<svg width="16" height="16" viewBox="0 0 24 24" fill="currentColor" aria-hidden="true">
					<path
						d="M12 2C6.477 2 2 6.484 2 12.017c0 4.425 2.865 8.18 6.839 9.504.5.092.682-.217.682-.483 0-.237-.008-.868-.013-1.703-2.782.605-3.369-1.343-3.369-1.343-.454-1.158-1.11-1.466-1.11-1.466-.908-.62.069-.608.069-.608 1.003.07 1.53 1.032 1.53 1.032.892 1.53 2.341 1.088 2.91.832.092-.647.35-1.088.636-1.338-2.22-.253-4.555-1.113-4.555-4.951 0-1.093.39-1.988 1.029-2.688-.103-.253-.446-1.272.098-2.65 0 0 .84-.27 2.75 1.026A9.564 9.564 0 0 1 12 6.844a9.59 9.59 0 0 1 2.504.337c1.909-1.296 2.747-1.027 2.747-1.027.546 1.379.202 2.398.1 2.651.64.7 1.028 1.595 1.028 2.688 0 3.848-2.339 4.695-4.566 4.943.359.309.678.92.678 1.855 0 1.338-.012 2.419-.012 2.747 0 .268.18.58.688.482A10.02 10.02 0 0 0 22 12.017C22 6.484 17.522 2 12 2Z"
					/>
				</svg>
			</a>

			<button
				type="button"
				class="{BTN_ICON} lg:hidden"
				aria-label={appState.mobileMenuOpen ? 'Close Navigation Menu' : 'Open Navigation Menu'}
				aria-expanded={appState.mobileMenuOpen}
				onclick={() => (appState.mobileMenuOpen = !appState.mobileMenuOpen)}
			>
				{#if appState.mobileMenuOpen}
					<svg
						width="17"
						height="17"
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
				{:else}
					<svg
						width="17"
						height="17"
						viewBox="0 0 24 24"
						fill="none"
						stroke="currentColor"
						stroke-width="2"
						stroke-linecap="round"
						stroke-linejoin="round"
						aria-hidden="true"
					>
						<line x1="4" y1="6" x2="20" y2="6" />
						<line x1="4" y1="12" x2="20" y2="12" />
						<line x1="4" y1="18" x2="20" y2="18" />
					</svg>
				{/if}
			</button>
		</div>
	</div>
</header>

{#if appState.mobileMenuOpen}
	<!-- svelte-ignore a11y_click_events_have_key_events -->
	<!-- svelte-ignore a11y_no_static_element_interactions -->
	<div
		class="fixed inset-x-0 top-[60px] bottom-0 z-30 bg-black/50 backdrop-blur-[2px] lg:hidden"
		onclick={(e) => {
			if (e.target === e.currentTarget) appState.mobileMenuOpen = false;
		}}
	>
		<div
			class="border-b border-zinc-200 bg-white/95 p-4 shadow-xl backdrop-blur-md dark:border-zinc-800 dark:bg-obsidian-sidebar/95"
			role="dialog"
			aria-modal="true"
			aria-label="Mobile Navigation"
		>
			<nav class="flex flex-col gap-1.5" aria-label="Mobile Navigation">
				<a
					href={homeHref()}
					class="{MOBILE_TAB_BASE} {activeSection === 'home' ? MOBILE_TAB_ACTIVE : MOBILE_TAB_IDLE}"
					aria-current={activeSection === 'home' ? 'page' : undefined}
					onclick={() => (appState.mobileMenuOpen = false)}
				>
					{t.navHome}
				</a>
				<a
					href={docsHref}
					class="{MOBILE_TAB_BASE} {activeSection === 'docs' ? MOBILE_TAB_ACTIVE : MOBILE_TAB_IDLE}"
					aria-current={activeSection === 'docs' ? 'page' : undefined}
					onclick={() => (appState.mobileMenuOpen = false)}
				>
					{t.navDocs}
				</a>
				<a
					href={changelogHref()}
					class="{MOBILE_TAB_BASE} {activeSection === 'changelog'
						? MOBILE_TAB_ACTIVE
						: MOBILE_TAB_IDLE}"
					aria-current={activeSection === 'changelog' ? 'page' : undefined}
					onclick={() => (appState.mobileMenuOpen = false)}
				>
					{t.navChangelog}
				</a>
				<a
					href={demoHref()}
					class="{MOBILE_TAB_BASE} {activeSection === 'demo' ? MOBILE_TAB_ACTIVE : MOBILE_TAB_IDLE}"
					aria-current={activeSection === 'demo' ? 'page' : undefined}
					onclick={() => (appState.mobileMenuOpen = false)}
				>
					{t.navDemo}
				</a>
				<button
					type="button"
					class="cursor-pointer rounded-lg px-3 py-2 text-left text-sm font-semibold text-amber-700 transition-colors hover:bg-amber-500/10 dark:text-vaultra-amber"
					onclick={() => {
						appState.mobileMenuOpen = false;
						appState.supportOpen = true;
					}}
				>
					{t.supportBtn} / Dukung
				</button>
				<a
					href={EXTERNAL_LINKS.github}
					target="_blank"
					rel="noopener noreferrer"
					class="rounded-lg px-3 py-2 text-left text-sm font-medium text-zinc-600 transition-colors hover:bg-zinc-100 dark:text-zinc-400 dark:hover:bg-obsidian-elevated"
				>
					{t.githubRepo} &#8599;
				</a>
			</nav>
		</div>
	</div>
{/if}
