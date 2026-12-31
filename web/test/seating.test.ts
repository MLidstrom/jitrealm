import assert from 'node:assert/strict';
import { test } from 'node:test';
import { cellBefore, groundPoseOf, hipsAt, lowering, poseOf, sitting } from '../src/lib/scene/seating.ts';

const seat = { x: 3, y: 2 };

/** Every stop on the way, a frame of the screen at a time */
const film = (from: number, staying: boolean) => {
	const all = [from];
	while (all.length < 200 && all.at(-1) !== (staying ? 2 : 0)) all.push(sitting(all.at(-1)!, staying, 16));
	return all;
};
const poses = (all: number[]) => all.map(poseOf).filter((p, i, list) => p !== list[i - 1]);

test('one sits down through every picture, and gets up through the same', () => {
	assert.deepEqual(poses(film(0, true)), ['stands', 0, 1, 'sits']);
	assert.deepEqual(poses(film(2, false)), ['sits', 1, 0, 'stands']);
	// Seen, but not waited for
	for (const all of [film(0, true), film(2, false)]) assert.ok(all.length * 16 > 300 && all.length * 16 < 700, `${all.length}`);
});

test('changing one\'s mind half way down goes back from there', () => {
	const half = sitting(1, true, 150);
	assert.ok(half > 1.4 && half < 1.6);
	assert.ok(sitting(half, false, 16) < half);
	assert.equal(sitting(half, false, 5000), 0);
	assert.equal(sitting(0, true, 5000), 2);
	assert.equal(sitting(2, true, 16), 2);
});

test('one starts on the cell before the seat, ends on it, and never jumps', () => {
	for (let facing = 0; facing < 4; facing++) {
		assert.deepEqual(hipsAt(seat, facing, 0), cellBefore(seat, facing));
		assert.deepEqual(hipsAt(seat, facing, 2), seat);
		const way = film(0, true).map((down) => hipsAt(seat, facing, down));
		for (let i = 1; i < way.length; i++) assert.ok(Math.hypot(way[i].x - way[i - 1].x, way[i].y - way[i - 1].y) < 0.08);
	}
	assert.deepEqual([0, 1, 2, 3].map((facing) => cellBefore(seat, facing)), [{ x: 3, y: 3 }, { x: 2, y: 2 }, { x: 3, y: 1 }, { x: 4, y: 2 }]);
});

test('one sits down on the ground through every picture, and gets up through the same', () => {
	const way = (from: number, staying: boolean) => {
		const all = [from];
		while (all.length < 200 && all.at(-1) !== Number(staying)) all.push(lowering(all.at(-1)!, staying, 16));
		return all;
	};
	const seen = (all: number[]) => all.map(groundPoseOf).filter((p, i, list) => p !== list[i - 1]);
	assert.deepEqual(seen(way(0, true)), ['stands', 0, 1, 2]);
	assert.deepEqual(seen(way(1, false)), [2, 1, 0, 'stands']);
	for (const all of [way(0, true), way(1, false)]) assert.ok(all.length * 16 > 300 && all.length * 16 < 700, `${all.length * 16} ms`);
	// Changing one's mind half way
	assert.ok(lowering(0.5, false, 100) < 0.5);
});
