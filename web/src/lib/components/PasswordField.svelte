<script lang="ts">
	import { t } from '#lib/i18n/index.ts';

	let { value = $bindable(), label = t.password, fresh = false }: { value: string; label?: string; fresh?: boolean } = $props();

	const id = $props.id();
	let show = $state(false);
</script>

<div class="field">
	<label for={id}>{label}</label>
	<div class="box">
		<input
			{id}
			type={show ? 'text' : 'password'}
			bind:value
			required
			maxlength="128"
			autocomplete={fresh ? 'new-password' : 'current-password'}
			aria-describedby={fresh ? `${id}-hint` : undefined}
		/>
		<button type="button" aria-label={show ? t.hidePassword : t.showPassword} onclick={() => (show = !show)}>{show ? t.hide : t.show}</button>
	</div>
	{#if fresh}<small id="{id}-hint">{t.passwordHint}</small>{/if}
</div>

<style>
	.box {
		position: relative;
		display: flex;
	}
	input {
		flex: 1;
		min-width: 0;
		padding-right: 5rem;
	}
	button {
		position: absolute;
		inset: 0 0 0 auto;
		border-color: transparent;
		background: none;
		color: var(--ink-muted);
	}
	button:hover {
		color: var(--ink);
	}
</style>
