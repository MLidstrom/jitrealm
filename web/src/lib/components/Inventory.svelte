<script lang="ts">
	import { target } from '#lib/completion.ts';
	import ActionList, { type Action } from '#lib/components/ActionList.svelte';
	import { t } from '#lib/i18n/index.ts';
	import type { GameState, Item } from '#lib/protocol.ts';

	let { player, send }: { player: GameState['player']; send: (line: string) => void } = $props();

	function actions(item: Item): Action[] {
		const name = target(item.name);
		const command = (label: string, verb: string) => ({ label, run: () => send(`${verb} ${name}`) });
		return [
			command(t.actions.look, 'look'),
			...(item.consume === 'food' ? [command(t.actions.eat, 'eat')] : []),
			...(item.consume === 'drink' ? [command(t.actions.drink, 'drink')] : []),
			...(item.canUse && !item.consume ? [command(t.actions.use, 'use')] : []),
			item.equipped ? command(t.actions.unequip, 'unequip') : command(t.actions.equip, 'equip'),
			command(t.actions.drop, 'drop')
		];
	}
</script>

{#if player}
	<section>
		<h3>{t.pack}</h3>
		<ul>
			{#each player.inventory as item (item.id)}
				<li><ActionList name={item.name} detail={item.equipped ? t.equipped : undefined} actions={actions(item)} /></li>
			{:else}
				<li>{t.emptyPack}</li>
			{/each}
		</ul>
		<p>{t.coins}: <span lang="en">{player.coins}</span></p>
	</section>
{/if}

<style>
	section {
		margin-bottom: 1.5rem;
	}
	ul {
		list-style: none;
		margin: 0.5rem 0;
		padding: 0;
	}
</style>
