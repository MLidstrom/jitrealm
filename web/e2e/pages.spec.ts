import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Page } from '@playwright/test';
import { command, playerName, register } from './helpers.ts';

const themes = ['darkblue', 'daylight', 'dusk', 'contrast'] as const;
const sizes = [
	{ name: 'desktop', width: 1440, height: 900 },
	{ name: 'tablet', width: 820, height: 1180 },
	{ name: 'phone', width: 390, height: 844 },
	{ name: 'small-phone', width: 360, height: 800 }
];

async function theme(page: Page, name: (typeof themes)[number]) {
	await page.addInitScript((value) => localStorage.setItem('millbrook.theme', value), name);
}

async function violations(page: Page) {
	const result = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa']).analyze();
	return result.violations.map((v) => `${v.id}: ${v.help} (${v.nodes.length}) ${v.nodes[0]?.target.join(' ')}`);
}

for (const name of themes) {
	test(`the landing page has no accessibility violations, ${name}`, async ({ page }) => {
		await theme(page, name);
		await page.goto('/');
		await expect(page.getByRole('heading', { name: 'JitRealm' })).toBeVisible();
		expect(await violations(page)).toEqual([]);
		await page.getByRole('button', { name: 'Create an account' }).first().click();
		expect(await violations(page)).toEqual([]);
		for (const path of ['/privacy', '/confirm#used']) {
			await page.goto(path);
			await expect(page.getByRole('link', { name: 'Back to the start page' })).toBeVisible();
			expect(await violations(page), path).toEqual([]);
		}
	});

	test(`the play page has no accessibility violations, ${name}`, async ({ page }) => {
		await theme(page, name);
		await register(page, playerName(), true);
		expect(await violations(page), 'appearance').toEqual([]);
		await page.getByRole('button', { name: 'Not now' }).click();
		expect(await violations(page)).toEqual([]);
		await page.getByRole('button', { name: 'Got it' }).click();
		for (const button of ['Open the map', 'Settings']) {
			await page.getByRole('button', { name: button }).click();
			expect(await violations(page), button).toEqual([]);
			await page.keyboard.press('Escape');
		}
		await page.keyboard.press('Control+k');
		expect(await violations(page), 'palette').toEqual([]);
		await page.keyboard.press('Escape');
		for (const menu of ['File', 'View', 'Actions', 'Help']) {
			await page.getByRole('menuitem', { name: menu, exact: true }).click();
			expect(await violations(page), menu).toEqual([]);
			await page.keyboard.press('Escape');
		}
	});
}

// Pictures for the design review: kept as test output, not compared
for (const size of sizes)
	for (const name of ['darkblue', 'daylight', 'dusk'] as const)
		test(`screens, ${size.name}, ${name}`, async ({ page }) => {
			await page.setViewportSize(size);
			await theme(page, name);
			await page.goto('/');
			await expect(page.getByRole('heading', { name: 'JitRealm' })).toBeVisible();
			await page.screenshot({ path: `test-results/screens/landing-${size.name}-${name}.png`, fullPage: true });
			await register(page, playerName());
			// Else it shows the plain shapes that stand in until the art is here
			await expect(page.getByRole('img', { name: /^Scene: / })).toHaveAttribute('data-ready', 'true');
			await page.screenshot({ path: `test-results/screens/play-${size.name}-${name}.png` });
		});

// The room in the mockup, at the mockup's size, to lay beside it (G5.17)
test('screens, the library as in the mockup', async ({ page }) => {
	await page.setViewportSize({ width: 1536, height: 1024 });
	await register(page, playerName());
	await page.getByRole('button', { name: 'Got it' }).click();
	for (const [way, room] of [['south', 'Millbrook Village Square'], ['northeast', 'Millbrook Library']]) {
		await command(page, way);
		await expect(page.getByRole('img', { name: `Scene: ${room}` })).toHaveAttribute('data-ready', 'true');
	}
	await page.screenshot({ path: 'test-results/screens/play-mockup-library.png' });
});

test('the pages write nothing to the console', async ({ page }) => {
	const problems: string[] = [];
	page.on('console', (m) => ['error', 'warning'].includes(m.type()) && problems.push(m.text()));
	page.on('pageerror', (e) => problems.push(e.message));
	await page.goto('/');
	await register(page, playerName());
	await page.getByRole('button', { name: 'Got it' }).click();
	expect(problems).toEqual([]);
});
