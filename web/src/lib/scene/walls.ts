// The camera looks in from the south-east: the walls on that side are cut low so the room shows.

export const lowWall = 0.5;
/** A wall at its full height, high enough for a door that one of the figures can walk through. */
export const tallWall = 3;
/** How much of a wall one wall picture covers; higher up it begins again. */
export const course = 2;

/** How high a wall is drawn, in tile sides. */
export function wallHeight(x: number, y: number, width: number, height: number, tall: number): number {
	return x === width - 1 || y === height - 1 ? Math.min(lowWall, tall) : tall;
}
