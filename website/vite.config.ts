import process from 'node:process';
import adapter from '@sveltejs/adapter-static';
import { sveltekit } from '@sveltejs/kit/vite';
import { vitePreprocess } from '@sveltejs/vite-plugin-svelte';
import tailwindcss from '@tailwindcss/vite';
import { defineConfig } from 'vite';
import { vaultraDocsPlugin } from './vite-docs-plugin.ts';

const rawBasePath = process.env.BASE_PATH ?? '';
const basePath: '' | `/${string}` = rawBasePath.startsWith('/')
	? (rawBasePath as `/${string}`)
	: '';

export default defineConfig({
	plugins: [
		vaultraDocsPlugin(),
		tailwindcss(),
		sveltekit({
			preprocess: vitePreprocess(),
			adapter: adapter({
				pages: 'build',
				assets: 'build',
				fallback: '404.html',
				strict: true
			}),
			paths: {
				base: basePath
			},
			prerender: {
				handleHttpError: 'fail',
				handleMissingId: 'fail'
			}
		})
	]
});
