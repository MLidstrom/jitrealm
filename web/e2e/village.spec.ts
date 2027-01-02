import { connect, type Socket } from 'node:net';
import { expect, test, type Page } from '@playwright/test';
import type { Scene } from '../src/lib/protocol.ts';
import { applySceneUpdate } from '../src/lib/scene.ts';
import { roomBounds, toScreen } from '../src/lib/scene/projection.ts';
import { command, emailOf, mailedLink, password, playerName, register } from './helpers.ts';
import { gamePort, webPort } from './server.ts';

/** The scene as the server has told it, with everyone where they are now. */
function watch(page: Page): { scene?: Scene; bubbles: string[] } {
	const seen: { scene?: Scene; bubbles: string[] } = { bubbles: [] };
	page.on('websocket', (socket) =>
		socket.on('framereceived', ({ payload }) => {
			const m = JSON.parse(String(payload));
			if (m.type === 'bubble') seen.bubbles.push(m.text);
			if (m.scene) seen.scene = m.scene;
			else if (m.type === 'scene_update' && seen.scene) seen.scene = applySceneUpdate(seen.scene, m)!;
		})
	);
	return seen;
}

const where = (seen: { scene?: Scene }, name: string) => {
	const found = seen.scene?.entities.find((e) => e.name === name);
	return found && `${found.x},${found.y}`;
};

/** Clicks with the mouse on a point of the floor, so many units above it. */
async function click(page: Page, { width, height }: Scene, x: number, y: number, up = 0): Promise<void> {
	const canvas = page.locator('.scene canvas');
	const box = (await canvas.boundingBox())!;
	const room = roomBounds(width, height);
	const scale = Math.min(1, box.width / room.width, box.height / room.height);
	const at = toScreen(x + 0.5, y + 0.5);
	await page.mouse.click(
		box.x + (box.width - room.width * scale) / 2 + (at.x - room.x) * scale,
		box.y + (box.height - room.height * scale) / 2 + (at.y - up - room.y) * scale
	);
}

/** Goes out by a door with the mouse alone: on the way itself outdoors, else on the door in the wall and its menu. */
async function leave(page: Page, seen: { scene?: Scene }, exit: string, to: string): Promise<void> {
	const scene = seen.scene!;
	const { x, y } = scene.doors.find((d) => d.exit === exit)!;
	const [dx, dy] = { north: [0, -0.5], south: [0, 0.5], west: [-0.5, 0], east: [0.5, 0] }[exit]!;
	const walled = scene.design?.walls.some(([wx, wy, side, , , opening]) =>
		opening === 1 && wx === x + (dx > 0 ? 1 : 0) && wy === y + (dy > 0 ? 1 : 0) && side === (dy ? 0 : 1));
	if (walled) {
		await click(page, scene, x + dx, y + dy, 120);
		await page.getByRole('menuitem', { name: 'Go through' }).click();
	} else {
		await click(page, scene, x, y);
		await page.getByRole('menuitem', { name: 'Go through' }).click();
	}
	await expect(page.getByRole('img', { name: `Scene: ${to}` })).toHaveAttribute('data-ready', 'true', { timeout: 20_000 });
}

/** An account for someone who never opens a browser. */
async function createAccount(name: string): Promise<void> {
	const origin = `http://127.0.0.1:${webPort}`;
	const post = async (path: string, body: object) => {
		const response = await fetch(`${origin}${path}`, { method: 'POST', headers: { 'content-type': 'application/json', origin }, body: JSON.stringify(body) });
		expect(response.ok, path).toBe(true);
	};
	await post('/api/auth/register', { email: emailOf(name), name, password });
	await post('/api/auth/confirm', { token: (await mailedLink(name)).split('#')[1] });
}

/** A player on telnet: what has been written to them, and a way to answer. */
async function telnet(name: string): Promise<{ socket: Socket; text: () => string; say: (line: string) => void }> {
	await createAccount(name);
	const socket = connect(gamePort, '127.0.0.1');
	let text = '';
	socket.on('data', (data) => (text += data.toString('utf8')));
	const say = (line: string) => void socket.write(`${line}\r\n`);
	const asked = (what: RegExp) => expect.poll(() => text).toMatch(what);
	await asked(/Email address: $/);
	say(emailOf(name));
	await asked(/Password: $/);
	say(password);
	await asked(/Welcome to Millbrook|Exits/);
	return { socket, text: () => text, say };
}

test('one walks through the village with the mouse, meets the others and talks to Bertram', async ({ page, browser }) => {
	test.setTimeout(180_000);
	const [ann, bo, tess] = [playerName(), playerName(), playerName()];
	await page.setViewportSize({ width: 1536, height: 1024 });
	const seen = watch(page);
	await register(page, ann);
	await page.getByRole('button', { name: 'Got it' }).click();
	await expect(page.getByRole('img', { name: /^Scene: / })).toHaveAttribute('data-ready', 'true');
	await leave(page, seen, 'south', 'Millbrook Village Square');

	// Another in a browser and one on telnet are seen where they are, by both who have a scene
	const other = await (await browser.newContext({ baseURL: 'http://127.0.0.1:8180' })).newPage();
	const seenByBo = watch(other);
	await register(other, bo);
	await command(other, 'south');
	const terminal = await telnet(tess);
	terminal.say('south');
	for (const name of [ann, bo, tess]) {
		await expect.poll(() => where(seen, name)).toBeTruthy();
		await expect.poll(() => where(seenByBo, name) === where(seen, name)).toBe(true);
	}
	expect(new Set([ann, bo, tess].map((name) => where(seen, name))).size).toBe(3);
	await command(page, 'say Good morning');
	await expect.poll(terminal.text).toContain('Good morning');
	await page.screenshot({ path: 'test-results/screens/village-together.png' });
	terminal.socket.destroy();
	await other.context().close();

	await leave(page, seen, 'south', 'The Sleepy Dragon Inn');
	const bertram = seen.scene!.entities.find((e) => e.name === 'Bertram')!;
	await click(page, seen.scene!, bertram.x, bertram.y, 110);
	await page.getByRole('menuitem', { name: 'Talk' }).click();
	const box = page.getByRole('combobox', { name: 'Command' });
	await expect(box).toBeFocused();
	await expect(box).toHaveValue(/^tell .*Bertram/i);
	await page.keyboard.type('what is on the menu?');
	await page.keyboard.press('Enter');
	await expect(page.getByRole('log')).toContainText('what is on the menu?');
	// He greets whoever comes in; what he answers takes a language model, which the tests do without
	await expect.poll(() => seen.bubbles).toEqual(expect.arrayContaining(['what is on the menu?', expect.stringContaining('Welcome to The Sleepy Dragon')]));
	// One walks up to whom one talks to
	await expect.poll(() => {
		const me = seen.scene!.entities.find((e) => e.name === ann)!;
		return Math.abs(me.x - bertram.x) + Math.abs(me.y - bertram.y);
	}, { timeout: 20_000 }).toBe(1);
	await page.screenshot({ path: 'test-results/screens/village-bertram.png' });

	await leave(page, seen, 'north', 'Millbrook Village Square');
	await leave(page, seen, 'east', 'The General Store');

	// Without the scene everything goes on in text
	await page.getByRole('button', { name: 'Hide the scene' }).click();
	await expect(page.getByRole('img', { name: /^Scene: / })).toBeHidden();
	await page.getByRole('complementary', { name: 'Navigation' }).getByRole('button', { name: 'Go west' }).click();
	await expect(page.getByRole('heading', { name: 'Village Square' }).first()).toBeVisible();
});

test('a click on the ground opens a menu, and only what is chosen there moves one', async ({ page }) => {
	const name = playerName();
	await page.setViewportSize({ width: 1536, height: 1024 });
	const seen = watch(page);
	await register(page, name);
	await page.getByRole('button', { name: 'Got it' }).click();
	await command(page, 'south');
	await expect(page.getByRole('img', { name: 'Scene: Millbrook Village Square' })).toHaveAttribute('data-ready', 'true');
	const me = () => seen.scene!.entities.find((e) => e.name === name)!;
	// Bare ground two steps from the player
	const { cells, tiles, things, flat, doors, entities, width, height } = seen.scene!;
	const covered = (x: number, y: number) => [...things, ...flat].some(([, tx, ty, w, d]) => x >= tx - 1 && x < tx + w + 1 && y >= ty - 1 && y < ty + d + 1)
		|| doors.some((d) => d.x === x && d.y === y) || entities.some((e) => Math.abs(e.x - x) + Math.abs(e.y - y) < 2);
	const bare = cells.flatMap((row, y) => row.map((tile, x) => ({ x, y, tile }))).filter(({ x, y, tile }) => x > 1 && y > 1 && x < width - 2 && y < height - 2 && tiles[tile]?.walkable && !covered(x, y));
	const spot = bare.sort((a, b) => Math.abs(a.x - me().x) + Math.abs(a.y - me().y) - Math.abs(b.x - me().x) - Math.abs(b.y - me().y))[0];

	const start = where(seen, name);
	await click(page, seen.scene!, spot.x, spot.y);
	await expect(page.getByRole('menu', { name: 'Ground' }).getByRole('menuitem')).toHaveText(['Walk here', 'Sit down']);
	await page.waitForTimeout(700);
	expect(where(seen, name)).toBe(start);
	await page.screenshot({ path: 'test-results/screens/ground-menu.png' });
	await page.getByRole('menuitem', { name: 'Sit down' }).click();
	await expect.poll(() => me().onGround, { timeout: 20_000 }).toBe(true);
	expect(where(seen, name)).toBe(`${spot.x},${spot.y}`);
	await expect(page.getByRole('log')).toContainText('You sit down on the ground.');
	await page.waitForTimeout(800);
	await page.screenshot({ path: 'test-results/screens/ground-sat.png' });
});
