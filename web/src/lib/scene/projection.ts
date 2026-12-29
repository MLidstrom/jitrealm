// Cells to the screen and back, 2:1 isometric. A tile side is 128 units, so a floor cell is 256 wide and 128 high.

import { tallWall } from './walls.ts';

export const halfWidth = 128;
export const halfHeight = 64;
export const side = 128;

export interface Point {
	x: number;
	y: number;
}

/** The screen point of a corner of the grid, <code>z</code> tile sides above the floor. */
export function toScreen(x: number, y: number, z = 0): Point {
	return { x: (x - y) * halfWidth, y: (x + y) * halfHeight - z * side };
}

/** The cell whose floor is under a screen point. */
export function toCell(x: number, y: number): Point {
	const across = x / halfWidth;
	const down = y / halfHeight;
	return { x: Math.floor((down + across) / 2), y: Math.floor((down - across) / 2) };
}

export interface Bounds {
	x: number;
	y: number;
	width: number;
	height: number;
}

/** What a room takes up on the screen, with room above for walls of the given height. */
export function roomBounds(width: number, height: number, tall = tallWall): Bounds {
	const x = -height * halfWidth;
	const y = -tall * side;
	return { x, y, width: (width + height) * halfWidth, height: (width + height) * halfHeight - y };
}
