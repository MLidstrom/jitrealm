<script lang="ts">
	import { t } from '#lib/i18n/index.ts';
	import { layout, lines } from '#lib/map.ts';
	import type { GameState } from '#lib/protocol.ts';

	let { world }: { world: GameState } = $props();

	const laid = $derived(layout(world.map?.places ?? [], world.map?.current ?? ''));
	const joined = $derived(lines(laid.placed, world.map?.links ?? []));
	const current = $derived(world.map?.current);
</script>

<p class="intro">{t.mapIntro}</p>

{#if !world.map || world.map.places.length === 0}
	<p>{t.mapNone}</p>
{:else}
	{#if laid.placed.length > 0}
		<svg viewBox="0 0 {laid.width} {laid.height}" role="img" aria-label={t.map}>
			{#each joined as { from, to } (from.place.id + to.place.id)}
				<line x1={from.x} y1={from.y} x2={to.x} y2={to.y} class="way" />
			{/each}
			{#each laid.placed as { place, x, y } (place.id)}
				<circle cx={x} cy={y} r={place.id === current ? 12 : 8} class={['dot', { here: place.id === current }]} />
				<text lang="en" {x} y={y + 28} text-anchor="middle">{place.name}</text>
			{/each}
		</svg>
	{/if}
	<ul>
		{#each world.map.places as place (place.id)}
			<li><span lang="en">{place.name}</span>{#if place.id === current} <em>({t.youAreHere})</em>{/if}</li>
		{/each}
	</ul>
{/if}

<style>
	.intro {
		color: var(--ink-muted);
	}
	svg {
		width: 100%;
		max-height: 60vh;
		border: 1px solid var(--line);
		background: var(--bg-sunken);
	}
	.way {
		stroke: var(--line-strong);
		stroke-width: 2;
	}
	.dot {
		fill: var(--ink-muted);
	}
	.dot.here {
		fill: var(--accent);
	}
	text {
		fill: var(--ink);
		font-size: 12px;
	}
	ul {
		padding-left: 1.2rem;
	}
</style>
