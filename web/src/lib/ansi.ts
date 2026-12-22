// The game colours its text with ANSI codes. Only the ones below become classes; every other escape
// sequence is thrown away, and the text is never treated as HTML.

export interface Span {
	text: string;
	classes: string;
}

export interface Style {
	bold: boolean;
	dim: boolean;
	italic: boolean;
	underline: boolean;
	color: string | null;
}

export const plain: Style = { bold: false, dim: false, italic: false, underline: false, color: null };

const colors = ['black', 'red', 'green', 'yellow', 'blue', 'magenta', 'cyan', 'white'];

// CSI sequences, other two-character escapes, and control characters except tab
const escapes = /\x1b\[([0-9;:?]*)([@-~])|\x1b[^\[]?|[\x00-\x08\x0b-\x1a\x1c-\x1f\x7f]/g;

function colorOf(index: number): string | null {
	if (index === 8) return 'gray';
	return index >= 0 && index < 16 ? colors[index % 8] : null;
}

function apply(style: Style, parameters: string): Style {
	const codes = parameters === '' ? [0] : parameters.split(';').map(Number);
	let next = { ...style };

	for (let i = 0; i < codes.length; i++) {
		const code = codes[i];
		if (code === 0) next = { ...plain };
		else if (code === 1) next.bold = true;
		else if (code === 2) next.dim = true;
		else if (code === 3) next.italic = true;
		else if (code === 4) next.underline = true;
		else if (code === 22) next.bold = next.dim = false;
		else if (code === 23) next.italic = false;
		else if (code === 24) next.underline = false;
		else if (code >= 30 && code <= 37) next.color = colors[code - 30];
		else if (code === 39) next.color = null;
		else if (code >= 90 && code <= 97) next.color = colorOf(code - 90 + 8);
		else if (code === 38 || code === 48) {
			// Extended colours: the first sixteen are known, the rest are left uncoloured
			const extended = codes[i + 1] === 5 ? 2 : codes[i + 1] === 2 ? 4 : 0;
			if (code === 38 && extended === 2) next.color = colorOf(codes[i + 2]);
			i += extended;
		}
	}

	return next;
}

function classesOf(style: Style): string {
	return [
		style.bold && 'ansi-bold',
		style.dim && 'ansi-dim',
		style.italic && 'ansi-italic',
		style.underline && 'ansi-underline',
		style.color && `ansi-fg-${style.color}`
	]
		.filter(Boolean)
		.join(' ');
}

/** One line as spans, and the style that carries on to the next line. */
export function parseAnsi(line: string, style: Style = plain): { spans: Span[]; style: Style } {
	const spans: Span[] = [];
	let at = 0;

	const add = (text: string) => {
		if (!text) return;
		const classes = classesOf(style);
		const last = spans.at(-1);
		if (last && last.classes === classes) last.text += text;
		else spans.push({ text, classes });
	};

	for (const match of line.matchAll(escapes)) {
		add(line.slice(at, match.index));
		at = match.index + match[0].length;
		if (match[2] === 'm') style = apply(style, match[1]);
	}

	add(line.slice(at));
	return { spans, style };
}
