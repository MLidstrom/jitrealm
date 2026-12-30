// Walking with the arrow keys: a tap is one step, a key held down goes on until it is let go.
import type { KeyPress } from './controls.ts';

/** The ways of the compass, as on the map and the buttons; north is up to the right in the scene. */
export const stepKeys = { ArrowUp: 'north', ArrowDown: 'south', ArrowLeft: 'west', ArrowRight: 'east' } as const;
export type Way = (typeof stepKeys)[keyof typeof stepKeys];

/** Twice to a step of the server, so that the next step is always asked for in time, and within its limit of ten a second. */
export const askEvery = 125;

export class Walking {
	/** The keys that are down, the last pressed last: that one counts */
	#down: string[] = [];
	#timer: ReturnType<typeof setInterval> | undefined;
	#step: (way: Way) => void;

	constructor(step: (way: Way) => void) {
		this.#step = step;
	}

	/** Whether the key was one to walk with, and is taken care of. `busy`: the key means something else where one is. */
	press(press: KeyPress, busy: boolean): boolean {
		if (busy || press.ctrlKey || press.metaKey || press.altKey || press.shiftKey || !Object.hasOwn(stepKeys, press.key)) return false;
		// The keyboard repeats a key at a pace of its own; one held since before the last stop is not pressed anew
		if (press.repeat || this.#down.includes(press.key)) return true;
		this.#down.push(press.key);
		this.#go();
		clearInterval(this.#timer);
		this.#timer = setInterval(() => this.#go(), askEvery);
		return true;
	}

	release(key: string): void {
		this.#down = this.#down.filter((k) => k !== key);
		if (this.#down.length === 0) this.stop();
	}

	/** Forgets the keys that are down: they have to be pressed again. */
	stop(): void {
		this.#down = [];
		clearInterval(this.#timer);
	}

	#go(): void {
		const key = this.#down.at(-1);
		if (key) this.#step(stepKeys[key as keyof typeof stepKeys]);
	}
}
