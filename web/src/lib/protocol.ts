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
		hp: number;
		maxHp: number;
		away: boolean;
		isWizard: boolean;
		inventory: Item[];
		coins: string;
	};
	combat?: { opponent: { name: string; hp: number; maxHp: number } };
	map?: { current: string; places: Place[] };
	social?: Social;
}

export type ServerMessage =
	| { type: 'auth'; protocol: number; playerName: string; isWizard: boolean; features: string[] }
	| { type: 'output'; text: string }
	| { type: 'state'; revision: number; state: GameState }
	| { type: 'input_mode'; secret: boolean }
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
