<script lang="ts">
	import { target } from '#lib/completion.ts';
	import ActionList, { type Action } from '#lib/components/ActionList.svelte';
	import { en } from '#lib/i18n/en.ts';
	import type { GameState, Item } from '#lib/protocol.ts';

	let { player, send }: { player: GameState['player']; send: (line: string) => void } = $props();

	function actions(item: Item): Action[] {
		const name = target(item.name);
		const command = (label: string, verb: string) => ({ label, run: () => send(`${verb} ${name}`) });
		return [
			command(en.actions.look, 'look'),
			...(item.consume === 'food' ? [command(en.actions.eat, 'eat')] : []),
			...(item.consume === 'drink' ? [command(en.actions.drink, 'drink')] : []),
			...(item.canUse && !item.consume ? [command(en.actions.use, 'use')] : []),
			item.equipped ? command(en.actions.unequip, 'unequip') : command(en.actions.equip, 'equip'),
			command(en.actions.drop, 'drop')
		];
	}
</script>

{#if player}
	<section>
		<h2>{player.name}</h2>
		{#if player.title}<p>{player.title}</p>{/if}
		<p>{en.level(player.level)}</p>
		<p>{en.health} {player.hp}/{player.maxHp}</p>
		<progress max={player.maxHp} value={player.hp} aria-label={en.health}></progress>
		<p>{en.experience} {player.xp}</p>
	</section>
	<section>
		<h3>{en.pack}</h3>
		<ul>
			{#each player.inventory as item (item.id)}
				<li><ActionList name={item.name} detail={item.equipped ? en.equipped : undefined} actions={actions(item)} /></li>
			{:else}
				<li>{en.emptyPack}</li>
			{/each}
		</ul>
		<p>{en.coins}: {player.coins}</p>
	</section>
{/if}

<style>
	section {
		margin-bottom: 1.5rem;
	}
	p {
		margin: 0.25rem 0;
		font-variant-numeric: tabular-nums;
	}
	progress {
		width: 100%;
		accent-color: var(--positive);
	}
	ul {
		list-style: none;
		margin: 0.5rem 0;
		padding: 0;
	}
</style>
