<script lang="ts">
	import CombatBanner from '#lib/components/CombatBanner.svelte';
	import CharacterPanel from '#lib/components/CharacterPanel.svelte';
	import ExitList from '#lib/components/ExitList.svelte';
	import DirectionPad from '#lib/components/DirectionPad.svelte';
	import Inventory from '#lib/components/Inventory.svelte';
	import MiniMap from '#lib/components/MiniMap.svelte';
	import QuickActions from '#lib/components/QuickActions.svelte';
	import StatusPanel from '#lib/components/StatusPanel.svelte';
	import MapSheet from '#lib/components/MapSheet.svelte';
	import MenuBar from '#lib/components/MenuBar.svelte';
	import RoomPanel from '#lib/components/RoomPanel.svelte';
	import ThemeSelect from '#lib/components/ThemeSelect.svelte';
	import TitleBar from '#lib/components/TitleBar.svelte';
	import Transcript from '#lib/components/Transcript.svelte';
	import WelcomeCard from '#lib/components/WelcomeCard.svelte';
	import type { GameState } from '#lib/protocol.ts';
	import { Transcript as Log } from '#lib/transcript.ts';

	// Every component is listed here; a new one is added to this page with it (plan 2.12)
	const swatches = ['bg', 'bg-raised', 'bg-sunken', 'ink', 'ink-muted', 'ink-faint', 'accent', 'accent-soft', 'positive', 'time', 'danger', 'info', 'line', 'line-strong'];

	const world: GameState = {
		room: {
			name: 'The Sleepy Dragon Inn',
			description: 'A low room with a fire.',
			exits: [{ direction: 'north' }, { direction: 'east' }, { direction: 'up' }],
			present: [
				{ id: 'b', kind: 'living', name: 'Bertram', properName: true },
				{ id: 'c', kind: 'living', name: 'a cat', properName: false },
				{ id: 't', kind: 'thing', name: 'a wooden sign', properName: false }
			]
		},
		player: {
			name: 'Tester',
			level: 3,
			xp: 240,
			hp: 18,
			maxHp: 30,
			away: false,
			isWizard: false,
			coins: '2 gold, 5 silver',
			inventory: [
				{ id: 'a', name: 'a meat pie', stack: 1, equipped: false, canUse: true, consume: 'food' },
				{ id: 'b', name: 'a rusty sword', stack: 1, equipped: true, canUse: false }
			]
		},
		combat: { opponent: { name: 'a goblin', hp: 4, maxHp: 10 } },
		social: { friendsOnline: [{ name: 'Lily', place: 'Village Square' }], party: { leader: 'Tester', members: ['Tester', 'Lily'] }, reputation: { title: 'a familiar face', score: 4 } },
		map: {
			current: 'Rooms/inn.cs',
			places: [
				{ id: 'Rooms/square.cs', name: 'Village Square', x: 0, y: 0, z: 0 },
				{ id: 'Rooms/inn.cs', name: 'The Sleepy Dragon Inn', x: 1, y: 0, z: 0 },
				{ id: 'Rooms/store.cs', name: 'General Store', x: 0, y: -1, z: 0 }
			]
		}
	};

	const log = new Log();
	log.write('\x1b[1m\x1b[96mA Worn Path\x1b[0m\nA dusty path winds between hills.\n\x1b[32mYou feel better.\x1b[0m \x1b[31mThe goblin hits you.\x1b[0m\n\x1b[90mQuiet grey text.\x1b[0m\n');
	log.echo('look');
	log.postmark('The Sleepy Dragon Inn', 'Evening, clear sky.');
	const entries = log.entries;
	const nothing = () => {};
</script>

<svelte:head><title>Design</title></svelte:head>

{#if import.meta.env.DEV}
	<main>
		<h1>Design</h1>
		<ThemeSelect />

		<h2>Colour tokens</h2>
		<ul class="swatches">
			{#each swatches as name (name)}
				<li><span class={['swatch', `sw-${name}`]}></span> --{name}</li>
			{/each}
		</ul>

		<h2>Type</h2>
		<p class="display">Display: Bricolage Grotesque, for headings</p>
		<p>Interface: Public Sans, for labels and buttons</p>
		<p class="game">Game text: IBM Plex Mono, for what the server sends</p>

		<h2>Buttons</h2>
		<p>
			<button>Default</button>
			<button class="primary">Primary</button>
			<button disabled>Disabled</button>
		</p>

		<h2>Exit list</h2>
		<ExitList exits={world.room?.exits ?? []} disabled={false} go={nothing} />

		<h2>Transcript</h2>
		<div class="frame"><Transcript {entries} /></div>

		<h2>Character panel</h2>
		<div class="frame narrow"><CharacterPanel player={world.player} /></div>

		<h2>Title and menu bar</h2>
		<TitleBar place={world.room?.name ?? ''} />
		<MenuBar menus={[{ label: 'Menu', groups: [{ items: [{ label: 'A choice', run: nothing }] }, { label: 'One of', items: [{ label: 'Chosen', radio: true, checked: true, run: nothing }] }] }]} />

		<h2>Status and pack</h2>
		<div class="frame narrow"><StatusPanel {world} /><Inventory player={world.player} send={nothing} /></div>

		<h2>Places, directions and shortcuts</h2>
		<div class="frame narrow">
			<MiniMap {world} open={nothing} />
			<DirectionPad exits={world.room?.exits ?? []} disabled={false} send={nothing} />
			<QuickActions disabled={false} send={nothing} settings={nothing} />
		</div>

		<h2>Room panel, in a fight</h2>
		<div class="frame narrow"><RoomPanel {world} send={nothing} fill={nothing} /></div>

		<h2>Combat banner</h2>
		<div class="frame narrow"><CombatBanner combat={world.combat} send={nothing} disabled={false} /></div>

		<h2>Map</h2>
		<div class="frame narrow"><MapSheet {world} /></div>

		<h2>Welcome card</h2>
		<WelcomeCard look={nothing} close={nothing} />
	</main>
{/if}

<style>
	main {
		max-width: 48rem;
		margin: 0 auto;
		padding: 1rem;
	}
	.swatches {
		display: grid;
		grid-template-columns: repeat(auto-fill, minmax(10rem, 1fr));
		gap: 0.5rem;
		list-style: none;
		padding: 0;
	}
	.swatch {
		display: inline-block;
		width: 1.5rem;
		height: 1.5rem;
		vertical-align: middle;
		border: 1px solid var(--line-strong);
	}
	.sw-bg { background: var(--bg); }
	.sw-bg-raised { background: var(--bg-raised); }
	.sw-bg-sunken { background: var(--bg-sunken); }
	.sw-ink { background: var(--ink); }
	.sw-ink-muted { background: var(--ink-muted); }
	.sw-ink-faint { background: var(--ink-faint); }
	.sw-accent { background: var(--accent); }
	.sw-accent-soft { background: var(--accent-soft); }
	.sw-positive { background: var(--positive); }
	.sw-time { background: var(--time); }
	.sw-danger { background: var(--danger); }
	.sw-info { background: var(--info); }
	.sw-line { background: var(--line); }
	.sw-line-strong { background: var(--line-strong); }
	.display {
		font-family: var(--font-display);
		font-size: 1.5rem;
	}
	.game {
		font-family: var(--font-game);
	}
	.frame {
		display: flex;
		height: 20rem;
		border: 1px solid var(--line);
		overflow: auto;
	}
	.narrow {
		display: block;
		height: auto;
		max-width: 20rem;
		padding: 1rem;
		background: var(--bg-raised);
	}
</style>
