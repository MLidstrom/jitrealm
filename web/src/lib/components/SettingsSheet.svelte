<script lang="ts">
	import { resolve } from '$app/paths';
	import InstallButton from '#lib/components/InstallButton.svelte';
	import ThemeSelect from '#lib/components/ThemeSelect.svelte';
	import { t } from '#lib/i18n/index.ts';
	import { settings } from '#lib/settings.svelte.ts';

	let { signOut }: { signOut: () => void } = $props();

	let dialog: HTMLDialogElement;

	export function show(): void {
		dialog.showModal();
	}
</script>

<dialog bind:this={dialog} aria-labelledby="settings-title" onclick={(e) => e.target === dialog && dialog.close()}>
	<h2 id="settings-title">{t.settings}</h2>
	<div class="row"><ThemeSelect /></div>
	<div class="row"><InstallButton /></div>
	<label class="row">
		<input type="checkbox" checked={settings.timestamps} onchange={(e) => settings.setTimestamps(e.currentTarget.checked)} />
		{t.timestamps}
	</label>
	<div class="row"><a href={resolve('/account')}>{t.account.open}</a></div>
	<div class="row">
		<button onclick={signOut}>{t.signOut}</button>
		<button onclick={() => dialog.close()}>{t.close}</button>
	</div>
</dialog>

<style>
	dialog {
		width: min(24rem, 92vw);
		border: 1px solid var(--line);
		background: var(--bg-raised);
		color: var(--ink);
	}
	dialog::backdrop {
		background: var(--scrim);
	}
	h2 {
		margin: 0 0 0.5rem;
		font-family: var(--font-display);
		font-size: 1.1rem;
	}
	.row {
		display: flex;
		align-items: center;
		gap: 0.5rem;
		min-height: 44px;
	}
</style>
