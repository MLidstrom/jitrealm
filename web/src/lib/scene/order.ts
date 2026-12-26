// What is drawn before what. Each thing stands on a rectangle of cells.

export interface Footprint {
	x: number;
	y: number;
	w: number;
	d: number;
}

// Behind: wholly to the west or north of the other
const behind = (a: Footprint, b: Footprint) => a.x + a.w <= b.x || a.y + a.d <= b.y;

// Only things that share some width of the screen can cover each other
const overlaps = (a: Footprint, b: Footprint) => a.x - (a.y + a.d) < b.x + b.w - b.y && b.x - (b.y + b.d) < a.x + a.w - a.y;

const depth = (f: Footprint) => f.x + f.w / 2 + f.y + f.d / 2;

/** The items from the furthest to the nearest. */
export function drawOrder<T extends Footprint>(items: T[]): T[] {
	const sorted = [...items].sort((a, b) => depth(a) - depth(b));
	const waits = sorted.map(() => 0);
	const after: number[][] = sorted.map(() => []);
	for (let i = 0; i < sorted.length; i++)
		for (let j = 0; j < sorted.length; j++) {
			const a = sorted[i];
			const b = sorted[j];
			if (i !== j && overlaps(a, b) && behind(a, b) && !behind(b, a)) {
				after[i].push(j);
				waits[j]++;
			}
		}

	const result: T[] = [];
	const done = sorted.map(() => false);
	while (result.length < sorted.length) {
		// The furthest of those that wait for nothing; should things ever wait for each other, the furthest left
		let next = waits.findIndex((n, i) => n === 0 && !done[i]);
		if (next < 0) next = done.indexOf(false);
		done[next] = true;
		result.push(sorted[next]);
		for (const j of after[next]) waits[j]--;
	}
	return result;
}
