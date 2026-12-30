import { readFileSync } from 'node:fs';
import { expect, test, type Page } from '@playwright/test';
import { command, register } from './helpers.ts';

// Pictures of the scene compared with saved ones (G8.9). Run on a developer's machine only: the saved
// pictures differ between systems, and running them in CI has not been decided.
// After an intended change of the look: npx playwright test visual --update-snapshots
test.skip(!!process.env.CI, 'the saved pictures are compared locally only');
test.use({ viewport: { width: 1200, height: 900 }, contextOptions: { reducedMotion: 'reduce' } });

// The rooms are dark, so a pixel counts as changed at a much smaller difference than usual
const tolerance = { threshold: 0.02, maxDiffPixelRatio: 0.005 };

/** Takes away what differs from run to run: the hour, the weather, who happens to be there and what is said. */
async function holdStill(page: Page): Promise<void> {
	await page.routeWebSocket(/.*/, (socket) => {
		const server = socket.connectToServer();
		server.onMessage((data) => {
			const message = JSON.parse(String(data));
			if (message.type === 'bubble') return;
			if (message.type === 'scene' && message.scene) {
				const scene = message.scene;
				scene.ambient = 1;
				scene.weather = 'clear';
				scene.entities = scene.entities.filter((e: { id: string }) => e.id === scene.you);
			}
			if (message.type === 'scene_update') {
				delete message.ambient;
				delete message.weather;
				delete message.entered;
				delete message.changed;
			}
			socket.send(JSON.stringify(message));
		});
	});
}

test('the sample room looks as saved', async ({ page }) => {
	await page.goto('/design/scene');
	const scene = page.getByRole('img', { name: 'Scene: Sample room' });
	await expect(scene).toHaveAttribute('data-ready', 'true');
	await expect(scene).toHaveScreenshot('sample-room.png', tolerance);
});

test('the tavern looks as saved', async ({ page }) => {
	await holdStill(page);
	// The server of the tests starts empty, so the same name can be taken every run
	await register(page, 'Visual');
	await page.getByRole('button', { name: 'Got it' }).click();
	for (const room of ['Millbrook Village Square', 'The Sleepy Dragon Inn']) {
		await command(page, 'south');
		await expect(page.getByRole('img', { name: `Scene: ${room}` })).toHaveAttribute('data-ready', 'true');
	}
	await expect(page.getByRole('img', { name: 'Scene: The Sleepy Dragon Inn' })).toHaveScreenshot('tavern.png', tolerance);
});

test('the library looks as saved', async ({ page }) => {
	await holdStill(page);
	await register(page, 'Reader');
	await page.getByRole('button', { name: 'Got it' }).click();
	await command(page, 'south');
	await expect(page.getByRole('img', { name: 'Scene: Millbrook Village Square' })).toHaveAttribute('data-ready', 'true');
	await command(page, 'northeast');
	const scene = page.getByRole('img', { name: 'Scene: Millbrook Library' });
	await expect(scene).toHaveAttribute('data-ready', 'true');
	await expect(scene).toHaveScreenshot('library.png', tolerance);
});

test('people sit on chairs and benches as saved', async ({ page }) => {
	await page.goto('/design/figures');
	const scene = page.getByRole('img', { name: 'Scene: Figures' });
	await page.getByLabel('Walk').uncheck();
	await page.getByLabel('Sit').check();
	await expect(scene).toHaveAttribute('data-ready', 'true');
	await expect(scene).toHaveScreenshot('sitting-chairs.png', tolerance);
	// A quarter turn to the side of the chair
	await page.getByLabel('Turned').selectOption('1');
	await expect(scene).toHaveScreenshot('sitting-chairs-sideways.png', tolerance);
	await page.getByLabel('Turned').selectOption('0');
	await page.getByLabel('On benches').check();
	await expect(scene).toHaveAttribute('data-ready', 'true');
	await expect(scene).toHaveScreenshot('sitting-benches.png', tolerance);
	// Out over the other side, where the bench hides the legs
	await page.getByLabel('Turned').selectOption('2');
	await expect(scene).toHaveScreenshot('sitting-benches-behind.png', tolerance);
	// Held on the way down: with bent knees, and almost there
	for (const [down, name] of [['1.25', 'bend'], ['1.5', 'crouch']]) {
		await page.getByLabel('How far down').fill(down);
		await expect(scene).toHaveScreenshot(`sitting-benches-behind-${name}.png`, tolerance);
	}
	await page.getByLabel('On benches').uncheck();
	await page.getByLabel('Turned').selectOption('0');
	await expect(scene).toHaveAttribute('data-ready', 'true');
	await expect(scene).toHaveScreenshot('sitting-chairs-crouch.png', tolerance);
});

test('one who comes in through a door towards the camera is seen through it', async ({ page }) => {
	await holdStill(page);
	await register(page, 'Doorway');
	await page.getByRole('button', { name: 'Got it' }).click();
	for (const [way, room] of [['south', 'Millbrook Village Square'], ['east', 'The General Store'], ['west', 'Millbrook Village Square']]) {
		await command(page, way);
		await expect(page.getByRole('img', { name: `Scene: ${room}` })).toHaveAttribute('data-ready', 'true');
	}
	await expect(page.getByRole('img', { name: 'Scene: Millbrook Village Square' })).toHaveScreenshot('behind-a-door.png', tolerance);
});

// The others are hidden in the rooms above, for they walk about. Here they stand still, as their own files say they look
const world = (file: string) => readFileSync(new URL(`../../World/${file}`, import.meta.url), 'utf8');
const { clothes } = JSON.parse(world('data/looks.json'));

function villager(file: string): string {
	const code = world(`npcs/${file}.cs`);
	const outfit = [...code.matchAll(/\("(Items\/\w+\.cs)", "([^"]*)"\)/g)].map(([, item, colour]) => {
		const garment = /Garment => "(\w+)"/.exec(world(item))![1];
		return `${clothes[garment].slot}=${[garment, ...(colour ? [colour] : [])].join('/')}`;
	});
	return [/Appearance => "([^"]+)"/.exec(code)![1], ...outfit].join(';');
}

for (const [name, files] of [
	['villagers-inside', ['blacksmith', 'innkeeper', 'shopkeeper', 'postmaster']],
	['villagers-outside', ['hollow_keeper', 'villager_tom', 'lily']]
] as const)
	test(`the villagers look as saved, ${name}`, async ({ page }) => {
		const looks = files.map(villager);
		await page.goto(`/design/figures?looks=${encodeURIComponent(looks.join('|'))}`);
		const scene = page.getByRole('img', { name: 'Scene: Figures' });
		await page.getByLabel('Walk').uncheck();
		await page.getByLabel('Sit').check();
		await expect(scene).toHaveAttribute('data-ready', 'true');
		await expect(scene).toHaveScreenshot(`${name}-sitting.png`, tolerance);
		await page.getByLabel('Sit').uncheck();
		await expect(scene).toHaveAttribute('data-ready', 'true');
		// Until they have got up and walked to their places
		await page.waitForTimeout(3000);
		await expect(scene).toHaveScreenshot(`${name}.png`, tolerance);
	});
