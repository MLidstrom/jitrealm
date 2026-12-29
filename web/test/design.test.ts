import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { SceneDesign } from '../src/lib/protocol.ts';
import { cornersOf, cutBehind, EAST, footprintOf, fringeAlpha, fringesOf, inside, loadLibrary, mountOf, shapeOf, SOUTH, viewOf, WEST, NORTH, tallWall, variant, wallsOf, exitBy } from '../src/lib/scene/design.ts';
import { pickOpening } from '../src/lib/scene/pick.ts';
import { drawOrder } from '../src/lib/scene/order.ts';
import { lowWall } from '../src/lib/scene/walls.ts';

// Two cells side by side, a wall around them and a door between them
const design: SceneDesign = {
	materials: ['floor_stone', 'wall_stone', 'wall_brick'],
	floor: [[0, 0, -1]],
	walls: [
		[0, 0, 0, 1, 1, 0],
		[0, 1, 0, 1, 1, 2],
		[1, 0, 1, 2, 1, 1]
	]
};

test('a wall that would hide floor behind it is cut low', () => {
	const [north, south, between] = wallsOf(design);
	assert.equal(north.low, false);
	assert.equal(south.low, true);
	assert.equal(between.low, true);
	assert.deepEqual([between.side, between.material, between.opening], ['w', 'wall_brick', 'door']);
});

test('a wall is built of one material and its face can be covered with another', () => {
	const [bare] = wallsOf(design);
	assert.deepEqual([bare.material, bare.cover], ['wall_stone', 'wall_stone']);
	const [covered] = wallsOf({ ...design, walls: [[0, 0, 0, 2, 1, 0, 1]] });
	assert.deepEqual([covered.material, covered.cover], ['wall_stone', 'wall_brick']);
});

test('a door takes the place of a low wall at full height, a window is cut down like a wall', () => {
	const [, south, between] = wallsOf(design);
	const door = shapeOf(between);
	assert.equal(door.height, tallWall);
	assert.equal(door.face[0].y - door.face[3].y, tallWall * 128);
	const window = shapeOf(south);
	assert.equal(window.height, lowWall);
});

test('the face of a wall runs from left to right and can be clicked', () => {
	for (const wall of wallsOf(design)) {
		const [left, right, topRight, topLeft] = shapeOf(wall).face;
		assert.ok(left.x < right.x);
		const middle = { x: (left.x + topRight.x) / 2, y: (left.y + topRight.y) / 2 };
		assert.ok(inside(middle, [left, right, topRight, topLeft]));
	}
	assert.equal(tallWall, 3);
});

test('a wall reaches out only where the row ends', () => {
	const [north, south] = wallsOf(design);
	assert.ok(north.from < 0 && north.to > 1);
	const [first, second] = wallsOf({ ...design, walls: [[0, 0, 0, 1, 1, 0], [1, 0, 0, 1, 1, 0]] });
	assert.deepEqual([first.to, second.from], [1, 0]);
	assert.ok(south.to > 1);
});

test('a thing on a wall can face four ways, each on its own edge', () => {
	const at = [SOUTH, WEST, NORTH, EAST].map((facing) => mountOf(0, 0, facing));
	assert.equal(new Set(at.map((p) => `${p.x},${p.y}`)).size, 4);
});

test('the four ways a thing faces give four pictures', () => {
	const frame = { image: {} as ImageBitmap, x: 0, y: 0, w: 1, h: 1 };
	const picture = { ...frame, back: { ...frame, x: 1 }, base: 0, mirrored: false };
	const seen = [SOUTH, WEST, NORTH, EAST].map((f) => viewOf(picture, f)).map((v) => `${v.frame.x}${v.flip ? 'f' : ''}`);
	assert.deepEqual(seen, ['0', '1f', '1', '0f']);
});

test('a rug turns with its corners', () => {
	const [south, west] = [cornersOf(0, 0, 2, 3, SOUTH), cornersOf(0, 0, 2, 3, WEST)];
	assert.deepEqual(west[0], south[1]);
});

test('a wall on an edge is behind what stands in front of it and before what is behind it', () => {
	const wall = { name: 'wall', ...footprintOf(wallsOf(design)[1]) };
	const front = { name: 'front', x: 0, y: 1, w: 1, d: 1 };
	const back = { name: 'back', x: 0, y: 0, w: 1, d: 1 };
	assert.deepEqual(drawOrder([front, wall, back]).map((i) => i.name), ['back', 'wall', 'front']);
});

test('the variant of a place is always one of them', () => {
	for (let x = 0; x < 33; x++)
		for (let y = 0; y < 33; y++) {
			const v = variant(x, y, 16);
			assert.ok(v >= 0 && v < 16 && Number.isInteger(v));
		}
});

test('a door leads out when an exit is on one of its two cells', () => {
	const [north, window, between] = wallsOf(design);
	const doors = [{ x: 1, y: 0, exit: 'east' }];
	assert.equal(exitBy(between, doors)?.exit, 'east');
	assert.equal(exitBy(north, doors), undefined);
	assert.deepEqual(pickOpening(between, doors)?.through, doors[0]);
	assert.deepEqual(pickOpening(window, doors), { name: 'window', target: 'window', reachable: false });
	assert.equal(pickOpening(north, doors), null);
});

test('only the pictures a room needs are fetched, and the others are let go of', async (t) => {
	const files: Record<string, unknown> = {
		'materials.json': { materials: { floor_stone: { color: '#000000', atlas: 'floor_stone', frames: ['f'] }, floor_sand: { color: '#000000', atlas: 'floor_sand', frames: ['f'] } } },
		'objects.json': { objects: { chair: { image: 'objects/chair.png', frame: { x: 0, y: 0, w: 1, h: 1 } }, bed: { image: 'objects/bed.png', frame: { x: 0, y: 0, w: 1, h: 1 } } } },
		'floor_stone.json': { frames: { f: { frame: { x: 0, y: 0, w: 1, h: 1 } } }, meta: { image: 'floor_stone.png' } }
	};
	const asked: string[] = [];
	const closed: string[] = [];
	t.mock.method(globalThis, 'fetch', async (url: string) => {
		const name = url.replace('/assets/materials/', '');
		asked.push(name);
		return { ok: true, json: async () => files[name], blob: async () => name };
	});
	Object.assign(globalThis, { createImageBitmap: async (name: string) => ({ name, close: () => closed.push(name) }) });

	const library = await loadLibrary();
	const room = { materials: ['floor_stone'], objects: ['chair'] };
	assert.equal(library.object('chair'), null);
	await library.load(room);
	assert.deepEqual(asked.sort(), ['floor_stone.json', 'floor_stone.png', 'materials.json', 'objects.json', 'objects/chair.png']);
	assert.equal(library.frames('floor_stone').length, 1);
	assert.ok(library.object('chair'));
	assert.equal(library.load(room), null);

	assert.equal(library.keep([{ materials: [], objects: ['chair'] }]).length, 1);
	assert.deepEqual(library.frames('floor_stone'), []);
	assert.ok(library.object('chair'));
	library.close();
	assert.deepEqual(closed, ['objects/chair.png']);
	delete (globalThis as { createImageBitmap?: unknown }).createImageBitmap;
});

test('a ground runs in over a lower one beside it, but not through a wall or onto a floor indoors', () => {
	const ground: SceneDesign = { materials: ['floor_cobble', 'floor_grass', 'floor_stone'], floor: [[0, 1, 2]], walls: [] };
	const same = (id: string) => id;
	assert.deepEqual(fringesOf(ground, same), [{ x: 0, y: 0, side: 1, material: 'floor_grass' }]);
	assert.deepEqual(fringesOf({ ...ground, walls: [[1, 0, 1, 1, 1, 0]] }, same), []);
});

test('the edge of a ground is whole at its side, gone further in and goes on in the next cell', () => {
	assert.equal(fringeAlpha(60, 0, 0, 128), 1);
	assert.equal(fringeAlpha(60, 64, 0, 128), 0);
	assert.ok(Math.abs(fringeAlpha(0, 24, 0, 128) - fringeAlpha(127, 24, 0, 128)) < 0.15);
});

test('a thing on a wall that is cut down has nothing to hang on', () => {
	const wall = { x: 1, y: 2, side: 'n' as const, low: true, opening: null, from: 0, to: 1, material: 'm', cover: 'm', near: 'm', far: 'm' };
	// The wall on the south of the cell (1, 1) is behind what faces north there
	assert.equal(cutBehind([wall], 1, 1, NORTH), true);
	assert.equal(cutBehind([wall], 1, 2, SOUTH), true);
	assert.equal(cutBehind([wall], 1, 1, SOUTH), false);
	assert.equal(cutBehind([{ ...wall, low: false }], 1, 1, NORTH), false);
});
