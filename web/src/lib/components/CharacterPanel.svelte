<script lang="ts">
	import { t } from '#lib/i18n/index.ts';
	import type { GameState } from '#lib/protocol.ts';

	let { player }: { player: GameState['player'] } = $props();

	const number = new Intl.NumberFormat('sv-SE');
</script>

{#if player}
	<section>
		<h2 lang="en">{player.name}</h2>
		{#if player.title}<p lang="en">{player.title}</p>{/if}
		<p>{t.level(player.level)}</p>
		<p class="row"><span>{t.health}</span> <span>{number.format(player.hp)} / {number.format(player.maxHp)}</span></p>
		<progress class="health" max={player.maxHp} value={player.hp} aria-label={t.health}></progress>
		<p class="row">
			<span>{t.experience}</span>
			<span>{player.xpNext ? `${number.format(player.xp)} / ${number.format(player.xpNext)}` : number.format(player.xp)}</span>
		</p>
		{#if player.xpNext}
			<progress class="experience" max={player.xpNext} value={Math.min(player.xp, player.xpNext)} aria-label={t.experience}></progress>
		{/if}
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
	.row {
		display: flex;
		justify-content: space-between;
		gap: 0.5rem;
	}
	progress {
		width: 100%;
	}
	.health {
		accent-color: var(--danger);
	}
	.experience {
		accent-color: var(--info);
	}
</style>
