// How someone gets onto a chair or a bench and up from it. One stands on the cell before the seat, steps back to it
// and sinks down; getting up is the same the other way. How far that has come is one number, `down`:
// 0 on the cell before it, 1 with the legs against the seat, 2 seated.

/** How far from the middle of the seat, in cells, the hips are when one stands before it. The feet of the pictures are drawn for this. */
const before = 0.36;
/** Milliseconds for the step back and for sinking down. The step away is a walk, and as fast as one */
const stepBack = 220;
const sink = 300;
const stepAway = 160;

/** The cell one faces, by facing: south, west, north, east */
const ways = [[0, 1], [-1, 0], [0, -1], [1, 0]];

export interface Place {
	x: number;
	y: number;
}

/** The cell that one faces who sits at a place. */
export const cellBefore = (at: Place, facing: number): Place => ({ x: at.x + ways[facing][0], y: at.y + ways[facing][1] });

/** How far down one is `ms` later: on the way to the seat while one is staying, else on the way from it. */
export function sitting(down: number, staying: boolean, ms: number): number {
	let left = ms;
	let now = down;
	while (left > 0 && now !== (staying ? 2 : 0)) {
		// Below 1 it is a step, above it one sinks or rises
		const low = staying ? now >= 1 : now > 1;
		const pace = low ? sink : staying ? stepBack : stepAway;
		const end = staying ? (low ? 2 : 1) : low ? 1 : 0;
		const part = Math.min(Math.abs(end - now), left / pace);
		left -= part * pace;
		now = part === Math.abs(end - now) ? end : now + (staying ? part : -part);
	}
	return now;
}

/** Milliseconds from one's feet to the ground, and up again */
const toGround = 480;

/** How far down to the ground one is `ms` later, from 0 on one's feet to 1 sitting. */
export const lowering = (low: number, staying: boolean, ms: number): number =>
	staying ? Math.min(1, low + ms / toGround) : Math.max(0, low - ms / toGround);

/** Which picture shows that: on one's feet, the two on the way down (0 and 1), or sitting (2). */
export const groundPoseOf = (low: number): 'stands' | 0 | 1 | 2 => (low <= 0.15 ? 'stands' : low < 0.55 ? 0 : low < 1 ? 1 : 2);

/** Where the hips are, that far down. */
export function hipsAt(at: Place, facing: number, down: number): Place {
	const away = down <= 1 ? 1 - (1 - before) * down : before * (2 - down);
	return { x: at.x + ways[facing][0] * away, y: at.y + ways[facing][1] * away };
}

/** Which picture shows it: on one's feet, the two on the way down, or seated. */
export const poseOf = (down: number): 'stands' | 0 | 1 | 'sits' => (down <= 1 ? 'stands' : down < 1.5 ? 0 : down < 2 ? 1 : 'sits');
