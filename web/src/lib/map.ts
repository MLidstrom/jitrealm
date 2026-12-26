// Where the visited rooms sit on the page. Rooms the server has no coordinates for are listed apart.

import type { Place } from './protocol.ts';

export const cell = 90;
export const margin = 50;

export interface Laid {
	place: Place;
	x: number;
	y: number;
}

export interface Layout {
	placed: Laid[];
	loose: Place[];
	width: number;
	height: number;
}

/** Only the level the player is on is drawn; north is up, so a larger y is further up. */
export function layout(places: Place[], current: string): Layout {
	const here = places.find((p) => p.id === current);
	const level = here?.z ?? 0;
	const onMap = places.filter((p) => typeof p.x === 'number' && typeof p.y === 'number');
	const drawn = onMap.filter((p) => (p.z ?? 0) === level);
	const loose = places.filter((p) => !onMap.includes(p));
	if (drawn.length === 0) return { placed: [], loose, width: 0, height: 0 };

	const xs = drawn.map((p) => p.x as number);
	const ys = drawn.map((p) => p.y as number);
	const minX = Math.min(...xs);
	const maxY = Math.max(...ys);
	const placed = drawn.map((place) => ({
		place,
		x: margin + ((place.x as number) - minX) * cell,
		y: margin + (maxY - (place.y as number)) * cell
	}));
	return {
		placed,
		loose,
		width: margin * 2 + (Math.max(...xs) - minX) * cell,
		height: margin * 2 + (maxY - Math.min(...ys)) * cell
	};
}

/** A line for each link that has both ends on the drawn level. */
export function lines(placed: Laid[], links: [string, string][]): { from: Laid; to: Laid }[] {
	const at = new Map(placed.map((p) => [p.place.id, p]));
	return links.flatMap(([a, b]) => {
		const from = at.get(a);
		const to = at.get(b);
		return from && to ? [{ from, to }] : [];
	});
}
