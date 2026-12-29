// Run with: npm test (Node's own test runner; no packages needed)
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { parseAnsi } from '../src/lib/ansi.ts';
import { complete, target, type Command } from '../src/lib/completion.ts';
import { closeAction, retryDelay, type Scene, type SceneEntity } from '../src/lib/protocol.ts';
import { addBubble, applySceneUpdate } from '../src/lib/scene.ts';
import { Transcript, maxEntries } from '../src/lib/transcript.ts';

test('colour codes become classes and reset ends them', () => {
	const { spans } = parseAnsi('\x1b[1m\x1b[96mA Worn Path\x1b[0m here \x1b[38;5;8mgrey\x1b[m');

	assert.deepEqual(spans, [
		{ text: 'A Worn Path', classes: 'ansi-bold ansi-fg-cyan' },
		{ text: ' here ', classes: '' },
		{ text: 'grey', classes: 'ansi-fg-gray' }
	]);
});

test('other escapes and control characters are dropped, markup stays text', () => {
	const { spans } = parseAnsi('\x1b[2J\x1b[3;1Ha\x07b <img onerror=x> åäö\x1b7');

	assert.equal(spans.map((s) => s.text).join(''), 'ab <img onerror=x> åäö');
});

test('a colour carries over to the next line', () => {
	const first = parseAnsi('\x1b[31mred');

	assert.equal(parseAnsi('still', first.style).spans[0].classes, 'ansi-fg-red');
});

test('pieces of text are joined into lines', () => {
	const transcript = new Transcript();
	transcript.write('Enter new ');
	transcript.write('password: ');
	assert.equal(transcript.entries.length, 0);

	transcript.echo('look');
	transcript.write('one\ntwo\n');

	assert.deepEqual(
		transcript.entries.map((e) => (e.kind === 'postmark' ? e.room : e.text)),
		['Enter new password: ', 'look', 'one', 'two']
	);
});

test('a question without a line end can be shown while it waits', () => {
	const transcript = new Transcript();
	transcript.write('Current \x1b[1mpassword: ');

	assert.equal(transcript.pending.map((s) => s.text).join(''), 'Current password: ');

	transcript.endLine();
	assert.deepEqual(transcript.pending, []);
	assert.equal(transcript.entries.length, 1);
});

test('a room mark goes before the line that names the room', () => {
	const transcript = new Transcript();
	transcript.write('You leave north.\n\x1b[1mA Quiet Meadow\x1b[0m\nSoft grass.\n');

	transcript.postmark('A Quiet Meadow', null);
	transcript.postmark('Elsewhere', 'Rain.');

	assert.deepEqual(
		transcript.entries.map((e) => e.kind),
		['line', 'postmark', 'line', 'line', 'postmark']
	);
});

test('the transcript keeps a limited number of entries', () => {
	const transcript = new Transcript();
	transcript.write('line\n'.repeat(maxEntries + 50));

	assert.equal(transcript.entries.length, maxEntries);
});

test('what a closed connection leads to', () => {
	assert.equal(closeAction(1006), 'retry');
	assert.equal(closeAction(1001), 'retry');
	assert.equal(closeAction(4001), 'signedOut');
	assert.equal(closeAction(4003), 'elsewhere');
	assert.equal(closeAction(1000), 'ended');
	assert.equal(closeAction(1008), 'ended');
});

test('the wait between attempts doubles up to fifteen seconds', () => {
	assert.equal(retryDelay(0, 0.5), 500);
	assert.equal(retryDelay(3, 0.5), 4000);
	assert.equal(retryDelay(20, 0.5), 15000);
});

const command = (name: string, aliases: string[] = []): Command => ({ name, aliases, usage: name, description: `do ${name}`, wizardOnly: false });
const commands = [command('look', ['l']), command('list'), command('go'), command('drop')];
const world = {
	room: {
		name: 'Meadow',
		description: '',
		exits: [{ direction: 'north' }, { direction: 'northeast' }],
		present: [{ id: '1', kind: 'living' as const, name: 'a cat', properName: false }]
	}
};

test('commands are completed from their first letters', () => {
	assert.deepEqual(
		complete('l', commands, world).map((c) => c.line),
		['list ', 'look ']
	);
	assert.deepEqual(complete('', commands, world), []);
});

test('what follows a command comes from the room', () => {
	assert.deepEqual(
		complete('go no', commands, world).map((c) => c.line),
		['go north', 'go northeast']
	);
	assert.deepEqual(complete('l c', commands, world)[0].line, 'l cat');
	assert.deepEqual(complete('look cat', commands, world), []);
	assert.deepEqual(complete('say c', commands, world), []);
});

test('a target is named without its article', () => {
	assert.equal(target('an old sword'), 'old sword');
	assert.equal(target('Tom'), 'Tom');
});

import { layout, lines } from '../src/lib/map.ts';

test('map: draws the current level, north up, and lists rooms without coordinates apart', () => {
	const result = layout(
		[
			{ id: 'a', name: 'A', x: 0, y: 0, z: 0 },
			{ id: 'b', name: 'B', x: 0, y: 1, z: 0 },
			{ id: 'c', name: 'C', x: 0, y: 0, z: 1 },
			{ id: 'd', name: 'D' }
		],
		'a'
	);
	assert.equal(result.placed.length, 2);
	const b = result.placed.find((p) => p.place.id === 'b')!;
	const a = result.placed.find((p) => p.place.id === 'a')!;
	assert.ok(b.y < a.y);
	assert.deepEqual(result.loose.map((p) => p.id), ['d']);
	assert.equal(layout([], '').placed.length, 0);
});

test('map: a line is drawn only when both rooms are on the drawn level', () => {
	const { placed } = layout(
		[
			{ id: 'a', name: 'A', x: 0, y: 0, z: 0 },
			{ id: 'b', name: 'B', x: 0, y: 1, z: 0 },
			{ id: 'c', name: 'C', x: 0, y: 0, z: 1 }
		],
		'a'
	);
	const drawn = lines(placed, [['a', 'b'], ['a', 'c'], ['b', 'unknown']]);
	assert.deepEqual(drawn.map((l) => [l.from.place.id, l.to.place.id]), [['a', 'b']]);
});

const figure = (id: string, x: number): SceneEntity => ({ id, kind: 'living', name: id, sprite: 'living', x, y: 0 });

test('a scene update moves, changes, adds and removes figures', () => {
	const scene = { ambient: 1, sky: 'day', entities: [figure('a', 0), figure('b', 1), figure('c', 2)] } as unknown as Scene;

	const next = applySceneUpdate(scene, {
		left: ['b'],
		moved: [{ id: 'a', x: 3, y: 4, facing: 2 }],
		changed: [{ ...figure('c', 2), posture: 'sitting' }],
		entered: [figure('d', 5)],
		ambient: 0.25
	});

	assert.deepEqual(next?.entities.map((e) => [e.id, e.x, e.y, e.posture]), [
		['a', 3, 4, undefined],
		['c', 2, 0, 'sitting'],
		['d', 5, 0, undefined]
	]);
	assert.deepEqual(next?.entities.map((e) => e.facing), [2, undefined, undefined]);
	assert.equal(next?.ambient, 0.25);
	assert.equal(next?.sky, 'day');
	assert.equal(applySceneUpdate(null, { left: ['a'] }), null);
});

test('a speaker has one bubble and old ones go', () => {
	let bubbles = addBubble([], { actorId: 'a', text: 'one', at: 0 });
	bubbles = addBubble(bubbles, { actorId: 'b', text: 'two', at: 1000 });
	bubbles = addBubble(bubbles, { actorId: 'a', text: 'three', at: 6500 });

	assert.deepEqual(bubbles.map((b) => b.text), ['two', 'three']);
});
