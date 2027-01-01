import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { Scene } from '../src/lib/protocol.ts';
import { burning, darkness, falloff, flicker, phaseOf, sceneResolution } from '../src/lib/scene/lighting.ts';
import { drawOrder } from '../src/lib/scene/order.ts';
import { pickEntity, pickGround, pickTile, sceneTargets } from '../src/lib/scene/pick.ts';
import { roomBounds, toCell, toScreen } from '../src/lib/scene/projection.ts';
import { lowWall, wallHeight } from '../src/lib/scene/walls.ts';

test('a click on the middle of a floor cell gives that cell', () => {
	for (const [x, y] of [[0, 0], [3, 7], [9, 1]]) {
		const middle = toScreen(x + 0.5, y + 0.5);
		assert.deepEqual(toCell(middle.x, middle.y), { x, y });
	}
	assert.deepEqual(toScreen(1, 0), { x: 128, y: 64 });
	assert.equal(toScreen(0, 0, 1).y, -128);
	assert.equal(roomBounds(10, 10).width, 2560);
});

test('what stands behind is drawn first, also beside something long', () => {
	const at = (name: string, x: number, y: number, w = 1, d = 1) => ({ name, x, y, w, d });
	const names = (items: { name: string }[]) => items.map((i) => i.name);
	assert.deepEqual(names(drawOrder([at('near', 2, 2), at('far', 1, 1)])), ['far', 'near']);
	// A long table and someone just south of its west end: the table is behind
	const order = names(drawOrder([at('guest', 1, 3), at('table', 1, 2, 4, 1)]));
	assert.deepEqual(order, ['table', 'guest']);
	// And someone north of its east end is behind the table
	assert.deepEqual(names(drawOrder([at('table', 1, 2, 4, 1), at('guest', 4, 1)])), ['guest', 'table']);
});

test('the walls nearest the camera are low', () => {
	assert.equal(wallHeight(0, 4, 10, 10, 2), 2);
	assert.equal(wallHeight(4, 0, 10, 10, 2), 2);
	assert.equal(wallHeight(9, 4, 10, 10, 2), lowWall);
	assert.equal(wallHeight(4, 9, 10, 10, 2), lowWall);
});

test('a flame stays within five percent or so, and each has its own beat', () => {
	for (let t = 0; t < 20; t += 0.05) assert.ok(Math.abs(flicker(t, 0, 0.05) - 1) <= 0.048001);
	assert.equal(flicker(3, 1, 0), 1);
	assert.notEqual(flicker(3, phaseOf(1), 0.05), flicker(3, phaseOf(2), 0.05));
});

test('indoors is dim by day, outdoors only at night', () => {
	assert.equal(darkness(true, 1), 0);
	assert.ok(darkness(true, 0.25) > 0.6);
	assert.equal(darkness(false, 1), 0.55);
});

test('a clicked thing is looked at by the name the command line takes', () => {
	const cat = { id: 'c', kind: 'living' as const, name: 'a cat', sprite: 'living', x: 1, y: 1 };
	assert.deepEqual(pickEntity(cat, 'me-id'), { name: 'a cat', target: 'cat', reachable: false, person: true });
	assert.equal(pickEntity({ ...cat, id: 'me-id', kind: 'player' }, 'me-id').target, 'me');
	// One can talk and give to others, not to oneself or a thing; attack only what the server allows
	assert.deepEqual(pickEntity({ ...cat, kind: 'living', attackable: true }, 'me-id'), { name: 'a cat', target: 'cat', reachable: false, person: true, attackable: true });
	assert.equal(pickEntity({ ...cat, id: 'me-id', kind: 'player' }, 'me-id').person, undefined);
	const torch = { name: 'torch_wall', kind: 'object' as const, sprite: 'torch_wall', height: 2, walkable: false };
	assert.equal(pickTile(torch).target, 'torch');
	assert.equal(pickTile({ ...torch, name: 'lantern_post' }).target, 'lantern post');
});

test('the keyboard finds people, things, furniture once, doors and oneself', () => {
	const tile = (name: string) => ({ name, kind: 'object' as const, sprite: name, height: 1, walkable: false });
	const entity = (id: string, kind: 'player' | 'living' | 'thing', name: string) => ({ id, kind, name, sprite: name, x: 1, y: 1 });
	const targets = sceneTargets({
		room: 'Inn', width: 5, height: 5, tiles: [tile('chair'), tile('torch_wall')], cells: [],
		things: [[0, 1, 1, 1, 1, 0], [0, 2, 1, 1, 1, 0], [1, 0, 0, 1, 1, 0]], flat: [],
		doors: [{ x: 2, y: 0, exit: 'north' }], lights: [], outdoors: false, ambient: 1,
		you: 'me', entities: [entity('me', 'player', 'Ann'), entity('c', 'thing', 'coin'), entity('t', 'living', 'Tom')]
	});
	assert.deepEqual(targets.map((t) => t.target), ['Tom', 'coin', 'chair', 'torch', 'north', 'me']);
	assert.equal(targets[4].exit, 'north');
	assert.equal(targets[0].person, true);
});

test('a light thins out all the way and ends without an edge', () => {
	assert.equal(falloff(0), 1);
	assert.equal(falloff(1), 0);
	for (let i = 1; i <= 20; i++) assert.ok(falloff(i / 20) < falloff((i - 1) / 20));
	assert.ok(falloff(0.95) < 0.01);
});

test('only the nearest lights burn, and a weak device draws fewer pixels', () => {
	const lights = Array.from({ length: 12 }, (_, x) => ({ x, y: 0 }));
	assert.deepEqual([...burning(lights, { x: 11, y: 0 }, 3)].sort((a, b) => a - b), [9, 10, 11]);
	assert.equal(burning(lights, { x: 0, y: 0 }).size, 8);
	assert.equal(sceneResolution(3, 8, 8), 2);
	assert.equal(sceneResolution(1.5), 1.5);
	assert.equal(sceneResolution(3, 2, 8), 1);
	assert.equal(sceneResolution(3, 8, 2), 1);
});

test('the bare ground can be walked to and sat on, but not where one cannot walk', () => {
	const tiles = [true, false].map((walkable) => ({ name: 'floor', kind: 'floor', sprite: 'floor', height: 0, walkable }));
	const scene = { tiles, cells: [[0, 1]] } as unknown as Scene;
	assert.deepEqual(pickGround(scene, 0, 0), { name: '', target: '', reachable: true, ground: true });
	assert.deepEqual(pickGround(scene, 0, 0, 'north')!.through, { x: 0, y: 0, exit: 'north' });
	assert.equal(pickGround(scene, 1, 0), null);
	assert.equal(pickGround(scene, 0, 5), null);
});
