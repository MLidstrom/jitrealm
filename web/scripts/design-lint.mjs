// Mechanical part of the design rules, plan section 2.12. Run: npm run design:lint
import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join, relative, sep } from 'node:path';

const root = new URL('../src/', import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1');
const tokens = join(root, 'app.css');

const fonts = /\b(Inter|Space Grotesk|Fraunces|Playfair Display|JetBrains Mono)\b/;
const mood = /(?<![a-z])(ember|parchment|ink-ember)(?![a-z])/i;
const rawColour = /#[0-9a-fA-F]{3,8}\b|\b(?:rgb|hsl)a?\(/;
const visual = /gradient|backdrop-filter|border-radius:\s*999px/;
const words =
	/\b(seamless|robust|elevate|unleash|delve|embark|magical|journey|realm|cutting-edge|game-changing|revolutionary|effortless|leverage|empower|oops|whoops)\b|not just|inte bara/i;
const emoji = /[\u{1F300}-\u{1FAFF}\u{2600}-\u{27BF}]/u;
const dash = /[—–]|…/;

/** @type {string[]} */
const hits = [];
const report = (file, line, rule, text) => hits.push(`${relative(join(root, '..'), file).split(sep).join('/')}:${line}  ${rule}  ${text.trim().slice(0, 100)}`);

function* files(dir) {
	for (const name of readdirSync(dir)) {
		const path = join(dir, name);
		if (statSync(path).isDirectory()) yield* files(path);
		else if (/\.(svelte|ts|css)$/.test(name)) yield path;
	}
}

// Only the three typefaces of the plan may be installed
const allowedFonts = ['@fontsource-variable/bricolage-grotesque', '@fontsource-variable/public-sans', '@fontsource/ibm-plex-mono'];
const manifest = JSON.parse(readFileSync(new URL('../package.json', import.meta.url), 'utf8'));
for (const name of Object.keys({ ...manifest.dependencies, ...manifest.devDependencies }))
	if (name.startsWith('@fontsource') && !allowedFonts.includes(name)) hits.push(`package.json  font-package  ${name}`);

/** Strings of en.ts: the copy the player reads. */
function strings(source) {
	return [...source.matchAll(/'((?:[^'\\\n]|\\.)*)'|`((?:[^`\\]|\\.)*)`/g)].map((m) => ({
		text: m[1] ?? m[2],
		line: source.slice(0, m.index).split('\n').length
	}));
}

for (const file of files(root)) {
	const source = readFileSync(file, 'utf8');
	const lines = source.split('\n');
	const isTokens = file === tokens;
	const isCopy = /i18n[\\/](en|sv)\.ts$/.test(file);

	lines.forEach((line, i) => {
		const code = line.replace(/\/\/.*$/, '').replace(/\/\*.*?\*\//g, '');
		if (fonts.test(code)) report(file, i + 1, 'font', line);
		if (mood.test(code)) report(file, i + 1, 'mood-name', line);
		if (!isTokens && rawColour.test(code)) report(file, i + 1, 'raw-colour', line);
		if (visual.test(code)) report(file, i + 1, 'visual', line);
		if (emoji.test(line)) report(file, i + 1, 'emoji', line);
		if (dash.test(code)) report(file, i + 1, 'dash-or-ellipsis', line);
	});

	if (isCopy)
		for (const { text, line } of strings(source)) {
			if (words.test(text)) report(file, line, 'banned-word', text);
			if (text.includes('!')) report(file, line, 'exclamation', text);
		}
}

if (hits.length) {
	console.error(hits.join('\n'));
	console.error(`\n${hits.length} hit(s) against the design rules (docs/plan_web_mobile_client_2026-12-21.md, 2.12)`);
	process.exit(1);
}
console.log('design:lint: no hits');
