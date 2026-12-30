<script lang="ts">
	import { onMount } from 'svelte';
	import { goto } from '$app/navigation';
	import { resolve } from '$app/paths';
	import { getCommands, getSession, logOut } from '#lib/api.ts';
	import AppearanceSheet from '#lib/components/AppearanceSheet.svelte';
	import CombatBanner from '#lib/components/CombatBanner.svelte';
	import CharacterPanel from '#lib/components/CharacterPanel.svelte';
	import Composer from '#lib/components/Composer.svelte';
	import DirectionPad from '#lib/components/DirectionPad.svelte';
	import Inventory from '#lib/components/Inventory.svelte';
	import MiniMap from '#lib/components/MiniMap.svelte';
	import QuickActions from '#lib/components/QuickActions.svelte';
	import StatusPanel from '#lib/components/StatusPanel.svelte';
	import ThemeSelect from '#lib/components/ThemeSelect.svelte';
	import TitleBar from '#lib/components/TitleBar.svelte';
	import CommandPalette from '#lib/components/CommandPalette.svelte';
	import ExitList from '#lib/components/ExitList.svelte';
	import MapSheet from '#lib/components/MapSheet.svelte';
	import MenuBar from '#lib/components/MenuBar.svelte';
	import WelcomeCard from '#lib/components/WelcomeCard.svelte';
	import RoomPanel from '#lib/components/RoomPanel.svelte';
	import SceneView from '#lib/components/SceneView.svelte';
	import SettingsSheet from '#lib/components/SettingsSheet.svelte';
	import Transcript from '#lib/components/Transcript.svelte';
	import type { Command } from '#lib/completion.ts';
	import { shortcutFor, turnFor } from '#lib/controls.ts';
	import { Walking } from '#lib/walking.ts';
	import { Game } from '#lib/game.svelte.ts';
	import { t } from '#lib/i18n/index.ts';
	import { install } from '#lib/install.svelte.ts';
	import type { Menu } from '#lib/menu.ts';
	import { settings } from '#lib/settings.svelte.ts';
	import { textSizes, themes } from '#lib/theme.ts';

	const game = new Game();
	const open = $derived(game.status === 'open');

	let drawer = $state<'character' | 'room' | null>(null);
	let commands = $state.raw<Command[]>([]);
	let composer: Composer;
	let transcript: Transcript;
	let palette: CommandPalette;
	let mapDialog: HTMLDialogElement;
	let settingsSheet: SettingsSheet;
	let appearanceSheet: AppearanceSheet;
	let middle: HTMLElement;
	// Known before the first paint, so that the card does not push the text down when it appears
	let welcome = $state(!localStorage.getItem('millbrook.welcomed'));

	// On a phone there is room for one menu button only
	const phone = window.matchMedia('(max-width: 699px)');
	let compact = $state(phone.matches);

	// The scene folds away on request, and on a phone while the keyboard takes its room
	let sceneHidden = $state(localStorage.getItem('millbrook.scene') === 'hidden');
	let keyboard = $state(false);

	function toggleScene() {
		sceneHidden = !sceneHidden;
		localStorage.setItem('millbrook.scene', sceneHidden ? 'hidden' : 'shown');
	}

	// Every choice leads to something the client already does
	const menus = $derived.by((): Menu[] => {
		const command = (label: string, line: string) => ({ label, disabled: !open, run: () => act(line) });
		const all: Menu[] = [
			{
				label: t.menu.file,
				groups: [
					{
						items: [
							...(install.available ? [{ label: t.install, run: () => void install.run() }] : []),
							{ label: t.settings, run: () => settingsSheet.show() },
							{ label: t.signOut, run: () => void signOut() }
						]
					}
				]
			},
			{
				label: t.menu.view,
				groups: [
					{ items: [{ label: t.map, run: () => mapDialog.showModal() }] },
					{
						label: t.theme,
						items: themes.map((theme) => ({ label: t.themes[theme], radio: true, checked: settings.theme === theme, run: () => settings.setTheme(theme) }))
					},
					{
						label: t.textSize,
						items: textSizes.map((size) => ({ label: t.textSizes[size], radio: true, checked: settings.textSize === size, run: () => settings.setTextSize(size) }))
					},
					{ items: [{ label: t.timestamps, toggle: true, checked: settings.timestamps, run: () => settings.setTimestamps(!settings.timestamps) }] }
				]
			},
			{
				label: t.menu.actions,
				groups: [
					{ items: [command(t.lookAround, 'look'), command(t.quickActions.inventory, 'inventory'), command(t.quickActions.score, 'score')] },
					{ items: [{ label: t.appearance.change, disabled: !open, run: () => game.askAppearance() }] },
					{
						items: (['who', 'friends', 'group', 'reputation'] as const).map((key) => command(t.socialCommands[key], key))
					}
				]
			},
			{
				label: t.menu.help,
				groups: [
					{
						items: [
							command(t.menu.helpCommand, 'help'),
							command(t.menu.guide, 'guide'),
							{ label: t.palette, keys: 'Control+K', run: () => void palette.show() }
						]
					}
				]
			}
		];
		if (!compact) return all;
		const groups = all.flatMap((menu) => menu.groups.map((group, i) => ({ label: group.label ?? (i === 0 ? menu.label : undefined), items: group.items })));
		return [{ label: t.menu.compact, groups }];
	});

	onMount(() => {
		settings.load();
		const narrowed = () => (compact = phone.matches);
		phone.addEventListener('change', narrowed);

		// On a phone the keyboard covers part of the window; the visible part is what the page gets
		const viewport = window.visualViewport;
		const fit = () => {
			const height = viewport?.height ?? window.innerHeight;
			keyboard = compact && height < window.screen.height * 0.6;
			document.documentElement.style.setProperty('--vvh', `${height}px`);
		};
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
			phone.removeEventListener('change', narrowed);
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

	// The server has told what there is to choose from: because one asked, or because one has not chosen yet
	$effect(() => {
		if (game.appearance) appearanceSheet.show(game.appearance);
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

	const walking = new Walking((way) => game.step(way));
	// Lists, menus and the text have the arrows for themselves
	const arrowsTaken = '[role="menu"], [role="toolbar"], [role="listbox"], [role="radiogroup"], [role="tablist"], [role="log"]';
	const sceneShown = $derived(!!game.scene && !sceneHidden && !keyboard && open);
	const sceneRoom = $derived(game.scene?.room);
	// Whoever comes into a room stops at the door, or a held key could lead straight back out
	$effect(() => {
		void sceneRoom;
		void sceneShown;
		return () => walking.stop();
	});

	function onKey(e: KeyboardEvent) {
		if (e.key === 'Escape') drawer = null;
		else if (e.key.toLowerCase() === 'k' && (e.ctrlKey || e.metaKey)) {
			e.preventDefault();
			void palette.show();
		} else if (open) {
			const target = e.target as Element;
			const typing = !!target.closest('input, textarea, select, [contenteditable], [role="menubar"]') || !!document.querySelector('dialog[open]');
			const way = game.scene && turnFor(e, typing);
			if (way) {
				e.preventDefault();
				game.turn(way);
			}
			if (sceneShown && walking.press(e, typing || e.defaultPrevented || !!target.closest(arrowsTaken))) e.preventDefault();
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
<svelte:window onkeydown={onKey} onkeyup={(e) => walking.release(e.key)} onblur={() => walking.stop()} />

<div class="shell">
	<header>
		<TitleBar place={game.world.room?.name ?? ''} />
		<div class="menus">
			<MenuBar {menus} />
			<button class="toggle character-toggle" aria-expanded={drawer === 'character'} onclick={() => (drawer = drawer === 'character' ? null : 'character')}>{t.character}</button>
			<button class="toggle room-toggle" aria-expanded={drawer === 'room'} onclick={() => (drawer = drawer === 'room' ? null : 'room')}>{t.room}</button>
		</div>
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
			<section class="panel"><MiniMap world={game.world} open={() => mapDialog.showModal()} /></section>
			<section class="panel"><DirectionPad exits={game.world.room?.exits ?? []} disabled={!open} {send} /></section>
			<section class="panel"><QuickActions disabled={!open} {send} settings={() => settingsSheet.show()} /></section>
			<section class="panel">
				<h2>{t.theme}</h2>
				<div class="themes"><ThemeSelect text={false} /></div>
			</section>
		</aside>

		<main bind:this={middle}>
			{#if welcome}
				<WelcomeCard look={() => { closeWelcome(); send('look'); }} close={closeWelcome} />
			{/if}
			<!-- Room is kept for the scene until it is known that there is none, so the text does not jump -->
			{#if game.scene !== null}
				<div class={['stage', { folded: sceneHidden || keyboard }]}>
					{#if game.scene && !sceneHidden && !keyboard}
						<SceneView scene={game.scene} bubbles={game.bubbles} walk={(at) => game.walk(at.x, at.y, at.exit)} sit={(x, y) => game.sit(x, y)} turn={(way) => game.turn(way)} appearance={() => game.askAppearance()} send={act} {fill} />
					{/if}
					<button class="fold" aria-expanded={!sceneHidden && !keyboard} onclick={toggleScene}>{sceneHidden ? t.showScene : t.hideScene}</button>
				</div>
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
<AppearanceSheet bind:this={appearanceSheet} disabled={!open} save={(look) => game.setAppearance(look)} skip={() => game.skipAppearance()} />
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
		background: var(--bg-raised);
		border-bottom: 1px solid var(--line);
	}
	.menus {
		display: flex;
		align-items: center;
		gap: 0.5rem;
		padding: 0.125rem 0.5rem;
	}
	.room-toggle {
		margin-left: auto;
	}
	.character-toggle {
		display: none;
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
	.stage {
		position: relative;
		flex: 0 0 45%;
		min-height: 0;
		border-bottom: 1px solid var(--line-strong);
	}
	.stage.folded {
		flex: none;
	}
	.fold {
		position: absolute;
		top: 0.25rem;
		right: 0.25rem;
	}
	.folded .fold {
		position: static;
		display: block;
		margin: 0.25rem 0.25rem 0.25rem auto;
	}
	aside {
		display: flex;
		flex-direction: column;
		gap: 0.5rem;
		padding: 0.5rem;
		overflow-y: auto;
		background: var(--bg-raised);
	}
	/* Boxes keep their height; the column scrolls when they do not fit */
	aside > :global(*) {
		flex: none;
	}
	.left {
		width: 15rem;
		border-right: 1px solid var(--line);
	}
	.themes {
		display: grid;
		gap: 0.25rem;
	}
	.right {
		display: flex;
		width: 18rem;
		border-left: 1px solid var(--line);
	}
	.right .character {
		width: 100%;
	}
	/* What is in the room shows in the scene and the text; the lists open over the text */
	.room {
		display: none;
		position: absolute;
		top: 0;
		bottom: 0;
		right: 0;
		width: min(20rem, 90%);
		border-left: 1px solid var(--line);
		z-index: 1;
	}
	.room.shown {
		display: flex;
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
	/* Below three columns the other side panels open over the text too */
	@media (max-width: 1099px) {
		.character-toggle {
			display: inline-block;
			margin-left: auto;
		}
		.room-toggle {
			margin-left: 0;
		}
		.right {
			display: contents;
		}
		.left {
			display: none;
		}
		.character {
			display: none;
			position: absolute;
			top: 0;
			bottom: 0;
			left: 0;
			border-right: 1px solid var(--line);
			z-index: 1;
		}
		.right .character {
			width: min(20rem, 90%);
		}
		.character.shown {
			display: flex;
		}
	}
</style>
