<script lang="ts">
	import { target } from '#lib/completion.ts';
	import { t } from '#lib/i18n/index.ts';
	import type { GameState } from '#lib/protocol.ts';

	let { combat, send, disabled }: { combat: GameState['combat']; send: (line: string) => void; disabled: boolean } = $props();

	const foe = $derived(combat?.opponent);
</script>

{#if foe}
	<section class="banner" aria-label={t.fighting}>
		<div class="foe">
			<strong lang="en">{foe.name}</strong>
			<span>{foe.hp}/{foe.maxHp}</span>
			<progress max={foe.maxHp} value={foe.hp} aria-label={foe.name}></progress>
		</div>
		<button {disabled} onclick={() => send(`consider ${target(foe.name)}`)}>{t.actions.consider}</button>
		<button {disabled} class="flee" onclick={() => send('flee')}>{t.actions.flee}</button>
	</section>
{/if}

<style>
	.banner {
		display: flex;
		align-items: center;
		gap: 0.5rem;
		padding: 0.5rem;
		border-top: 2px solid var(--danger);
		background: var(--bg-raised);
	}
	.foe {
		flex: 1;
		min-width: 0;
		display: grid;
		grid-template-columns: 1fr auto;
		gap: 0 0.5rem;
	}
	.foe progress {
		grid-column: 1 / -1;
		width: 100%;
		accent-color: var(--danger);
	}
	.flee {
		border-color: var(--danger);
	}
</style>
