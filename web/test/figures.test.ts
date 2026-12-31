import assert from 'node:assert/strict';
import { existsSync, readFileSync } from 'node:fs';
import { test } from 'node:test';
import type { Scene } from '../src/lib/protocol.ts';
import { maxLooks, needsOf, personArt } from '../src/lib/scene/design.ts';
import { compose, composedFrames, filesOf, frameAt, loweringAt, onGroundAt, sittingAt, layersOf, parseLook, ramp, type Book, type Pixels } from '../src/lib/scene/figures.ts';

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
		for (const { slot } of part.rows) assert.ok(book.order.front.includes(slot) || book.order.back.includes(slot), `${name} ${slot}`);
		if (part.on === 'body') assert.deepEqual(Object.keys(part.files!), Object.keys(book.bodies), name);
		for (const file of part.file ? [part.file] : Object.values(part.files!)) assert.ok(existsSync(new URL(file, assets)), file);
	}
	for (const body of Object.values(book.bodies)) assert.equal(body.head.length, composedFrames);
	// The renderer places a figure before the book is read, so it has the measures too
	assert.deepEqual(personArt, book.frame);
});

test('grey turns into the dark, the middle and the light of a dye', () => {
	const table = ramp(['#102030', '#405060', '#a0b0c0']);
	const at = (grey: number) => [...table.slice(grey * 3, grey * 3 + 3)].map(Math.round);
	assert.deepEqual([at(38), at(140), at(232)], [[16, 32, 48], [64, 80, 96], [160, 176, 192]]);
	assert.ok(at(255)[0] > 160 && at(0)[0] < 16);
});

test('parts are laid on each other, dyed, moved with the head and ringed in', () => {
	const dye = { x: ['#000000', '#c80000', '#ffffff'] };
	const small: Book = {
		frame: { w: 8, h: 8, foot: 0, seat: [4, 4], lowering: { front: [], back: [] }, ground: { front: [], back: [] } },
		head: { w: 4, h: 4, x: 1, y: 1 },
		order: { front: ['torso', 'head'], back: ['torso', 'head'] },
		kinds: ['body', 'face'],
		bodies: { b: { sex: 'm', head: Array.from({ length: composedFrames }, (_, k) => [k === 1 ? 5 : 3, 2] as [number, number]) } },
		parts: {
			body: { kind: 'body', on: 'body', files: { b: 'body' }, wide: 2, rows: [{ slot: 'torso', dye: 'skin', box: [3, 4, 2, 2], at: 0 }] },
			face_m_1: { kind: 'face', on: 'head', file: 'face', wide: 1, rows: [{ slot: 'head', dye: null, box: [1, 1, 1, 1], at: 0 }] }
		},
		dyes: { skin: dye, hair: dye, cloth: { linen: dye.x } }
	};
	const solid = (width: number, height: number, color: number[]): Pixels => ({ width, data: new Uint8ClampedArray(Array.from({ length: width * height }, () => color).flat()) });
	const look = parseLook('b')!;
	const out = compose(look, layersOf(look, small)!, small, new Map([['body', solid(2 * composedFrames, 2, [140, 140, 140, 255])], ['face', solid(2, 1, [0, 0, 250, 255])]]));
	const at = (x: number, y: number) => [...out.slice((y * 8 * composedFrames + x) * 4, (y * 8 * composedFrames + x) * 4 + 4)];
	assert.deepEqual(at(3, 4), [200, 0, 0, 255]);
	assert.deepEqual(at(3, 2), [0, 0, 250, 255]);
	assert.deepEqual(at(8 + 5, 2), [0, 0, 250, 255]);
	assert.equal(at(8 + 3, 2)[3], Math.trunc(0.3 * 255 + 0.5));
	assert.equal(at(2, 4)[3], 255);
	assert.ok(at(2, 4)[0] < 30);
	assert.equal(at(7, 7)[3], 0);
});

test('the frames: standing, walking and sitting, from the front and from behind', () => {
	assert.deepEqual([frameAt(false, null), frameAt(false, 3), frameAt(true, null), frameAt(true, 0)], [0, 4, 5, 6]);
	assert.deepEqual([sittingAt(false), sittingAt(true)], [10, 11]);
	assert.deepEqual([loweringAt(false, 0), loweringAt(false, 1), loweringAt(true, 0), loweringAt(true, 1)], [12, 13, 14, 15]);
	assert.deepEqual([onGroundAt(false, 0), onGroundAt(false, 2), onGroundAt(true, 0), onGroundAt(true, 2)], [16, 18, 19, 21]);
});

test('a room asks for each look once, its own player first, and for no more than there is space for', () => {
	const entities = Array.from({ length: 60 }, (_, i) => ({ id: `${i}`, sprite: 'player', look: `man_normal;face=${i >> 1}` }));
	const { looks, figures } = needsOf({ things: [], flat: [], tiles: [], entities, you: '59' } as unknown as Scene);
	assert.equal(needsOf({ things: [], flat: [], tiles: [], entities: entities.slice(0, 4), you: '3' } as unknown as Scene).looks!.length, 2);
	assert.deepEqual(looks!.slice(0, 2), ['man_normal;face=29', 'man_normal;face=0']);
	assert.equal(looks!.length, Math.min(30, maxLooks));
	assert.deepEqual(figures, []);
});
