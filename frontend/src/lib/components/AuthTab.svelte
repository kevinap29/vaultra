<script lang="ts">
	import { untrack } from 'svelte';
	import {
		badgeClasses,
		dedupeStrings,
		formatRelativeTime,
		formatUtcTimestamp,
		outcomeBadgeClasses
	} from '#lib/format.ts';
	import type {
		CreatePatResultDto,
		OAuthConnectorDto,
		RotateSecretResultDto,
		TokenListItemDto
	} from '#lib/types.ts';

	interface Props {
		connector: OAuthConnectorDto | null;
		tokens: TokenListItemDto[];
		loading: boolean;
		error: string | null;
		busyConsentId: string | null;
		openPatTick?: number;
		onPatTriggerConsumed?: () => void;
		onCopy: (text: string, label: string) => void;
		onRotateSecret: (mode: 'grace_10m' | 'revoke_now') => Promise<RotateSecretResultDto>;
		onCreatePat: (label: string, expiresInDays: number | null) => Promise<CreatePatResultDto>;
		onRevokeToken: (id: string) => Promise<void>;
		onApproveConsent: (reqId: string) => void;
		onDenyConsent: (reqId: string) => void;
		onRetry: () => void;
	}

	let {
		connector,
		tokens,
		loading,
		error,
		busyConsentId,
		openPatTick = 0,
		onPatTriggerConsumed,
		onCopy,
		onRotateSecret,
		onCreatePat,
		onRevokeToken,
		onApproveConsent,
		onDenyConsent,
		onRetry
	}: Props = $props();

	let rotating = $state(false);
	let rotateMode = $state<'grace_10m' | 'revoke_now'>('grace_10m');
	let showRotateModal = $state(false);
	let rotatedSecret = $state<RotateSecretResultDto | null>(null);
	let rotateError = $state<string | null>(null);

	let showPatModal = $state(false);
	let patLabel = $state('');
	let patDays = $state<number | null>(90);
	let creatingPat = $state(false);
	let createdPat = $state<CreatePatResultDto | null>(null);
	let patError = $state<string | null>(null);
	let revokingId = $state<string | null>(null);

	const activeTokenCount = $derived(tokens.filter((t) => t.status === 'Active').length);
	const acceptedPrefixes = $derived(dedupeStrings(connector?.acceptedPatPrefixes));
	const legacyPrefixes = $derived(
		acceptedPrefixes.filter((p) => p !== (connector?.tokenPrefix ?? 'vlt_live_'))
	);

	const discoveryUrlsText = $derived.by(() => {
		const origin = connector?.publicOrigin ?? 'http://127.0.0.1:8100';
		return [
			`${origin}/.well-known/oauth-protected-resource`,
			`${origin}/.well-known/oauth-protected-resource/mcp`,
			`${origin}/.well-known/oauth-authorization-server`
		].join('\n');
	});

	function openRotateModal() {
		rotatedSecret = null;
		rotateError = null;
		showRotateModal = true;
	}

	function closeRotateModal() {
		if (rotating) return;
		showRotateModal = false;
		rotateError = null;
	}

	function openPatModal() {
		patLabel = '';
		patDays = 90;
		createdPat = null;
		patError = null;
		showPatModal = true;
	}

	function closePatModal() {
		if (creatingPat) return;
		showPatModal = false;
		patError = null;
	}

	$effect(() => {
		if (openPatTick > 0) {
			untrack(() => {
				openPatModal();
				onPatTriggerConsumed?.();
			});
		}
	});

	$effect(() => {
		if (!showRotateModal && !showPatModal) return;
		function onKey(e: KeyboardEvent) {
			if (e.key !== 'Escape') return;
			if (showRotateModal && !rotating) {
				closeRotateModal();
			} else if (showPatModal && !creatingPat) {
				closePatModal();
			}
		}
		document.addEventListener('keydown', onKey);
		return () => document.removeEventListener('keydown', onKey);
	});

	async function handleRotateSubmit() {
		if (rotating) return;
		rotating = true;
		rotateError = null;
		try {
			rotatedSecret = await onRotateSecret(rotateMode);
		} catch (err) {
			rotateError = err instanceof Error ? err.message : 'Failed to rotate client secret.';
		} finally {
			rotating = false;
		}
	}

	async function handleCreatePatSubmit(e: SubmitEvent) {
		e.preventDefault();
		if (creatingPat || !patLabel.trim()) return;
		creatingPat = true;
		patError = null;
		try {
			let expiresInDays: number | null = null;
			if (patDays !== null && patDays !== undefined) {
				if (!Number.isInteger(patDays) || patDays < 1 || patDays > 3650) {
					patError =
						'Expires in Days must be a whole number between 1 and 3650, or left blank for no expiry.';
					return;
				}
				expiresInDays = patDays;
			}
			createdPat = await onCreatePat(patLabel.trim(), expiresInDays);
			patLabel = '';
			patDays = 90;
		} catch (err) {
			patError = err instanceof Error ? err.message : 'Failed to generate PAT.';
		} finally {
			creatingPat = false;
		}
	}

	async function handleRevoke(id: string) {
		if (revokingId) return;
		revokingId = id;
		try {
			await onRevokeToken(id);
		} finally {
			revokingId = null;
		}
	}
</script>

<div class="space-y-4">
	{#if error && !connector}
		<div class="p-6 rounded-2xl bg-rose-500/10 border border-rose-500/30 flex items-center justify-between gap-4">
			<p class="text-xs font-mono text-rose-700 dark:text-rose-400">{error}</p>
			<button
				type="button"
				onclick={onRetry}
				class="px-3 py-1.5 rounded-lg text-xs font-medium bg-rose-600 hover:bg-rose-500 text-white"
			>
				Retry
			</button>
		</div>
	{:else if loading && !connector}
		<div class="grid grid-cols-1 lg:grid-cols-2 gap-4">
			<div class="h-72 rounded-2xl bg-zinc-200/70 dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] animate-pulse"></div>
			<div class="h-72 rounded-2xl bg-zinc-200/70 dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] animate-pulse"></div>
		</div>
	{:else if connector}
		<!-- PENDING OAUTH 2.1 CONSENT REQUESTS -->
		{#if connector.pendingRequests.length > 0}
			<section class="space-y-2.5" aria-label="Pending OAuth 2.1 Approvals">
				{#each connector.pendingRequests as req (req.id)}
					<div
						class="p-4 rounded-2xl bg-amber-500/10 border border-amber-500/35 flex flex-col md:flex-row md:items-center justify-between gap-3"
					>
						<div class="space-y-1 min-w-0">
							<div class="flex flex-wrap items-center gap-2">
								<span class="w-2 h-2 rounded-full bg-amber-500 animate-pulse-soft shrink-0"></span>
								<p class="text-sm font-semibold text-amber-800 dark:text-amber-300">
									Pending OAuth 2.1 Consent · {req.clientName}
								</p>
								<span class={badgeClasses('amber')}>
									PKCE {req.pkceMethod} · {req.scope}
								</span>
							</div>
							<p class="text-xs font-mono text-zinc-600 dark:text-zinc-300 truncate">
								req={req.id} · redirect={req.redirectUri}
							</p>
							<p class="text-[11px] font-mono text-zinc-500 dark:text-zinc-400">
								Expires {formatUtcTimestamp(req.expiresUtc)} · challenge={req.codeChallengePreview}
							</p>
						</div>
						<div class="flex items-center gap-2 shrink-0">
							<button
								type="button"
								disabled={busyConsentId === req.id}
								onclick={() => onDenyConsent(req.id)}
								class="px-3 py-1.5 rounded-lg text-xs font-semibold bg-rose-600 hover:bg-rose-500 text-white disabled:opacity-50"
							>
								Deny
							</button>
							<button
								type="button"
								disabled={busyConsentId === req.id}
								onclick={() => onApproveConsent(req.id)}
								class="px-3.5 py-1.5 rounded-lg text-xs font-semibold bg-emerald-600 hover:bg-emerald-500 text-white disabled:opacity-50"
							>
								{busyConsentId === req.id ? 'Processing...' : 'Approve'}
							</button>
						</div>
					</div>
				{/each}
			</section>
		{/if}

		<!-- 2-COLUMN GRID: OAUTH 2.1 GATEWAY + STATIC PATs -->
		<div class="grid grid-cols-1 lg:grid-cols-2 gap-4">
			<!-- Left: OAuth 2.1 + PKCE (S256) Panel -->
			<section
				class="p-4 rounded-2xl bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] space-y-4"
			>
				<div class="flex items-center justify-between gap-2">
					<div>
						<h2 class="text-sm font-semibold text-zinc-900 dark:text-zinc-100">
							OAuth 2.1 + PKCE (S256) Gateway
						</h2>
						<p class="text-[11px] text-zinc-500 dark:text-zinc-400">
							{connector.clientName} · Built-in connector auth for Gemini Web &amp; remote MCP
						</p>
					</div>
					<span class={badgeClasses('emerald')}>PKCE Required</span>
				</div>

				<div class="flex flex-wrap gap-1.5">
					<span class={badgeClasses('indigo')}>RFC 9728 Protected Resource</span>
					<span class={badgeClasses('indigo')}>RFC 8414 Auth Server</span>
					<span class={badgeClasses(connector.pendingRequests.length > 0 ? 'amber' : 'emerald')}>
						Pending: {connector.pendingRequests.length}
					</span>
				</div>

				<div
					class="space-y-2 p-3 rounded-xl bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a] text-xs font-mono"
				>
					<div class="flex items-center justify-between gap-2">
						<span class="text-zinc-500 shrink-0">MCP URL</span>
						<button
							type="button"
							onclick={() => onCopy(connector.mcpUrl, 'MCP URL copied')}
							class="text-indigo-600 dark:text-indigo-400 hover:underline truncate"
						>
							{connector.mcpUrl}
						</button>
					</div>
					<div class="flex items-center justify-between gap-2">
						<span class="text-zinc-500 shrink-0">Client ID</span>
						<button
							type="button"
							onclick={() => onCopy(connector.clientId, 'Client ID copied')}
							class="text-zinc-800 dark:text-zinc-200 hover:underline truncate"
						>
							{connector.clientId}
						</button>
					</div>
					<div class="flex items-center justify-between gap-2">
						<span class="text-zinc-500 shrink-0">Secret SHA-256</span>
						<span class="text-zinc-700 dark:text-zinc-300 truncate">
							{connector.clientSecretFingerprint}
						</span>
					</div>
					{#if connector.hasPreviousSecret && connector.previousSecretExpiresUtc}
						<p class="text-[10px] text-amber-600 dark:text-amber-400 pt-1 border-t border-zinc-200 dark:border-[#27272a]">
							Grace window secret valid until {formatUtcTimestamp(connector.previousSecretExpiresUtc)}
						</p>
					{/if}
				</div>

				<!-- Dual RFC Discovery URLs -->
				<div class="space-y-1.5">
					<div class="flex items-center justify-between">
						<p class="text-[10px] font-mono uppercase tracking-wider text-zinc-400 dark:text-zinc-500">
							Well-Known Discovery Endpoints
						</p>
						<button
							type="button"
							onclick={() => onCopy(discoveryUrlsText, 'Discovery endpoints copied')}
							class="text-[11px] font-mono text-indigo-600 dark:text-indigo-400 hover:underline"
						>
							Copy URLs
						</button>
					</div>
					<pre
						class="p-2.5 rounded-xl bg-zinc-950 text-zinc-300 border border-zinc-800 text-[11px] font-mono leading-relaxed overflow-x-auto"
					>{discoveryUrlsText}</pre>
				</div>

				<div class="flex flex-wrap items-center gap-2 pt-1">
					<button
						type="button"
						onclick={() => {
							rotateMode = 'grace_10m';
							openRotateModal();
						}}
						class="px-3 py-1.5 rounded-lg text-xs font-semibold bg-indigo-600 hover:bg-indigo-500 text-white transition-colors"
					>
						Rotate Secret (10m Grace)
					</button>
					<button
						type="button"
						onclick={() => {
							rotateMode = 'revoke_now';
							openRotateModal();
						}}
						class="px-3 py-1.5 rounded-lg text-xs font-semibold bg-rose-500/15 text-rose-600 dark:text-rose-400 border border-rose-500/30 hover:bg-rose-500/25 transition-colors"
					>
						Revoke &amp; Rotate Now
					</button>
				</div>
			</section>

			<!-- Right: Static Bearer PATs & Active Sessions -->
			<section
				class="p-4 rounded-2xl bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] space-y-4 flex flex-col justify-between"
			>
				<div class="space-y-3">
					<div class="flex items-start justify-between gap-2">
						<div>
							<h2 class="text-sm font-semibold text-zinc-900 dark:text-zinc-100">
								Personal Access Tokens (Bearer PAT)
							</h2>
							<p class="text-[11px] text-zinc-500 dark:text-zinc-400 mt-0.5">
								Issues <code class="font-mono">{connector.tokenPrefix}*</code> static tokens &amp; manages OAuth sessions.
							</p>
						</div>
						<span class={badgeClasses('sky')}>{activeTokenCount} Active</span>
					</div>

					<div class="flex flex-wrap items-center justify-between gap-2">
						<div class="flex flex-wrap items-center gap-1.5">
							<span class={badgeClasses('indigo')}>{connector.tokenPrefix}* primary</span>
							{#each legacyPrefixes as pref, idx (`${pref}:${idx}`)}
								<span class={badgeClasses('amber')}>{pref}* compat</span>
							{/each}
						</div>

						<button
							type="button"
							onclick={openPatModal}
							class="px-3 py-1.5 rounded-lg text-xs font-semibold bg-indigo-600 hover:bg-indigo-500 text-white transition-colors shrink-0"
						>
							+ Generate PAT
						</button>
					</div>

					{#if tokens.length === 0}
						<div
							class="p-6 rounded-xl border border-dashed border-zinc-300 dark:border-[#27272a] text-center text-xs text-zinc-500 dark:text-zinc-400"
						>
							No OAuth sessions or Personal Access Tokens issued yet.
						</div>
					{:else}
						<div class="space-y-2 max-h-[340px] overflow-y-auto pr-0.5">
							{#each tokens as tok (tok.id)}
								<div
									class="p-3 rounded-xl bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a] flex items-center justify-between gap-2"
								>
									<div class="min-w-0 space-y-0.5">
										<div class="flex flex-wrap items-center gap-1.5">
											<span class="text-xs font-semibold text-zinc-900 dark:text-zinc-100 truncate">
												{tok.clientLabel}
											</span>
											<span class={badgeClasses(tok.type.includes('OAuth') ? 'indigo' : 'sky')}>
												{tok.type}
											</span>
											<span class={outcomeBadgeClasses(tok.status)}>{tok.status}</span>
										</div>
										<p class="text-[11px] font-mono text-zinc-500 dark:text-zinc-400 truncate">
											{tok.fingerprint} · {tok.scope} · Used {formatRelativeTime(tok.lastUsedUtc)}
										</p>
										<p class="text-[10px] font-mono text-zinc-400 dark:text-zinc-500 tabular-nums">
											Expires: {tok.expiresUtc ? formatUtcTimestamp(tok.expiresUtc) : 'No expiry'}
										</p>
									</div>

									{#if tok.status === 'Active'}
										<button
											type="button"
											disabled={revokingId === tok.id}
											onclick={() => handleRevoke(tok.id)}
											class="px-2.5 py-1 rounded-lg text-[11px] font-medium bg-rose-500/10 text-rose-600 dark:text-rose-400 border border-rose-500/25 hover:bg-rose-500/20 disabled:opacity-50 shrink-0"
										>
											{revokingId === tok.id ? 'Revoking...' : 'Revoke'}
										</button>
									{/if}
								</div>
							{/each}
						</div>
					{/if}
				</div>
			</section>
		</div>
	{/if}
</div>

<!-- Modal: Rotate OAuth Client Secret -->
{#if showRotateModal}
	<div class="fixed inset-0 z-50 flex items-center justify-center p-4">
		<button
			type="button"
			tabindex="-1"
			disabled={rotating}
			aria-label="Close Rotate Secret modal"
			onclick={closeRotateModal}
			class="fixed inset-0 w-full h-full bg-black/70 backdrop-blur-sm cursor-default"
		></button>
		<div
			role="dialog"
			aria-modal="true"
			aria-labelledby="rotate-secret-title"
			class="relative z-10 w-full max-w-md rounded-2xl bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] shadow-2xl overflow-hidden"
		>
			<div
				class="px-5 py-3.5 border-b border-zinc-200 dark:border-[#27272a] flex items-center justify-between"
			>
				<h3 id="rotate-secret-title" class="text-sm font-semibold text-zinc-900 dark:text-zinc-100">
					Rotate OAuth Client Secret
				</h3>
				<button
					type="button"
					disabled={rotating}
					onclick={closeRotateModal}
					class="text-xs text-zinc-500 hover:text-zinc-900 dark:hover:text-white disabled:opacity-50"
				>
					Close
				</button>
			</div>

			<div class="p-5 space-y-4">
				{#if rotateError}
					<div
						role="alert"
						class="p-3 rounded-xl bg-rose-500/10 border border-rose-500/30 text-xs text-rose-600 dark:text-rose-400"
					>
						{rotateError}
					</div>
				{/if}

				{#if rotatedSecret}
					<div class="p-3.5 rounded-xl bg-emerald-500/10 border border-emerald-500/35 space-y-2">
						<p class="text-xs font-semibold text-emerald-700 dark:text-emerald-300">
							One-Time Client Secret (Copy Now)
						</p>
						<code
							class="block p-2.5 rounded-lg bg-zinc-950 text-emerald-300 text-xs font-mono break-all"
						>
							{rotatedSecret.newClientSecret}
						</code>
						<button
							type="button"
							onclick={() => onCopy(rotatedSecret!.newClientSecret, 'New client secret copied')}
							class="w-full py-2 rounded-lg text-xs font-semibold bg-indigo-600 hover:bg-indigo-500 text-white"
						>
							Copy New Client Secret
						</button>
					</div>
				{:else}
					<p class="text-xs text-zinc-600 dark:text-zinc-400">
						Choose whether the previous client secret remains valid for a 10-minute dual-valid grace
						window or is revoked immediately.
					</p>
					<div class="space-y-2 text-xs">
						<label
							class="flex items-center gap-2 p-2.5 rounded-xl border border-zinc-200 dark:border-[#27272a] cursor-pointer"
						>
							<input type="radio" name="rot-mode" value="grace_10m" bind:group={rotateMode} />
							<span><strong>10-Minute Grace Window</strong> (Zero-downtime rotation)</span>
						</label>
						<label
							class="flex items-center gap-2 p-2.5 rounded-xl border border-zinc-200 dark:border-[#27272a] cursor-pointer"
						>
							<input type="radio" name="rot-mode" value="revoke_now" bind:group={rotateMode} />
							<span><strong>Revoke Immediately</strong> (Emergency compromise rotation)</span>
						</label>
					</div>
					<div class="flex justify-end gap-2 pt-2">
						<button
							type="button"
							disabled={rotating}
							onclick={closeRotateModal}
							class="px-3 py-1.5 rounded-lg text-xs border border-zinc-200 dark:border-[#27272a] disabled:opacity-50"
						>
							Cancel
						</button>
						<button
							type="button"
							disabled={rotating}
							onclick={handleRotateSubmit}
							class="px-3.5 py-1.5 rounded-lg text-xs font-semibold bg-amber-600 hover:bg-amber-500 text-white disabled:opacity-50"
						>
							{rotating ? 'Rotating...' : 'Confirm Rotation'}
						</button>
					</div>
				{/if}
			</div>
		</div>
	</div>
{/if}

<!-- Modal: Generate Static PAT -->
{#if showPatModal}
	<div class="fixed inset-0 z-50 flex items-center justify-center p-4">
		<button
			type="button"
			tabindex="-1"
			disabled={creatingPat}
			aria-label="Close Generate PAT modal"
			onclick={closePatModal}
			class="fixed inset-0 w-full h-full bg-black/70 backdrop-blur-sm cursor-default"
		></button>
		<div
			role="dialog"
			aria-modal="true"
			aria-labelledby="pat-modal-title"
			class="relative z-10 w-full max-w-md rounded-2xl bg-white dark:bg-[#18181b] border border-zinc-200 dark:border-[#27272a] shadow-2xl overflow-hidden"
		>
			<div
				class="px-5 py-3.5 border-b border-zinc-200 dark:border-[#27272a] flex items-center justify-between"
			>
				<h3 id="pat-modal-title" class="text-sm font-semibold text-zinc-900 dark:text-zinc-100">
					Generate Static Bearer PAT
				</h3>
				<button
					type="button"
					disabled={creatingPat}
					onclick={closePatModal}
					class="text-xs text-zinc-500 hover:text-zinc-900 dark:hover:text-white disabled:opacity-50"
				>
					Close
				</button>
			</div>

			<div class="p-5 space-y-4">
				{#if patError}
					<div
						role="alert"
						class="p-3 rounded-xl bg-rose-500/10 border border-rose-500/30 text-xs text-rose-600 dark:text-rose-400"
					>
						{patError}
					</div>
				{/if}

				{#if createdPat}
					<div class="p-3.5 rounded-xl bg-emerald-500/10 border border-emerald-500/35 space-y-2">
						<p class="text-xs font-semibold text-emerald-700 dark:text-emerald-300">
							PAT Created for "{createdPat.label}" (Shown ONCE)
						</p>
						<code
							class="block p-2.5 rounded-lg bg-zinc-950 text-emerald-300 text-xs font-mono break-all"
						>
							{createdPat.plaintextToken}
						</code>
						<button
							type="button"
							onclick={() => onCopy(createdPat!.plaintextToken, 'PAT copied to clipboard')}
							class="w-full py-2 rounded-lg text-xs font-semibold bg-indigo-600 hover:bg-indigo-500 text-white"
						>
							Copy PAT Token
						</button>
					</div>
				{:else}
					<form class="space-y-3" onsubmit={handleCreatePatSubmit}>
						<div class="space-y-1">
							<label for="pat-label" class="block text-xs font-medium text-zinc-700 dark:text-zinc-300">
								Client Label
							</label>
							<input
								id="pat-label"
								type="text"
								required
								bind:value={patLabel}
								placeholder="e.g., Antigravity Desktop CLI"
								class="w-full px-3 py-2 text-xs rounded-lg bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a] text-zinc-900 dark:text-zinc-100 focus:outline-none focus:ring-2 focus:ring-indigo-500"
							/>
						</div>
						<div class="space-y-1">
							<label for="pat-days" class="block text-xs font-medium text-zinc-700 dark:text-zinc-300">
								Expires in Days (leave blank for no expiry)
							</label>
							<input
								id="pat-days"
								type="number"
								min="1"
								max="3650"
								step="1"
								bind:value={patDays}
								class="w-full px-3 py-2 text-xs font-mono rounded-lg bg-zinc-50 dark:bg-[#09090b] border border-zinc-200 dark:border-[#27272a] text-zinc-900 dark:text-zinc-100 focus:outline-none focus:ring-2 focus:ring-indigo-500"
							/>
						</div>
						<div class="flex justify-end gap-2 pt-2">
							<button
								type="button"
								disabled={creatingPat}
								onclick={closePatModal}
								class="px-3 py-1.5 rounded-lg text-xs border border-zinc-200 dark:border-[#27272a] disabled:opacity-50"
							>
								Cancel
							</button>
							<button
								type="submit"
								disabled={creatingPat || !patLabel.trim()}
								class="px-3.5 py-1.5 rounded-lg text-xs font-semibold bg-indigo-600 hover:bg-indigo-500 text-white disabled:opacity-50"
							>
								{creatingPat ? 'Generating...' : 'Generate PAT'}
							</button>
						</div>
					</form>
				{/if}
			</div>
		</div>
	</div>
{/if}
