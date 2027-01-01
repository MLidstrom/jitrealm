// How a figure crosses the floor. The server says which cell one is in, a cell at a time and never quite evenly; here it
// becomes one even movement. No browser and no Pixi.

interface Cell {
	x: number;
	y: number;
}

export interface Mover extends Cell {
	/** The cell it is on its way to */
	to: Cell;
	/** From 0 standing to 1 at full speed */
	speed: number;
}

/** Milliseconds for a step: WalkService.StepTime on the server */
export const stepMs = 250;
/** Setting off takes this long. It leaves one half as far behind the server, so that a step that comes late is still in time. */
const setOff = 200;
/** How many cells one may have ahead before one hurries: the next step, what one is behind, and a step that came early */
const ahead = 1.7;

/** Moves it on by `ms`, through as many cells as it has time for, and gives how far it came. `next` gives the cell after the one it has reached, `waiting` how many such there are. */
export function advance(m: Mover, ms: number, next: () => Cell | undefined, waiting = 0): number {
	const left = () => Math.hypot(m.to.x - m.x, m.to.y - m.y);
	if (left() === 0) {
		const cell = next();
		if (!cell) {
			m.speed = Math.max(0, m.speed - ms / setOff);
			return 0;
		}
		m.to = cell;
		waiting = Math.max(0, waiting - 1);
	}
	const before = m.speed;
	m.speed = Math.min(1, before + ms / setOff);
	const hurry = 1 + 0.5 * Math.max(0, left() + waiting - ahead);
	const way = (ms / stepMs) * ((before + m.speed) / 2) * hurry;
	let rest = way;
	while (rest > 0) {
		const far = left();
		if (far > rest) {
			m.x += ((m.to.x - m.x) * rest) / far;
			m.y += ((m.to.y - m.y) * rest) / far;
			return way;
		}
		rest -= far;
		m.x = m.to.x;
		m.y = m.to.y;
		const cell = next();
		if (!cell) break;
		m.to = cell;
	}
	return way - rest;
}
