// See https://svelte.dev/docs/kit/types#app.d.ts
// for information about these interfaces
declare global {
	namespace App {
		// interface Error {}
		// interface Locals {}
		// interface PageData {}
		// interface PageState {}
		// interface Platform {}
	}
}

declare module '*.md' {
	export interface DocHeading {
		id: string;
		text: string;
		level: 2 | 3;
	}
	export type DocGroupId =
		| 'getting-started'
		| 'storage-embeddings'
		| 'arch-sec'
		| 'clients-migration'
		| 'reference';
	export interface DocFrontmatter {
		slug: string;
		group: DocGroupId;
		title: string;
		lead: string;
		headings: DocHeading[];
		keywords?: string[];
	}
	export const metadata: DocFrontmatter;
	export const html: string;
	const doc: { metadata: DocFrontmatter; html: string };
	export default doc;
}

export {};
