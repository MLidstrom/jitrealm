// What something in the scene is called on the command line.

import { target } from '../completion.ts';
import type { Scene, SceneEntity, ScenePlaced, SceneTile } from '../protocol.ts';
import { exitBy, wallsOf, type Wall } from './design.ts';

/** What was clicked: something, or the bare ground, which has no name and no target. */
export interface Picked {
	/** The name shown in the menu */
	name: string;
	/** What follows "look at" */
	target: string;
	/** Whether one can walk to where it is */
	reachable: boolean;
	/** Someone else than oneself, to talk and give to */
	person?: boolean;
	attackable?: boolean;
	/** One can sit on it */
	seat?: boolean;
	/** One can sit down on the ground there */
	ground?: boolean;
	/** The door one can go through: the cell to walk to and the exit to take there */
	through?: { x: number; y: number; exit: string };
}

/** A door or a window in a wall. */
export function pickOpening(wall: Wall, doors: Scene['doors']): Picked | null {
	if (!wall.opening) return null;
	const through = exitBy(wall, doors);
	return { name: through ? `${wall.opening} ${through.exit}` : wall.opening, target: wall.opening, reachable: false, ...(through && { through }) };
}

export function pickEntity(entity: SceneEntity, you: string): Picked {
	const self = entity.id === you;
	const picked: Picked = { name: entity.name, target: self ? 'me' : target(entity.name), reachable: entity.kind === 'thing' };
	if (!self && entity.kind !== 'thing') picked.person = true;
	if (entity.attackable) picked.attackable = true;
	return picked;
}

// A wall torch is a torch to the one who looks at it
const called: Record<string, string> = { torch_wall: 'torch' };

export function pickTile(tile: SceneTile): Picked {
	const name = called[tile.name] ?? tile.name.replaceAll('_', ' ');
	return { name, target: name, reachable: tile.walkable, ...(tile.seat && { seat: true }), ...(tile.walkable && { ground: true }) };
}

/** The bare ground of a cell, or null where one cannot walk. A way out without a door in the wall can be gone through. */
export function pickGround(scene: Scene, x: number, y: number, exit?: string): Picked | null {
	if (!scene.tiles[scene.cells[y]?.[x]]?.walkable) return null;
	return { name: '', target: '', reachable: true, ground: true, ...(exit && { through: { x, y, exit } }) };
}

/** Something the scene offers, with the cells it stands on; for those who use the keyboard. */
export interface Target extends Picked {
	key: string;
	x: number;
	y: number;
	w: number;
	d: number;
	/** The figure, which may be walking */
	id?: string;
	/** Set when it is a door */
	exit?: string;
}

/** Others first, then what lies and stands there, the doors and oneself. Furniture of one name is listed once. */
export function sceneTargets(scene: Scene): Target[] {
	const figure = (e: SceneEntity): Target => ({ ...pickEntity(e, scene.you), key: `e:${e.id}`, id: e.id, x: e.x, y: e.y, w: 1, d: 1 });
	const others = scene.entities.filter((e) => e.id !== scene.you);
	const furniture = new Map<string, Target>();
	for (const [index, x, y, w, d] of [...scene.things, ...scene.flat] as ScenePlaced[]) {
		const picked = pickTile(scene.tiles[index]);
		if (!furniture.has(picked.target)) furniture.set(picked.target, { ...picked, key: `t:${picked.target}`, x, y, w, d });
	}
	// Doors and windows of the walls; a way out with a door is reached by its door
	const openings = new Map<string, Target>();
	for (const wall of scene.design ? wallsOf(scene.design) : []) {
		const picked = pickOpening(wall, scene.doors);
		if (!picked) continue;
		const key = picked.through ? `d:${picked.through.exit}` : `o:${picked.name}`;
		const at = picked.through ?? wall;
		if (!openings.has(key)) openings.set(key, { ...picked, key, x: at.x, y: at.y, w: 1, d: 1 });
	}
	return [
		...others.filter((e) => e.kind !== 'thing').map(figure),
		...others.filter((e) => e.kind === 'thing').map(figure),
		...furniture.values(),
		...openings.values(),
		...scene.doors.filter((door) => !openings.has(`d:${door.exit}`)).map((door) => ({ key: `d:${door.exit}`, name: door.exit, target: door.exit, exit: door.exit, reachable: true, x: door.x, y: door.y, w: 1, d: 1 })),
		...scene.entities.filter((e) => e.id === scene.you).map(figure)
	];
}
