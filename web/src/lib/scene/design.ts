// Floors and walls of a room drawn in the room editor: where each wall stands and which piece of a
// sprite map it wears. No drawing here; renderer.ts does that.

import type { Scene, SceneDesign } from '../protocol.ts';
import { figureMaker } from './figures.ts';
import type { Footprint } from './order.ts';
import { toScreen, type Point } from './projection.ts';
import { lowWall, tallWall } from './walls.ts';

export { tallWall };

export const thick = 0.26; // of a cell

export interface Wall {
	x: number;
	y: number;
	/** The north or the west edge of the cell */
	side: 'n' | 'w';
	/** What it is built of: its end and top */
	material: string;
	/** What the face the camera sees is covered with */
	cover: string;
	opening: 'door' | 'window' | null;
	/** Cut low, because it would hide the floor behind it */
	low: boolean;
	/** Where it starts and ends along its edge; at an end of a row it reaches out to close the corner */
	from: number;
	to: number;
}

export function wallsOf(design: SceneDesign): Wall[] {
	const at = new Set(design.walls.map(([x, y, side]) => `${x},${y},${side}`));
	return design.walls.map(([x, y, side, near, , opening, built = near]) => {
		const [bx, by] = side === 0 ? [x, y - 1] : [x - 1, y];
		return {
			x,
			y,
			side: side === 0 ? 'n' : 'w',
			material: design.materials[built],
			cover: design.materials[near],
			opening: opening === 1 ? 'door' : opening === 2 ? 'window' : null,
			low: (design.floor[by]?.[bx] ?? -1) >= 0,
			from: at.has(side === 0 ? `${x - 1},${y},0` : `${x},${y - 1},1`) ? 0 : -thick / 2,
			to: at.has(side === 0 ? `${x + 1},${y},0` : `${x},${y + 1},1`) ? 1 : 1 + thick / 2
		};
	});
}

/** The way out that a door leads to: the exit on one of the two cells the door stands between. */
export function exitBy(wall: Wall, doors: Scene['doors']): Scene['doors'][number] | undefined {
	const [bx, by] = wall.side === 'n' ? [wall.x, wall.y - 1] : [wall.x - 1, wall.y];
	return wall.opening === 'door' ? doors.find((d) => (d.x === wall.x && d.y === wall.y) || (d.x === bx && d.y === by)) : undefined;
}

export const footprintOf = (wall: Wall): Footprint => ({ x: wall.x, y: wall.y, w: wall.side === 'n' ? 1 : 0, d: wall.side === 'w' ? 1 : 0 });

export interface WallShape {
	/** Bottom left, bottom right, top right and top left of the face */
	face: Point[];
	top: Point[];
	end: Point[];
	height: number;
}

export function shapeOf(wall: Wall): WallShape {
	const [ax, ay] = wall.side === 'n' ? [1, 0] : [0, 1]; // along the wall
	const [ox, oy] = wall.side === 'n' ? [0, 1] : [1, 0]; // towards the camera
	const at = (t: number, o: number, z: number) => toScreen(wall.x + ax * t + ox * o, wall.y + ay * t + oy * o, z);
	// A door is a kind of wall and takes its place. It keeps its full height, so that it is seen where walls are cut down
	const height = wall.low && wall.opening !== 'door' ? lowWall : tallWall;
	// The west edge runs from right to left on the screen
	const [start, end] = wall.side === 'n' ? [wall.from, wall.to] : [wall.to, wall.from];
	const span = (a: number, b: number, z0: number, z1: number) => {
		const [l, r] = [start + (end - start) * a, start + (end - start) * b];
		return [at(l, thick / 2, z0), at(r, thick / 2, z0), at(r, thick / 2, z1), at(l, thick / 2, z1)];
	};
	const { from, to } = wall;
	return {
		face: span(0, 1, 0, height),
		top: [at(from, -thick / 2, height), at(to, -thick / 2, height), at(to, thick / 2, height), at(from, thick / 2, height)],
		end: [at(to, -thick / 2, 0), at(to, thick / 2, 0), at(to, thick / 2, height), at(to, -thick / 2, height)],
		height
	};
}

/** The way a thing faces, as a scene gives it. */
export const SOUTH = 0, WEST = 1, NORTH = 2, EAST = 3;

/** Which picture of a thing shows the way it faces, and whether it is flipped. */
export function viewOf(picture: Picture, facing: number): { frame: Frame; flip: boolean } {
	const back = facing === NORTH || facing === WEST;
	return { frame: (back && picture.back) || picture, flip: (facing === EAST || facing === WEST) !== picture.mirrored };
}

/** The corners of a flat thing's picture (top left, top right, bottom left), turned with the thing. */
export function cornersOf(x: number, y: number, w: number, d: number, facing: number): [Point, Point, Point] {
	const all = [toScreen(x, y), toScreen(x + w, y), toScreen(x + w, y + d), toScreen(x, y + d)];
	const corner = (i: number) => all[(facing + i) % 4];
	return [corner(0), corner(1), corner(3)];
}

/** Where a thing on a wall hangs: the edge of its cell that it turns its back to, wall or not. Above the
 *  heads, and as high on a wall towards the camera, though that one is cut down under it. */
export function mountOf(x: number, y: number, facing: number): Point {
	const edges = [
		[x + 0.5, y + thick / 2],
		[x + 1 - thick / 2, y + 0.5],
		[x + 0.5, y + 1 - thick / 2],
		[x + thick / 2, y + 0.5]
	];
	// A thing that faces south has its back to the north, and so on round
	const [mx, my] = edges[facing];
	return toScreen(mx, my, 1.8);
}

/** The wall that a thing hangs on, if there is one. */
export function wallBehind(walls: Wall[], x: number, y: number, facing: number): Wall | undefined {
	// The edge of the cell that the thing turns its back to, in the order south, west, north, east
	const [wx, wy, side] = ([[x, y, 'n'], [x + 1, y, 'w'], [x, y + 1, 'n'], [x, y, 'w']] as const)[facing];
	return walls.find((w) => w.x === wx && w.y === wy && w.side === side);
}

/** Whether the wall that a thing hangs on is cut down, so that there is nothing to hang it on. */
export function cutBehind(walls: Wall[], x: number, y: number, facing: number): boolean {
	const wall = wallBehind(walls, x, y, facing);
	return !!wall?.low && !wall.opening;
}

export function inside(p: Point, shape: Point[]): boolean {
	let hit = false;
	for (let i = 0, j = shape.length - 1; i < shape.length; j = i++) {
		const a = shape[i];
		const b = shape[j];
		if (a.y > p.y !== b.y > p.y && p.x < ((b.x - a.x) * (p.y - a.y)) / (b.y - a.y) + a.x) hit = !hit;
	}
	return hit;
}

// Grounds that run into each other out of doors: the one with the higher number reaches in over the lower.
// Stone and plank floors have no number and keep their edge. The same as in the room editor.
const grounds: Record<string, number> = { floor_water: 0, floor_cobble: 1, floor_field: 2, floor_dirt: 3, floor_sand: 4, floor_grass: 5 };

/** A ground that reaches in over a cell, from the neighbour on one side: 0 north, 1 east, 2 south, 3 west. */
export interface Fringe {
	x: number;
	y: number;
	side: number;
	material: string;
}

/** Where one ground runs over another. A wall or a door between two cells keeps them apart. */
export function fringesOf(design: SceneDesign, countsAs: (material: string) => string | undefined): Fringe[] {
	const walls = new Set(design.walls.map(([x, y, side]) => `${x},${y},${side}`));
	const rank = (x: number, y: number) => grounds[countsAs(design.materials[design.floor[y]?.[x] ?? -1]) ?? ''];
	const fringes: Fringe[] = [];
	design.floor.forEach((row, y) =>
		row.forEach((_, x) => {
			const own = rank(x, y);
			if (own === undefined) return;
			const sides: [number, number, string][] = [[0, -1, `${x},${y},0`], [1, 0, `${x + 1},${y},1`], [0, 1, `${x},${y + 1},0`], [-1, 0, `${x},${y},1`]];
			const over = sides
				.map(([dx, dy, edge], side) => ({ side, rank: walls.has(edge) ? undefined : rank(x + dx, y + dy), material: design.materials[design.floor[y + dy]?.[x + dx] ?? -1] }))
				.filter((n): n is { side: number; rank: number; material: string } => n.rank !== undefined && n.rank > own)
				.sort((a, b) => a.rank - b.rank);
			for (const { side, material } of over) fringes.push({ x, y, side, material });
		})
	);
	return fringes;
}

/** How much of the neighbour shows at a pixel of a floor picture, 0 to 1: a ragged, soft edge. */
export function fringeAlpha(px: number, py: number, side: number, size: number): number {
	const inward = [py, size - 1 - px, size - 1 - py, px][side];
	const along = (side % 2 ? py : px) / size;
	// Whole waves along the side, so that the edge goes on in the next cell
	const depth = (size / 128) * (20 + 8 * Math.sin(2 * Math.PI * 3 * along) + 5 * Math.sin(2 * Math.PI * 7 * along + 1));
	return Math.max(0, Math.min(1, (depth * 1.3 - inward) / (depth * 0.8)));
}

/** A stable choice of variant for a place; the same as in the room editor. */
export const variant = (x: number, y: number, count: number): number =>
	(((x * 73856093) ^ (y * 19349663) ^ (x * y * 83492791)) >>> 3) % count;

export interface Frame {
	image: ImageBitmap;
	x: number;
	y: number;
	w: number;
	h: number;
}

/** A painted thing, in the units of the game. */
export interface Picture extends Frame {
	/** What it looks like from behind, facing up and to the right (or left, when mirrored) */
	back?: Frame;
	/** How far below the middle of its cells it reaches */
	base: number;
	/** The picture faces down and to the right instead of down and to the left */
	mirrored: boolean;
	/** Hangs on a wall if there is one */
	mounted?: boolean;
	/** Cloth that follows the slope of its wall */
	hangs?: boolean;
	/** How high above the middle of its cell one sits on it */
	seat?: number;
	/** What of it, seen from behind, is in front of whoever sits there */
	over?: Frame;
}

/** The figures that are drawn whole, in the units of the game. People are put together from parts (figures.ts). */
export const figureArt: Record<string, { art: string; w: number; h: number; foot: number }> = {
	cat: { art: 'cat', w: 128, h: 112, foot: 20 }
};
/** The frame of a person, as in the book of parts */
export const personArt = { w: 128, h: 240, foot: 19, seat: [52, 152], lowering: { front: [[37, 149], [46, 150]], back: [[37, 186], [46, 168]] }, ground: { front: [[66, 215], [64, 210], [63, 208]], back: [[66, 212], [64, 209], [63, 207]] } };
/** How high one sits on something that has no picture, or none that says */
export const plainSeat = 72;
/** The pictures were drawn to the style guide, and beside the painted furniture that is too small */
export const figureScale = 1.36;
export const walkFrames = 4;
/** Every person made takes 2 MB; the rest of a crowd stands in plain shapes */
export const maxLooks = 40;

export interface FigurePictures {
	/** Seen from the front, facing down and to the right, and from behind, facing up and to the right */
	front: { idle: ImageBitmap; walk: ImageBitmap };
	back: { idle: ImageBitmap; walk: ImageBitmap };
}

const views = ['front_right_idle', 'front_right_walk', 'back_right_idle', 'back_right_walk'];

/** The materials and things a room is made of. */
export interface Needs {
	materials: string[];
	objects: string[];
	figures?: string[];
	/** People put together from parts */
	looks?: string[];
}

export function needsOf(scene: Scene): Needs {
	const materials = new Set(scene.design?.materials);
	const objects = new Set<string>();
	for (const [index] of [...scene.things, ...scene.flat]) objects.add(scene.tiles[index].sprite);
	for (const wall of scene.design ? wallsOf(scene.design) : []) if (wall.opening) objects.add(wall.opening);
	const figures = new Set(scene.entities.flatMap((e) => (e.look ? [] : (figureArt[e.sprite]?.art ?? []))));
	const own = scene.entities.filter((e) => e.id === scene.you);
	const looks = new Set([...own, ...scene.entities].flatMap((e) => e.look || []));
	return { materials: [...materials], objects: [...objects], figures: [...figures], looks: [...looks].slice(0, maxLooks) };
}

export interface Library {
	/** The pictures of a material, or none before they are loaded */
	frames(material: string): Frame[];
	colour(material: string): number;
	/** The floor tile a material counts as */
	countsAs(material: string): string | undefined;
	object(name: string): Picture | null;
	/** The pictures of a figure, once all of them are here */
	figure(art: string): FigurePictures | null;
	/** All the frames of a person put together from parts, once made */
	look(text: string): ImageBitmap | null;
	/** Fetches what is needed and not yet here. Nothing to wait for gives null */
	load(needs: Needs): Promise<void> | null;
	/** Lets go of every picture that none of the needs uses, and hands them back to be closed */
	keep(needs: Needs[]): ImageBitmap[];
	close(): void;
}

interface Box {
	x: number;
	y: number;
	w: number;
	h: number;
}

interface ObjectFile {
	objects: Record<string, { image: string; frame: Box; back?: Box; over?: Box; seat?: number; base?: number; mirrored?: boolean; mounted?: boolean; hangs?: boolean }>;
}

interface MaterialFile {
	materials: Record<string, { color: string; tile?: string; atlas: string; frames: string[] }>;
}

interface Sheet {
	frames: Record<string, { frame: Box }>;
	meta: { image: string };
}

/** A picture file, on its way or here, with the list of its pieces if it is a sprite map. */
interface Held {
	ready: Promise<void>;
	got?: { image: ImageBitmap; sheet?: Sheet };
}

const folder = '/assets/materials/';

// The files keep their names when they are built again, so a saved copy is always checked with the server:
// a list saved by a browser before the server asked for that would name pictures that are gone
async function fetched(name: string): Promise<Response> {
	const response = await fetch(folder + name, { cache: 'no-cache' });
	if (!response.ok) throw new Error(`${name}: ${response.status}`);
	return response;
}

const read = async <T>(name: string): Promise<T> => (await fetched(name)).json() as Promise<T>;

// Unpacked off the main thread, and as the graphics card wants it
const picture = async (name: string) => createImageBitmap(await (await fetched(name)).blob(), { premultiplyAlpha: 'premultiply' });

/** The material library. The pictures come when a room needs them; one that cannot be read leaves a plain shape. */
export async function loadLibrary(): Promise<Library> {
	const { materials } = await read<MaterialFile>('materials.json');
	const things = await read<ObjectFile>('objects.json')
		.then((file) => file.objects)
		.catch((error) => {
			console.warn('No furniture pictures:', error);
			return {} as ObjectFile['objects'];
		});
	const held = new Map<string, Held>();
	const make = figureMaker();

	const fileOf = (material: string) => materials[material]?.atlas;
	const keysOf = (needs: Needs) => [
		...needs.materials.flatMap((id) => (fileOf(id) ? [`map:${fileOf(id)}`] : [])),
		...needs.objects.flatMap((name) => (things[name] ? [`thing:${things[name].image}`] : [])),
		...(needs.figures ?? []).flatMap((art) => views.map((view) => `thing:../figures/char_${art}_${view}.png`)),
		...(needs.looks ?? []).map((text) => `look:${text}`)
	];

	async function get(key: string): Promise<NonNullable<Held['got']>> {
		const name = key.slice(key.indexOf(':') + 1);
		if (key.startsWith('look:')) return { image: await make(name) };
		if (key.startsWith('thing:')) return { image: await picture(name) };
		const sheet = await read<Sheet>(`${name}.json`);
		return { sheet, image: await picture(sheet.meta.image) };
	}

	function want(key: string): Promise<void> | null {
		const known = held.get(key);
		if (known) return known.got ? null : known.ready;
		const entry = {} as Held;
		held.set(key, entry);
		entry.ready = get(key).then(
			(got) => {
				// Let go of while it was on its way
				if (held.get(key) === entry) entry.got = got;
				else got.image.close();
			},
			(error) => {
				console.warn('Picture left out:', key, error);
				// The next room that needs it tries again
				if (held.get(key) === entry) held.delete(key);
			}
		);
		return entry.ready;
	}

	function keep(needs: Needs[]): ImageBitmap[] {
		const wanted = new Set(needs.flatMap(keysOf));
		const dropped: ImageBitmap[] = [];
		for (const [key, entry] of held) {
			if (wanted.has(key)) continue;
			held.delete(key);
			if (entry.got) dropped.push(entry.got.image);
		}
		return dropped;
	}

	return {
		object(name) {
			const found = things[name];
			const image = found && held.get(`thing:${found.image}`)?.got?.image;
			return image ? { image, ...found.frame, back: found.back && { image, ...found.back }, base: found.base ?? 0, mirrored: !!found.mirrored, mounted: found.mounted, hangs: found.hangs, seat: found.seat, over: found.over && { image, ...found.over } } : null;
		},
		frames(id) {
			const got = held.get(`map:${fileOf(id)}`)?.got;
			const sheet = got?.sheet;
			if (!sheet) return [];
			return materials[id].frames.filter((name) => sheet.frames[name]).map((name) => ({ image: got.image, ...sheet.frames[name].frame }));
		},
		colour: (id) => (materials[id] ? Number.parseInt(materials[id].color.slice(1), 16) : 0x77707a),
		countsAs: (id) => materials[id]?.tile,
		figure(art) {
			const [a, b, c, d] = views.map((view) => held.get(`thing:../figures/char_${art}_${view}.png`)?.got?.image);
			return a && b && c && d ? { front: { idle: a, walk: b }, back: { idle: c, walk: d } } : null;
		},
		look: (text) => held.get(`look:${text}`)?.got?.image ?? null,
		load(needs) {
			const waiting = keysOf(needs).flatMap((key) => want(key) ?? []);
			return waiting.length ? Promise.all(waiting).then(() => {}) : null;
		},
		keep,
		close() {
			for (const image of keep([])) image.close();
		}
	};
}
