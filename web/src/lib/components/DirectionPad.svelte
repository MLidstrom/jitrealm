<script lang="ts">
	import { padButtons, type Direction } from '#lib/controls.ts';
	import { t } from '#lib/i18n/index.ts';

	let { exits, disabled, send }: { exits: { direction: string }[]; disabled: boolean; send: (line: string) => void } = $props();

	const arrows: Record<Direction, string> = { north: '↑', west: '←', east: '→', south: '↓', up: '↑', down: '↓' };
	const buttons = $derived(padButtons(exits));

	function label(direction: Direction, open: boolean): string {
		const name = t.directionNames[direction];
		return open ? t.goTo(name) : t.noExit(name);
	}
</script>

<h2>{t.directions}</h2>
<div class="pad">
	{#each buttons as button (button.direction)}
		<button
			class={button.direction}
			disabled={disabled || !button.open}
			aria-label={label(button.direction, button.open)}
			title={label(button.direction, button.open)}
			onclick={() => send(`go ${button.direction}`)}
		>
			<span aria-hidden="true">{arrows[button.direction]}</span>
			{#if button.direction === 'up' || button.direction === 'down'}<small aria-hidden="true">{t.directionNames[button.direction]}</small>{/if}
		</button>
	{/each}
	<button class="look" {disabled} aria-label={t.lookAround} title={t.lookAround} onclick={() => send('look')}>
		<span aria-hidden="true">•</span>
	</button>
</div>

<style>
	.pad {
		display: grid;
		grid-template-columns: repeat(3, 1fr);
		grid-template-areas:
			'up north .'
			'west look east'
			'down south .';
		gap: 0.25rem;
	}
	button {
		min-height: 3.5rem;
		padding: 0;
		font-size: 1.4rem;
		line-height: 1.1;
	}
	small {
		margin-left: 0.15rem;
		font-size: 0.875rem;
	}
	.north {
		grid-area: north;
	}
	.west {
		grid-area: west;
	}
	.east {
		grid-area: east;
	}
	.south {
		grid-area: south;
	}
	.up {
		grid-area: up;
	}
	.down {
		grid-area: down;
	}
	.look {
		grid-area: look;
	}
</style>
