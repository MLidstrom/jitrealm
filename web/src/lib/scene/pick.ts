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
}

export function pickEntity(entity: SceneEntity, you: string): Picked {
	return { name: entity.name, target: entity.id === you ? 'me' : target(entity.name), reachable: entity.kind === 'thing' };
}

// A wall torch is a torch to the one who looks at it
const called: Record<string, string> = { torch_wall: 'torch' };

export function pickTile(tile: SceneTile): Picked {
	const name = called[tile.name] ?? tile.name.replaceAll('_', ' ');
	return { name, target: name, reachable: tile.walkable };
}
