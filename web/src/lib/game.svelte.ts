import { getSession } from './api';
import type { Span } from './ansi';
import type { Turn } from './controls';
import { closeAction, retryDelay, type AppearanceChoices, type GameState, type Scene, type ServerMessage } from './protocol';
import { addBubble, applySceneUpdate, type Bubble } from './scene';
import { Transcript, type Entry } from './transcript';

export type Status = 'connecting' | 'open' | 'reconnecting' | 'signedOut' | 'elsewhere' | 'ended';

const pingEvery = 25_000;
const pongWithin = 60_000;

/** The connection to the game and what it has told us. It formats and shows; the rules are the server's. */
export class Game {
	status = $state<Status>('connecting');
	world = $state.raw<GameState>({});
	entries = $state.raw<Entry[]>([]);
	/** The room as a scene, null when it has none, and undefined until that is known. */
	scene = $state.raw<Scene | null | undefined>(undefined);
	bubbles = $state.raw<Bubble[]>([]);
	/** What the player can choose to look like, when the server has just told us. */
	appearance = $state.raw<AppearanceChoices | null>(null);
	private noScene?: ReturnType<typeof setTimeout>;
	/** A question from the game that has not ended its line. */
	pending = $state.raw<Span[]>([]);
	/** The next line is a password. */
	secret = $state(false);

	private readonly transcript = new Transcript();
	private socket: WebSocket | null = null;
	private attempt = 0;
	private revision = 0;
	private room = '';
	private lastPong = 0;
	private retryTimer: ReturnType<typeof setTimeout> | undefined;
	private pingTimer: ReturnType<typeof setInterval> | undefined;
	private size = { width: 80, height: 24 };
	private stopped = false;

	connect(): void {
		clearTimeout(this.retryTimer);
		this.drop();
		this.stopped = false;

		const socket = new WebSocket(`${location.origin.replace(/^http/, 'ws')}/ws`, 'jitrealm.v1');
		let opened = false;
		this.socket = socket;
		this.revision = 0;

		socket.onopen = () => {
			opened = true;
			this.lastPong = Date.now();
			this.sendMessage({ type: 'resize', ...this.size });
			this.pingTimer = setInterval(() => this.ping(), pingEvery);
		};
		socket.onmessage = (event) => this.receive(JSON.parse(event.data));
		socket.onclose = (event) => void this.closed(event.code, opened);
	}

	disconnect(): void {
		this.stopped = true;
		clearTimeout(this.retryTimer);
		this.drop();
	}

	send(line: string): void {
		if (this.status !== 'open') return;
		// A password is not shown, but the question before it stays
		if (this.secret) {
			this.transcript.endLine();
			this.publish();
		} else if (line.trim()) {
			this.transcript.echo(line);
			this.publish();
		}
		this.sendMessage({ type: 'input', text: line });
	}

	/** Walk to a cell of the scene; with an exit, go through that door on arrival. */
	walk(x: number, y: number, exit?: string): void {
		if (this.status === 'open') this.sendMessage({ type: 'walk', x, y, exit });
	}

	/** Sit down on the chair or the bench on a cell. */
	sit(x: number, y: number): void {
		if (this.status === 'open') this.sendMessage({ type: 'sit', x, y });
	}

	step(direction: 'north' | 'south' | 'east' | 'west'): void {
		if (this.status === 'open') this.sendMessage({ type: 'step', direction });
	}

	/** A quarter turn where one stands or sits. */
	turn(way: Turn): void {
		if (this.status === 'open') this.sendMessage({ type: 'turn', way });
	}

	/** Ask what there is to choose from; the answer comes in `appearance`. */
	askAppearance(): void {
		if (this.status === 'open') this.sendMessage({ type: 'appearance' });
	}

	setAppearance(look: string): void {
		if (this.status === 'open') this.sendMessage({ type: 'appearance', look });
	}

	/** Not to be asked again. */
	skipAppearance(): void {
		if (this.status === 'open') this.sendMessage({ type: 'appearance', skip: true });
	}

	resize(width: number, height: number): void {
		this.size = { width, height };
		this.sendMessage({ type: 'resize', width, height });
	}

	private sendMessage(message: object): void {
		if (this.socket?.readyState === WebSocket.OPEN) this.socket.send(JSON.stringify(message));
	}

	private ping(): void {
		if (Date.now() - this.lastPong > pongWithin) {
			this.drop();
			this.retry();
			return;
		}
		this.sendMessage({ type: 'ping', t: Date.now() });
	}

	private receive(message: ServerMessage): void {
		switch (message.type) {
			case 'auth':
				this.status = 'open';
				this.attempt = 0;
				this.room = '';
				this.scene = undefined;
				this.bubbles = [];
				break;
			case 'scene':
				clearTimeout(this.noScene);
				this.scene = message.scene;
				break;
			case 'scene_update':
				this.scene = applySceneUpdate(this.scene ?? null, message);
				break;
			case 'bubble':
				this.bubbles = addBubble(this.bubbles, { actorId: message.actorId, text: message.text, at: Date.now() });
				break;
			case 'output':
				this.transcript.write(message.text);
				this.publish();
				break;
			case 'state': {
				// The server says nothing when the first room has no floor plan
				if (this.scene === undefined) {
					clearTimeout(this.noScene);
					this.noScene = setTimeout(() => (this.scene ??= null), 1000);
				}
				if (message.revision <= this.revision) return;
				this.revision = message.revision;
				this.world = message.state;
				const room = message.state.room;
				if (room && room.name !== this.room) {
					this.room = room.name;
					this.transcript.postmark(room.name, room.sky ?? null);
					this.publish();
				}
				break;
			}
			case 'appearance':
				this.appearance = message;
				break;
			case 'input_mode':
				this.secret = message.secret;
				break;
			case 'error':
				// A click on a wall or a key held down needs no line in the text
				if (message.code === 'walk_invalid' || message.code === 'walk_rate_limited') break;
				this.transcript.write(message.message + '\n');
				this.publish();
				break;
			case 'pong':
				this.lastPong = Date.now();
				break;
		}
	}

	private publish(): void {
		this.entries = [...this.transcript.entries];
		this.pending = this.transcript.pending;
	}

	private async closed(code: number, opened: boolean): Promise<void> {
		clearInterval(this.pingTimer);
		this.secret = false;
		if (this.stopped) return;

		let action = closeAction(code);
		// A refused upgrade looks like a lost connection: ask whether we are still logged in
		if (action === 'retry' && !opened) {
			const session = await getSession().catch(() => null);
			if (this.stopped) return;
			if (session && !session.authenticated) action = 'signedOut';
		}

		if (action === 'retry') this.retry();
		else this.status = action;
	}

	private retry(): void {
		this.status = 'reconnecting';
		this.retryTimer = setTimeout(() => this.connect(), retryDelay(this.attempt++));
	}

	// Close without acting on it
	private drop(): void {
		clearInterval(this.pingTimer);
		const socket = this.socket;
		this.socket = null;
		if (!socket) return;
		socket.onopen = socket.onmessage = socket.onclose = null;
		socket.close(1000);
	}
}
