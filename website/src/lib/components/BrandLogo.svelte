<script lang="ts">
	interface Props {
		size?: number;
		colorMode?: 'color' | 'mono-dark' | 'mono-light';
		class?: string;
	}

	let { size = 28, colorMode = 'color', class: className = '' }: Props = $props();

	const primary = $derived(
		colorMode === 'mono-dark' ? '#f4f4f5' : colorMode === 'mono-light' ? '#18181b' : '#6366f1'
	);
	const soft = $derived(
		colorMode === 'mono-dark' ? '#d4d4d8' : colorMode === 'mono-light' ? '#3f3f46' : '#818cf8'
	);
	const amber = $derived(colorMode === 'color' ? '#f59e0b' : primary);
	const squircleFillOpacity = $derived(colorMode === 'color' ? '0.12' : '0.08');
</script>

<!-- Approved Brand Mark: V3 Constellation V — Minimal Monolith -->
<svg
	width={size}
	height={size}
	viewBox="0 0 32 32"
	fill="none"
	aria-hidden="true"
	class={className}
>
	<rect
		x="2.5"
		y="2.5"
		width="27"
		height="27"
		rx="7.5"
		fill={primary}
		fill-opacity={squircleFillOpacity}
		stroke={primary}
		stroke-width="1.9"
	/>
	<path
		d="M8.5 9.5L16 22.8L23.5 9.5"
		stroke={primary}
		stroke-width="3"
		stroke-linecap="round"
		stroke-linejoin="round"
	/>
	<circle cx="8.5" cy="9.5" r="2.4" fill={soft} stroke={primary} stroke-width="1.3" />
	<circle cx="23.5" cy="9.5" r="2.4" fill={soft} stroke={primary} stroke-width="1.3" />
	<path d="M16 19.6L19.1 22.8L16 26L12.9 22.8Z" fill={amber} />
</svg>
