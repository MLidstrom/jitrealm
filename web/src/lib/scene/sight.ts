// What stands in the way of seeing the player is faded: walls, doors, windows, trees, tall furniture.
// The one rule for all of it: it is drawn in front, and it covers the head or the upper body.

import type { Point } from './projection.ts';

/** How much is left of what is in the way: enough to see that it is there. */
export const fadedAlpha = 0.45;
const fadeMs = 200;

/** The points that should be seen of someone who stands at a point of the screen: the head and the upper body. */
export function sightPoints(feet: Point, tall: number): Point[] {
	return [
		[-0.07, 0.88],
		[0, 0.95],
		[0.07, 0.88],
		[-0.09, 0.62],
		[0, 0.62],
		[0.09, 0.62]
	].map(([across, up]) => ({ x: feet.x + across * tall, y: feet.y - up * tall }));
}

export const inTheWay = (covers: (at: Point) => boolean, points: Point[]): boolean => points.some(covers);

/** The next alpha on the way to clear or whole. */
export function fadeStep(alpha: number, hidden: boolean, ms: number): number {
	const part = (ms / fadeMs) * (1 - fadedAlpha);
	return hidden ? Math.max(fadedAlpha, alpha - part) : Math.min(1, alpha + part);
}
