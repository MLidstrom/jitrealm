import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { SceneDesign } from '../src/lib/protocol.ts';
import { cornersOf, EAST, footprintOf, inside, mountOf, shapeOf, SOUTH, viewOf, WEST, NORTH, tallWall, variant, wallsOf, exitBy } from '../src/lib/scene/design.ts';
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
	assert.equal(tallWall, 2);
});

test('a wall reaches out only where the row ends', () => {
	const [north, south] = wallsOf(design);
	assert.ok(north.from < 0 && north.to > 1);
	const [first, second] = wallsOf({ ...design, walls: [[0, 0, 0, 1, 1, 0], [1, 0, 0, 1, 1, 0]] });
	assert.deepEqual([first.to, second.from], [1, 0]);
	assert.ok(south.to > 1);
});

test('a thing hangs on the wall of its cell, if there is one', () => {
	assert.ok(mountOf(design, 0, 0, SOUTH));
	assert.equal(mountOf({ ...design, walls: [] }, 0, 0, SOUTH), null);
	// Facing east it takes the west wall, facing south the north one
	const corner: SceneDesign = { ...design, walls: [[0, 0, 0, 1, 1, 0], [0, 0, 1, 1, 1, 0]] };
	assert.notDeepEqual(mountOf(corner, 0, 0, EAST), mountOf(corner, 0, 0, SOUTH));
});

test('the four ways a thing faces give four pictures', () => {
	const frame = { image: {} as HTMLImageElement, x: 0, y: 0, w: 1, h: 1 };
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
