<script lang="ts">
	import SeoHead from '#lib/components/SeoHead.svelte';
	import ArchitectureDiagram from '#lib/components/home/ArchitectureDiagram.svelte';
	import HeroSection from '#lib/components/home/HeroSection.svelte';
	import McpToolsSection from '#lib/components/home/McpToolsSection.svelte';
	import QuickStartSection from '#lib/components/home/QuickStartSection.svelte';
	import SecurityOAuthSection from '#lib/components/home/SecurityOAuthSection.svelte';
	import SupportBanner from '#lib/components/home/SupportBanner.svelte';
	import { buildSoftwareApplicationJsonLd } from '#lib/seo.ts';
	import { appState } from '#lib/state.svelte.ts';

	const homeJsonLd = buildSoftwareApplicationJsonLd();
</script>

<SeoHead
	title={appState.t.pageTitleHome}
	description={appState.t.pageDescHome}
	canonicalPath="/"
	lang={appState.lang}
	type="website"
	jsonLd={homeJsonLd}
/>

<HeroSection />
<ArchitectureDiagram />
<QuickStartSection />
<McpToolsSection />
<SecurityOAuthSection />
<SupportBanner />
