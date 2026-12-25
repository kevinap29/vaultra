<script lang="ts">
	import { browser } from '$app/env';
	import { goto } from '$app/navigation';
	import SeoHead from '#lib/components/SeoHead.svelte';
	import { DEFAULT_DOC_SLUG } from '#lib/constants.ts';
	import { I18N } from '#lib/i18n.ts';
	import { docHref } from '#lib/paths.ts';
	import { appState } from '#lib/state.svelte.ts';
	import { BTN_PRIMARY, SECTION_DESC, SECTION_TITLE } from '#lib/ui/styles.ts';
	import type { PageData } from './$types';

	interface Props {
		data: PageData;
	}

	let { data }: Props = $props();

	let targetHref = $derived(docHref(data.lang, DEFAULT_DOC_SLUG));
	let t = $derived(I18N[data.lang]);

	$effect(() => {
		appState.setLang(data.lang);
		if (!browser) return;
		void goto(targetHref, { replace: true });
	});
</script>

<SeoHead
	title={data.lang === 'id' ? 'Dokumentasi Vaultra MCP' : 'Vaultra MCP Documentation'}
	description={data.lang === 'id'
		? 'Mengarahkan ke Dokumentasi Vaultra MCP — Mulai Cepat.'
		: 'Redirecting to Vaultra MCP Documentation — Quick Start.'}
	canonicalPath={`/${data.lang}/docs/${DEFAULT_DOC_SLUG}/`}
	lang={data.lang}
	noindex={true}
/>

<svelte:head>
	<meta http-equiv="refresh" content="0;url={targetHref}" />
</svelte:head>

<section class="py-14 sm:py-20">
	<div class="mx-auto w-full max-w-[520px] px-4 text-center sm:px-6">
		<h1 class={SECTION_TITLE}>{t.navDocs}</h1>
		<p class="{SECTION_DESC} mb-5">
			{data.lang === 'id'
				? 'Mengarahkan ke panduan Mulai Cepat Vaultra MCP...'
				: 'Redirecting to Vaultra MCP Quick Start...'}
		</p>
		<a href={targetHref} class={BTN_PRIMARY}>
			{data.lang === 'id' ? 'Buka Mulai Cepat' : 'Open Quick Start'}
		</a>
	</div>
</section>
