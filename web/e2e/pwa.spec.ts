import { expect, test } from '@playwright/test';

test('the manifest names the app and its icons are served', async ({ page, request }) => {
	await page.goto('/');
	const href = await page.locator('link[rel="manifest"]').getAttribute('href');
	const manifest = await (await request.get(href!)).json();
	expect(manifest).toMatchObject({ name: 'JitRealm', display: 'standalone', start_url: '/play' });
	for (const icon of manifest.icons) {
		const response = await request.get(icon.src);
		expect(response.status(), icon.src).toBe(200);
		expect(response.headers()['content-type'], icon.src).toBe('image/png');
	}
});

test('without a connection the offline page is shown, and the game is back when it returns', async ({ page, context }) => {
	await page.goto('/');
	await page.evaluate(() => navigator.serviceWorker.ready);
	// The worker takes over the page on its first start; a reload makes sure it is in charge
	await page.reload();
	await expect.poll(() => page.evaluate(() => !!navigator.serviceWorker.controller)).toBe(true);

	await context.setOffline(true);
	await page.goto('/');
	await expect(page.getByText('No connection to the server')).toBeVisible();

	await context.setOffline(false);
	await page.getByRole('link', { name: 'Try again' }).click();
	await expect(page.getByRole('heading', { name: 'A world that remembers you.' })).toBeVisible();
});
