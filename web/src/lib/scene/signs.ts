// Names and speech over people who stand close together: none lies on another.

/** What a sign takes up on the screen: the middle and the bottom of it, and its size. */
export interface Sign {
	x: number;
	bottom: number;
	width: number;
	height: number;
}

const gap = 2;

/** How far each sign is lifted to be clear of those before it in the list, which keep their places. */
export function liftsOf(signs: Sign[]): number[] {
	const placed: Sign[] = [];
	return signs.map((sign) => {
		const beside = placed.filter((other) => Math.abs(other.x - sign.x) < (other.width + sign.width) / 2);
		let bottom = sign.bottom;
		// From the lowest up, so that one lift does not bring it onto another that was passed
		for (const other of beside.sort((a, b) => b.bottom - a.bottom))
			if (bottom > other.bottom - other.height - gap && bottom - sign.height < other.bottom + gap) bottom = other.bottom - other.height - gap;
		placed.push({ ...sign, bottom });
		return sign.bottom - bottom;
	});
}

/** The lift on the way to where it should be, so that a sign glides and does not jump. */
export const glide = (from: number, to: number, ms: number): number => (Math.abs(to - from) < 0.5 ? to : from + (to - from) * Math.min(1, ms / 120));
