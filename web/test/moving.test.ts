import assert from 'node:assert/strict';
import { test } from 'node:test';
import { advance, stepMs, type Mover } from '../src/lib/scene/moving.ts';

/** Walks east, a cell each time one is told of it, and gives how far it came in each frame of the screen */
function walk(told: number[], frame = 16) {
	const m: Mover = { x: 0, y: 0, to: { x: 0, y: 0 }, speed: 0 };
	const trail: { x: number; y: number }[] = [];
	const way: number[] = [];
	let cells = 0;
	for (let now = 0; now < told.at(-1)! + 1000; now += frame) {
		while (told.length > cells && told[cells] <= now) trail.push({ x: ++cells, y: 0 });
		way.push(advance(m, frame, () => trail.shift(), trail.length));
	}
	return { m, way, moving: way.slice(way.findIndex((w) => w > 0), way.findLastIndex((w) => w > 0) + 1) };
}

test('steps that come unevenly become an even walk without a stop', () => {
	// As the server sends them: on the beat, up to a turn of its loop late
	const late = [0, 60, 10, 45, 0, 62, 30, 5, 60, 0, 50];
	const { m, moving } = walk(late.map((l, i) => i * stepMs + l));
	assert.deepEqual([m.x, m.speed], [11, 0]);
	const even = moving.slice(14, -1);
	assert.ok(Math.min(...even) > 0.95 * (16 / stepMs), `${Math.min(...even)}`);
	assert.ok(Math.max(...even) < 1.1 * (16 / stepMs), `${Math.max(...even)}`);
});

test('one sets off gently, and ends on the cell, a tenth of a second behind', () => {
	const { m, moving } = walk([0]);
	assert.ok(moving[0] < 0.2 * (16 / stepMs));
	assert.deepEqual(m.to, { x: 1, y: 0 });
	assert.equal(m.x, 1);
	assert.ok(moving.length * 16 >= stepMs + 80 && moving.length * 16 <= stepMs + 130, `${moving.length * 16}`);
});

test('one who is far behind catches up', () => {
	const all = Array.from({ length: 7 }, () => 0);
	assert.ok(walk(all).moving.length * 16 < 6 * stepMs);
});

test('a long frame goes through a corner, not past it', () => {
	const m: Mover = { x: 0, y: 0, to: { x: 1, y: 0 }, speed: 1 };
	const trail = [{ x: 1, y: 1 }];
	const way = advance(m, stepMs * 1.5, () => trail.shift(), 1);
	assert.ok(way >= 1.5 && way < 2);
	assert.equal(m.x, 1);
	assert.ok(Math.abs(m.y - (way - 1)) < 1e-9);
});
