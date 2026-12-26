<script lang="ts">
	import { onMount } from 'svelte';
	import { goto } from '$app/navigation';
	import { resolve } from '$app/paths';
	import { getCommands, getSession, logOut } from '#lib/api.ts';
	import CombatBanner from '#lib/components/CombatBanner.svelte';
	import CharacterPanel from '#lib/components/CharacterPanel.svelte';
	import Composer from '#lib/components/Composer.svelte';
	import DirectionPad from '#lib/components/DirectionPad.svelte';
	import Inventory from '#lib/components/Inventory.svelte';
	import MiniMap from '#lib/components/MiniMap.svelte';
	import QuickActions from '#lib/components/QuickActions.svelte';
	import StatusPanel from '#lib/components/StatusPanel.svelte';
	import ThemeSelect from '#lib/components/ThemeSelect.svelte';
	import CommandPalette from '#lib/components/CommandPalette.svelte';
	import ExitList from '#lib/components/ExitList.svelte';
	import MapSheet from '#lib/components/MapSheet.svelte';
	import WelcomeCard from '#lib/components/WelcomeCard.svelte';
	import RoomPanel from '#lib/components/RoomPanel.svelte';
	import SettingsSheet from '#lib/components/SettingsSheet.svelte';
	import Transcript from '#lib/components/Transcript.svelte';
	import type { Command } from '#lib/completion.ts';
	import { shortcutFor } from '#lib/controls.ts';
	import { Game } from '#lib/game.svelte.ts';
	import { t } from '#lib/i18n/index.ts';
	import { settings } from '#lib/settings.svelte.ts';

	const game = new Game();
	const open = $derived(game.status === 'open');

	let drawer = $state<'character' | 'room' | null>(null);
	let commands = $state.raw<Command[]>([]);
	let composer: Composer;
	let transcript: Transcript;
	let palette: CommandPalette;
	let mapDialog: HTMLDialogElement;
	let settingsSheet: SettingsSheet;
	let middle: HTMLElement;
	// Known before the first paint, so that the card does not push the text down when it appears
	let welcome = $state(!localStorage.getItem('millbrook.welcomed'));

	onMount(() => {
		settings.load();

		// On a phone the keyboard covers part of the window; the visible part is what the page gets
		const viewport = window.visualViewport;
		const fit = () => document.documentElement.style.setProperty('--vvh', `${viewport?.height ?? window.innerHeight}px`);
		fit();
		viewport?.addEventListener('resize', fit);
		viewport?.addEventListener('scroll', fit);
		void getSession()
			.catch(() => null)
			.then((session) => {
				if (session && !session.authenticated) return goto(resolve('/'));
				// The first text already wraps to the window, so the size goes in before the connection
				game.resize(columns(middle.clientWidth), Math.round(middle.clientHeight / 24));
				game.connect();
				void getCommands().then((list) => (commands = list));
			});

		// The server wraps some text to the width of the window, in characters
		let timer: ReturnType<typeof setTimeout>;
		const observer = new ResizeObserver(() => {
			clearTimeout(timer);
			timer = setTimeout(() => game.resize(columns(middle.clientWidth), Math.round(middle.clientHeight / 24)), 150);
		});
		observer.observe(middle);

		return () => {
			viewport?.removeEventListener('resize', fit);
			viewport?.removeEventListener('scroll', fit);
			document.documentElement.style.removeProperty('--vvh');
			observer.disconnect();
			clearTimeout(timer);
			game.disconnect();
		};
	});

	// Quit, or a login that is no longer valid
	$effect(() => {
		if (game.status === 'ended' || game.status === 'signedOut') void goto(resolve('/'));
	});

	// Characters that fit on a line of the text: it is 72 wide at most and has 1 rem of padding on each side
	// (one character is 9 pixels at the size of the game text)
	function columns(width: number): number {
		return Math.max(20, Math.min(72, Math.floor((width - 32) / 9)));
	}

	function send(line: string) {
		game.send(line);
		transcript.toBottom();
	}

	function fill(text: string, cursor?: number) {
		drawer = null;
		void composer.fill(text, cursor);
	}

	// A command from a button in a side panel: close the panel so the answer can be read
	function act(line: string) {
		drawer = null;
		send(line);
	}

	function closeWelcome() {
		welcome = false;
		localStorage.setItem('millbrook.welcomed', '1');
	}

	function onKey(e: KeyboardEvent) {
		if (e.key === 'Escape') drawer = null;
		else if (e.key.toLowerCase() === 'k' && (e.ctrlKey || e.metaKey)) {
			e.preventDefault();
			void palette.show();
		} else if (open) {
			const target = e.target as Element;
			const typing = !!target.closest('input, textarea, select, [contenteditable]') || !!document.querySelector('dialog[open]');
			const line = shortcutFor(e, typing);
			if (line) {
				e.preventDefault();
				act(line);
			}
		}
	}

	async function signOut() {
		game.disconnect();
		await logOut();
		await goto(resolve('/'));
	}
</script>

<svelte:head><title>{game.world.room?.name ?? t.name}</title></svelte:head>
<svelte:window onkeydown={onKey} />

<div class="shell">
	<header>
		<strong>{t.name}</strong>
		<span class="where" lang="en">{game.world.room?.name ?? ''}</span>
		<button class="toggle" aria-expanded={drawer === 'character'} onclick={() => (drawer = drawer === 'character' ? null : 'character')}>{t.character}</button>
		<button class="toggle" aria-expanded={drawer === 'room'} onclick={() => (drawer = drawer === 'room' ? null : 'room')}>{t.room}</button>
		<button onclick={() => palette.show()}>{t.palette}</button>
		<button class="narrow" onclick={() => mapDialog.showModal()}>{t.map}</button>
		<button class="narrow" onclick={() => settingsSheet.show()}>{t.settings}</button>
	</header>

	{#if game.status !== 'open'}
		<div class="banner" role="status">
			{#if game.status === 'connecting'}{t.connecting}{/if}
			{#if game.status === 'reconnecting'}{t.reconnecting} <button onclick={() => game.connect()}>{t.retry}</button>{/if}
			{#if game.status === 'elsewhere'}{t.otherDevice} <button onclick={() => goto(resolve('/'))}>{t.backToStart}</button>{/if}
		</div>
	{/if}

	<div class="columns">
		<aside class="left" aria-label={t.navigation}>
			<section><MiniMap world={game.world} open={() => mapDialog.showModal()} /></section>
			<section><DirectionPad exits={game.world.room?.exits ?? []} disabled={!open} {send} /></section>
			<section><QuickActions disabled={!open} {send} settings={() => settingsSheet.show()} /></section>
			<section>
				<h2>{t.theme}</h2>
				<div class="themes"><ThemeSelect /></div>
			</section>
		</aside>

		<main bind:this={middle}>
			{#if welcome}
				<WelcomeCard look={() => { closeWelcome(); send('look'); }} close={closeWelcome} />
			{/if}
			<Transcript bind:this={transcript} entries={game.entries} pending={game.pending} />
			<CombatBanner combat={game.world.combat} send={send} disabled={!open} />
			<div class="exits"><ExitList exits={game.world.room?.exits ?? []} disabled={!open} go={(d) => send(`go ${d}`)} /></div>
			<Composer bind:this={composer} secret={game.secret} disabled={!open} {commands} world={game.world} {send} />
		</main>

		<div class="right">
			<aside class={['character', { shown: drawer === 'character' }]} aria-label={t.character}>
				<CharacterPanel player={game.world.player} />
				<StatusPanel world={game.world} />
				<Inventory player={game.world.player} send={act} />
			</aside>
			<aside class={['room', { shown: drawer === 'room' }]} aria-label={t.room}>
				<RoomPanel world={game.world} send={act} {fill} />
			</aside>
		</div>
	</div>
</div>

<SettingsSheet bind:this={settingsSheet} {signOut} />
<CommandPalette bind:this={palette} {commands} choose={(text) => fill(text)} />

<dialog bind:this={mapDialog} aria-label={t.map} onclick={(e) => e.target === mapDialog && mapDialog.close()}>
	<MapSheet world={game.world} />
	<button onclick={() => mapDialog.close()}>{t.close}</button>
</dialog>

<style>
	.shell {
		display: flex;
		flex-direction: column;
		height: var(--vvh, 100dvh);
		padding-bottom: env(safe-area-inset-bottom);
		padding-left: env(safe-area-inset-left);
		padding-right: env(safe-area-inset-right);
	}
	header {
		display: flex;
		align-items: center;
		gap: 0.5rem;
		padding: 0.25rem 0.5rem;
		padding-top: max(0.25rem, env(safe-area-inset-top));
		border-bottom: 1px solid var(--line);
		background: var(--bg-raised);
	}
	header strong {
		font-family: var(--font-display);
	}
	.where {
		flex: 1;
		min-width: 0;
		overflow: hidden;
		white-space: nowrap;
		text-overflow: ellipsis;
		color: var(--ink-muted);
	}
	.banner {
		padding: 0.5rem 1rem;
		background: var(--bg-sunken);
		border-bottom: 1px solid var(--line);
	}
	.columns {
		position: relative;
		flex: 1;
		min-height: 0;
		display: flex;
	}
	main {
		flex: 1;
		min-width: 0;
		display: flex;
		flex-direction: column;
	}
	aside {
		padding: 1rem;
		background: var(--bg-raised);
	}
	.left {
		width: 15rem;
		overflow-y: auto;
		border-right: 1px solid var(--line);
	}
	.left section {
		margin-bottom: 1.5rem;
	}
	.left h2 {
		font-size: 1rem;
	}
	.themes {
		display: grid;
		gap: 0.25rem;
		margin-top: 0.5rem;
	}
	.right {
		width: 18rem;
		overflow-y: auto;
		background: var(--bg-raised);
		border-left: 1px solid var(--line);
	}
	.toggle {
		display: none;
	}
	dialog {
		width: min(36rem, 92vw);
		border: 1px solid var(--line);
		background: var(--bg-raised);
		color: var(--ink);
	}
	dialog::backdrop {
		background: var(--scrim);
	}
	@media (min-width: 1100px) {
		.narrow {
			display: none;
		}
	}

	/* Below three columns the side panels open over the text */
	@media (max-width: 1099px) {
		.toggle {
			display: inline-block;
		}
		/* The two side panels of the right column become drawers of their own */
		.right {
			display: contents;
		}
		aside {
			display: none;
			position: absolute;
			top: 0;
			bottom: 0;
			width: min(20rem, 90%);
			overflow-y: auto;
			z-index: 1;
		}
		aside.shown {
			display: block;
		}
		.character {
			left: 0;
			border-right: 1px solid var(--line);
		}
		.room {
			right: 0;
			border-left: 1px solid var(--line);
		}
	}

	@media (max-width: 699px) {
		header {
			flex-wrap: wrap;
		}
		header strong {
			display: none;
		}
		.where {
			flex-basis: 100%;
			/* Keeps its line before the first room is known, so that nothing moves when it arrives */
			min-height: 1.5em;
		}
	}
</style>
