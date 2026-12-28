// Where the rain and the fog are at a time, in seconds. The drawing is in renderer.ts.

/** A number from 0 to 1 that looks random but is the same for the same index. */
const scatter = (index: number, salt: number) => {
	const value = Math.sin(index * 127.1 + salt * 311.7) * 43758.5453;
	return value - Math.floor(value);
};

/** As many drops as the view has room for, never more than 120, so that a phone keeps up. */
export function rainDrops(time: number, width: number, height: number): { x: number; y: number }[] {
	const count = Math.min(120, Math.round((width * height) / 4000));
	return Array.from({ length: count }, (_, i) => ({
		x: scatter(i, 1) * width,
		y: (scatter(i, 2) * height + time * (380 + 120 * scatter(i, 3))) % height
	}));
}

/** A few wide banks that drift slowly to the side and come in again from the other. */
export function fogBanks(time: number, width: number, height: number): { x: number; y: number; rx: number; ry: number }[] {
	return Array.from({ length: 5 }, (_, i) => {
		const rx = width * (0.2 + 0.15 * scatter(i, 4));
		const across = width + 2 * rx;
		return {
			x: ((scatter(i, 5) * across + time * (8 + 10 * scatter(i, 6))) % across) - rx,
			y: ((i + 0.5) / 5) * height,
			rx,
			ry: height * 0.12
		};
	});
}
