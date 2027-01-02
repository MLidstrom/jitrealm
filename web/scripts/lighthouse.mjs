// Lighthouse on a phone profile, against the test server of the E2E suite (own folders, no database).
// Budget: plan section 5.8. Run: npm run lighthouse
import { chromium } from '@playwright/test';
import * as chromeLauncher from 'chrome-launcher';
import lighthouse from 'lighthouse';
import { linkTo, start, stop, webPort } from '../e2e/server.ts';

const origin = `http://127.0.0.1:${webPort}`;
const budget = { performance: 90, accessibility: 95, 'best-practices': 95, seo: 90 };
// Decided 2026-12-30: starting the graphics engine takes about a second on the slow phone that is simulated
const withScene = 70;

const game = await start();
const chrome = await chromeLauncher.launch({ chromeFlags: ['--headless=new', '--no-sandbox'] });
let failed = false;

/** What a player does who wants no scene: answers the box for their looks and puts the scene away. Lighthouse leaves the choice alone. */
async function hideScene(cookie) {
	const browser = await chromium.connectOverCDP(`http://127.0.0.1:${chrome.port}`);
	const context = browser.contexts()[0];
	const page = await context.newPage();
	await page.setExtraHTTPHeaders({ Cookie: cookie });
	await page.goto(`${origin}/play`);
	await page.getByRole('button', { name: 'Not now' }).click();
	await page.getByRole('button', { name: 'Hide the scene' }).click();
	await page.close();
	await browser.close();
}

try {
	// A player to log in as, for /play
	const name = `Lh${Date.now().toString(36)}`.slice(0, 20);
	const email = `${name.toLowerCase()}@example.com`;
	const post = async (path, body) => {
		const response = await fetch(`${origin}${path}`, {
			method: 'POST',
			headers: { 'content-type': 'application/json', origin },
			body: JSON.stringify(body)
		});
		if (!response.ok) throw new Error(`${path} answered ${response.status}`);
		return response;
	};
	await post('/api/auth/register', { email, name, password: 'correct horse 42' });
	const response = await post('/api/auth/confirm', { token: (await linkTo(game.folder, email)).split('#')[1] });
	const cookie = response.headers.getSetCookie().map((c) => c.split(';')[0]).join('; ');

	for (const [label, path, headers] of [
		['landing', '/', {}],
		['play', '/play', { Cookie: cookie }],
		['no scene', '/play', { Cookie: cookie }]
	]) {
		if (label === 'no scene') await hideScene(cookie);
		const result = await lighthouse(
			`${origin}${path}`,
			{ port: chrome.port, output: 'json', logLevel: 'error', extraHeaders: headers },
			{ extends: 'lighthouse:default', settings: { onlyCategories: Object.keys(budget) } }
		);
		const lines = [];
		for (const [id, category] of Object.entries(result.lhr.categories)) {
			const score = Math.round(category.score * 100);
			// SEO is a budget for the landing page only
			const needed = path === '/play' && id === 'seo' ? 0 : label === 'play' && id === 'performance' ? withScene : budget[id];
			const ok = score >= needed;
			if (!ok) failed = true;
			lines.push(`${id} ${score}${ok ? '' : ` (needs ${needed})`}`);
		}
		// Else the numbers would be of something else than they say
		const drawn = result.lhr.audits['network-requests'].details.items.some(({ url }) => url.includes('/assets/materials/'));
		if (drawn !== (label === 'play')) throw new Error(`${label}: the scene was ${drawn ? '' : 'not '}drawn`);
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
