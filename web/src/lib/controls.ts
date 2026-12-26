// The direction buttons and the shortcut keys: what they stand for, without any page.

export const directions = ['north', 'west', 'east', 'south', 'up', 'down'] as const;
export type Direction = (typeof directions)[number];

export interface PadButton {
	direction: Direction;
	open: boolean;
}

/** The four compass buttons are always there; up and down only when the room has such a way. */
export function padButtons(exits: { direction: string }[]): PadButton[] {
	const open = new Set(exits.map((e) => e.direction));
	return directions
		.map((direction) => ({ direction, open: open.has(direction) }))
		.filter((b) => b.open || (b.direction !== 'up' && b.direction !== 'down'));
}

/** Ways out that the buttons have no place for, such as northeast or "in". */
export function isOtherExit(direction: string): boolean {
	return !(directions as readonly string[]).includes(direction);
}

/**
 * The item a key moves to in a list of so many, or null for a key that does not move. The arrows go
 * around the ends; which pair of arrows counts depends on whether the list lies flat or stands.
 */
export function menuMove(key: string, index: number, count: number, flat: boolean): number | null {
	if (count === 0) return null;
	if (key === 'Home') return 0;
	if (key === 'End') return count - 1;
	if (key === (flat ? 'ArrowRight' : 'ArrowDown')) return (index + 1) % count;
	if (key === (flat ? 'ArrowLeft' : 'ArrowUp')) return (index - 1 + count) % count;
	return null;
}

export const shortcuts = { i: 'inventory', s: 'score', h: 'help' } as const;

export interface KeyPress {
	key: string;
	ctrlKey?: boolean;
	metaKey?: boolean;
	altKey?: boolean;
	repeat?: boolean;
}

/**
 * The command a key stands for, or null. Keys are only shortcuts while nobody is typing: not in a
 * field or a list to pick from, and not while a dialog is open.
 */
export function shortcutFor(press: KeyPress, typing: boolean): string | null {
	if (typing || press.ctrlKey || press.metaKey || press.altKey || press.repeat) return null;
	const key = press.key.toLowerCase();
	return Object.hasOwn(shortcuts, key) ? shortcuts[key as keyof typeof shortcuts] : null;
}
