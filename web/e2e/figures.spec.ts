import { expect, test } from '@playwright/test';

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
