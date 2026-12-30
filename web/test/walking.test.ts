import assert from 'node:assert/strict';
import { test } from 'node:test';
import { askEvery, Walking } from '../src/lib/walking.ts';

test('a tap is one step, a held key goes on until it is let go', (t) => {
	t.mock.timers.enable({ apis: ['setInterval'] });
	const steps: string[] = [];
	const walking = new Walking((way) => steps.push(way));

	assert.equal(walking.press({ key: 'ArrowUp' }, false), true);
	walking.release('ArrowUp');
	t.mock.timers.tick(askEvery * 3);
	assert.deepEqual(steps, ['north']);

	walking.press({ key: 'ArrowLeft' }, false);
	assert.equal(walking.press({ key: 'ArrowLeft', repeat: true }, false), true);
	t.mock.timers.tick(askEvery * 2);
	assert.deepEqual(steps, ['north', 'west', 'west', 'west']);

	// The key pressed last counts, and the one still held takes over after it
	walking.press({ key: 'ArrowDown' }, false);
	walking.release('ArrowDown');
	t.mock.timers.tick(askEvery);
	assert.deepEqual(steps.slice(4), ['south', 'west']);

	// After a stop, as in a new room, a key still held does not go on
	walking.stop();
	walking.press({ key: 'ArrowLeft', repeat: true }, false);
	t.mock.timers.tick(askEvery * 3);
	assert.equal(steps.length, 6);
});

test('the arrows are left alone while they mean something else', () => {
	const walking = new Walking(() => assert.fail('no step'));
	for (const press of [{ key: 'ArrowUp', ctrlKey: true }, { key: 'ArrowLeft', altKey: true }, { key: 'ArrowDown', shiftKey: true }, { key: 'w' }, { key: 'toString' }])
		assert.equal(walking.press(press, false), false, press.key);
	assert.equal(walking.press({ key: 'ArrowUp' }, true), false);
});
