<script lang="ts">
	import { onMount } from 'svelte';
	import SceneView from '#lib/components/SceneView.svelte';
	import type { Scene, ScenePlaced } from '#lib/protocol.ts';
	import { readBook, type Book } from '#lib/scene/figures.ts';
	import { cellBefore } from '#lib/scene/seating.ts';

	// One person in four copies, each on its way along one side of a square, so that every direction is seen
	const size = 8;
	const span = Array.from({ length: size }, (_, i) => i);
	const corners = [[2, 2], [5, 2], [5, 5], [2, 5]];
	const walls = span.flatMap((i) => [
		[i, 0, 0, 1, 1, i === 4 ? 1 : 0],
		[0, i, 1, 1, 1, 0]
	]);

	let book = $state.raw<Book | null>(null);
	let floor = $state('floor_cobble');
	let body = $state('woman_normal');
	let skin = $state('tan');
	let face = $state('1');
	let hair = $state('braid');
	let hairDye = $state('auburn');
	let beard = $state('');
	// The kinds of garment, with the part chosen and its two colours
	const wear = $state([
		{ kind: 'bottom', part: 'skirt', main: 'blue', trim: 'linen' },
		{ kind: 'feet', part: 'boots', main: 'leather', trim: 'linen' },
		{ kind: 'top', part: 'shirt', main: 'linen', trim: 'linen' },
		{ kind: 'belt', part: '', main: 'linen', trim: 'linen' },
		{ kind: 'scarf', part: '', main: 'red', trim: 'linen' },
		{ kind: 'glasses', part: '', main: 'linen', trim: 'linen' },
		{ kind: 'apron', part: '', main: 'leather', trim: 'linen' },
		{ kind: 'cloak', part: '', main: 'green', trim: 'linen' },
		{ kind: 'visor', part: '', main: 'green', trim: 'linen' },
		{ kind: 'hat', part: '', main: 'straw', trim: 'leather' }
	]);
	let turn = $state(0);
	let walking = $state(true);
	let sitting = $state(false);
	let bench = $state(false);
	let ground = $state(false);
	/** Those who sit get up and sit down again, in turn with the walk */
	let upAndDown = $state(false);
	/** How far down they are held, from 0 to 2 (seating.ts) */
	let down = $state(2);
	/** Quarter turns that those who sit are turned from the way of the seat */
	let turned = $state(0);
	let pace = $state(75);
	let dark = $state(0);
	let failed = $state(false);
	/** Others to show in place of the four copies: ?looks=<look>|<look> */
	let others = $state.raw<string[]>([]);

	const look = $derived(
		[body, `skin=${skin}`, `face=${face}`, `hair=${hair || 'none'}/${hairDye}`, ...(beard ? [`beard=${beard}`] : []), ...wear.filter((w) => w.part).map((w) => `${w.kind}=${w.part}/${w.main}/${w.trim}`)].join(';')
	);
	const scene = $derived<Scene>({
		room: 'Figures',
		width: size,
		height: size,
		tiles: [
			{ name: floor, kind: 'floor', sprite: floor, height: 0, walkable: true },
			{ name: 'chair', kind: 'object', sprite: 'chair', height: 1, walkable: false, seat: true },
			{ name: 'bench', kind: 'object', sprite: 'bench', height: 1, walkable: false, seat: true }
		],
		cells: span.map(() => span.map(() => 0)),
		design: { materials: [floor, 'wall_wood'], floor: span.map(() => span.map(() => 0)), walls },
		// Four chairs, one facing each way, or two to a bench
		things: !sitting || ground ? [] : bench ? [[2, 2, 2, 2, 1, 0], [2, 5, 4, 1, 2, 3]] : corners.map(([x, y], i): ScenePlaced => [1, x, y, 1, 1, i]),
		flat: [],
		doors: [{ x: 4, y: 0, exit: 'north' }],
		lights: [],
		outdoors: true,
		ambient: 1,
		you: '0',
		entities: corners.map((_, i) => {
			const [cx, cy] = sitting ? (bench && !ground ? [[2, 2], [3, 2], [5, 4], [5, 5]][i] : corners[i]) : corners[(i + turn) % 4];
			const facing = ((bench && !ground ? (i < 2 ? 0 : 3) : i) + turned) % 4;
			const seated = sitting && !(upAndDown && turn % 2);
			const { x, y } = sitting && !seated && !ground ? cellBefore({ x: cx, y: cy }, facing) : { x: cx, y: cy };
			return { id: `${i}`, kind: 'player', name: `Copy ${i + 1}`, sprite: 'player', look: others.length ? others[i % others.length] : look, x, y, posture: seated ? 'sitting' : undefined, onGround: (seated && ground) || undefined, facing: seated ? facing : undefined };
		})
	});

	const partsOf = (kind: string) => Object.entries(book?.parts ?? {}).filter(([, p]) => p.kind === kind).map(([id]) => id);

	onMount(() => {
		others = new URLSearchParams(location.search).get('looks')?.split('|') ?? [];
		readBook().then(
			(read) => (book = read),
			() => (failed = true)
		);
		const clock = setInterval(() => {
			if (walking || upAndDown) turn++;
		}, 1600);
		return () => clearInterval(clock);
	});
</script>

<svelte:head><title>Figures</title></svelte:head>

{#snippet options(values: string[])}
	{#each values as value (value)}<option>{value}</option>{/each}
{/snippet}

<main>
	<h1>Figures</h1>
	<div class="stage">
		<SceneView {scene} tune={{ dark, pace, down: down < 2 ? down : undefined }} walk={() => {}} sit={() => {}} turn={() => {}} send={() => {}} fill={() => {}} />
	</div>
	{#if failed}<p>The list of parts cannot be read.</p>{/if}
	{#if book}
		<div class="choices">
			<label>Body <select bind:value={body}>{@render options(Object.keys(book.bodies))}</select></label>
			<label>Skin <select bind:value={skin}>{@render options(Object.keys(book.dyes.skin))}</select></label>
			<label>Face <select bind:value={face}>{@render options(['1', '2', '3', '4'])}</select></label>
			<label>Hair <select bind:value={hair}><option value="">none</option>{@render options(partsOf('hair'))}</select></label>
			<label>Hair colour <select bind:value={hairDye}>{@render options(Object.keys(book.dyes.hair))}</select></label>
			<label>Beard <select bind:value={beard}><option value="">none</option>{@render options(partsOf('beard'))}</select></label>
			{#each wear as w (w.kind)}
				<fieldset>
					<legend>{w.kind}</legend>
					<select aria-label={w.kind} bind:value={w.part}><option value="">none</option>{@render options(partsOf(w.kind))}</select>
					<select aria-label="{w.kind} colour" bind:value={w.main}>{@render options(Object.keys(book.dyes.cloth))}</select>
					<select aria-label="{w.kind} second colour" bind:value={w.trim}>{@render options(Object.keys(book.dyes.cloth))}</select>
				</fieldset>
			{/each}
			<label>Floor <select bind:value={floor}>{@render options(['floor_cobble', 'floor_wood', 'floor_grass'])}</select></label>
			<label>Darkness <input type="range" min="0" max="0.95" step="0.05" bind:value={dark} /></label>
			<label><input type="checkbox" bind:checked={walking} /> Walk</label>
			<label><input type="checkbox" bind:checked={sitting} /> Sit</label>
			<label><input type="checkbox" bind:checked={bench} /> On benches</label>
			<label><input type="checkbox" bind:checked={ground} /> On the ground</label>
			<label><input type="checkbox" bind:checked={upAndDown} /> Up and down</label>
			<label>How far down <input type="range" min="0" max="2" step="0.25" bind:value={down} /></label>
			<label>Turned <select bind:value={turned}>{#each [0, 1, 2, 3] as n (n)}<option value={n}>{n}</option>{/each}</select></label>
			<label>Milliseconds per frame <input type="range" min="50" max="140" step="5" bind:value={pace} /> <output>{pace}</output></label>
		</div>
	{/if}
	<p>Look: <code>{look}</code></p>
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
	.choices {
		display: flex;
		flex-wrap: wrap;
		gap: 0.75rem;
		margin-top: 1rem;
	}
	label {
		display: flex;
		gap: 0.5rem;
		align-items: center;
	}
	fieldset {
		display: flex;
		gap: 0.25rem;
	}
	code {
		overflow-wrap: anywhere;
	}
</style>
