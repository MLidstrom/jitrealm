import { expect, test, type Page } from '@playwright/test';
import { command, password, playerName, register } from './helpers.ts';

// People put together from parts, on the page where each part can be changed (plan of the modular characters, K2)
// The service worker would fetch the picture that is held up here past the test
test.use({ serviceWorkers: 'block', viewport: { width: 1200, height: 1100 }, contextOptions: { reducedMotion: 'reduce' } });

test('new clothes come on without the figure going away first', async ({ page }) => {
	const wrong: string[] = [];
	// From the test itself: pictures taken of the scene, and the service worker that is kept out
	const ours = /GL Driver Message|Service Worker registration blocked/;
	page.on('console', (m) => ['warning', 'error'].includes(m.type()) && !ours.test(m.text()) && wrong.push(m.text()));
	page.on('pageerror', (e) => wrong.push(String(e)));
	await page.goto('/design/figures');
	const scene = page.getByRole('img', { name: 'Scene: Figures' });
	await page.getByLabel('Walk').uncheck();
	await expect(scene).toHaveAttribute('data-ready', 'true');
	// Past the last frame that was asked for before
	const look = async () => {
		await page.waitForTimeout(300);
		return (await scene.screenshot()).toString('base64');
	};
	const before = await look();

	let let_go = () => {};
	const held = new Promise<void>((resolve) => (let_go = resolve));
	await page.route('**/tunic_woman_normal.webp', async (route) => {
		await held;
		await route.continue();
	});
	await page.getByLabel('top', { exact: true }).selectOption('tunic');
	await expect(scene).not.toHaveAttribute('data-ready', 'true');
	expect(await look()).toBe(before);
	let_go();
	await expect(scene).toHaveAttribute('data-ready', 'true');
	expect(await look()).not.toBe(before);

	// Many changes in a row let go of the old pictures without a word
	for (const colour of ['red', 'blue', 'green', 'yellow', 'plum']) await page.getByLabel('top colour').selectOption(colour);
	await page.getByLabel('hat', { exact: true }).selectOption('straw_hat');
	await page.getByLabel('Body').selectOption('man_normal');
	await expect(scene).toHaveAttribute('data-ready', 'true');
	await page.waitForTimeout(300);
	expect(wrong).toEqual([]);
});

// The looks that a page has been told of, by the name of the one who has it
const watch = (on: Page) => {
	const looks = new Map<string, string>();
	on.on('websocket', (socket) =>
		socket.on('framereceived', ({ payload }) => {
			const m = JSON.parse(String(payload));
			for (const e of [...(m.scene?.entities ?? []), ...(m.entered ?? []), ...(m.changed ?? [])])
				if (e.look) looks.set(e.name, e.look);
		})
	);
	return looks;
};

test('two players see each other as each has chosen to look, also after logging in again', async ({ page, browser }) => {
	const [ann, bo] = [playerName(), playerName()];
	const seenByAnn = watch(page);
	await register(page, ann);
	const other = await (await browser.newContext({ baseURL: 'http://127.0.0.1:8180' })).newPage();
	const seenByBo = watch(other);
	await register(other, bo);

	await command(page, 'appearance body woman_normal');
	await command(page, 'appearance hair braid auburn');
	await command(other, 'appearance beard full_beard');
	for (const seen of [seenByAnn, seenByBo]) {
		await expect.poll(() => seen.get(ann)).toContain('woman_normal;skin=tan;face=1;hair=braid/auburn');
		await expect.poll(() => seen.get(bo)).toContain('beard=full_beard');
	}

	await page.getByRole('button', { name: 'Settings' }).click();
	await page.getByRole('button', { name: 'Sign out' }).click();
	await expect(page).toHaveURL(/\/$/);
	seenByAnn.clear();
	await page.getByLabel('Name', { exact: true }).fill(ann);
	await page.getByLabel('Password', { exact: true }).fill(password);
	await page.locator('form').getByRole('button', { name: 'Log in' }).click();
	await expect(page).toHaveURL(/\/play$/);
	await expect.poll(() => seenByAnn.get(ann)).toContain('hair=braid/auburn');
	await other.context().close();
});

test('a hat bought in the shop is seen by the others as soon as it is put on', async ({ page, browser }) => {
	const [ann, bo] = [playerName(), playerName()];
	await register(page, ann);
	const other = await (await browser.newContext({ baseURL: 'http://127.0.0.1:8180' })).newPage();
	const seenByBo = watch(other);
	await register(other, bo);
	// Tom in the square has such a hat, so the picture may come before Ann puts hers on
	const picture = other.waitForResponse('**/straw_hat.webp');
	for (const who of [page, other]) {
		await command(who, 'south');
		await expect(who.getByRole('heading', { name: 'Village Square' }).first()).toBeVisible();
		await command(who, 'east');
		await expect(who.getByRole('heading', { name: 'General Store' }).first()).toBeVisible();
	}
	await expect.poll(() => seenByBo.get(ann)).toBeTruthy();
	expect(seenByBo.get(ann)).not.toContain('head=');

	await command(page, 'buy hat');
	await expect(page.getByRole('log')).toContainText('You purchase a straw hat');
	await command(page, 'equip hat');
	await expect.poll(() => seenByBo.get(ann)).toContain('head=straw_hat/straw/');
	expect((await picture).ok()).toBe(true);

	await command(page, 'sell hat');
	await expect.poll(() => seenByBo.get(ann)).not.toContain('head=');
	await other.context().close();
});
