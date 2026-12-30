import assert from 'node:assert/strict';
import { test } from 'node:test';
import { glide, liftsOf, type Sign } from '../src/lib/scene/signs.ts';

const sign = (x: number, bottom: number, width = 80, height = 20): Sign => ({ x, bottom, width, height });

test('signs that are clear of each other stay where they are', () => {
	assert.deepEqual(liftsOf([sign(0, 100), sign(100, 100), sign(0, 60)]), [0, 0, 0]);
});

test('no sign lies on another, whatever the crowd', () => {
	const crowds = [
		[sign(0, 100), sign(10, 95)],
		[sign(0, 100), sign(10, 95), sign(-10, 110), sign(20, 90, 300, 40)],
		// The second is lifted into the third's place, and the last goes over them all
		[sign(0, 100), sign(0, 70), sign(5, 98), sign(60, 100, 120)]
	];
	for (const crowd of crowds) {
		const lifts = liftsOf(crowd);
		assert.equal(lifts[0], 0);
		const at = crowd.map((s, i) => ({ ...s, bottom: s.bottom - lifts[i] }));
		at.forEach((a, i) => {
			assert.ok(lifts[i] >= 0);
			for (const b of at.slice(i + 1))
				assert.ok(Math.abs(a.x - b.x) >= (a.width + b.width) / 2 || a.bottom <= b.bottom - b.height || b.bottom <= a.bottom - a.height);
		});
	}
});

test('a sign glides to its place and gets there', () => {
	assert.equal(glide(0, 40, 1000), 40);
	assert.ok(glide(0, 40, 16) > 0 && glide(0, 40, 16) < 40);
	assert.equal(glide(39.8, 40, 1), 40);
});
