<script lang="ts">
	import { appState } from '#lib/state.svelte.ts';
	import { CONTAINER, SECTION, SECTION_DESC, SECTION_KICKER, SECTION_TITLE } from '#lib/ui/styles.ts';

	let t = $derived(appState.t);
</script>

<section class={SECTION}>
	<div class={CONTAINER}>
		<div class="mb-8 max-w-2xl">
			<span class={SECTION_KICKER}>{t.archKicker}</span>
			<h2 class={SECTION_TITLE}>{t.archTitle}</h2>
			<p class={SECTION_DESC}>{t.archSub}</p>
		</div>

		<div class="grid grid-cols-1 gap-4 lg:grid-cols-4">
			<div
				class="rounded-xl border border-zinc-200 bg-white p-4 dark:border-zinc-800 dark:bg-obsidian-surface"
			>
				<div class="mb-2 flex items-center justify-between">
					<span class="font-mono text-[11px] font-semibold text-indigo-600 uppercase dark:text-vaultra-soft">
						01 · AI Clients
					</span>
					<span class="h-2 w-2 rounded-full bg-indigo-500"></span>
				</div>
				<h3 class="text-sm font-bold text-zinc-900 dark:text-zinc-100">MCP Consumers</h3>
				<ul class="mt-3 space-y-1.5 font-mono text-xs text-zinc-600 dark:text-zinc-300">
					<li class="rounded bg-zinc-100 px-2.5 py-1.5 dark:bg-obsidian-elevated">
						Claude Desktop / Code
					</li>
					<li class="rounded bg-zinc-100 px-2.5 py-1.5 dark:bg-obsidian-elevated">
						Cursor / Windsurf / Codex
					</li>
					<li class="rounded bg-zinc-100 px-2.5 py-1.5 dark:bg-obsidian-elevated">
						Antigravity / VS Code
					</li>
					<li class="rounded bg-zinc-100 px-2.5 py-1.5 dark:bg-obsidian-elevated">
						Gemini Web / Connectors
					</li>
				</ul>
			</div>

			<div
				class="rounded-xl border border-zinc-200 bg-white p-4 dark:border-zinc-800 dark:bg-obsidian-surface"
			>
				<div class="mb-2 flex items-center justify-between">
					<span class="font-mono text-[11px] font-semibold text-emerald-600 uppercase dark:text-emerald-400">
						02 · Transport
					</span>
					<span class="h-2 w-2 rounded-full bg-emerald-500"></span>
				</div>
				<h3 class="text-sm font-bold text-zinc-900 dark:text-zinc-100">Dual MCP Endpoints</h3>
				<div class="mt-3 space-y-2 text-xs">
					<div
						class="rounded-lg border border-zinc-200 bg-zinc-50 p-2.5 dark:border-zinc-700/70 dark:bg-obsidian-code"
					>
						<div class="font-mono font-semibold text-zinc-900 dark:text-zinc-100">
							vaultra --stdio
						</div>
						<div class="mt-0.5 text-zinc-500 dark:text-zinc-400">
							Local pipe · logs strictly to stderr
						</div>
					</div>
					<div
						class="rounded-lg border border-zinc-200 bg-zinc-50 p-2.5 dark:border-zinc-700/70 dark:bg-obsidian-code"
					>
						<div class="font-mono font-semibold text-zinc-900 dark:text-zinc-100">POST /mcp</div>
						<div class="mt-0.5 text-zinc-500 dark:text-zinc-400">
							Streamable HTTP + OAuth 2.1 / PAT
						</div>
					</div>
				</div>
			</div>

			<div
				class="rounded-xl border border-zinc-200 bg-white p-4 dark:border-zinc-800 dark:bg-obsidian-surface"
			>
				<div class="mb-2 flex items-center justify-between">
					<span class="font-mono text-[11px] font-semibold text-amber-600 uppercase dark:text-vaultra-amber">
						03 · Core &amp; Guard
					</span>
					<span class="h-2 w-2 rounded-full bg-amber-500"></span>
				</div>
				<h3 class="text-sm font-bold text-zinc-900 dark:text-zinc-100">VaultraMcp.Core</h3>
				<ul class="mt-3 space-y-1.5 text-xs text-zinc-600 dark:text-zinc-300">
					<li class="rounded bg-zinc-100 px-2.5 py-1.5 dark:bg-obsidian-elevated">
						<span class="font-mono font-semibold">SecretGuard</span> (15 rules pre-embed)
					</li>
					<li class="rounded bg-zinc-100 px-2.5 py-1.5 dark:bg-obsidian-elevated">
						<span class="font-mono font-semibold">VaultPathGuard</span> (symlink &amp; 2 MiB)
					</li>
					<li class="rounded bg-zinc-100 px-2.5 py-1.5 dark:bg-obsidian-elevated">
						<span class="font-mono font-semibold">VSA + IMediator</span> pipeline
					</li>
					<li class="rounded bg-zinc-100 px-2.5 py-1.5 dark:bg-obsidian-elevated">
						<span class="font-mono font-semibold">4-Layer</span> delete confirmation
					</li>
				</ul>
			</div>

			<div
				class="rounded-xl border border-zinc-200 bg-white p-4 dark:border-zinc-800 dark:bg-obsidian-surface"
			>
				<div class="mb-2 flex items-center justify-between">
					<span class="font-mono text-[11px] font-semibold text-indigo-600 uppercase dark:text-vaultra-soft">
						04 · Backends
					</span>
					<span class="h-2 w-2 rounded-full bg-indigo-500"></span>
				</div>
				<h3 class="text-sm font-bold text-zinc-900 dark:text-zinc-100">Storage &amp; Embeddings</h3>
				<div class="mt-3 space-y-2 text-xs">
					<div>
						<div class="mb-1 font-mono text-[10px] font-semibold text-zinc-500 uppercase">
							IMemoryStore / IMemoryMirror
						</div>
						<div class="flex flex-wrap gap-1.5 font-mono">
							<span class="rounded bg-indigo-500/12 px-2 py-0.5 text-indigo-700 dark:text-vaultra-soft">
								sqlite
							</span>
							<span
								class="rounded bg-zinc-100 px-2 py-0.5 text-zinc-700 dark:bg-obsidian-elevated dark:text-zinc-300"
							>
								qdrant
							</span>
							<span class="rounded bg-amber-500/12 px-2 py-0.5 text-amber-700 dark:text-vaultra-amber">
								obsidian A/B
							</span>
						</div>
					</div>
					<div>
						<div class="mb-1 font-mono text-[10px] font-semibold text-zinc-500 uppercase">
							IEmbeddingProvider
						</div>
						<div class="flex flex-wrap gap-1.5 font-mono">
							<span
								class="rounded bg-emerald-500/12 px-2 py-0.5 text-emerald-700 dark:text-emerald-400"
							>
								onnx INT8
							</span>
							<span
								class="rounded bg-zinc-100 px-2 py-0.5 text-zinc-700 dark:bg-obsidian-elevated dark:text-zinc-300"
							>
								ollama
							</span>
							<span
								class="rounded bg-zinc-100 px-2 py-0.5 text-zinc-700 dark:bg-obsidian-elevated dark:text-zinc-300"
							>
								openai
							</span>
							<span
								class="rounded bg-zinc-100 px-2 py-0.5 text-zinc-700 dark:bg-obsidian-elevated dark:text-zinc-300"
							>
								gemini
							</span>
							<span
								class="rounded bg-zinc-100 px-2 py-0.5 text-zinc-700 dark:bg-obsidian-elevated dark:text-zinc-300"
							>
								none
							</span>
						</div>
					</div>
				</div>
			</div>
		</div>
	</div>
</section>
