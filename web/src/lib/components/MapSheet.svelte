<script lang="ts">
	import { en } from '#lib/i18n/en.ts';
	import { layout } from '#lib/map.ts';
	import type { GameState } from '#lib/protocol.ts';

	let { world }: { world: GameState } = $props();

	const laid = $derived(layout(world.map?.places ?? [], world.map?.current ?? ''));
	const current = $derived(world.map?.current);
</script>

<p class="intro">{en.mapIntro}</p>

{#if !world.map || world.map.places.length === 0}
	<p>{en.mapNone}</p>
{:else}
	{#if laid.placed.length > 0}
		<svg viewBox="0 0 {laid.width} {laid.height}" role="img" aria-label={en.map}>
			{#each laid.placed as { place, x, y } (place.id)}
				<circle cx={x} cy={y} r={place.id === current ? 12 : 8} class={['dot', { here: place.id === current }]} />
				<text {x} y={y + 28} text-anchor="middle">{place.name}</text>
			{/each}
		</svg>
	{/if}
	<ul>
		{#each world.map.places as place (place.id)}
			<li>{place.name}{#if place.id === current} <em>({en.youAreHere})</em>{/if}</li>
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
