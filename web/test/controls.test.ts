import assert from 'node:assert/strict';
import { test } from 'node:test';
import { isOtherExit, menuMove, padButtons, shortcutFor, turnFor } from '../src/lib/controls.ts';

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

test('Q and E turn, by the same rules as the shortcuts', () => {
	assert.deepEqual([turnFor({ key: 'q' }, false), turnFor({ key: 'E' }, false), turnFor({ key: 'i' }, false)], ['left', 'right', null]);
	assert.deepEqual([turnFor({ key: 'q' }, true), turnFor({ key: 'e', ctrlKey: true }, false), turnFor({ key: 'e', repeat: true }, false)], [null, null, null]);
});

test('a key held with a modifier, held down or unknown is left alone', () => {
	for (const press of [{ key: 's', ctrlKey: true }, { key: 'h', metaKey: true }, { key: 'i', altKey: true }, { key: 'i', repeat: true }, { key: 'x' }, { key: 'constructor' }])
		assert.equal(shortcutFor(press, false), null, press.key);
});

test('the arrows go round a menu, along the way it lies', () => {
	assert.equal(menuMove('ArrowRight', 3, 4, true), 0);
	assert.equal(menuMove('ArrowLeft', 0, 4, true), 3);
	assert.equal(menuMove('ArrowDown', 0, 4, true), null);
	assert.equal(menuMove('ArrowDown', 1, 4, false), 2);
	assert.equal(menuMove('ArrowUp', 0, 4, false), 3);
	assert.equal(menuMove('Home', 2, 4, false), 0);
	assert.equal(menuMove('End', 0, 4, false), 3);
	assert.equal(menuMove('ArrowDown', 0, 0, false), null);
});
