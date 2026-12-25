import type { ChangelogRelease } from './changelog.ts';
import {
	APP_VERSION,
	AUTHOR_URL,
	DEFAULT_DOC_SLUG,
	EXTERNAL_LINKS,
	OG_IMAGE_URL,
	SITE_BASE_URL,
	SITE_NAME
} from './constants.ts';
import type { ResolvedDocPage } from './docs.ts';
import type { Lang } from './i18n.ts';

export interface SeoAlternates {
	en: string;
	id: string;
	xDefault?: string;
}

export function toAbsoluteSiteUrl(path: string): string {
	const normalized = path.startsWith('/') ? path : `/${path}`;
	return `${SITE_BASE_URL}${normalized}`;
}

export function getDocAlternates(slug: string): SeoAlternates {
	const en = `/en/docs/${slug}/`;
	const id = `/id/docs/${slug}/`;
	return { en, id, xDefault: en };
}

export function buildSoftwareApplicationJsonLd(): Record<string, unknown> {
	return {
		'@context': 'https://schema.org',
		'@type': 'SoftwareApplication',
		name: SITE_NAME,
		softwareVersion: APP_VERSION.replace(/^v/, ''),
		operatingSystem: 'Windows, Linux, macOS',
		applicationCategory: 'DeveloperApplication',
		description:
			'Private, pluggable .NET 10 MCP memory server with hybrid SQLite FTS5 + Vector RRF search, optional Qdrant & Obsidian Markdown storage, built-in OAuth 2.1 + PKCE, SecretGuard, and Operator Dashboard.',
		url: toAbsoluteSiteUrl('/'),
		image: OG_IMAGE_URL,
		license: 'https://www.apache.org/licenses/LICENSE-2.0',
		codeRepository: EXTERNAL_LINKS.github,
		downloadUrl: `${EXTERNAL_LINKS.github}/releases/latest`,
		offers: {
			'@type': 'Offer',
			price: '0',
			priceCurrency: 'USD'
		},
		author: {
			'@type': 'Person',
			name: 'kevinap29',
			url: AUTHOR_URL
		}
	};
}

export function buildWebApplicationJsonLd(): Record<string, unknown> {
	return {
		'@context': 'https://schema.org',
		'@type': 'WebApplication',
		name: 'Vaultra MCP Operator Dashboard — Interactive Demo',
		applicationCategory: 'DeveloperApplication',
		operatingSystem: 'Any (Web Browser)',
		browserRequirements: 'Requires JavaScript',
		description:
			'Interactive mock-mode preview of the Vaultra MCP Svelte 5 Operator Dashboard featuring Overview metrics, Memory Explorer, 6-client Provider Snippets, OAuth 2.1/PAT Auth, and live Audit Log.',
		url: toAbsoluteSiteUrl('/demo/'),
		image: OG_IMAGE_URL,
		isAccessibleForFree: true,
		offers: {
			'@type': 'Offer',
			price: '0',
			priceCurrency: 'USD'
		},
		author: {
			'@type': 'Person',
			name: 'kevinap29',
			url: AUTHOR_URL
		}
	};
}

export function buildDocTechArticleJsonLd(
	doc: ResolvedDocPage,
	canonicalPath: string
): Record<string, unknown> {
	const jsonLd: Record<string, unknown> = {
		'@context': 'https://schema.org',
		'@type': 'TechArticle',
		headline: doc.meta.title,
		description: doc.meta.lead,
		inLanguage: doc.lang,
		url: toAbsoluteSiteUrl(canonicalPath),
		image: OG_IMAGE_URL,
		isPartOf: {
			'@type': 'WebSite',
			name: SITE_NAME,
			url: toAbsoluteSiteUrl('/')
		},
		author: {
			'@type': 'Person',
			name: 'kevinap29',
			url: AUTHOR_URL
		}
	};

	if (doc.meta.keywords && doc.meta.keywords.length > 0) {
		jsonLd.keywords = doc.meta.keywords.join(', ');
	}

	return jsonLd;
}

export function buildDocBreadcrumbJsonLd(
	lang: Lang,
	title: string,
	canonicalPath: string
): Record<string, unknown> {
	return {
		'@context': 'https://schema.org',
		'@type': 'BreadcrumbList',
		itemListElement: [
			{
				'@type': 'ListItem',
				position: 1,
				name: SITE_NAME,
				item: toAbsoluteSiteUrl('/')
			},
			{
				'@type': 'ListItem',
				position: 2,
				name: lang === 'id' ? 'Dokumentasi' : 'Documentation',
				item: toAbsoluteSiteUrl(`/${lang}/docs/${DEFAULT_DOC_SLUG}/`)
			},
			{
				'@type': 'ListItem',
				position: 3,
				name: title,
				item: toAbsoluteSiteUrl(canonicalPath)
			}
		]
	};
}

export function buildChangelogJsonLd(
	releases: readonly ChangelogRelease[]
): Record<string, unknown>[] {
	const collectionPage: Record<string, unknown> = {
		'@context': 'https://schema.org',
		'@type': 'CollectionPage',
		name: `${SITE_NAME} Changelog`,
		description:
			'Semantic Versioning releases, OAuth 2.1 security hardening, vaultra CLI updates, and pluggable storage milestones for Vaultra MCP.',
		url: toAbsoluteSiteUrl('/changelog/'),
		image: OG_IMAGE_URL,
		isPartOf: {
			'@type': 'WebSite',
			name: SITE_NAME,
			url: toAbsoluteSiteUrl('/')
		},
		about: {
			'@type': 'SoftwareApplication',
			name: SITE_NAME,
			softwareVersion: APP_VERSION.replace(/^v/, ''),
			operatingSystem: 'Windows, Linux, macOS',
			applicationCategory: 'DeveloperApplication',
			license: 'https://www.apache.org/licenses/LICENSE-2.0',
			codeRepository: EXTERNAL_LINKS.github,
			downloadUrl: `${EXTERNAL_LINKS.github}/releases/latest`
		},
		mainEntity: {
			'@type': 'ItemList',
			itemListOrder: 'https://schema.org/ItemListOrderDescending',
			numberOfItems: releases.length,
			itemListElement: releases.map((release, index) => ({
				'@type': 'ListItem',
				position: index + 1,
				name: `${SITE_NAME} ${release.version} — ${release.summary.en}`,
				url: toAbsoluteSiteUrl(`/changelog/#${release.id}`)
			}))
		},
		author: {
			'@type': 'Person',
			name: 'kevinap29',
			url: AUTHOR_URL
		}
	};

	const breadcrumb: Record<string, unknown> = {
		'@context': 'https://schema.org',
		'@type': 'BreadcrumbList',
		itemListElement: [
			{
				'@type': 'ListItem',
				position: 1,
				name: SITE_NAME,
				item: toAbsoluteSiteUrl('/')
			},
			{
				'@type': 'ListItem',
				position: 2,
				name: 'Changelog',
				item: toAbsoluteSiteUrl('/changelog/')
			}
		]
	};

	return [collectionPage, breadcrumb];
}
