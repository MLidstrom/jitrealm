<script lang="ts">
	import { t } from '#lib/i18n/index.ts';

	let { look, close }: { look: () => void; close: () => void } = $props();
</script>

<section class="card" aria-labelledby="welcome-title">
	<h2 id="welcome-title">{t.welcomeTitle}</h2>
	<p>{t.welcomeBody}</p>
	<button onclick={look}>{t.welcomeGo}</button>
	<button onclick={close}>{t.welcomeClose}</button>
</section>

<style>
	.card {
		margin: 0.5rem;
		padding: 0.75rem 1rem;
		border: 1px solid var(--line);
		background: var(--bg-raised);
	}
	h2 {
		margin: 0 0 0.25rem;
		font-family: var(--font-display);
		font-size: 1.1rem;
	}
</style>
