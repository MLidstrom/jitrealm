<script lang="ts">
	import { shortcuts } from '#lib/controls.ts';
	import { t } from '#lib/i18n/index.ts';

	let { disabled, send, settings }: { disabled: boolean; send: (line: string) => void; settings: () => void } = $props();

	const actions = Object.entries(shortcuts) as [string, keyof typeof t.quickActions][];
</script>

<h2>{t.quick}</h2>
<ul>
	{#each actions as [key, command] (key)}
		<li>
			<button {disabled} aria-keyshortcuts={key.toUpperCase()} onclick={() => send(command)}>
				{t.quickActions[command]}
				<kbd aria-hidden="true">{key.toUpperCase()}</kbd>
			</button>
		</li>
	{/each}
	<li><button onclick={settings}>{t.settings}</button></li>
</ul>

<style>
	h2 {
		font-size: 1rem;
		margin-bottom: 0.5rem;
	}
	ul {
		list-style: none;
		margin: 0;
		padding: 0;
		display: grid;
		gap: 0.25rem;
	}
	button {
		display: flex;
		justify-content: space-between;
		align-items: center;
		width: 100%;
	}
	kbd {
		font-family: var(--font-game);
		color: var(--ink-muted);
	}
</style>
