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
