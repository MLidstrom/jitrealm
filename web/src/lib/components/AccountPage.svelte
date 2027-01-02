<!-- The frame of every page outside the game: the name on top, one column, and how forms look in it. -->
<script lang="ts">
	import type { Snippet } from 'svelte';
	import { resolve } from '$app/paths';
	import InstallButton from '#lib/components/InstallButton.svelte';
	import { t } from '#lib/i18n/index.ts';

	let { title, children }: { title?: string; children: Snippet } = $props();
</script>

<svelte:head><title>{title ? `${title} - ${t.name}` : t.name}</title></svelte:head>

<main>
	<h1>{#if title}<a href={resolve('/')}>{t.name}</a>{:else}{t.name}{/if}</h1>
	<div class="card">
		{#if title}<h2>{title}</h2>{/if}
		{@render children()}
	</div>
	<footer><a href={resolve('/privacy')}>{t.account.privacy}</a> <InstallButton /></footer>
</main>

<style>
	main {
		max-width: 28rem;
		margin: 0 auto;
		padding: clamp(1.5rem, 9vh, 6rem) 1rem 1rem;
	}
	h1 {
		margin-bottom: 1.5rem;
		font-size: 3rem;
		font-weight: 800;
		line-height: 1;
		letter-spacing: -0.03em;
		text-align: center;
	}
	.card {
		overflow: hidden;
		border: 1px solid var(--line);
		border-radius: 8px;
		background: var(--bg-raised);
		padding: 1.5rem;
	}
	footer {
		display: flex;
		align-items: center;
		justify-content: center;
		gap: 1.5rem;
		margin-top: 1rem;
		color: var(--ink-muted);
	}
	footer a {
		display: inline-flex;
		align-items: center;
		min-height: 44px;
	}

	main :global(h2) {
		margin: 0 0 1rem;
		font-size: 1.375rem;
	}
	main :global(h3) {
		margin: 2rem 0 0.5rem;
	}
	main :global(a),
	main :global(.link) {
		color: inherit;
		text-decoration: underline;
		text-decoration-color: var(--accent);
		text-underline-offset: 0.25em;
	}
	main :global(h1 a) {
		text-decoration: none;
	}
	main :global(.link) {
		border: 0;
		background: none;
		padding: 0;
	}
	/* A field is a hollow in the card */
	main :global(.card input:not([type='checkbox'])) {
		background: var(--bg);
	}
	main :global(form) {
		display: flex;
		flex-direction: column;
		gap: 1rem;
	}
	main :global(.field) {
		display: flex;
		flex-direction: column;
		gap: 0.375rem;
	}
	main :global(.field label) {
		font-weight: 600;
	}
	main :global(small) {
		color: var(--ink-muted);
	}
	main :global(.tick) {
		display: flex;
		align-items: center;
		gap: 0.5rem;
		min-height: 44px;
	}
	main :global(.tick input) {
		width: 1.125rem;
		height: 1.125rem;
		margin: 0;
		accent-color: var(--accent);
	}
	main :global(.problem) {
		color: var(--danger);
		margin: 0;
	}
</style>
