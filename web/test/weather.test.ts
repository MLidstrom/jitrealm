import assert from 'node:assert/strict';
import test from 'node:test';
import { fogBanks, rainDrops } from '../src/lib/scene/weather.ts';

test('rain stays within the view, falls with time and is capped', () => {
	const now = rainDrops(1, 800, 400);
	assert.equal(now.length, 80);
	assert.equal(rainDrops(1, 4000, 3000).length, 120);
	assert.ok(now.every((d) => d.x >= 0 && d.x < 800 && d.y >= 0 && d.y < 400));
	assert.notDeepEqual(rainDrops(1.05, 800, 400), now);
});

test('fog drifts in a few banks that never leave the view far behind', () => {
	for (const time of [0, 100, 10_000]) {
		const banks = fogBanks(time, 800, 400);
		assert.equal(banks.length, 5);
		assert.ok(banks.every((b) => b.x >= -b.rx && b.x <= 800 + b.rx && b.y > 0 && b.y < 400));
	}
});
