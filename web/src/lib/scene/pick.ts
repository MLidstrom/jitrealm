// What something in the scene is called on the command line.

import { target } from '../completion.ts';
import type { SceneEntity, SceneTile } from '../protocol.ts';

/** What was clicked, when it was something and not the bare floor. */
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
	return { name, target: name, reachable: tile.walkable };
}
