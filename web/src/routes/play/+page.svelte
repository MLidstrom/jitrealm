<script lang="ts">
	import { onMount } from 'svelte';
	import { goto } from '$app/navigation';
	import { resolve } from '$app/paths';
	import { getCommands, getSession, logOut } from '#lib/api.ts';
	import CombatBanner from '#lib/components/CombatBanner.svelte';
	import CharacterPanel from '#lib/components/CharacterPanel.svelte';
	import Composer from '#lib/components/Composer.svelte';
	import CommandPalette from '#lib/components/CommandPalette.svelte';
	import ExitList from '#lib/components/ExitList.svelte';
	import MapSheet from '#lib/components/MapSheet.svelte';
	import WelcomeCard from '#lib/components/WelcomeCard.svelte';
	import RoomPanel from '#lib/components/RoomPanel.svelte';
	import SettingsSheet from '#lib/components/SettingsSheet.svelte';
	import Transcript from '#lib/components/Transcript.svelte';
	import type { Command } from '#lib/completion.ts';
	import { Game } from '#lib/game.svelte.ts';
	import { en } from '#lib/i18n/en.ts';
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
		}
	}

	async function signOut() {
		game.disconnect();
		await logOut();
		await goto(resolve('/'));
	}
</script>

<svelte:head><title>{game.world.room?.name ?? en.name}</title></svelte:head>
<svelte:window onkeydown={onKey} />

<div class="shell">
	<header>
		<strong>{en.name}</strong>
		<span class="where">{game.world.room?.name ?? ''}</span>
		<button class="toggle" aria-expanded={drawer === 'character'} onclick={() => (drawer = drawer === 'character' ? null : 'character')}>{en.character}</button>
		<button class="toggle" aria-expanded={drawer === 'room'} onclick={() => (drawer = drawer === 'room' ? null : 'room')}>{en.room}</button>
		<button onclick={() => palette.show()}>{en.palette}</button>
		<button onclick={() => mapDialog.showModal()}>{en.map}</button>
		<button onclick={() => settingsSheet.show()}>{en.settings}</button>
	</header>

	{#if game.status !== 'open'}
		<div class="banner" role="status">
			{#if game.status === 'connecting'}{en.connecting}{/if}
			{#if game.status === 'reconnecting'}{en.reconnecting} <button onclick={() => game.connect()}>{en.retry}</button>{/if}
			{#if game.status === 'elsewhere'}{en.otherDevice} <button onclick={() => goto(resolve('/'))}>{en.backToStart}</button>{/if}
		</div>
	{/if}

	<div class="columns">
		<aside class={['character', { shown: drawer === 'character' }]} aria-label={en.character}>
			<CharacterPanel player={game.world.player} send={act} />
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

		<aside class={['room', { shown: drawer === 'room' }]} aria-label={en.room}>
			<RoomPanel world={game.world} send={act} {fill} />
		</aside>
	</div>
</div>

<SettingsSheet bind:this={settingsSheet} {signOut} />
<CommandPalette bind:this={palette} {commands} choose={(text) => fill(text)} />

<dialog bind:this={mapDialog} aria-label={en.map} onclick={(e) => e.target === mapDialog && mapDialog.close()}>
	<MapSheet world={game.world} />
	<button onclick={() => mapDialog.close()}>{en.close}</button>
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
		width: 16rem;
		overflow-y: auto;
		padding: 1rem;
		background: var(--bg-raised);
	}
	.character {
		border-right: 1px solid var(--line);
	}
	.room {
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

	/* Below three columns the side panels open over the text */
	@media (max-width: 1099px) {
		.toggle {
			display: inline-block;
		}
		aside {
			display: none;
			position: absolute;
			top: 0;
			bottom: 0;
			width: min(20rem, 90%);
			z-index: 1;
		}
		aside.shown {
			display: block;
		}
		.character {
			left: 0;
		}
		.room {
			right: 0;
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
		}
	}
</style>
