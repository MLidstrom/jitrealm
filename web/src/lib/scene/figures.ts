// People put together from parts. A look is a line of text from the server, such as
//   woman_normal;skin=tan;face=2;hair=braid/auburn;top=tunic/red/linen;bottom=skirt/grey;feet=boots/leather
// The parts are drawn by tools/art/figures/build.py, which also writes the list of them, the book.
// What to lay where is worked out here without a browser; only figureMaker needs one.

/** Dark, middle and light, as #rrggbb */
export type Dye = string[];

interface Row {
	slot: string;
	/** What colours it; null keeps the colours it is drawn in */
	dye: 'skin' | 'hair' | 'main' | 'trim' | 'linen' | null;
	/** Hair is drawn once more without its top, to go under a hat */
	when?: 'bare' | 'hat';
	/** Where in a frame it belongs: x, y, width and height */
	box: [number, number, number, number];
	/** Where in the file the row starts */
	at: number;
}

export interface Part {
	kind: string;
	/** A part of the body has a file for each body and all the frames; one of the head has one file, with front and back */
	on: 'body' | 'head';
	file?: string;
	files?: Record<string, string>;
	/** From one frame to the next in the file */
	wide: number;
	rows: Row[];
}

export interface Book {
	/** `seat` is the point of the frame that rests on the seat when one sits */
	/** `ground` is the point over the middle of the cell, in the two frames on the way down to the ground and sitting there */
	/** `lowering` is where the middle of the seat is in the two frames on the way down to it */
	frame: { w: number; h: number; foot: number; seat: [number, number]; lowering: { front: [number, number][]; back: [number, number][] }; ground: { front: [number, number][]; back: [number, number][] } };
	head: { w: number; h: number; x: number; y: number };
	/** The slots of each view, from the back to the front */
	order: { front: string[]; back: string[] };
	/** In one slot, what is worn over what */
	kinds: string[];
	bodies: Record<string, { sex: string; head: [number, number][] }>;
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

/** Five frames from the front, standing and four of walking, the same from behind, sitting from the front and from behind, two of each on the way down, and two on the way to the ground and one sitting there, from the front and from behind. */
export const composedFrames = 22;
/** Which frame shows a figure: `step` is one of the four of walking, or null when it stands. */
export const frameAt = (back: boolean, step: number | null): number => (back ? 5 : 0) + (step === null ? 0 : 1 + step);
export const sittingAt = (back: boolean): number => (back ? 11 : 10);
export const loweringAt = (back: boolean, step: 0 | 1): number => (back ? 14 : 12) + step;
/** `step` is 0 or 1 on the way down, and 2 on the ground. */
export const onGroundAt = (back: boolean, step: 0 | 1 | 2): number => (back ? 19 : 16) + step;
const fromBehind = (frame: number) => (frame >= 5 && frame < 10) || [sittingAt(true), loweringAt(true, 0), loweringAt(true, 1)].includes(frame) || frame >= onGroundAt(true, 0);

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
export function layersOf(look: Look, book: Book): { front: Layer[]; back: Layer[] } | null {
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

export const filesOf = (layers: { front: Layer[]; back: Layer[] }): string[] => [...new Set([...layers.front, ...layers.back].map((l) => l.file))];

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

/** The figure in all its frames, side by side. A file that is missing leaves its part out. */
export function compose(look: Look, layers: { front: Layer[]; back: Layer[] }, book: Book, files: Map<string, Pixels>): Uint8ClampedArray<ArrayBuffer> {
	const { w, h } = book.frame;
	const width = w * composedFrames;
	const sum = new Float32Array(width * h * 4); // colours times how solid they are
	const ramps = new Map<Dye, Float32Array>();
	const { head } = book.bodies[look.body];

	for (let k = 0; k < composedFrames; k++) {
		const back = fromBehind(k);
		for (const { file, part, row, dye } of layers[back ? 'back' : 'front']) {
			const from = files.get(file);
			if (!from) continue;
			if (dye && !ramps.has(dye)) ramps.set(dye, ramp(dye));
			const table = dye && ramps.get(dye);
			const { data } = from;
			const colours = table ?? data;
			const [bx, by, bw, bh] = row.box;
			const onHead = part.on === 'head';
			const x = bx + (onHead ? head[k][0] - book.head.x : 0);
			const y = by + (onHead ? head[k][1] - book.head.y : 0);
			const left = (onHead ? Number(back) : k) * part.wide;
			// Nothing runs over into the next frame
			const [x0, x1] = [Math.max(0, -x), Math.min(bw, w - x)];
			for (let py = Math.max(0, -y); py < Math.min(bh, h - y); py++) {
				let s = ((row.at + py) * from.width + left + x0) * 4;
				let d = ((y + py) * width + k * w + x + x0) * 4;
				for (let px = x0; px < x1; px++, s += 4, d += 4) {
					const solid = data[s + 3] / 255;
					if (!solid) continue;
					const rest = 1 - solid;
					// Written out, as is the line below: this runs a million times for a figure
					const at = table ? data[s] * 3 : s;
					sum[d] = colours[at] * solid + sum[d] * rest;
					sum[d + 1] = colours[at + 1] * solid + sum[d + 1] * rest;
					sum[d + 2] = colours[at + 2] * solid + sum[d + 2] * rest;
					sum[d + 3] = solid + sum[d + 3] * rest;
				}
			}
		}
	}

	// The soft shadows outside the figure go, and one line is drawn round the whole of it
	const cut = new Float32Array(width * h);
	const line = new Float32Array(width * h);
	const inner = (i: number) => sum[i * 4 + 3] >= 1;
	for (let i = 0; i < cut.length; i++) {
		const solid = Math.min(1, sum[i * 4 + 3] * 3.2 - 2.2);
		if (solid <= 0) continue;
		cut[i] = solid;
		const px = i % width;
		// Inside the figure there is no line to draw
		if (px > 1 && px < width - 2 && inner(i - 2) && inner(i + 2) && inner(i - 2 * width) && inner(i + 2 * width)) continue;
		for (let r = 0; r < reach.length; r++) {
			const [dx, dy, strength] = reach[r];
			const at = i + dy * width + dx;
			if (px + dx >= 0 && px + dx < width && at >= 0 && at < line.length && line[at] < strength * solid) line[at] = strength * solid;
		}
	}
	const out = new Uint8ClampedArray(width * h * 4);
	for (let i = 0; i < cut.length; i++) {
		const edge = line[i] * (1 - cut[i]);
		const alpha = cut[i] + edge;
		if (!alpha) continue;
		const solid = sum[i * 4 + 3];
		const inside = solid ? cut[i] / solid / alpha : 0;
		out[i * 4] = sum[i * 4] * inside + (outline[0] * edge) / alpha;
		out[i * 4 + 1] = sum[i * 4 + 1] * inside + (outline[1] * edge) / alpha;
		out[i * 4 + 2] = sum[i * 4 + 2] * inside + (outline[2] * edge) / alpha;
		out[i * 4 + 3] = alpha * 255;
	}
	return out;
}

const folder = '/assets/figures/';

async function fetched(file: string): Promise<Response> {
	const response = await fetch(folder + file, { cache: 'no-cache' });
	if (!response.ok) throw new Error(`${file}: ${response.status}`);
	return response;
}

export const readBook = async (): Promise<Book> => (await fetched('figures.json')).json() as Promise<Book>;

/** Makes the picture of a look. One is made at a time, with a pause between, so that the room keeps moving. */
export function figureMaker(): (text: string) => Promise<ImageBitmap> {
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

	async function make(text: string): Promise<ImageBitmap> {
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
			const pixels = compose(look, layers, list, unpacked);
			const image = await createImageBitmap(new ImageData(pixels, list.frame.w * composedFrames, list.frame.h), { premultiplyAlpha: 'premultiply' });
			performance.measure('figure-unpack', { start, end: middle });
			performance.measure('figure', { start: middle, end: performance.now() });
			return image;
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
