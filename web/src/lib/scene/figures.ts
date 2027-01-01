// People put together from parts. A look is a line of text from the server, such as
//   woman_normal;skin=tan;face=2;hair=braid/auburn;top=tunic/red/linen;bottom=skirt/grey;feet=boots/leather
// The parts are drawn by tools/art/figures/build.py, which also writes the list of them, the book.
// What to lay where is worked out here without a browser; only figureMaker needs one. How it bends is in skeleton.ts.

import { drawingFor, joints, reachOf, rigOf, roomFor, type Body, type Drawing, type Piece, type Poses, type Rig, type View } from './skeleton.ts';

/** Dark, middle and light, as #rrggbb */
export type Dye = string[];

interface Row {
	slot: string;
	/** What colours it; null keeps the colours it is drawn in */
	dye: 'skin' | 'hair' | 'main' | 'trim' | 'linen' | null;
	/** Hair is drawn once more without its top, to go under a hat */
	when?: 'bare' | 'hat';
	/** The poses it is drawn in, if there are more than standing */
	keys?: number[];
	/** The shape it hangs in, if it is loose cloth */
	cloth?: string;
	/** Where in a frame it belongs: x, y, width and height */
	box: [number, number, number, number];
	/** Where in the file the row starts. In it are the front and the back for each pose, side by side */
	at: number;
}

export interface Part {
	kind: string;
	/** A part of the body has a file for each body; one of the head has one file */
	on: 'body' | 'head';
	file?: string;
	files?: Record<string, string>;
	rows: Row[];
}

export interface Book {
	frame: { w: number; h: number };
	/** The canvas of a head, and where the middle of the head is on it */
	head: { w: number; h: number; x: number; y: number };
	poses: Poses;
	/** The slots of each view, from the back to the front */
	order: Record<View, string[]>;
	/** In one slot, what is worn over what */
	kinds: string[];
	/** `head` is where on the canvas the head is, `origin` where the point between the feet is, for each pose */
	bodies: Record<string, Body & { sex: string; head: Record<View, [number, number]>; origin: Record<View, [number, number][]> }>;
	parts: Record<string, Part>;
	dyes: { skin: Record<string, Dye>; hair: Record<string, Dye>; cloth: Record<string, Dye> };
}

export interface Look {
	body: string;
	skin?: string;
	face?: string;
	/** The part may be one that does not exist, such as none, for a bald head with coloured brows */
	hair?: { part: string; dye?: string };
	beard?: string;
	wear: { part: string; main?: string; trim?: string }[];
}

const name = /^[a-z0-9_]+$/;

/** Reads a look. What is not understood is left out; without a body there is no look. */
export function parseLook(text: string): Look | null {
	const [body, ...rest] = text.split(';');
	if (!name.test(body)) return null;
	const look: Look = { body, wear: [] };
	for (const piece of rest) {
		const [key, value, more] = piece.split('=');
		const [part, main, trim] = value?.split('/') ?? [];
		if (more !== undefined || !name.test(key) || ![part, main ?? 'x', trim ?? 'x'].every((v) => name.test(v ?? ''))) continue;
		if (key === 'skin' || key === 'face' || key === 'beard') look[key] = part;
		else if (key === 'hair') look.hair = { part, dye: main };
		else look.wear.push({ part, main, trim });
	}
	return look;
}

const own = <T>(from: Record<string, T>, key: string | undefined): T | undefined => (key !== undefined && Object.hasOwn(from, key) ? from[key] : undefined);

export interface Layer {
	file: string;
	part: Part;
	row: Row;
	dye: Dye | null;
}

/** What is laid on what, in each view. A part or a colour that is not in the book is left out or plain; an unknown body gives null. */
export function layersOf(look: Look, book: Book): Record<View, Layer[]> | null {
	const body = own(book.bodies, look.body);
	if (!body) return null;
	const { skin, hair, cloth } = book.dyes;
	const face = `face_${body.sex}_${look.face}`;
	const worn: { part?: string; main?: string; trim?: string }[] = [
		{ part: 'body' },
		{ part: own(book.parts, face) ? face : `face_${body.sex}_1` },
		{ part: look.hair?.part },
		{ part: look.beard },
		...look.wear
	];
	const parts = worn.flatMap((w) => {
		const part = own(book.parts, w.part);
		return part ? [{ ...w, part }] : [];
	});
	const hat = parts.some(({ part }) => part.kind === 'hat') ? 'hat' : 'bare';
	const layers = parts.flatMap(({ part, main, trim }) => {
		const file = part.on === 'head' ? part.file : own(part.files ?? {}, look.body);
		if (!file) return [];
		const dyes = {
			skin: own(skin, look.skin) ?? Object.values(skin)[0],
			hair: own(hair, look.hair?.dye) ?? Object.values(hair)[0],
			main: own(cloth, main) ?? cloth.linen,
			trim: own(cloth, trim) ?? cloth.linen,
			linen: cloth.linen
		};
		return part.rows.filter((row) => !row.when || row.when === hat).map((row): Layer => ({ file, part, row, dye: row.dye && dyes[row.dye] }));
	});
	const seen = (order: string[]) =>
		layers
			.filter((l) => order.includes(l.row.slot))
			.sort((a, b) => order.indexOf(a.row.slot) - order.indexOf(b.row.slot) || book.kinds.indexOf(a.part.kind) - book.kinds.indexOf(b.part.kind));
	return { front: seen(book.order.front), back: seen(book.order.back) };
}

export const filesOf = (layers: Record<View, Layer[]>): string[] => [...new Set([...layers.front, ...layers.back].map((l) => l.file))];

const channels = (color: string) => [1, 3, 5].map((i) => Number.parseInt(color.slice(i, i + 2), 16));
const ink = [15, 10, 9];

/** The colour that each grey turns into, three numbers for each of the 256. The same as in contact.py. */
export function ramp(dye: Dye): Float32Array {
	const [dark, mid, light] = dye.map(channels);
	const stops: [number, number[]][] = [
		[0, ink.map((c) => c * 0.6)],
		[14, ink],
		[38, dark],
		[140, mid],
		[232, light],
		[255, light.map((c) => c + (255 - c) * 0.4)]
	];
	const table = new Float32Array(256 * 3);
	for (let grey = 0, i = 0; grey < 256; grey++) {
		if (grey > stops[i + 1][0]) i++;
		const [from, a] = stops[i];
		const [to, b] = stops[i + 1];
		for (let c = 0; c < 3; c++) table[grey * 3 + c] = a[c] + ((b[c] - a[c]) * (grey - from)) / (to - from);
	}
	return table;
}

export interface Pixels {
	data: Uint8ClampedArray;
	width: number;
}

// The dark line round a figure: how strongly a pixel marks those near it
const reach = [[0, 0, 1], [1, 0, 1], [-1, 0, 1], [0, 1, 1], [0, -1, 1], [1, 1, 0.75], [1, -1, 0.75], [-1, 1, 0.75], [-1, -1, 0.75], [2, 0, 0.3], [-2, 0, 0.3], [0, 2, 0.3], [0, -2, 0.3]];
const outline = [19, 11.5, 10];

// What moves together, by slot. All else is on the trunk
const places: Record<string, [Piece['how'], (0 | 1)?]> = {
	foot_far: ['foot', 1], leg_far: ['leg', 1], foot_near: ['foot', 0], leg_near: ['leg', 0], arm_far: ['arm', 1], arm_near: ['arm', 0],
	hips: ['cloth'], apron: ['cloth'], cape: ['cloth'], belt: ['belt']
};

interface Laid extends Pick<Piece, 'how' | 'side'> {
	slot: string;
	layers: Layer[];
}

/** The layers of a view put together to pieces: what moves together and lies next to each other. */
export function piecesOf(layers: Layer[]): Laid[] {
	const pieces: Laid[] = [];
	for (const layer of layers) {
		const { slot } = layer.row;
		const [how, side = 0] = layer.part.on === 'head' ? (['head'] as const) : (places[slot] ?? ['torso']);
		const last = pieces.at(-1);
		if (last && last.how === how && last.side === side && (last.slot === slot || !places[slot])) last.layers.push(layer);
		else pieces.push({ how, side, slot, layers: [layer] });
	}
	return pieces;
}

/** One piece as it is painted, with the line that goes round the whole figure drawn round it alone. */
interface Painted {
	x: number;
	y: number;
	w: number;
	h: number;
	colours: Uint8ClampedArray;
	/** How solid the line is */
	line: Uint8ClampedArray;
}

function paint(layers: Layer[], key: number, back: boolean, body: Book['bodies'][string], book: Book, files: Map<string, Pixels>, ramps: Map<Dye, Float32Array>): Painted | null {
	const view = back ? 'back' : 'front';
	const boxes = layers.map(({ part, row }) => (part.on === 'head' ? [row.box[0] + body.head[view][0] - book.head.x, row.box[1] + body.head[view][1] - book.head.y] : row.box));
	const edge = 3;
	const left = Math.min(...boxes.map(([x]) => x)) - edge;
	const top = Math.min(...boxes.map(([, y]) => y)) - edge;
	const w = Math.max(...boxes.map(([x], i) => x + layers[i].row.box[2])) + edge - left;
	const h = Math.max(...boxes.map(([, y], i) => y + layers[i].row.box[3])) + edge - top;
	const sum = new Float32Array(w * h * 4); // colours times how solid they are
	layers.forEach(({ file, row, dye }, i) => {
		const from = files.get(file);
		const column = (row.keys ?? [0]).indexOf(key);
		if (!from || column < 0) return;
		if (dye && !ramps.has(dye)) ramps.set(dye, ramp(dye));
		const table = dye && ramps.get(dye);
		const { data } = from;
		const colours = table ?? data;
		const [, , bw, bh] = row.box;
		for (let py = 0; py < bh; py++) {
			let s = ((row.at + py) * from.width + (column * 2 + Number(back)) * bw) * 4;
			let d = ((boxes[i][1] - top + py) * w + boxes[i][0] - left) * 4;
			for (let px = 0; px < bw; px++, s += 4, d += 4) {
				const solid = data[s + 3] / 255;
				if (!solid) continue;
				const rest = 1 - solid;
				// Written out: this runs a hundred thousand times for a figure
				const at = table ? data[s] * 3 : s;
				sum[d] = colours[at] * solid + sum[d] * rest;
				sum[d + 1] = colours[at + 1] * solid + sum[d + 1] * rest;
				sum[d + 2] = colours[at + 2] * solid + sum[d + 2] * rest;
				sum[d + 3] = solid + sum[d + 3] * rest;
			}
		}
	});

	// The soft shadow outside the piece goes, and the place for a line round it is worked out
	const cut = new Float32Array(w * h);
	const line = new Float32Array(w * h);
	let [x0, y0, x1, y1] = [w, h, -1, -1];
	for (let i = 0; i < cut.length; i++) {
		const solid = Math.min(1, sum[i * 4 + 3] * 3.2 - 2.2);
		if (solid <= 0) continue;
		cut[i] = solid;
		const [px, py] = [i % w, Math.floor(i / w)];
		[x0, y0, x1, y1] = [Math.min(x0, px), Math.min(y0, py), Math.max(x1, px), Math.max(y1, py)];
		for (const [dx, dy, strength] of reach) {
			const at = i + dy * w + dx;
			if (px + dx >= 0 && px + dx < w && at >= 0 && at < line.length && line[at] < strength * solid) line[at] = strength * solid;
		}
	}
	if (x1 < 0) return null;
	[x0, y0, x1, y1] = [Math.max(0, x0 - edge), Math.max(0, y0 - edge), Math.min(w, x1 + 1 + edge), Math.min(h, y1 + 1 + edge)];
	const out = { x: left + x0, y: top + y0, w: x1 - x0, h: y1 - y0 };
	const colours = new Uint8ClampedArray(out.w * out.h * 4);
	const round = new Uint8ClampedArray(out.w * out.h);
	for (let y = 0; y < out.h; y++)
		for (let x = 0; x < out.w; x++) {
			const [from, to] = [(y + y0) * w + x + x0, y * out.w + x];
			round[to] = line[from] * 255;
			if (!cut[from]) continue;
			for (let c = 0; c < 3; c++) colours[to * 4 + c] = sum[from * 4 + c] / sum[from * 4 + 3];
			colours[to * 4 + 3] = cut[from] * 255;
		}
	return { ...out, colours, line: round };
}

const sheetWidth = 256;

export interface Doll {
	width: number;
	height: number;
	data: Uint8ClampedArray<ArrayBuffer>;
	pieces: Record<View, Piece[]>;
}

/** All that a look is drawn with, dyed and packed in one sheet: each piece, and its outline to lay under them all. A file that is missing leaves its part out. */
export function compose(look: Look, layers: Record<View, Layer[]>, book: Book, files: Map<string, Pixels>): Doll {
	const body = book.bodies[look.body];
	const ramps = new Map<Dye, Float32Array>();
	const waiting: { painted: Painted; drawing: Drawing; which: 'at' | 'line'; in: [number, number] }[] = [];
	const pieces = { front: [] as Piece[], back: [] as Piece[] };
	for (const view of ['front', 'back'] as const) {
		const rest = joints(body, view, book.poses.stand);
		for (const { how, side, layers: own } of piecesOf(layers[view])) {
			const piece: Piece = { how, side, cloth: [...new Set(own.flatMap(({ row }) => row.cloth ?? []))], drawings: [] };
			const { drawings } = piece;
			for (const key of [...new Set(own.flatMap(({ row }) => row.keys ?? [0]))]) {
				const painted = paint(own, key, view === 'back', body, book, files, ramps);
				if (!painted) continue;
				const [ox, oy] = body.origin[view][key];
				const drawing: Drawing = { key, box: [painted.x - ox, painted.y - oy, painted.w, painted.h], at: [0, 0], line: [0, 0] };
				if (how === 'leg' || how === 'arm') {
					const dots = function* (): Generator<[number, number]> {
						for (let i = 0; i < painted.line.length; i++) if (painted.line[i]) yield [drawing.box[0] + (i % painted.w) + 0.5, drawing.box[1] + Math.floor(i / painted.w) + 0.5];
					};
					const { hip, knee, ankle } = rest.legs[side];
					drawing.reach = reachOf(how === 'leg' ? [hip, knee, ankle] : rest.arms[side], dots());
				}
				drawings.push(drawing);
				const [px, py] = drawing.box;
				drawing.box = roomFor(piece, drawing, body, book.poses, view);
				for (const which of ['at', 'line'] as const) waiting.push({ painted, drawing, which, in: [Math.round(px - drawing.box[0]), Math.round(py - drawing.box[1])] });
			}
			// Nothing of it is drawn while standing: then there is nothing to go from
			if (drawings.some((d) => d.key === 0)) pieces[view].push(piece);
		}
	}

	// In rows, the highest first
	waiting.sort((a, b) => b.drawing.box[3] - a.drawing.box[3]);
	let [x, y, high] = [0, 0, 0];
	for (const { drawing, which } of waiting) {
		const [, , w, h] = drawing.box;
		if (x + w > sheetWidth) [x, y, high] = [0, y + high, 0];
		drawing[which] = [x, y];
		x += w;
		high = Math.max(high, h);
	}
	const height = Math.max(1, y + high);
	const data = new Uint8ClampedArray(sheetWidth * height * 4);
	for (const { painted, drawing, which, in: [dx, dy] } of waiting) {
		const [left, top] = [drawing[which][0] + dx, drawing[which][1] + dy];
		for (let i = 0; i < painted.line.length; i++) {
			const to = ((top + Math.floor(i / painted.w)) * sheetWidth + left + (i % painted.w)) * 4;
			if (which === 'line') data.set([...outline, painted.line[i]], to);
			else for (let c = 0; c < 4; c++) data[to + c] = painted.colours[i * 4 + c];
		}
	}
	return { width: sheetWidth, height, data, pieces };
}

/** A person ready to be shown: the sheet, and how to bend what is in it. */
export interface Person {
	image: ImageBitmap;
	body: Body;
	poses: Poses;
	pieces: Record<View, Piece[]>;
	rigs: Record<View, Rig>;
}

/** Draws someone standing, with the point between the feet at x, y. */
export function portrait(c: CanvasRenderingContext2D, { image, pieces }: Person, view: View, x: number, y: number): void {
	for (const which of ['line', 'at'] as const)
		for (const piece of pieces[view]) {
			const { box: [bx, by, w, h], [which]: [sx, sy] } = drawingFor(piece, 0);
			c.drawImage(image, sx, sy, w, h, x + bx, y + by, w, h);
		}
}

const folder = '/assets/figures/';

async function fetched(file: string): Promise<Response> {
	const response = await fetch(folder + file, { cache: 'no-cache' });
	if (!response.ok) throw new Error(`${file}: ${response.status}`);
	return response;
}

export const readBook = async (): Promise<Book> => (await fetched('figures.json')).json() as Promise<Book>;

/** Makes the picture of a look. One is made at a time, with a pause between, so that the room keeps moving. */
export function figureMaker(): (text: string) => Promise<Person> {
	let book: Promise<Book> | undefined;
	// The files stay packed, which is a tenth of what they are unpacked
	const files = new Map<string, Promise<Blob>>();
	const unpacked = new Map<string, Pixels>();
	let making = 0;
	let last: Promise<unknown> = Promise.resolve();

	function file(name: string): Promise<Blob> {
		let blob = files.get(name);
		if (!blob) {
			files.set(name, (blob = fetched(name).then((r) => r.blob())));
			blob.catch(() => files.delete(name));
		}
		return blob;
	}

	async function unpack(name: string): Promise<void> {
		if (unpacked.has(name)) return;
		const image = await createImageBitmap(await file(name), { premultiplyAlpha: 'none', colorSpaceConversion: 'none' });
		const canvas = document.createElement('canvas');
		canvas.width = image.width;
		canvas.height = image.height;
		const c = canvas.getContext('2d', { willReadFrequently: true })!;
		c.drawImage(image, 0, 0);
		image.close();
		unpacked.set(name, c.getImageData(0, 0, canvas.width, canvas.height));
	}

	async function make(text: string): Promise<Person> {
		book ??= readBook();
		book.catch(() => (book = undefined));
		const list = await book;
		const look = parseLook(text);
		const layers = look && layersOf(look, list);
		if (!layers) throw new Error(`no such body: ${text}`);
		const names = filesOf(layers);
		await file(list.parts.body.files![look.body]);
		await Promise.allSettled(names.map(file));

		const turn = last.then(async () => {
			await new Promise((resolve) => setTimeout(resolve));
			const start = performance.now();
			for (const [i, got] of (await Promise.allSettled(names.map(unpack))).entries()) if (got.status === 'rejected') console.warn('Part left out:', names[i], got.reason);
			await new Promise((resolve) => setTimeout(resolve));
			const middle = performance.now();
			const { data, width, height, pieces } = compose(look, layers, list, unpacked);
			const image = await createImageBitmap(new ImageData(data, width, height), { premultiplyAlpha: 'premultiply' });
			const body = list.bodies[look.body];
			const rig = (view: View) => rigOf(body, list.poses, view, pieces[view], { width, height });
			const person = { image, body, poses: list.poses, pieces, rigs: { front: rig('front'), back: rig('back') } };
			performance.measure('figure-unpack', { start, end: middle });
			performance.measure('figure', { start: middle, end: performance.now() });
			return person;
		});
		last = turn.catch(() => {});
		return turn;
	}

	return async (text) => {
		making++;
		try {
			return await make(text);
		} finally {
			// People in a room share most of their parts; when all are made nothing unpacked is kept
			if (!--making) unpacked.clear();
		}
	};
}
