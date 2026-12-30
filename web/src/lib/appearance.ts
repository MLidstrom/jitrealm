// What is chosen in the box for one's looks: for each part of the body or the clothes, the choice and its colours.
import type { AppearancePart } from './protocol.ts';

export type Chosen = Record<string, string[]>;

/** The line of the server, such as `man_normal;skin=tan;hair=short/brown`, taken apart. */
export function readLook(look: string): Chosen {
	const [body, ...rest] = look.split(';');
	return { body: [body], ...Object.fromEntries(rest.map((piece) => piece.split('=')).map(([key, value]) => [key, value.split('/')])) };
}

export const writeLook = (chosen: Chosen, parts: AppearancePart[]): string =>
	parts.map(({ key }) => (key === 'body' ? chosen.body[0] : `${key}=${chosen[key].join('/')}`)).join(';');

export const coloursTaken = (part: AppearancePart, option: string): number => part.options.find((o) => o.name === option)?.colours ?? 0;

/** Another choice for a part. The colours stay; one that is new follows the first, as in the command `appearance`. */
export function choose(chosen: Chosen, part: AppearancePart, option: string): Chosen {
	const before = chosen[part.key].slice(1);
	const colours = Array.from({ length: coloursTaken(part, option) }, (_, i) => before[i] ?? before[0] ?? part.colours[0]);
	return { ...chosen, [part.key]: [option, ...colours] };
}

/** Another colour for a part: the first, or the second. */
export const dye = (chosen: Chosen, key: string, which: number, colour: string): Chosen => ({ ...chosen, [key]: chosen[key].with(which + 1, colour) });
