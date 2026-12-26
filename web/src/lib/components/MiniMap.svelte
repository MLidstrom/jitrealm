<script lang="ts">
	import { t } from '#lib/i18n/index.ts';
	import { layout, lines } from '#lib/map.ts';
	import type { GameState } from '#lib/protocol.ts';

	let { world, open }: { world: GameState; open: () => void } = $props();

	const laid = $derived(layout(world.map?.places ?? [], world.map?.current ?? ''));
	const joined = $derived(lines(laid.placed, world.map?.links ?? []));
	const current = $derived(world.map?.current);
	const here = $derived(world.map?.places.find((p) => p.id === current));
</script>

<h2>{t.places}</h2>
<button aria-label={t.openMap} onclick={open}>
	{#if laid.placed.length > 0}
		<svg viewBox="0 0 {laid.width} {laid.height}" aria-hidden="true">
			{#each joined as { from, to } (from.place.id + to.place.id)}
				<line x1={from.x} y1={from.y} x2={to.x} y2={to.y} class="way" />
			{/each}
			{#each laid.placed as { place, x, y } (place.id)}
				<rect x={x - 22} y={y - 22} width="44" height="44" class={['place', { here: place.id === current }]} />
			{/each}
		</svg>
	{:else}
		<span>{t.mapNone}</span>
	{/if}
</button>
{#if here}<p lang="en">{here.name}</p>{/if}

<style>
	button {
		display: block;
		width: 100%;
		padding: 0.5rem;
		background: var(--bg-sunken);
	}
	svg {
		display: block;
		width: 100%;
		height: 8rem;
	}
	.way {
		stroke: var(--line-strong);
		stroke-width: 8;
	}
	.place {
		fill: var(--line);
		stroke: var(--line-strong);
		stroke-width: 4;
	}
	.place.here {
		fill: var(--accent);
	}
	p {
		margin: 0.25rem 0 0;
		color: var(--ink-muted);
	}
</style>
