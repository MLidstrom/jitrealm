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
	<section class="panel">
		<h3>{t.status}</h3>
		<ul>
			{#if player.adventure !== false}
				<li class={player.hp < player.maxHp ? 'bad' : 'good'}>{player.hp <= 0 ? t.down : player.hp < player.maxHp ? t.hurt : t.unhurt}</li>
			{/if}
			{#if foe}<li class="bad">{t.inCombat}: <span lang="en">{foe.name}</span></li>{/if}
			{#if player.away}<li class="quiet">{t.away}</li>{/if}
			{#if world.social?.party}<li class="good">{t.inGroup}</li>{/if}
			{#if reputation}<li class="good">{t.standing} <span lang="en">{reputation.title}</span></li>{/if}
		</ul>
	</section>
{/if}

<style>
	ul {
		list-style: none;
		margin: 0;
		padding: 0;
	}
	li {
		display: flex;
		align-items: baseline;
		gap: 0.5rem;
	}
	li::before {
		content: '';
		flex: none;
		width: 0.6rem;
		height: 0.6rem;
		border-radius: 50%;
		background: var(--positive);
	}
	.bad::before {
		background: var(--danger);
	}
	.quiet::before {
		background: var(--ink-faint);
	}
</style>
