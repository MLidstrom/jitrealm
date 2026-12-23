import { parseAnsi, plain, type Span, type Style } from './ansi.ts';

export type Entry =
	| { id: number; kind: 'line'; at: number; spans: Span[]; text: string }
	| { id: number; kind: 'echo'; at: number; text: string }
	| { id: number; kind: 'postmark'; room: string; sky: string | null };

export const maxEntries = 2000;

/** What has been said so far. The server sends pieces of text; a piece need not end a line. */
export class Transcript {
	entries: Entry[] = [];
	private nextId = 1;
	private rest = '';
	private style: Style = plain;

	/** Add text from the game. */
	write(text: string): void {
		const lines = (this.rest + text).split('\n');
		this.rest = lines.pop()!;
		for (const line of lines) this.addLine(line);
		this.trim();
	}

	/** Text whose line has not ended yet, such as a question that waits for an answer. */
	get pending(): Span[] {
		const { spans } = parseAnsi(this.rest, this.style);
		return spans.some((s) => s.text.trim()) ? spans : [];
	}

	/** Add the line the player typed. */
	echo(command: string): void {
		this.endLine();
		this.entries.push({ id: this.nextId++, kind: 'echo', at: Date.now(), text: command });
		this.trim();
	}

	/**
	 * Mark that the player has come to another room. The state arrives after the room's text, so the
	 * mark is put before the line that names the room, when there is one close by.
	 */
	postmark(room: string, sky: string | null): void {
		this.endLine();
		const entry: Entry = { id: this.nextId++, kind: 'postmark', room, sky };
		for (let i = this.entries.length - 1; i >= Math.max(0, this.entries.length - 30); i--) {
			const candidate = this.entries[i];
			if (candidate.kind === 'line' && candidate.text === room) {
				this.entries.splice(i, 0, entry);
				this.trim();
				return;
			}
		}
		this.entries.push(entry);
		this.trim();
	}

	clear(): void {
		this.entries = [];
		this.rest = '';
		this.style = plain;
	}

	/** Keep what has no line end yet as a line of its own. */
	endLine(): void {
		if (!this.rest) return;
		this.addLine(this.rest);
		this.rest = '';
	}

	private addLine(line: string): void {
		const parsed = parseAnsi(line, this.style);
		this.style = parsed.style;
		const text = parsed.spans.map((s) => s.text).join('');
		this.entries.push({ id: this.nextId++, kind: 'line', at: Date.now(), spans: parsed.spans, text });
	}

	private trim(): void {
		if (this.entries.length > maxEntries) this.entries.splice(0, this.entries.length - maxEntries);
	}
}
