// What could come next on the command line: commands first, then what the room and the pack offer.

import type { GameState } from './protocol.ts';

export interface Command {
	name: string;
	aliases: string[];
	usage: string;
	description: string;
	wizardOnly: boolean;
}

export interface Completion {
	/** The whole line, should this one be chosen. */
	line: string;
	label: string;
	hint: string;
}

/** The name a command takes: without "a", "an" or "the". */
export function target(name: string): string {
	return name.replace(/^(a|an|the) /i, '');
}

type Source = 'exits' | 'present' | 'things' | 'pack';

const sources: Record<string, Source[]> = {
	go: ['exits'],
	look: ['present', 'pack'],
	examine: ['present', 'pack'],
	read: ['present', 'pack'],
	consider: ['present'],
	kill: ['present'],
	tell: ['present'],
	get: ['things'],
	drop: ['pack'],
	equip: ['pack'],
	unequip: ['pack'],
	eat: ['pack'],
	drink: ['pack'],
	use: ['pack']
};

export const maxCompletions = 6;

function names(source: Source, world: GameState): string[] {
	switch (source) {
		case 'exits':
			return world.room?.exits.map((e) => e.direction) ?? [];
		case 'present':
			return world.room?.present.map((p) => target(p.name)) ?? [];
		case 'things':
			return world.room?.present.filter((p) => p.kind === 'thing').map((p) => target(p.name)) ?? [];
		case 'pack':
			return world.player?.inventory.map((i) => target(i.name)) ?? [];
	}
}

export function complete(line: string, commands: Command[], world: GameState): Completion[] {
	const text = line.trimStart();
	if (!text) return [];

	const space = text.indexOf(' ');
	if (space < 0) {
		const typed = text.toLowerCase();
		return commands
			.filter((c) => c.name.startsWith(typed) && c.name !== typed)
			.sort((a, b) => a.name.localeCompare(b.name))
			.slice(0, maxCompletions)
			.map((c) => ({ line: c.name + ' ', label: c.name, hint: c.description }));
	}

	const verb = text.slice(0, space).toLowerCase();
	const command = commands.find((c) => c.name === verb || c.aliases.includes(verb));
	const wanted = sources[command?.name ?? verb];
	if (!wanted) return [];

	const typed = text.slice(space + 1).toLowerCase();
	const found = new Set(wanted.flatMap((source) => names(source, world)));
	return [...found]
		.filter((n) => n.toLowerCase().startsWith(typed) && n.toLowerCase() !== typed)
		.slice(0, maxCompletions)
		.map((n) => ({ line: `${text.slice(0, space)} ${n}`, label: n, hint: '' }));
}
