import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { SceneDesign } from '../src/lib/protocol.ts';
import { inside, shapeOf, wallsOf } from '../src/lib/scene/design.ts';
import { toScreen } from '../src/lib/scene/projection.ts';
import { fadedAlpha, fadeStep, inTheWay, sightPoints } from '../src/lib/scene/sight.ts';

// A room of 5 x 5 with one opening in the middle of its south side, which is towards the camera
const room = (opening: number): SceneDesign => ({
	materials: ['floor_stone', 'wall_stone'],
	floor: Array.from({ length: 5 }, () => [0, 0, 0, 0, 0]),
	walls: [0, 1, 2, 3, 4].map((x) => [x, 5, 0, 1, 1, x === 2 ? opening : 0])
});
const hides = (opening: number, x: number, y: number) => {
	const points = sightPoints(toScreen(x + 0.5, y + 0.5), 300);
	return wallsOf(room(opening)).some((wall) => {
		const shape = shapeOf(wall);
		return inTheWay((at) => inside(at, shape.face) || inside(at, shape.top) || inside(at, shape.end), points);
	});
};

test('a door hides the one who just came in through it, and nobody at the other end of the room', () => {
	assert.equal(hides(1, 2, 4), true);
	assert.equal(hides(1, 2, 0), false);
	assert.equal(hides(1, 0, 4), false);
});

test('a wall that is cut low, with a window or without, hides nobody', () => {
	for (const opening of [0, 2]) for (const x of [0, 2, 4]) assert.equal(hides(opening, x, 4), false);
});

test('fading goes a bit at a time, both ways, and stops at its ends', () => {
	const half = fadeStep(1, true, 100);
	assert.ok(half < 1 && half > fadedAlpha);
	assert.equal(fadeStep(half, true, 1000), fadedAlpha);
	assert.equal(fadeStep(half, false, 1000), 1);
	assert.equal(fadeStep(1, true, Infinity), fadedAlpha);
	assert.equal(fadeStep(fadedAlpha, false, Infinity), 1);
});
