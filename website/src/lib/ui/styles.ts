// Shared Tailwind CSS v4 utility class presets for Vaultra MCP Website & Docs
// All classes are statically written so Tailwind Oxide scans and compiles them cleanly.

export const CONTAINER = 'mx-auto w-full max-w-[1320px] min-w-0 px-4 sm:px-6';

export const HERO_GLOW =
	'relative border-b border-zinc-200/80 bg-[radial-gradient(ellipse_75%_55%_at_50%_-12%,rgba(79,70,229,0.09),transparent_72%)] dark:border-zinc-800/80 dark:bg-[radial-gradient(ellipse_75%_55%_at_50%_-12%,rgba(99,102,241,0.16),transparent_72%)]';

export const SECTION = 'border-b border-zinc-200/80 py-12 sm:py-16 dark:border-zinc-800/80';
export const SECTION_KICKER =
	'font-mono text-xs font-semibold tracking-wider text-indigo-600 uppercase dark:text-vaultra-soft';
export const SECTION_TITLE =
	'mt-2 text-2xl font-bold tracking-tight text-zinc-950 sm:text-3xl dark:text-zinc-100';
export const SECTION_DESC = 'mt-2 text-sm leading-relaxed text-zinc-600 dark:text-zinc-400';

export const CARD_SHADOW =
	'shadow-[0_10px_28px_rgba(9,9,11,0.07)] dark:shadow-[0_12px_32px_rgba(0,0,0,0.45)]';

export const BTN_BASE =
	'inline-flex cursor-pointer items-center justify-center gap-2 rounded-lg border px-4 py-2 text-sm font-semibold whitespace-nowrap transition-colors duration-150 disabled:cursor-not-allowed disabled:opacity-55';

export const BTN_PRIMARY = `${BTN_BASE} border-indigo-600 bg-indigo-600 text-white shadow-sm hover:border-indigo-500 hover:bg-indigo-500 dark:border-vaultra-indigo dark:bg-vaultra-indigo dark:hover:bg-indigo-500`;

export const BTN_DEFAULT = `${BTN_BASE} border-zinc-300 bg-white text-zinc-800 hover:border-zinc-400 hover:bg-zinc-50 dark:border-zinc-700 dark:bg-obsidian-surface dark:text-zinc-100 dark:hover:border-zinc-600 dark:hover:bg-obsidian-elevated`;

export const BTN_SM =
	'inline-flex cursor-pointer items-center justify-center gap-1.5 rounded-md border border-zinc-300 bg-white px-2.5 py-1 text-xs font-semibold whitespace-nowrap text-zinc-700 transition-colors hover:border-indigo-500 hover:text-indigo-600 dark:border-zinc-700 dark:bg-obsidian-surface dark:text-zinc-200 dark:hover:border-vaultra-soft dark:hover:text-vaultra-soft';

export const BTN_SM_PRIMARY =
	'inline-flex cursor-pointer items-center justify-center gap-1.5 rounded-md border border-indigo-600 bg-indigo-600 px-2.5 py-1 text-xs font-semibold whitespace-nowrap text-white transition-colors hover:bg-indigo-500 dark:border-vaultra-indigo dark:bg-vaultra-indigo';

export const BTN_ICON =
	'inline-flex h-[34px] w-[34px] shrink-0 cursor-pointer items-center justify-center rounded-md border border-zinc-300 bg-white text-zinc-600 transition-colors hover:border-zinc-400 hover:text-zinc-900 dark:border-zinc-700 dark:bg-obsidian-surface dark:text-zinc-400 dark:hover:border-zinc-500 dark:hover:text-zinc-100';

export const BTN_GITHUB_SPONSORS =
	'inline-flex cursor-pointer items-center justify-center gap-2 rounded-lg border border-pink-600 bg-pink-600 px-4 py-2.5 text-sm font-semibold text-white shadow-sm transition-colors hover:border-pink-500 hover:bg-pink-500 dark:border-pink-500 dark:bg-pink-600 dark:hover:border-pink-400 dark:hover:bg-pink-500';

export const BTN_KOFI =
	'inline-flex cursor-pointer items-center justify-center gap-2 rounded-lg border border-amber-500/40 bg-amber-500/12 px-4 py-2.5 text-sm font-semibold text-amber-800 transition-colors hover:border-amber-500 hover:bg-amber-500/20 dark:text-vaultra-amber';

export const BTN_TRAKTEER =
	'inline-flex cursor-pointer items-center justify-center gap-2 rounded-lg border border-rose-500/40 bg-rose-500/12 px-4 py-2.5 text-sm font-semibold text-rose-700 transition-colors hover:border-rose-500 hover:bg-rose-500/20 dark:text-rose-400';

export const PILL_BASE =
	'inline-flex max-w-full items-center gap-1.5 rounded-full border px-2.5 py-0.5 text-[11px] font-semibold whitespace-nowrap';
export const PILL_NEUTRAL = `${PILL_BASE} border-zinc-300 bg-white text-zinc-700 dark:border-zinc-700 dark:bg-obsidian-surface dark:text-zinc-300`;
export const PILL_INDIGO = `${PILL_BASE} border-indigo-500/30 bg-indigo-500/10 text-indigo-700 dark:text-vaultra-soft`;
export const PILL_EMERALD = `${PILL_BASE} border-emerald-500/30 bg-emerald-500/10 text-emerald-700 dark:text-emerald-400`;
export const PILL_AMBER = `${PILL_BASE} border-amber-500/30 bg-amber-500/10 text-amber-700 dark:text-vaultra-amber`;
export const PILL_ROSE = `${PILL_BASE} border-rose-500/30 bg-rose-500/10 text-rose-700 dark:text-rose-400`;

export function pillToneClass(tone: string): string {
	switch (tone) {
		case 'pill-indigo':
			return PILL_INDIGO;
		case 'pill-emerald':
			return PILL_EMERALD;
		case 'pill-amber':
			return PILL_AMBER;
		case 'pill-rose':
			return PILL_ROSE;
		default:
			return PILL_NEUTRAL;
	}
}

export const KBD_BADGE =
	'inline-flex items-center rounded border border-zinc-300 bg-zinc-100 px-1.5 py-0.5 font-mono text-[10px] font-semibold text-zinc-500 dark:border-zinc-700 dark:bg-obsidian-elevated dark:text-zinc-400';

export const MODAL_DIALOG = `m-auto max-h-[85vh] w-[min(560px,calc(100vw-24px))] overflow-hidden rounded-2xl border border-zinc-300 bg-white p-0 text-zinc-900 shadow-2xl dark:border-zinc-700 dark:bg-obsidian-surface dark:text-zinc-100`;

export const INLINE_CODE =
	'rounded border border-zinc-200 bg-zinc-100 px-[5px] py-px font-mono text-xs [overflow-wrap:anywhere] text-indigo-700 dark:border-zinc-800 dark:bg-obsidian-code dark:text-vaultra-soft';
