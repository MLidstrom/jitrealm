<script lang="ts">
	import SceneView from '#lib/components/SceneView.svelte';
	import type { Scene, SceneTile, Weather } from '#lib/protocol.ts';

	// A room written by hand, so that the scene can be tried without a server
	const tile = (name: string, kind: SceneTile['kind'], height: number): SceneTile => ({ name, kind, sprite: name, height, walkable: height === 0 });
	const tiles = [
		tile('floor_wood', 'floor', 0),
		tile('wall_wood', 'wall', 2),
		tile('table', 'object', 1),
		{ ...tile('chair', 'object', 1), seat: true },
		tile('bar', 'object', 1),
		tile('fireplace', 'object', 2),
		tile('torch_wall', 'object', 2),
		tile('rug', 'object', 0)
	];
	const size = 15;
	const hex = (color: number) => '#' + color.toString(16);
	const span = Array.from({ length: size }, (_, i) => i);
	// Walls on the four outer edges, [x, y, side 0 north 1 west, near, far, opening], with a door to the north
	const walls = span.flatMap((i) => [
		[i, 0, 0, 1, 1, i === 7 ? 1 : 0],
		[i, size, 0, 1, 1, 0],
		[0, i, 1, 1, 1, 0],
		[size, i, 1, 1, 1, 0]
	]);
	const room: Scene = {
		room: 'Sample room',
		width: size,
		height: size,
		tiles,
		cells: span.map(() => span.map(() => 0)),
		design: { materials: ['floor_wood', 'wall_wood'], floor: span.map(() => span.map(() => 0)), walls },
		things: [
			[2, 3, 2, 2, 1, 0],
			[3, 4, 3, 1, 1, 0],
			[4, 5, 7, 4, 1, 0],
			[5, 0, 4, 1, 1, 3],
			[6, 0, 0, 1, 1, 0]
		],
		flat: [[7, 2, 3, 3, 3, 0]],
		doors: [{ x: 7, y: 0, exit: 'north' }],
		lights: [
			{ x: 0, y: 4, color: hex(0xff9a3c), radius: 6.5, flicker: 0.05 },
			{ x: 0, y: 0, color: hex(0xffb060), radius: 5.25, flicker: 0.05 }
		],
		outdoors: false,
		ambient: 1,
		you: 'you',
		entities: [
			{ id: 'you', kind: 'player', name: 'You', sprite: 'player', look: 'woman_normal;skin=fair;face=1;hair=loose/auburn;top=shirt/linen;bottom=skirt/blue;feet=boots/leather', x: 5, y: 5 },
			{ id: 'keeper', kind: 'living', name: 'Innkeeper', sprite: 'living', look: 'man_normal;skin=tan;face=2;hair=short/brown;beard=full_beard;top=tunic/green/linen;bottom=trousers/brown;feet=boots/leather', x: 7, y: 6 },
			{ id: 'rat', kind: 'living', name: 'a rat', sprite: 'living', x: 10, y: 10, attackable: true },
			{ id: 'menu', kind: 'thing', name: 'menu', sprite: 'thing', x: 3, y: 8 }
		]
	};

	let scene = $state.raw(room);
	let dark = $state(0.55);
	let radius = $state(1);
	let flicker = $state(1);
	let last = $state('');
	let command = $state('');

	function click({ x, y, exit }: { x: number; y: number; exit?: string }) {
		last = exit ? `${x}, ${y}, ${exit}` : `${x}, ${y}`;
		scene = { ...scene, entities: scene.entities.map((e) => (e.id === 'you' ? { ...e, x, y } : e)) };
	}
</script>

<svelte:head><title>Scene sample</title></svelte:head>

<main>
	<h1>Scene sample</h1>
	<div class="stage">
		<SceneView {scene} tune={{ dark, radius, flicker }} walk={click} sit={(x, y) => (command = `sit ${x}, ${y}`)} turn={(way) => (command = `turn ${way}`)} send={(line) => (command = line)} fill={(text) => (command = text)} bubbles={[]} />
	</div>
	<label>Darkness <input type="range" min="0" max="0.95" step="0.05" bind:value={dark} /></label>
	<label>Light radius <input type="range" min="0.5" max="2" step="0.1" bind:value={radius} /></label>
	<label>Flicker <input type="range" min="0" max="3" step="0.25" bind:value={flicker} /></label>
	<label>Weather <select value={scene.weather ?? 'clear'} onchange={(e) => (scene = { ...scene, weather: e.currentTarget.value as Weather })}>
		<option>clear</option>
		<option>rain</option>
		<option>fog</option>
	</select></label>
	<p>Clicked cell: <output>{last}</output></p>
	<p>Command: <code>{command}</code></p>
</main>

<style>
	main {
		padding: 1rem;
		max-width: 60rem;
		margin: 0 auto;
	}
	.stage {
		height: 32rem;
		border: 1px solid var(--line-strong);
	}
	label {
		display: flex;
		gap: 0.5rem;
		align-items: center;
	}
</style>
