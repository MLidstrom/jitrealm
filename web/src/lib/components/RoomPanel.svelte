<script lang="ts">
	import { target } from '#lib/completion.ts';
	import ActionList, { type Action } from '#lib/components/ActionList.svelte';
	import { en } from '#lib/i18n/en.ts';
	import type { GameState, Present } from '#lib/protocol.ts';

	let {
		world,
		send,
		fill
	}: { world: GameState; send: (line: string) => void; fill: (text: string, cursor?: number) => void } = $props();

	const foe = $derived(world.combat?.opponent);

	function actions(present: Present): Action[] {
		const name = target(present.name);
		const look = { label: en.actions.look, run: () => send(`look ${name}`) };
		if (present.kind === 'thing') return [look, { label: en.actions.get, run: () => send(`get ${name}`) }];
		return [
			look,
			{ label: en.actions.talk, run: () => fill(`tell ${name} `) },
			// The cursor is left where the item's name goes
			{ label: en.actions.give, run: () => fill(`give  to ${name}`, 5) }
		];
	}
</script>

{#if foe}
	<section class="combat">
		<h3>{en.fighting}</h3>
		<p>{foe.name} {foe.hp}/{foe.maxHp}</p>
		<progress max={foe.maxHp} value={foe.hp} aria-label={foe.name}></progress>
		<button onclick={() => send('flee')}>{en.actions.flee}</button>
	</section>
{/if}

<section>
	<h3>{en.inTheRoom}</h3>
	<ul>
		{#each world.room?.present ?? [] as present (present.id)}
			<li><ActionList name={present.name} detail={present.note} actions={actions(present)} /></li>
		{:else}
			<li>{en.nobody}</li>
		{/each}
	</ul>
</section>

<style>
	section {
		margin-bottom: 1.5rem;
	}
	.combat h3 {
		color: var(--danger);
	}
	progress {
		width: 100%;
		accent-color: var(--danger);
	}
	ul {
		list-style: none;
		margin: 0.5rem 0;
		padding: 0;
	}
</style>
