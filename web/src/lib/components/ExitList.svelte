<script lang="ts">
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
		<li>
			<button {disabled} onclick={() => go(exit.direction)}>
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
</style>
