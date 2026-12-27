<script lang="ts">
	import { t } from '#lib/i18n/index.ts';
	import type { GameState } from '#lib/protocol.ts';

	let { player }: { player: GameState['player'] } = $props();

	const number = new Intl.NumberFormat('en-US');
</script>

{#if player}
	<section class="panel">
		<h2>{t.character}</h2>
		<p class="row"><span>{t.playerName}:</span> <span lang="en">{player.name}</span></p>
		{#if player.title}<p lang="en">{player.title}</p>{/if}
		{#if player.adventure !== false}
			<p class="row"><span>{t.levelLabel}:</span> <span>{player.level}</span></p>
			<p class="row"><span>{t.hp}:</span> <span>{number.format(player.hp)} / {number.format(player.maxHp)}</span></p>
			<progress class="health" max={player.maxHp} value={player.hp} aria-label={t.health}></progress>
			<p class="row">
				<span>{t.xp}:</span>
				<span>{player.xpNext ? `${number.format(player.xp)} / ${number.format(player.xpNext)}` : number.format(player.xp)}</span>
			</p>
			{#if player.xpNext}
				<progress class="experience" max={player.xpNext} value={Math.min(player.xp, player.xpNext)} aria-label={t.experience}></progress>
			{/if}
		{/if}
	</section>
{/if}

<style>
	p {
		margin: 0.125rem 0;
		font-variant-numeric: tabular-nums;
	}
	.row {
		display: flex;
		justify-content: space-between;
		gap: 0.5rem;
	}
	progress {
		display: block;
		width: 100%;
	}
	.health {
		accent-color: var(--danger);
	}
	.experience {
		accent-color: var(--positive);
	}
</style>
