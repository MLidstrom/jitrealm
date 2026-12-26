<script lang="ts">
	import { tick } from 'svelte';
	import { complete, type Command } from '#lib/completion.ts';
	import { t } from '#lib/i18n/index.ts';
	import type { GameState } from '#lib/protocol.ts';

	let {
		secret,
		disabled,
		commands,
		world,
		send
	}: { secret: boolean; disabled: boolean; commands: Command[]; world: GameState; send: (line: string) => void } = $props();

	let line = $state('');
	/** The list is open only while the player types, not when a line is filled in or fetched back. */
	let typing = $state(false);
	/** The chosen completion; -1 until the player steps into the list. */
	let active = $state(-1);
	let input: HTMLInputElement;
	const history: string[] = [];
	let at = 0;

	const options = $derived(typing && !secret ? complete(line, commands, world) : []);

	/** Put text in the field for the player to finish, with the cursor at a chosen place. */
	export async function fill(text: string, cursor: number = text.length) {
		line = text;
		typing = false;
		input.focus();
		await tick();
		input.setSelectionRange(cursor, cursor);
	}

	function choose(index: number) {
		line = options[index].line;
		active = -1;
		input.focus();
	}

	function submit(event: SubmitEvent) {
		event.preventDefault();
		if (disabled) return;
		send(line);
		if (!secret && line.trim()) {
			history.push(line);
			if (history.length > 50) history.shift();
		}
		at = history.length;
		line = '';
		typing = false;
		active = -1;
	}

	function typed() {
		typing = true;
		active = -1;
	}

	function key(event: KeyboardEvent) {
		const arrow = event.key === 'ArrowUp' ? -1 : event.key === 'ArrowDown' ? 1 : 0;

		if (options.length > 0) {
			if (arrow) {
				event.preventDefault();
				if (active < 0) active = arrow > 0 ? 0 : options.length - 1;
				else active = (active + arrow + options.length) % options.length;
				return;
			}
			if ((event.key === 'Tab' && !event.shiftKey) || (event.key === 'Enter' && active >= 0)) {
				event.preventDefault();
				choose(Math.max(0, active));
				return;
			}
			if (event.key === 'Escape') {
				event.stopPropagation();
				typing = false;
				return;
			}
		}

		if (secret || !arrow) return;
		event.preventDefault();
		at = Math.max(0, Math.min(history.length, at + arrow));
		line = history[at] ?? '';
		typing = false;
	}
</script>

<form onsubmit={submit}>
	{#if options.length > 0}
		<ul id="completions" lang="en" role="listbox" aria-label={t.completions}>
			{#each options as option, i (option.line)}
				<!-- The keys are handled by the field, which keeps the focus -->
				<!-- svelte-ignore a11y_click_events_have_key_events -->
				<li id="completion-{i}" role="option" aria-selected={i === active} onpointerdown={(e) => e.preventDefault()} onclick={() => choose(i)}>
					<strong>{option.label}</strong>
					{#if option.hint}<small>{option.hint}</small>{/if}
				</li>
			{/each}
		</ul>
	{/if}
	<label for="command" class="sr-only">{secret ? t.passwordInput : t.command}</label>
	<input
		id="command"
		lang="en"
		bind:this={input}
		bind:value={line}
		oninput={typed}
		onkeydown={key}
		onblur={() => (typing = false)}
		type={secret ? 'password' : 'text'}
		maxlength="1024"
		autocomplete="off"
		autocapitalize="off"
		spellcheck="false"
		enterkeyhint="send"
		role="combobox"
		aria-expanded={options.length > 0}
		aria-controls="completions"
		aria-autocomplete="list"
		aria-activedescendant={active >= 0 ? `completion-${active}` : undefined}
	/>
	<button class="primary" {disabled}>{t.send}</button>
</form>

<style>
	form {
		position: relative;
		display: flex;
		gap: 0.5rem;
		padding: 0.5rem;
		padding-bottom: max(0.5rem, env(safe-area-inset-bottom));
		border-top: 1px solid var(--line);
	}
	ul {
		position: absolute;
		bottom: 100%;
		left: 0.5rem;
		right: 0.5rem;
		max-height: 40dvh;
		overflow-y: auto;
		margin: 0;
		padding: 0;
		list-style: none;
		background: var(--bg-raised);
		border: 1px solid var(--line-strong);
		border-radius: 8px;
	}
	li {
		display: flex;
		align-items: center;
		gap: 0.75rem;
		min-height: 44px;
		padding: 0 0.75rem;
		cursor: pointer;
	}
	li:hover,
	li[aria-selected='true'] {
		background: var(--bg-sunken);
	}
	li strong {
		font-family: var(--font-game);
		font-weight: 500;
	}
	li small {
		min-width: 0;
		overflow: hidden;
		white-space: nowrap;
		text-overflow: ellipsis;
		color: var(--ink-muted);
	}
	input {
		flex: 1;
		min-width: 0;
		font-family: var(--font-game);
		/* Smaller text makes iOS zoom in on the field */
		font-size: 16px;
	}
</style>
