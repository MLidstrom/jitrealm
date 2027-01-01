import assert from 'node:assert/strict';
import { existsSync, readFileSync } from 'node:fs';
import { test } from 'node:test';
import type { Scene } from '../src/lib/protocol.ts';
import { maxLooks, needsOf, personArt } from '../src/lib/scene/design.ts';
import { compose, filesOf, layersOf, parseLook, ramp, type Book, type Pixels } from '../src/lib/scene/figures.ts';

const assets = new URL('../static/assets/figures/', import.meta.url);
const book = JSON.parse(readFileSync(new URL('figures.json', assets), 'utf8')) as Book;
const braid = 'woman_normal;skin=tan;face=2;hair=braid/auburn;top=tunic/red/linen;bottom=skirt/grey;feet=boots/leather';
const layers = (text: string) => layersOf(parseLook(text)!, book)!;
const parts = (text: string) => filesOf(layers(text));

test('a look is read into its parts', () => {
	assert.deepEqual(parseLook(braid), {
		body: 'woman_normal',
		skin: 'tan',
		face: '2',
		hair: { part: 'braid', dye: 'auburn' },
		wear: [
			{ part: 'tunic', main: 'red', trim: 'linen' },
			{ part: 'skirt', main: 'grey', trim: undefined },
			{ part: 'boots', main: 'leather', trim: undefined }
		]
	});
});

test('a broken look loses only what is broken', () => {
	for (const text of ['', ';skin=tan', '../secret;skin=tan', 'Woman']) assert.equal(parseLook(text), null, text);
	assert.deepEqual(parseLook('man_normal;;skin;=x;hair=;top=../x/red;feet=boots/a=b;bottom=skirt/red')!.wear, [{ part: 'skirt', main: 'red', trim: undefined }]);
	assert.equal(layersOf(parseLook('giant')!, book), null);
	assert.equal(layersOf(parseLook('constructor')!, book), null);
	// Parts and colours that are not in the book
	assert.deepEqual(parts('man_normal;skin=toString;face=9;hair=constructor/blue;top=toga/red'), ['body_man_normal.webp', 'face_man_1.webp']);
});

test('clothes go in the order of the book, whatever order they are named in', () => {
	const slots = (text: string) => layers(text).front.map((l) => `${l.row.slot}:${l.part.kind}`);
	const one = slots('man_normal;top=tunic/red;bottom=trousers/blue;feet=boots/leather;waist=belt');
	assert.deepEqual(one, slots('man_normal;waist=belt;feet=boots/leather;bottom=trousers/blue;top=tunic/red'));
	assert.ok(one.indexOf('leg_near:body') < one.indexOf('leg_near:bottom') && one.indexOf('leg_near:bottom') < one.indexOf('leg_near:feet'));
	assert.ok(one.indexOf('hips:bottom') < one.indexOf('hips:top') && one.indexOf('torso:top') < one.indexOf('belt:belt'));
});

test('hair goes flat under a hat', () => {
	const when = (text: string) => new Set(layers(text).front.flatMap((l) => l.row.when ?? []));
	assert.deepEqual([...when('man_normal;hair=short/brown')], ['bare']);
	assert.deepEqual([...when('man_normal;hair=short/brown;head=straw_hat/straw/red')], ['hat']);
});

test('every picture in the book is there, and every slot has its place', () => {
	for (const [name, part] of Object.entries(book.parts)) {
		assert.ok(book.kinds.includes(part.kind), name);
		for (const { slot, cloth, keys } of part.rows) {
			assert.ok(book.order.front.includes(slot) || book.order.back.includes(slot), `${name} ${slot}`);
			for (const body of Object.values(book.bodies)) assert.ok(!cloth || body.cloth[cloth], `${name} ${cloth}`);
			assert.equal(keys?.[0] ?? 0, 0, `${name} ${slot} is drawn standing`);
		}
		if (part.on === 'body') assert.deepEqual(Object.keys(part.files!), Object.keys(book.bodies), name);
		for (const file of part.file ? [part.file] : Object.values(part.files!)) assert.ok(existsSync(new URL(file, assets)), file);
	}
	// The renderer writes the name over a figure before the book is read, so it has the measures too
	const { foot, ...frame } = personArt;
	assert.deepEqual(frame, book.frame);
	for (const body of Object.values(book.bodies)) for (const view of ['front', 'back'] as const) assert.equal(body.origin[view][0][1], frame.h - foot);
});

test('grey turns into the dark, the middle and the light of a dye', () => {
	const table = ramp(['#102030', '#405060', '#a0b0c0']);
	const at = (grey: number) => [...table.slice(grey * 3, grey * 3 + 3)].map(Math.round);
	assert.deepEqual([at(38), at(140), at(232)], [[16, 32, 48], [64, 80, 96], [160, 176, 192]]);
	assert.ok(at(255)[0] > 160 && at(0)[0] < 16);
});

const body = { up: 1, sh: 20, hl: 10, cloth: {} };
const point = (at: [number, number]) => ({ front: at, back: at });

test('parts that move together are laid on each other, dyed and ringed in, and each piece has its place in the sheet', () => {
	const dye = { x: ['#000000', '#c80000', '#ffffff'] };
	const small: Book = {
		frame: { w: 8, h: 8 },
		head: { w: 4, h: 4, x: 1, y: 1 },
		poses: book.poses,
		order: { front: ['torso', 'head'], back: ['torso', 'head'] },
		kinds: ['body', 'belly', 'face'],
		bodies: { b: { ...body, sex: 'm', head: point([3, 2]), origin: { front: Array(4).fill([4, 8]), back: Array(4).fill([4, 8]) } } },
		parts: {
			body: { kind: 'body', on: 'body', files: { b: 'body' }, rows: [{ slot: 'torso', dye: 'skin', box: [3, 4, 2, 2], at: 0 }] },
			face_m_1: { kind: 'face', on: 'head', file: 'face', rows: [{ slot: 'head', dye: null, box: [1, 1, 1, 1], at: 0 }] },
			button: { kind: 'belly', on: 'body', files: { b: 'button' }, rows: [{ slot: 'torso', dye: null, box: [4, 5, 1, 1], at: 0 }] }
		},
		dyes: { skin: dye, hair: dye, cloth: { linen: dye.x } }
	};
	const solid = (width: number, height: number, color: number[]): Pixels => ({ width, data: new Uint8ClampedArray(Array.from({ length: width * height }, () => color).flat()) });
	const look = parseLook('b;belly=button')!;
	const doll = compose(look, layersOf(look, small)!, small, new Map([['body', solid(4, 2, [140, 140, 140, 255])], ['face', solid(2, 1, [0, 0, 250, 255])], ['button', solid(2, 1, [0, 250, 0, 255])]]));
	assert.deepEqual(doll.pieces.front.map((p) => p.how), ['torso', 'head']);
	const [torso, head] = doll.pieces.front.map((p) => p.drawings[0]);
	/** The colour at a place seen from the point between the feet, in the piece or in its outline */
	const at = (d: typeof torso, which: 'at' | 'line', x: number, y: number) => {
		const i = ((d[which][1] + y - d.box[1]) * doll.width + d[which][0] + x - d.box[0]) * 4;
		return [...doll.data.slice(i, i + 4)];
	};
	assert.deepEqual(at(torso, 'at', -1, -4), [200, 0, 0, 255]);
	assert.deepEqual(at(torso, 'at', 0, -3), [0, 250, 0, 255]);
	assert.deepEqual(at(head, 'at', -1, -6), [0, 0, 250, 255]);
	assert.equal(at(torso, 'at', -2, -4)[3], 0);
	assert.equal(at(torso, 'line', -2, -4)[3], 255);
	assert.ok(at(torso, 'line', -2, -4)[0] < 30);
	assert.equal(at(torso, 'line', -4, -4)[3], 0);
	// No two pictures in the same place
	const boxes = [...doll.pieces.front, ...doll.pieces.back].flatMap((p) => p.drawings).flatMap((d) => [d.at, d.line].map(([x, y]) => [x, y, x + d.box[2], y + d.box[3]]));
	boxes.forEach((a, i) => boxes.slice(i + 1).forEach((b) => assert.ok(a[2] <= b[0] || b[2] <= a[0] || a[3] <= b[1] || b[3] <= a[1])));
});

test('every kind of piece has its place in whole pixels, also where a pose lies between two', () => {
	// All of it painted: what is checked is where it goes
	const look = parseLook('woman_slim;hair=braid/grey;bottom=skirt/brown;feet=boots/leather;top=shirt/grey;belt=key_belt;cloak=cloak/green;apron=apron/leather')!;
	const own = layersOf(look, book)!;
	const files = new Map(filesOf(own).map((name) => [name, { width: 2000, data: new Uint8ClampedArray(2000 * 900 * 4).fill(255) }]));
	const doll = compose(look, own, book, files);
	const pieces = [...doll.pieces.front, ...doll.pieces.back];
	assert.deepEqual([...new Set(pieces.map((p) => p.how))].sort(), ['arm', 'belt', 'cloth', 'foot', 'head', 'leg', 'torso']);
	for (const d of pieces.flatMap((p) => p.drawings)) for (const n of [...d.at, ...d.line, d.box[2], d.box[3]]) assert.ok(Number.isInteger(n));
	assert.deepEqual(pieces.find((p) => p.cloth.includes('skirt'))!.drawings.map((d) => d.key), [0, 1, 2, 3]);
});

test('a room asks for each look once, its own player first, and for no more than there is space for', () => {
	const entities = Array.from({ length: 60 }, (_, i) => ({ id: `${i}`, sprite: 'player', look: `man_normal;face=${i >> 1}` }));
	const { looks, figures } = needsOf({ things: [], flat: [], tiles: [], entities, you: '59' } as unknown as Scene);
	assert.equal(needsOf({ things: [], flat: [], tiles: [], entities: entities.slice(0, 4), you: '3' } as unknown as Scene).looks!.length, 2);
	assert.deepEqual(looks!.slice(0, 2), ['man_normal;face=29', 'man_normal;face=0']);
	assert.equal(looks!.length, Math.min(30, maxLooks));
	assert.deepEqual(figures, []);
});
