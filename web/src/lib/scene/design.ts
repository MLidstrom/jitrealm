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

/** The wall a thing on a cell hangs on: the middle of its face, one side up. The wall behind it, if any. */
export function mountOf(design: SceneDesign, x: number, y: number, facing: number): Point | null {
	const edges: [number, number, number, number, number][] = [
		[x, y, 0, x + 0.5, y + thick / 2],
		[x, y, 1, x + thick / 2, y + 0.5],
		[x, y + 1, 0, x + 0.5, y + 1 - thick / 2],
		[x + 1, y, 1, x + 1 - thick / 2, y + 0.5]
	];
	const [north, west, south, east] = edges;
	const behind = [north, east, south, west][facing];
	const found = [behind, ...edges].find(([wx, wy, side]) => design.walls.some((w) => w[0] === wx && w[1] === wy && w[2] === side));
	return found ? toScreen(found[3], found[4], 1) : null;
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
	image: HTMLImageElement;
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

export interface Library {
	frames(material: string): Frame[];
	colour(material: string): number;
	object(name: string): Picture | null;
}

interface ObjectFile {
	image: string;
	objects: Record<string, { frame: { x: number; y: number; w: number; h: number }; back?: { x: number; y: number; w: number; h: number }; base?: number; mirrored?: boolean; mounted?: boolean; hangs?: boolean }>;
}

interface MaterialFile {
	materials: Record<string, { color: string; atlas: string; frames: string[] }>;
}

interface Sheet {
	frames: Record<string, { frame: { x: number; y: number; w: number; h: number } }>;
	meta: { image: string };
}

const folder = '/assets/materials/';

async function read<T>(name: string): Promise<T> {
	const response = await fetch(folder + name);
	if (!response.ok) throw new Error(`${name}: ${response.status}`);
	return response.json() as Promise<T>;
}

async function picture(name: string): Promise<HTMLImageElement> {
	const image = new Image();
	image.src = folder + name;
	await image.decode();
	return image;
}

/** The material library. A sprite map that cannot be read leaves its materials in their plain colour. */
export async function loadLibrary(): Promise<Library> {
	const { materials } = await read<MaterialFile>('materials.json');
	const maps = new Map<string, Frame[] | null>();
	const sheets = new Map<string, { sheet: Sheet; image: HTMLImageElement }>();
	for (const atlas of new Set(Object.values(materials).map((m) => m.atlas))) {
		try {
			const sheet = await read<Sheet>(`${atlas}.json`);
			sheets.set(atlas, { sheet, image: await picture(sheet.meta.image) });
		} catch (error) {
			console.warn('Sprite map left out:', atlas, error);
		}
	}
	let furniture: { list: ObjectFile; image: HTMLImageElement } | null = null;
	try {
		const list = await read<ObjectFile>('objects.json');
		furniture = { list, image: await picture(list.image) };
	} catch (error) {
		console.warn('No furniture pictures:', error);
	}
	return {
		object(name) {
			const found = furniture?.list.objects[name];
			return found ? { image: furniture!.image, ...found.frame, back: found.back && { image: furniture!.image, ...found.back }, base: found.base ?? 0, mirrored: !!found.mirrored, mounted: found.mounted, hangs: found.hangs } : null;
		},
		frames(id) {
			let frames = maps.get(id);
			if (frames === undefined) {
				const material = materials[id];
				const found = material && sheets.get(material.atlas);
				frames = found
					? material.frames.filter((name) => found.sheet.frames[name]).map((name) => ({ image: found.image, ...found.sheet.frames[name].frame }))
					: null;
				maps.set(id, frames);
			}
			return frames ?? [];
		},
		colour: (id) => (materials[id] ? Number.parseInt(materials[id].color.slice(1), 16) : 0x77707a)
	};
}
