// Floors and walls of a room drawn in the room editor: where each wall stands and which piece of a
// sprite map it wears. No drawing here; renderer.ts does that.

import type { Scene, SceneDesign } from '../protocol.ts';
import type { Footprint } from './order.ts';
import { toScreen, type Point } from './projection.ts';
import { lowWall } from './walls.ts';

export const tallWall = 2;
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

/** Where a thing on a wall hangs: the edge of its cell that it turns its back to, wall or not, one side up. */
export function mountOf(x: number, y: number, facing: number): Point {
	const edges = [
		[x + 0.5, y + thick / 2],
		[x + 1 - thick / 2, y + 0.5],
		[x + 0.5, y + 1 - thick / 2],
		[x + thick / 2, y + 0.5]
	];
	// A thing that faces south has its back to the north, and so on round
	const [mx, my] = edges[facing];
	return toScreen(mx, my, 1);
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
}

/** The materials and things a room is made of. */
export interface Needs {
	materials: string[];
	objects: string[];
}

export function needsOf(scene: Scene): Needs {
	const materials = new Set(scene.design?.materials);
	const objects = new Set<string>();
	for (const [index] of [...scene.things, ...scene.flat]) objects.add(scene.tiles[index].sprite);
	for (const wall of scene.design ? wallsOf(scene.design) : []) if (wall.opening) objects.add(wall.opening);
	return { materials: [...materials], objects: [...objects] };
}

export interface Library {
	/** The pictures of a material, or none before they are loaded */
	frames(material: string): Frame[];
	colour(material: string): number;
	object(name: string): Picture | null;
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
	objects: Record<string, { image: string; frame: Box; back?: Box; base?: number; mirrored?: boolean; mounted?: boolean; hangs?: boolean }>;
}

interface MaterialFile {
	materials: Record<string, { color: string; atlas: string; frames: string[] }>;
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

	const fileOf = (material: string) => materials[material]?.atlas;
	const keysOf = (needs: Needs) => [
		...needs.materials.flatMap((id) => (fileOf(id) ? [`map:${fileOf(id)}`] : [])),
		...needs.objects.flatMap((name) => (things[name] ? [`thing:${things[name].image}`] : []))
	];

	async function get(key: string): Promise<NonNullable<Held['got']>> {
		const name = key.slice(key.indexOf(':') + 1);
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
			return image ? { image, ...found.frame, back: found.back && { image, ...found.back }, base: found.base ?? 0, mirrored: !!found.mirrored, mounted: found.mounted, hangs: found.hangs } : null;
		},
		frames(id) {
			const got = held.get(`map:${fileOf(id)}`)?.got;
			const sheet = got?.sheet;
			if (!sheet) return [];
			return materials[id].frames.filter((name) => sheet.frames[name]).map((name) => ({ image: got.image, ...sheet.frames[name].frame }));
		},
		colour: (id) => (materials[id] ? Number.parseInt(materials[id].color.slice(1), 16) : 0x77707a),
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
