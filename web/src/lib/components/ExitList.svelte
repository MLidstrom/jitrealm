<script lang="ts">
	import { isOtherExit } from '#lib/controls.ts';

	let { exits, disabled, go }: { exits: { direction: string }[]; disabled: boolean; go: (direction: string) => void } = $props();

	const arrows: Record<string, string> = {
		north: '↑',
		south: '↓',
		east: '→',
		west: '←',
		northeast: '↗',
		northwest: '↖',
		southeast: '↘',
		southwest: '↙'
	};
</script>

<ul>
	{#each exits as exit (exit.direction)}
		<li class={{ compass: !isOtherExit(exit.direction) }}>
			<button {disabled} lang="en" onclick={() => go(exit.direction)}>
				{#if arrows[exit.direction]}<span aria-hidden="true">{arrows[exit.direction]}</span>{/if}
				{exit.direction}
			</button>
		</li>
	{/each}
</ul>

<style>
	ul {
		display: flex;
		gap: 0.5rem;
		overflow-x: auto;
		list-style: none;
		margin: 0;
		padding: 0.5rem;
	}
	button {
		white-space: nowrap;
	}
	/* On a wide screen the direction buttons at the side have these */
	@media (min-width: 1100px) {
		.compass {
			display: none;
		}
	}
</style>
