// Lighthouse on a phone profile, against the test server of the E2E suite (own folders, no database).
// Budget: plan section 5.8. Run: npm run lighthouse
import * as chromeLauncher from 'chrome-launcher';
import lighthouse from 'lighthouse';
import { start, stop, webPort } from '../e2e/server.ts';

const origin = `http://127.0.0.1:${webPort}`;
const budget = { performance: 90, accessibility: 95, 'best-practices': 95, seo: 90 };

const game = await start();
const chrome = await chromeLauncher.launch({ chromeFlags: ['--headless=new', '--no-sandbox'] });
let failed = false;

try {
	// A player to log in as, for /play
	const name = `Lh${Date.now().toString(36)}`.slice(0, 20);
	const response = await fetch(`${origin}/api/auth/register`, {
		method: 'POST',
		headers: { 'content-type': 'application/json', origin },
		body: JSON.stringify({ name, password: 'correct horse 42', rememberMe: false })
	});
	if (!response.ok) throw new Error(`could not register a player (${response.status})`);
	const cookie = response.headers.getSetCookie().map((c) => c.split(';')[0]).join('; ');

	for (const [label, path, headers] of [
		['landing', '/', {}],
		['play', '/play', { Cookie: cookie }]
	]) {
		const result = await lighthouse(
			`${origin}${path}`,
			{ port: chrome.port, output: 'json', logLevel: 'error', extraHeaders: headers },
			{ extends: 'lighthouse:default', settings: { onlyCategories: Object.keys(budget) } }
		);
		const lines = [];
		for (const [id, category] of Object.entries(result.lhr.categories)) {
			const score = Math.round(category.score * 100);
			// SEO is a budget for the landing page only
			const needed = label === 'play' && id === 'seo' ? 0 : budget[id];
			const ok = score >= needed;
			if (!ok) failed = true;
			lines.push(`${id} ${score}${ok ? '' : ` (needs ${needed})`}`);
		}
		console.log(`${label.padEnd(8)} ${lines.join('   ')}`);
		for (const audit of Object.values(result.lhr.audits))
			if (audit.score !== null && audit.score < 0.9 && audit.scoreDisplayMode !== 'informative' && audit.scoreDisplayMode !== 'notApplicable')
				console.log(`           - ${audit.id}: ${audit.title}${audit.displayValue ? ` (${audit.displayValue})` : ''}`);
		if (process.env.LH_DETAILS)
			for (const id of ['layout-shifts', 'largest-contentful-paint-element'])
				for (const item of result.lhr.audits[id]?.details?.items ?? []) console.log(`             ${id}: ${JSON.stringify(item).slice(0, 400)}`);
	}
} finally {
	await chrome.kill();
	stop(game);
}
process.exit(failed ? 1 : 0);
