<script lang="ts">
	import { t } from '#lib/i18n/index.ts';
	import type { GameState } from '#lib/protocol.ts';

	let { world }: { world: GameState } = $props();

	// Only what the server has told: there are no status effects in the game
	const player = $derived(world.player);
	const foe = $derived(world.combat?.opponent);
	const reputation = $derived(world.social?.reputation);
</script>

{#if player}
	<section>
		<h3>{t.status}</h3>
		<ul>
			<li>{player.hp <= 0 ? t.down : player.hp < player.maxHp ? t.hurt : t.unhurt}</li>
			{#if foe}<li>{t.inCombat}: <span lang="en">{foe.name}</span></li>{/if}
			{#if player.away}<li>{t.away}</li>{/if}
			{#if world.social?.party}<li>{t.inGroup}</li>{/if}
			{#if reputation}<li>{t.standing} <span lang="en">{reputation.title}</span></li>{/if}
		</ul>
	</section>
{/if}

<style>
	section {
		margin-bottom: 1.5rem;
	}
	ul {
		list-style: none;
		margin: 0.5rem 0 0;
		padding: 0;
	}
</style>
