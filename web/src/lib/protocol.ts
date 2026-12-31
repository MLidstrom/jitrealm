// Protocol version 1, as in Mud/Network/Web/WebProtocol.cs and WebStateBuilder.cs

export interface Present {
	id: string;
	kind: 'player' | 'living' | 'thing';
	name: string;
	properName: boolean;
	note?: string;
}

export interface Item {
	id: string;
	name: string;
	stack: number;
	equipped: boolean;
	slot?: string;
	canUse: boolean;
	consume?: string;
	/** Name of the small picture */
	icon?: string;
}

export interface Place {
	id: string;
	name: string;
	x?: number | null;
	y?: number | null;
	z?: number | null;
}

export interface Social {
	friendsOnline: { name: string; place?: string | null }[];
	party?: { leader: string; members: string[] } | null;
	reputation?: { title: string; score: number } | null;
}

export interface GameState {
	room?: {
		name: string;
		description: string;
		sky?: string;
		exits: { direction: string }[];
		present: Present[];
	};
	player?: {
		name: string;
		title?: string;
		level: number;
		xp: number;
		/** Total experience at which the next level is reached */
		xpNext?: number;
	/** False in a game without combat: level, HP and experience are not shown */
	adventure?: boolean;
		hp: number;
		maxHp: number;
		away: boolean;
		isWizard: boolean;
		inventory: Item[];
		coins: string;
	};
	combat?: { opponent: { name: string; hp: number; maxHp: number } };
	map?: { current: string; places: Place[]; links?: [string, string][] };
	social?: Social;
}

export interface SceneTile {
	name: string;
	kind: 'floor' | 'wall' | 'object' | 'decal';
	sprite: string;
	height: number;
	walkable: boolean;
	/** One can sit on it, one person to a cell */
	seat?: boolean;
}

export interface SceneEntity {
	id: string;
	kind: 'player' | 'living' | 'thing';
	name: string;
	sprite: string;
	/** How a person looks, as one line that names the parts (scene/figures.ts); without it the sprite is shown */
	look?: string;
	x: number;
	y: number;
	posture?: string;
	/** Sitting, or asleep, on the ground: not on a seat, nor on the way to one */
	onGround?: boolean;
	/** The way a player or a living faces: 0 south, 1 west, 2 north, 3 east */
	facing?: number;
	/** A living the player may attack */
	attackable?: boolean;
}

/** Floors and walls drawn in the room editor */
export interface SceneDesign {
	materials: string[];
	/** Indices into materials by [y][x], -1 for no floor */
	floor: number[][];
	/** [x, y, side (0 north, 1 west), near cover, far cover, type (0 wall, 1 door, 2 window), material] */
	walls: number[][];
}

/** [tile, x, y, width, depth, facing (0 south, 1 west, 2 north, 3 east)] */
export type ScenePlaced = [number, number, number, number, number, number];

export interface Scene {
	room: string;
	width: number;
	height: number;
	tiles: SceneTile[];
	/** Indices into tiles by [y][x], -1 for none */
	cells: number[][];
	things: ScenePlaced[];
	flat: ScenePlaced[];
	doors: { x: number; y: number; exit: string }[];
	lights: { x: number; y: number; color: string; radius: number; flicker: number }[];
	outdoors: boolean;
	sky?: string;
	ambient: number;
	/** What falls or hangs over a room outdoors; clear when absent */
	weather?: Weather;
	/** Set for a room with a design; it then takes the place of the floor and wall tiles */
	design?: SceneDesign;
	/** The player's own figure among the entities */
	you: string;
	entities: SceneEntity[];
	/** Who has just left by a door, from the last update */
	leaving?: SceneLeave[];
}

/** The cells, each [x, y], that one who has left walks over to the door. */
export interface SceneLeave {
	id: string;
	path: number[][];
}

export type Weather = 'clear' | 'rain' | 'fog';

export interface SceneUpdate {
	entered?: SceneEntity[];
	left?: string[];
	moved?: { id: string; x: number; y: number; facing?: number }[];
	changed?: SceneEntity[];
	sky?: string;
	ambient?: number;
	weather?: Weather;
	leaving?: SceneLeave[];
}

/** How the player's own figure looks without what they wear, and all that can be chosen for it. */
export interface AppearanceChoices {
	look: string;
	/** Nothing is chosen yet, and the player did not ask */
	first: boolean;
	parts: AppearancePart[];
}

export interface AppearancePart {
	key: string;
	/** `colours` is how many colours it takes */
	options: { name: string; colours: number }[];
	colours: string[];
}

export type ServerMessage =
	| { type: 'auth'; protocol: number; playerName: string; isWizard: boolean; features: string[] }
	| { type: 'output'; text: string }
	| { type: 'state'; revision: number; state: GameState }
	| { type: 'scene'; scene: Scene | null }
	| ({ type: 'scene_update' } & SceneUpdate)
	| { type: 'bubble'; actorId: string; text: string }
	| { type: 'input_mode'; secret: boolean }
	| ({ type: 'appearance' } & AppearanceChoices)
	| { type: 'error'; code: string; message: string }
	| { type: 'pong'; t?: number }
	| { type: 'close'; code: number; reason: string };

/** What a closed socket means for the client. */
export type CloseAction = 'retry' | 'signedOut' | 'elsewhere' | 'ended';

export function closeAction(code: number): CloseAction {
	if (code === 4001) return 'signedOut';
	if (code === 4003) return 'elsewhere';
	if (code === 1001 || code === 1006 || code === 1013 || code === 4008) return 'retry';
	return 'ended';
}

/** Half a second, doubling up to 15 seconds, spread a little so that all do not return at once. */
export function retryDelay(attempt: number, random: number = Math.random()): number {
	const base = Math.min(15000, 500 * 2 ** attempt);
	return Math.round(base * (0.8 + 0.4 * random));
}
