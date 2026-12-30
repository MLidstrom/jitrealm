import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import { choose, dye, readLook, writeLook } from '../src/lib/appearance.ts';
import { en } from '../src/lib/i18n/en.ts';
import { sv } from '../src/lib/i18n/sv.ts';
import type { AppearancePart } from '../src/lib/protocol.ts';

const parts: AppearancePart[] = [
	{ key: 'body', options: [{ name: 'man_normal', colours: 0 }, { name: 'woman_normal', colours: 0 }], colours: [] },
	{ key: 'hair', options: [{ name: 'none', colours: 1 }, { name: 'braid', colours: 1 }], colours: ['brown', 'auburn'] },
	{ key: 'top', options: [{ name: 'shirt', colours: 1 }, { name: 'tunic', colours: 2 }], colours: ['green', 'blue', 'linen'] }
];
const line = 'man_normal;hair=none/brown;top=tunic/blue/linen';

test('a look is written as it was read', () => {
	assert.equal(writeLook(readLook(line), parts), line);
});

test('colours stay with a new choice, and one that is new follows the first', () => {
	const shirt = choose(readLook(line), parts[2], 'shirt');
	assert.deepEqual(shirt.top, ['shirt', 'blue']);
	assert.deepEqual(choose(shirt, parts[2], 'tunic').top, ['tunic', 'blue', 'blue']);
	assert.deepEqual(dye(readLook(line), 'top', 1, 'green').top, ['tunic', 'blue', 'green']);
	assert.deepEqual(choose(readLook(line), parts[0], 'woman_normal').body, ['woman_normal']);
});

test('everything that can be chosen has its words in both languages', () => {
	const looks = JSON.parse(readFileSync(new URL('../../World/data/looks.json', import.meta.url), 'utf8'));
	const choices: Record<string, string[]> = {
		body: Object.keys(looks.bodies),
		skin: Object.keys(looks.skin),
		face: Object.keys(looks.faces),
		hair: Object.keys(looks.hair),
		beard: Object.keys(looks.beards),
		glasses: Object.keys(looks.glasses)
	};
	for (const slot of ['top', 'bottom', 'feet']) choices[slot] = Object.keys(looks.clothes).filter((name) => looks.clothes[name].slot === slot);

	for (const { appearance } of [en, sv]) {
		for (const [key, names] of Object.entries(choices)) {
			assert.ok(appearance.parts[key], key);
			for (const name of names) assert.ok(appearance.options[key][name], `${key} ${name}`);
		}
		for (const colour of [...Object.keys(looks.hairColours), ...Object.keys(looks.colours)]) assert.ok(appearance.colours[colour], colour);
	}
});
