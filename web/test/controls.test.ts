import assert from 'node:assert/strict';
import { test } from 'node:test';
import { isOtherExit, padButtons, shortcutFor } from '../src/lib/controls.ts';

const exits = (...directions: string[]) => directions.map((direction) => ({ direction }));

test('the compass buttons are always there and open only where the room has an exit', () => {
	assert.deepEqual(
		padButtons(exits('south', 'northeast')).map((b) => [b.direction, b.open]),
		[
			['north', false],
			['west', false],
			['east', false],
			['south', true]
		]
	);
});

test('up and down appear only with such an exit', () => {
	assert.deepEqual(
		padButtons(exits('down')).map((b) => b.direction),
		['north', 'west', 'east', 'south', 'down']
	);
});

test('an exit without a button of its own is left to the list', () => {
	assert.equal(isOtherExit('northeast'), true);
	assert.equal(isOtherExit('in'), true);
	assert.equal(isOtherExit('up'), false);
});

test('a letter is a shortcut only while nobody is typing', () => {
	assert.equal(shortcutFor({ key: 'i' }, false), 'inventory');
	assert.equal(shortcutFor({ key: 'S' }, false), 'score');
	assert.equal(shortcutFor({ key: 'h' }, false), 'help');
	assert.equal(shortcutFor({ key: 'i' }, true), null);
});

test('a key held with a modifier, held down or unknown is left alone', () => {
	for (const press of [{ key: 's', ctrlKey: true }, { key: 'h', metaKey: true }, { key: 'i', altKey: true }, { key: 'i', repeat: true }, { key: 'x' }, { key: 'constructor' }])
		assert.equal(shortcutFor(press, false), null, press.key);
});
