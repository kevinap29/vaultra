import path from 'node:path';
import rehypeStringify from 'rehype-stringify';
import remarkFrontmatter from 'remark-frontmatter';
import remarkGfm from 'remark-gfm';
import remarkParse from 'remark-parse';
import remarkRehype from 'remark-rehype';
import { createHighlighter, type Highlighter } from 'shiki';
import { unified } from 'unified';
import type { Plugin } from 'vite';
import { parse as parseYaml } from 'yaml';

const SHIKI_LANGS = [
	'bash',
	'powershell',
	'json',
	'yaml',
	'toml',
	'ini',
	'dockerfile',
	'sql',
	'csharp',
	'text'
] as const;

type ShikiLang = (typeof SHIKI_LANGS)[number];

const LANG_ALIASES: Record<string, ShikiLang> = {
	sh: 'bash',
	shell: 'bash',
	zsh: 'bash',
	ps1: 'powershell',
	pwsh: 'powershell',
	ps: 'powershell',
	yml: 'yaml',
	cs: 'csharp',
	'c#': 'csharp',
	docker: 'dockerfile',
	conf: 'ini',
	nginx: 'ini',
	caddyfile: 'ini',
	caddy: 'ini',
	systemd: 'ini',
	service: 'ini',
	env: 'ini',
	jsonc: 'json',
	plaintext: 'text',
	txt: 'text',
	md: 'text',
	markdown: 'text'
};

let highlighterPromise: Promise<Highlighter> | null = null;

function getHighlighter(): Promise<Highlighter> {
	if (!highlighterPromise) {
		highlighterPromise = createHighlighter({
			themes: ['github-dark-default', 'github-light-default'],
			langs: [...SHIKI_LANGS]
		});
	}
	return highlighterPromise;
}

function escapeAttr(value: string): string {
	return value
		.replace(/&/g, '&amp;')
		.replace(/"/g, '&quot;')
		.replace(/</g, '&lt;')
		.replace(/>/g, '&gt;');
}

function resolveShikiLang(rawLang: string): ShikiLang {
	const normalized = rawLang.trim().toLowerCase();
	if ((SHIKI_LANGS as readonly string[]).includes(normalized)) {
		return normalized as ShikiLang;
	}
	return LANG_ALIASES[normalized] ?? 'text';
}

interface AstNode {
	type: string;
	tagName?: string;
	value?: string;
	properties?: Record<string, unknown>;
	children?: AstNode[];
}

interface ExtractedHeading {
	id: string;
	text: string;
	level: 2 | 3;
}

function extractText(node: AstNode | null | undefined): string {
	if (!node) return '';
	if (node.type === 'text') return node.value ?? '';
	if (Array.isArray(node.children)) {
		return node.children.map(extractText).join('');
	}
	return '';
}

function slugify(text: string): string {
	return text
		.toLowerCase()
		.replace(/[^a-z0-9\s-]/g, '')
		.trim()
		.replace(/\s+/g, '-')
		.replace(/-+/g, '-');
}

function normalizeClasses(value: unknown): string[] {
	if (Array.isArray(value)) {
		return value.map(String);
	}
	if (typeof value === 'string' && value.trim()) {
		return value.trim().split(/\s+/);
	}
	return [];
}

type CalloutKind = 'tip' | 'security' | 'warning' | 'note';

interface CalloutMatch {
	kind: CalloutKind;
	stripAlertTag?: boolean;
}

function detectCallout(blockquote: AstNode): CalloutMatch | null {
	const children = blockquote.children ?? [];
	const firstPara = children.find((c) => c.type === 'element' && c.tagName === 'p');
	if (!firstPara || !Array.isArray(firstPara.children) || firstPara.children.length === 0) {
		return null;
	}

	const leadingText = extractText(firstPara).trim();
	const alertMatch = leadingText.match(/^\[!(TIP|NOTE|WARNING|CAUTION|IMPORTANT)\]/i);
	if (alertMatch) {
		const token = alertMatch[1].toUpperCase();
		if (token === 'TIP') return { kind: 'tip', stripAlertTag: true };
		if (token === 'CAUTION') return { kind: 'security', stripAlertTag: true };
		if (token === 'WARNING') return { kind: 'warning', stripAlertTag: true };
		return { kind: 'note', stripAlertTag: true };
	}

	const prefixMatch = leadingText.match(
		/^(Tip|Tips|Security|Keamanan|Warning|Peringatan|Note|Catatan)\s*:/i
	);
	if (!prefixMatch) return null;

	const keyword = prefixMatch[1].toLowerCase();
	if (keyword === 'tip' || keyword === 'tips') return { kind: 'tip' };
	if (keyword === 'security' || keyword === 'keamanan') return { kind: 'security' };
	if (keyword === 'warning' || keyword === 'peringatan') return { kind: 'warning' };
	return { kind: 'note' };
}

function stripAlertPrefix(blockquote: AstNode, kind: CalloutKind): void {
	const firstPara = (blockquote.children ?? []).find(
		(c) => c.type === 'element' && c.tagName === 'p'
	);
	if (!firstPara || !Array.isArray(firstPara.children) || firstPara.children.length === 0) return;

	const firstNode = firstPara.children[0];
	if (firstNode?.type === 'text' && typeof firstNode.value === 'string') {
		firstNode.value = firstNode.value.replace(
			/^\s*\[!(TIP|NOTE|WARNING|CAUTION|IMPORTANT)\]\s*/i,
			''
		);
	}

	const labels: Record<CalloutKind, string> = {
		tip: 'Tip',
		security: 'Security',
		warning: 'Warning',
		note: 'Note'
	};

	const labelNode: AstNode = {
		type: 'element',
		tagName: 'div',
		properties: { className: ['docs-callout-title'] },
		children: [{ type: 'text', value: labels[kind] }]
	};

	blockquote.children = [labelNode, ...(blockquote.children ?? [])];
}

interface PendingCodeBlock {
	parent: AstNode;
	index: number;
	displayLang: string;
	shikiLang: ShikiLang;
	codeText: string;
}

async function compileMarkdownDoc(
	source: string,
	filePath: string
): Promise<{ metadata: Record<string, unknown>; html: string }> {
	let parsedFrontmatter: Record<string, unknown> = {};
	const extractedHeadings: ExtractedHeading[] = [];

	const remarkExtractFrontmatter = () => (tree: AstNode) => {
		if (!Array.isArray(tree.children)) return;
		const yamlIndex = tree.children.findIndex((child) => child.type === 'yaml');
		if (yamlIndex >= 0) {
			const yamlNode = tree.children[yamlIndex];
			if (typeof yamlNode.value === 'string' && yamlNode.value.trim()) {
				const parsed = parseYaml(yamlNode.value);
				if (parsed && typeof parsed === 'object' && !Array.isArray(parsed)) {
					parsedFrontmatter = parsed as Record<string, unknown>;
				}
			}
			tree.children.splice(yamlIndex, 1);
		}
	};

	const rehypeVaultraDocs = () => async (tree: AstNode) => {
		const seenIds = new Set<string>();
		const pendingCodeBlocks: PendingCodeBlock[] = [];

		function walk(node: AstNode | undefined, parent: AstNode | null, index: number): void {
			if (!node || typeof node !== 'object') return;

			if (node.type === 'element') {
				node.properties = node.properties ?? {};

				if (node.tagName === 'h2' || node.tagName === 'h3') {
					let customId: string | null = null;
					const lastChild =
						Array.isArray(node.children) && node.children.length > 0
							? node.children[node.children.length - 1]
							: null;

					if (lastChild && lastChild.type === 'text' && typeof lastChild.value === 'string') {
						const m = lastChild.value.match(/\s*\{#([a-zA-Z0-9_-]+)\}\s*$/);
						if (m && m.index !== undefined) {
							customId = m[1];
							lastChild.value = lastChild.value.slice(0, m.index);
						}
					}

					const cleanText = extractText(node).trim();
					const existingId = typeof node.properties.id === 'string' ? node.properties.id : '';
					const baseId = customId || existingId || slugify(cleanText) || 'section';
					let uniqueId = baseId;
					let counter = 2;
					while (seenIds.has(uniqueId)) {
						uniqueId = `${baseId}-${counter++}`;
					}
					seenIds.add(uniqueId);
					node.properties.id = uniqueId;
					extractedHeadings.push({
						id: uniqueId,
						text: cleanText,
						level: node.tagName === 'h3' ? 3 : 2
					});
				} else if (node.tagName === 'a') {
					const href = String(node.properties.href ?? '');
					const classes = normalizeClasses(node.properties.className);
					if (href.startsWith('https://') || href.startsWith('http://')) {
						node.properties.target = '_blank';
						node.properties.rel = 'noopener noreferrer';
						if (!classes.includes('doc-link')) {
							classes.push('doc-link');
						}
					} else if (!classes.includes('doc-link')) {
						classes.push('doc-link');
					}
					node.properties.className = classes;
				} else if (
					node.tagName === 'table' &&
					parent &&
					Array.isArray(parent.children) &&
					!(
						parent.type === 'element' &&
						parent.tagName === 'div' &&
						normalizeClasses(parent.properties?.className).includes('docs-table-wrap')
					)
				) {
					const classes = normalizeClasses(node.properties.className);
					if (!classes.includes('docs-table')) {
						classes.push('docs-table');
					}
					node.properties.className = classes;

					const wrapper: AstNode = {
						type: 'element',
						tagName: 'div',
						properties: { className: ['docs-table-wrap'] },
						children: [node]
					};
					parent.children[index] = wrapper;
					return;
				} else if (node.tagName === 'blockquote') {
					const match = detectCallout(node);
					if (match) {
						node.tagName = 'div';
						node.properties.role = 'note';
						node.properties.className = ['docs-callout', `docs-callout-${match.kind}`];
						if (match.stripAlertTag) {
							stripAlertPrefix(node, match.kind);
						}
					} else {
						const classes = normalizeClasses(node.properties.className);
						if (!classes.includes('docs-blockquote')) {
							classes.push('docs-blockquote');
						}
						node.properties.className = classes;
					}
				} else if (node.tagName === 'pre' && parent && Array.isArray(parent.children)) {
					const codeChild = (node.children ?? []).find(
						(c) => c.type === 'element' && c.tagName === 'code'
					);
					if (codeChild) {
						const codeClasses = normalizeClasses(codeChild.properties?.className);
						const langClass = codeClasses.find((cls) => cls.startsWith('language-'));
						const displayLang = langClass ? langClass.slice('language-'.length).toLowerCase() : 'text';
						const shikiLang = resolveShikiLang(displayLang);
						const codeText = extractText(codeChild).replace(/\r\n/g, '\n').trimEnd();

						pendingCodeBlocks.push({
							parent,
							index,
							displayLang,
							shikiLang,
							codeText
						});
						return;
					}
				}
			}

			if (Array.isArray(node.children)) {
				for (let i = 0; i < node.children.length; i++) {
					walk(node.children[i], node, i);
				}
			}
		}

		walk(tree, null, -1);

		if (pendingCodeBlocks.length > 0) {
			const highlighter = await getHighlighter();
			for (const block of pendingCodeBlocks) {
				const shikiHtml = highlighter.codeToHtml(block.codeText, {
					lang: block.shikiLang,
					themes: {
						dark: 'github-dark-default',
						light: 'github-light-default'
					},
					defaultColor: false
				});
				const preEnhanced = shikiHtml
					.replace('<pre class="shiki', '<pre class="docs-code-pre shiki')
					.replace(' tabindex="0"', '');

				const wrapped =
					`<div class="docs-code-block" data-lang="${escapeAttr(block.displayLang)}">` +
					`<div class="docs-code-head">` +
					`<span class="docs-code-lang">${escapeAttr(block.displayLang)}</span>` +
					`<button type="button" class="docs-code-copy" data-copy-code>Copy</button>` +
					`</div>` +
					`${preEnhanced}` +
					`</div>`;

				if (Array.isArray(block.parent.children)) {
					block.parent.children[block.index] = {
						type: 'raw',
						value: wrapped
					};
				}
			}
		}
	};

	const file = await unified()
		.use(remarkParse)
		.use(remarkGfm)
		.use(remarkFrontmatter, ['yaml'])
		.use(remarkExtractFrontmatter)
		.use(remarkRehype, { allowDangerousHtml: false })
		.use(rehypeVaultraDocs)
		.use(rehypeStringify, { allowDangerousHtml: true })
		.process(source);

	const fallbackSlug = path.basename(filePath, '.md');
	const fmHeadings = Array.isArray(parsedFrontmatter.headings) ? parsedFrontmatter.headings : [];

	const metadata: Record<string, unknown> = {
		slug: typeof parsedFrontmatter.slug === 'string' ? parsedFrontmatter.slug : fallbackSlug,
		group: typeof parsedFrontmatter.group === 'string' ? parsedFrontmatter.group : 'getting-started',
		title: typeof parsedFrontmatter.title === 'string' ? parsedFrontmatter.title : fallbackSlug,
		lead: typeof parsedFrontmatter.lead === 'string' ? parsedFrontmatter.lead : '',
		headings: fmHeadings.length > 0 ? fmHeadings : extractedHeadings,
		keywords: Array.isArray(parsedFrontmatter.keywords)
			? parsedFrontmatter.keywords.map(String)
			: []
	};

	return {
		metadata,
		html: String(file)
	};
}

export function vaultraDocsPlugin(): Plugin {
	return {
		name: 'vaultra-docs-markdown',
		enforce: 'pre',
		async transform(code: string, id: string) {
			const [cleanId] = id.split('?');
			if (!cleanId.endsWith('.md')) return null;

			const normalized = cleanId.replace(/\\/g, '/');
			if (!normalized.includes('/src/content/docs/')) return null;

			const { metadata, html } = await compileMarkdownDoc(code, cleanId);
			const output =
				`export const metadata = ${JSON.stringify(metadata)};\n` +
				`export const html = ${JSON.stringify(html)};\n` +
				`export default { metadata, html };\n`;

			return {
				code: output,
				map: null
			};
		}
	};
}
