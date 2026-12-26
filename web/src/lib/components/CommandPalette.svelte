<script lang="ts">
	import { tick } from 'svelte';
	import type { Command } from '#lib/completion.ts';
	import { t } from '#lib/i18n/index.ts';

	let { commands, choose }: { commands: Command[]; choose: (text: string) => void } = $props();

	let dialog: HTMLDialogElement;
	let input: HTMLInputElement;
	let query = $state('');
	let active = $state(0);

	const matches = $derived.by(() => {
		const q = query.trim().toLowerCase();
		const visible = commands.filter((c) => !c.wizardOnly);
		if (!q) return visible.slice(0, 12);
		return visible
			.filter((c) => c.name.startsWith(q) || c.aliases.some((a) => a.startsWith(q)) || c.description.toLowerCase().includes(q))
			.sort((a, b) => Number(b.name.startsWith(q)) - Number(a.name.startsWith(q)) || a.name.localeCompare(b.name))
			.slice(0, 12);
	});

	export async function show(): Promise<void> {
		query = '';
		active = 0;
		dialog.showModal();
		await tick();
		input.focus();
	}

	function pick(command: Command): void {
		dialog.close();
		choose(command.name + ' ');
	}

	function key(event: KeyboardEvent): void {
		if (event.key === 'ArrowDown') active = Math.min(active + 1, matches.length - 1);
		else if (event.key === 'ArrowUp') active = Math.max(active - 1, 0);
		else if (event.key === 'Enter' && matches[active]) pick(matches[active]);
		else return;
		event.preventDefault();
	}
</script>

<dialog bind:this={dialog} aria-label={t.palette} onclick={(e) => e.target === dialog && dialog.close()}>
	<input
		bind:this={input}
		bind:value={query}
		oninput={() => (active = 0)}
		onkeydown={key}
		placeholder={t.paletteHint}
		aria-label={t.paletteHint}
		role="combobox"
		aria-expanded="true"
		aria-controls="palette-list"
		aria-activedescendant={matches[active] ? `palette-${matches[active].name}` : undefined}
		autocomplete="off"
	/>
	<ul id="palette-list" role="listbox" aria-label={t.palette}>
		{#each matches as command, i (command.name)}
			<!-- Focus stays in the search field, which handles the keys; the mouse picks with a click -->
			<!-- svelte-ignore a11y_click_events_have_key_events, a11y_interactive_supports_focus -->
			<li id={`palette-${command.name}`} role="option" aria-selected={i === active} onclick={() => pick(command)}>
				<strong lang="en">{command.name}</strong> <span lang="en">{command.description}</span>
			</li>
		{:else}
			<li class="none">{t.paletteNone}</li>
		{/each}
	</ul>
</dialog>

<style>
	dialog {
		width: min(32rem, 92vw);
		padding: 0.5rem;
		border: 1px solid var(--line);
		background: var(--bg-raised);
		color: var(--ink);
	}
	dialog::backdrop {
		background: var(--scrim);
	}
	input {
		width: 100%;
		box-sizing: border-box;
	}
	ul {
		list-style: none;
		margin: 0.5rem 0 0;
		padding: 0;
		max-height: 50vh;
		overflow-y: auto;
	}
	li[role='option'] {
		padding: 0.5rem;
		min-height: 44px;
		box-sizing: border-box;
		cursor: pointer;
	}
	li[aria-selected='true'] {
		background: var(--bg-sunken);
		outline: 2px solid var(--accent);
	}
	span {
		color: var(--ink-muted);
	}
	.none {
		padding: 0.5rem;
		color: var(--ink-muted);
	}
</style>
