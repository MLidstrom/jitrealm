import AxeBuilder from '@axe-core/playwright';
import { expect, test } from '@playwright/test';
import { command, playerName, register } from './helpers.ts';

test('the sample scene is drawn under the content security policy and a click gives the cell', async ({ page }) => {
	const errors: string[] = [];
	page.on('console', (m) => (m.type() === 'error' || m.text().includes('cannot be drawn')) && errors.push(m.text()));
	page.on('pageerror', (e) => errors.push(e.message));
	await page.setViewportSize({ width: 1200, height: 900 });
	await page.goto('/design/scene');
	const scene = page.getByRole('img', { name: 'Scene: Sample room' });
	await expect(scene).toHaveAttribute('data-ready', 'true');
	await page.screenshot({ path: 'test-results/screens/scene-sample.png' });

	// The middle of a 15 x 15 room is the middle of the floor diamond, which the walls leave below the middle of the view
	const box = (await scene.boundingBox())!;
	const scale = Math.min(box.width / 3840, box.height / 2176);
	const middle = (x: number, y: number) => ({
		x: box.width / 2 + (x - y) * 128 * scale,
		y: (box.height - 2176 * scale) / 2 + (256 + (x + y + 1) * 64) * scale
	});
	await scene.click({ position: middle(10, 8) });
	await expect(page.getByRole('status')).toHaveText('10, 8');
	await scene.click({ position: middle(7, 0) });
	await expect(page.getByRole('status')).toHaveText('7, 0, north');

	// A figure opens a menu; its body stands above the middle of its cell
	const floor = middle(7, 6);
	await scene.click({ position: { x: floor.x, y: floor.y - 70 * scale } });
	await page.getByRole('menuitem', { name: 'Examine' }).click();
	await expect(page.locator('code')).toHaveText('look at Innkeeper');
	await expect(page.getByRole('menu')).toBeHidden();

	// A person can be talked to and given things; only one that may be attacked offers that
	const figure = async (x: number, y: number) => {
		const at = middle(x, y);
		await scene.click({ position: { x: at.x, y: at.y - 70 * scale } });
	};
	await figure(7, 6);
	await expect(page.getByRole('menuitem')).toHaveText(['Examine', 'Talk', 'Give']);
	await page.getByRole('menuitem', { name: 'Talk' }).click();
	await expect(page.locator('code')).toHaveText('tell Innkeeper');
	await figure(10, 10);
	await expect(page.getByRole('menuitem')).toHaveText(['Examine', 'Talk', 'Give', 'Attack']);
	await page.getByRole('menuitem', { name: 'Attack' }).click();
	await expect(page.locator('code')).toHaveText('kill rat');
	expect(errors).toEqual([]);
});

test('on a phone a room without a floor plan is text only, and a scene takes at most 45 percent', async ({ page }) => {
	await page.setViewportSize({ width: 360, height: 800 });
	await register(page, playerName());
	await page.getByRole('button', { name: 'Got it' }).click();
	const scene = page.getByRole('img', { name: /^Scene: / });
	await expect(scene).toHaveAttribute('data-ready', 'true');

	// North of the start room is the meadow, which has no floor plan.
	await page.getByRole('button', { name: 'north', exact: true }).click();
	await expect(scene).toBeHidden();

	await page.getByRole('button', { name: 'south', exact: true }).click();
	await expect(scene).toHaveAttribute('data-ready', 'true');
	expect((await scene.boundingBox())!.height).toBeLessThanOrEqual(800 * 0.45);
	await page.screenshot({ path: 'test-results/screens/scene-phone.png' });
});

test('everything in the scene can be reached and used with the keyboard', async ({ page }) => {
	await page.setViewportSize({ width: 1200, height: 900 });
	await page.goto('/design/scene');
	const scene = page.getByRole('img', { name: 'Scene: Sample room' });
	await expect(scene).toHaveAttribute('data-ready', 'true');
	await expect(scene).toHaveAccessibleDescription(/^In the scene: .*Innkeeper.*Door north/);

	const list = page.getByRole('toolbar', { name: 'Things in the scene' });
	const stops = list.locator('button[tabindex="0"]');
	await expect(stops).toHaveCount(1);
	await stops.focus();
	await page.screenshot({ path: 'test-results/screens/scene-keyboard.png' });

	// Enter opens the menu, the arrows move in it, and Escape goes back to where one was
	await list.getByRole('button', { name: 'Innkeeper' }).focus();
	await page.keyboard.press('Enter');
	await expect(page.getByRole('menuitem', { name: 'Examine' })).toBeFocused();
	await page.keyboard.press('ArrowDown');
	await expect(page.getByRole('menuitem', { name: 'Talk' })).toBeFocused();
	await page.keyboard.press('Escape');
	await expect(page.getByRole('menu')).toBeHidden();
	await expect(list.getByRole('button', { name: 'Innkeeper' })).toBeFocused();
	await page.keyboard.press('Enter');
	await page.keyboard.press('Enter');
	await expect(page.locator('code')).toHaveText('look at Innkeeper');
	await expect(list.getByRole('button', { name: 'Innkeeper' })).toBeFocused();

	await page.keyboard.press('End');
	await page.keyboard.press('Home');
	await expect(list.getByRole('button').first()).toBeFocused();

	// A door is walked to at once
	await list.getByRole('button', { name: 'Door north' }).focus();
	await page.keyboard.press('Enter');
	await expect(page.getByRole('status')).toHaveText(/north$/);

	const result = await new AxeBuilder({ page }).include('.frame').analyze();
	expect(result.violations).toEqual([]);
});

test('walking between rooms does not pile up memory', async ({ page }) => {
	test.setTimeout(180_000);
	const warnings: string[] = [];
	page.on('console', (m) => /WebGL|context/i.test(m.text()) && warnings.push(m.text()));
	await page.setViewportSize({ width: 1200, height: 900 });
	await register(page, playerName());
	await page.getByRole('button', { name: 'Got it' }).click();
	const scene = page.getByRole('img', { name: /^Scene: / });
	const cdp = await page.context().newCDPSession(page);
	const used = async () => {
		await cdp.send('HeapProfiler.collectGarbage');
		const { usedSize } = await cdp.send('Runtime.getHeapUsage');
		const { nodes, jsEventListeners } = await cdp.send('Memory.getDOMCounters');
		return { megabytes: usedSize / 1_048_576, nodes, listeners: jsEventListeners };
	};

	// South and back is another room with a scene; north is the meadow, where the scene is closed
	for (const [away, back, closes] of [['south', 'north', false], ['north', 'south', true]] as const) {
		const walk = async (times: number) => {
			for (let i = 0; i < times; i++) {
				const before = await scene.getAttribute('aria-label');
				await command(page, away);
				if (closes) await expect(scene).toBeHidden();
				else await expect(scene).not.toHaveAttribute('aria-label', before!);
				await command(page, back);
				await expect(scene).toHaveAttribute('aria-label', before!);
				await expect(scene).toHaveAttribute('data-ready', 'true');
			}
		};
		await expect(scene).toHaveAttribute('data-ready', 'true');
		await walk(5);
		const first = await used();
		await walk(20);
		const last = await used();
		console.log(`${away}/${back}: heap ${first.megabytes.toFixed(1)} -> ${last.megabytes.toFixed(1)} MB, nodes ${first.nodes} -> ${last.nodes}, listeners ${first.listeners} -> ${last.listeners}`);
		// The transcript grows with every step, and that is counted too
		expect(last.megabytes - first.megabytes).toBeLessThan(15);
		expect(await page.locator('.scene canvas').count()).toBeLessThanOrEqual(1);
	}
	expect(warnings).toEqual([]);
});
