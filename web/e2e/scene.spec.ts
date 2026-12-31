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
	const scale = Math.min(box.width / 3840, box.height / 2304);
	const middle = (x: number, y: number) => ({
		x: box.width / 2 + (x - y) * 128 * scale,
		y: (box.height - 2304 * scale) / 2 + (384 + (x + y + 1) * 64) * scale
	});
	// The ground has a menu, and nobody walks before something is chosen
	await scene.click({ position: middle(10, 8) });
	await expect(page.getByRole('menuitem')).toHaveText(['Walk here', 'Sit down']);
	await expect(page.getByRole('status')).not.toHaveText('10, 8');
	await page.getByRole('menuitem', { name: 'Sit down' }).click();
	await expect(page.locator('code')).toHaveText('sit 10, 8');
	await scene.click({ position: middle(10, 8) });
	await page.getByRole('menuitem', { name: 'Walk here' }).click();
	await expect(page.getByRole('status')).toHaveText('10, 8');
	// The floor before a door is only floor; the door itself has a menu with the way through
	await scene.click({ position: middle(7, 0) });
	await expect(page.getByRole('menuitem')).toHaveText(['Walk here', 'Sit down']);
	await page.getByRole('menuitem', { name: 'Walk here' }).click();
	await expect(page.getByRole('status')).toHaveText('7, 0');
	const edge = middle(7, -0.5);
	await scene.click({ position: { x: edge.x, y: edge.y - 120 * scale } });
	await expect(page.getByRole('menuitem')).toHaveText(['Examine', 'Go through']);
	await page.getByRole('menuitem', { name: 'Go through' }).click();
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
	// A chair can be sat on
	await figure(4, 3);
	await expect(page.getByRole('menuitem')).toHaveText(['Examine', 'Sit down']);
	await page.getByRole('menuitem', { name: 'Sit down' }).click();
	await expect(page.locator('code')).toHaveText('sit 4, 3');
	expect(errors).toEqual([]);
});

test('sitting down on a chair and getting up again from the menus of the scene', async ({ page }) => {
	// What the server says of the player's own figure
	let you = '';
	const own = { x: 0, y: 0, posture: '', onGround: false };
	page.on('websocket', (socket) =>
		socket.on('framereceived', ({ payload }) => {
			const m = JSON.parse(String(payload));
			if (m.scene) you = m.scene.you;
			for (const e of [...(m.scene?.entities ?? []), ...(m.changed ?? []), ...(m.moved ?? [])])
				if (e.id === you) Object.assign(own, 'name' in e ? { posture: '', onGround: false } : {}, e);
		})
	);
	await page.setViewportSize({ width: 1200, height: 900 });
	await register(page, playerName());
	await page.getByRole('button', { name: 'Got it' }).click();
	for (const room of ['Millbrook Village Square', 'The Sleepy Dragon Inn']) {
		await command(page, 'south');
		await expect(page.getByRole('img', { name: `Scene: ${room}` })).toHaveAttribute('data-ready', 'true');
	}
	const log = page.getByRole('log');
	const list = page.getByRole('toolbar', { name: 'Things in the scene' });
	const choose = async (thing: RegExp | string, what: string) => {
		await list.getByRole('button', { name: thing, exact: true }).focus();
		await page.keyboard.press('Enter');
		await page.getByRole('menuitem', { name: what }).press('Enter');
	};
	await choose('chair', 'Sit down');
	await expect(log).toContainText('You sit down on a chair.');
	await expect.poll(() => own.posture).toBe('sitting');
	// The figure goes there: every chair of the inn stands at a table on one of these cells
	await expect.poll(() => `${own.x},${own.y}`, { timeout: 10_000 }).toMatch(/^(2,3|5,3|11,3|11,7|2,9)$/);
	await page.waitForTimeout(500);
	await page.screenshot({ path: 'test-results/screens/scene-sitting.png' });

	const name = await list.getByRole('button').last().textContent();
	await choose(name!, 'Stand up');
	await expect(log).toContainText('You stand up.');
	await expect.poll(() => own.posture).toBeFalsy();
	await expect(page.getByRole('menu')).toBeHidden();

	// On the ground, where one stands
	const spot = `${own.x},${own.y}`;
	await choose(name!, 'Sit down here');
	await expect(log).toContainText('You sit down.');
	await expect.poll(() => own.onGround).toBe(true);
	expect(`${own.x},${own.y}`).toBe(spot);
	await page.waitForTimeout(500);
	await page.screenshot({ path: 'test-results/screens/scene-on-ground.png' });

	// Walking gets one up by itself
	await choose('chair', 'Sit down');
	await expect.poll(() => own.posture).toBe('sitting');
	await expect.poll(() => `${own.x},${own.y}`, { timeout: 10_000 }).toMatch(/^(2,3|5,3|11,3|11,7|2,9)$/);
	const seat = `${own.x},${own.y}`;
	await choose('Door north', 'Go through');
	await expect(log.getByText('You stand up.')).toHaveCount(2);
	await expect.poll(() => own.posture).toBeFalsy();
	expect(`${own.x},${own.y}`).not.toBe(seat);
	await expect(page.getByRole('img', { name: 'Scene: Millbrook Village Square' })).toBeVisible();
});

test('walking with the arrow keys, and out through a door', async ({ page }) => {
	let you = '';
	const own = { x: 0, y: 0 };
	page.on('websocket', (socket) =>
		socket.on('framereceived', ({ payload }) => {
			const m = JSON.parse(String(payload));
			if (m.scene) you = m.scene.you;
			for (const e of [...(m.scene?.entities ?? []), ...(m.changed ?? []), ...(m.moved ?? [])]) if (e.id === you) Object.assign(own, { x: e.x, y: e.y });
		})
	);
	await page.setViewportSize({ width: 1200, height: 900 });
	await register(page, playerName());
	await page.getByRole('button', { name: 'Got it' }).click();
	const scene = (room: string) => page.getByRole('img', { name: `Scene: ${room}` });
	for (const room of ['Millbrook Village Square', 'The Sleepy Dragon Inn']) {
		await command(page, 'south');
		await expect(scene(room)).toHaveAttribute('data-ready', 'true');
	}
	const at = () => `${own.x},${own.y}`;
	await expect.poll(at).toBe('7,0');

	// On the command line the arrows go through what was written before
	const box = page.getByRole('combobox', { name: 'Command' });
	await box.press('ArrowUp');
	await expect(box).toHaveValue('south');
	await box.fill('');
	await box.blur();
	expect(at()).toBe('7,0');

	// A tap is one step
	await page.keyboard.press('ArrowDown');
	await expect.poll(at).toBe('7,1');
	await page.waitForTimeout(600);
	expect(at()).toBe('7,1');

	// Held down one goes on, and stops when it is let go
	await page.keyboard.down('ArrowRight');
	await expect.poll(() => own.x).toBeGreaterThan(8);
	await page.keyboard.up('ArrowRight');
	await page.waitForTimeout(400);
	const stopped = at();
	await page.waitForTimeout(600);
	expect(at()).toBe(stopped);

	// Back to the door and out; the key is still down, but one stops inside the next room
	for (let left = own.x - 7; left > 0; left--) {
		const x = own.x;
		await page.keyboard.press('ArrowLeft');
		await expect.poll(() => own.x).toBe(x - 1);
	}
	await page.keyboard.down('ArrowUp');
	await expect(scene('Millbrook Village Square')).toHaveAttribute('data-ready', 'true');
	await page.waitForTimeout(500);
	const inside = at();
	await page.waitForTimeout(800);
	expect(at()).toBe(inside);
	await page.keyboard.up('ArrowUp');
});

test('turning with the keys and from the menu on oneself', async ({ page }) => {
	let you = '';
	let facing: number | undefined;
	page.on('websocket', (socket) =>
		socket.on('framereceived', ({ payload }) => {
			const m = JSON.parse(String(payload));
			if (m.scene) you = m.scene.you;
			for (const e of [...(m.scene?.entities ?? []), ...(m.changed ?? []), ...(m.moved ?? [])]) if (e.id === you) facing = e.facing;
		})
	);
	await page.setViewportSize({ width: 1200, height: 900 });
	const name = playerName();
	await register(page, name);
	await page.getByRole('button', { name: 'Got it' }).click();
	await command(page, 'south');
	const scene = page.getByRole('img', { name: 'Scene: Millbrook Village Square' });
	await expect(scene).toHaveAttribute('data-ready', 'true');
	// In by the north door, with one's back to it
	await expect.poll(() => facing).toBe(0);

	// On the command line they are letters
	const box = page.getByRole('combobox', { name: 'Command' });
	await box.fill('');
	await box.pressSequentially('qe');
	await expect(box).toHaveValue('qe');
	await box.fill('');
	await box.blur();
	await page.keyboard.press('q');
	await expect.poll(() => facing).toBe(3);
	await page.keyboard.press('e');
	await expect.poll(() => facing).toBe(0);

	// The menu stays open for the next turn
	const me = page.getByRole('toolbar', { name: 'Things in the scene' }).getByRole('button', { name, exact: true });
	await me.focus();
	await page.keyboard.press('Enter');
	const right = page.getByRole('menuitem', { name: 'Turn right' });
	await right.click();
	await expect.poll(() => facing).toBe(1);
	await page.screenshot({ path: 'test-results/screens/scene-turn.png' });
	await right.click();
	await expect.poll(() => facing).toBe(2);
	await page.getByRole('menuitem', { name: 'Turn left' }).press('Enter');
	await expect.poll(() => facing).toBe(1);
	await page.keyboard.press('Escape');
	await expect(page.getByRole('menu')).toBeHidden();
	await expect(page.getByRole('log')).not.toContainText('You turn');
	await command(page, 'turn north');
	await expect(page.getByRole('log')).toContainText('You turn north.');
	await expect.poll(() => facing).toBe(2);
});

test('on a phone every room has a scene, and it takes at most 45 percent', async ({ page }) => {
	await page.setViewportSize({ width: 360, height: 800 });
	await register(page, playerName());
	await page.getByRole('button', { name: 'Got it' }).click();
	const scene = page.getByRole('img', { name: /^Scene: / });
	await expect(scene).toHaveAttribute('data-ready', 'true');

	const first = await scene.getAttribute('aria-label');
	await page.getByRole('button', { name: 'north', exact: true }).click();
	await expect(scene).not.toHaveAttribute('aria-label', first!);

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

	// A door offers to be looked at and gone through
	await list.getByRole('button', { name: 'Door north' }).focus();
	await page.keyboard.press('Enter');
	await page.keyboard.press('ArrowDown');
	await expect(page.getByRole('menuitem', { name: 'Go through' })).toBeFocused();
	await page.keyboard.press('Enter');
	await expect(page.getByRole('status')).toHaveText(/north$/);

	const result = await new AxeBuilder({ page }).include('.frame').analyze();
	expect(result.violations).toEqual([]);
});

test('walking between rooms does not pile up memory', async ({ page }) => {
	test.setTimeout(180_000);
	const warnings: string[] = [];
	page.on('console', (m) => /too many active webgl|context (was )?lost/i.test(m.text()) && warnings.push(m.text()));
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

	// Walking to another room builds the scene again; hiding it closes it and showing it opens a new one
	const home = await scene.getAttribute('aria-label');
	const walk = async () => {
		// The server takes five commands a second
		await page.waitForTimeout(400);
		await command(page, 'south');
		await expect(scene).not.toHaveAttribute('aria-label', home!);
		await command(page, 'north');
		await expect(scene).toHaveAttribute('aria-label', home!);
	};
	const reopen = async () => {
		await page.getByRole('button', { name: 'Hide the scene' }).click();
		await expect(scene).toBeHidden();
		await page.getByRole('button', { name: 'Show the scene' }).click();
		await expect(scene).toHaveAttribute('data-ready', 'true');
	};
	for (const [label, step] of [['walk', walk], ['reopen', reopen]] as const) {
		await expect(scene).toHaveAttribute('data-ready', 'true');
		for (let i = 0; i < 5; i++) await step();
		const before = await used();
		for (let i = 0; i < 20; i++) await step();
		const after = await used();
		console.log(`${label}: heap ${before.megabytes.toFixed(1)} -> ${after.megabytes.toFixed(1)} MB, nodes ${before.nodes} -> ${after.nodes}, listeners ${before.listeners} -> ${after.listeners}`);
		// The transcript grows with every step, and that is counted too
		expect(after.megabytes - before.megabytes).toBeLessThan(15);
		expect(await page.locator('.scene canvas').count()).toBeLessThanOrEqual(1);
	}
	expect(warnings).toEqual([]);
});
