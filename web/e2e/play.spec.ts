import { expect, test } from '@playwright/test';
import { command, password, playerName, register } from './helpers.ts';

test('a new player registers, plays, walks, signs out and signs in again', async ({ page }) => {
	const name = playerName();
	await register(page, name);

	// The first visit shows the welcome card once
	await expect(page.getByRole('heading', { name: 'Welcome to Millbrook' })).toBeVisible();
	await page.getByRole('button', { name: 'Got it' }).click();
	await expect(page.getByRole('heading', { name: 'Welcome to Millbrook' })).toBeHidden();

	await command(page, 'look');
	await expect(page.getByRole('log')).toContainText('A Worn Path');
	await expect(page).toHaveTitle('A Worn Path');

	// An exit button walks
	await page.getByRole('button', { name: 'Go south' }).click();
	await expect(page).not.toHaveTitle('A Worn Path');

	// The command palette puts a command on the line
	await page.keyboard.press('Control+k');
	await page.getByRole('combobox', { name: 'Search commands' }).fill('inv');
	await page.keyboard.press('Enter');
	await expect(page.getByRole('combobox', { name: 'Command' })).toHaveValue(/^inventory /);

	// A reload keeps the session
	await page.reload();
	await expect(page).toHaveURL(/\/play$/);
	await expect(page.getByRole('combobox', { name: 'Command' })).toBeEnabled();

	// Sign out, then in again with the same name
	await page.getByRole('button', { name: 'Settings' }).click();
	await page.getByRole('button', { name: 'Sign out' }).click();
	await expect(page).toHaveURL(/\/$/);
	await page.getByLabel('Name', { exact: true }).fill(name);
	await page.getByLabel('Password', { exact: true }).fill(password);
	await page.locator('form').getByRole('button', { name: 'Log in' }).click();
	await expect(page).toHaveURL(/\/play$/);
	await expect(page.getByRole('combobox', { name: 'Command' })).toBeEnabled();

	// The welcome card does not come back
	await expect(page.getByRole('heading', { name: 'Welcome to Millbrook' })).toBeHidden();

	// The map still has the rooms from before
	await page.getByRole('button', { name: 'Open the map' }).click();
	const visited = page.getByRole('dialog', { name: 'Map' }).getByRole('listitem');
	await expect(visited).toHaveCount(2);
	await expect(visited.filter({ hasText: 'A Worn Path' })).toHaveCount(1);
});

test('a wrong password is refused with a message', async ({ page }) => {
	await page.goto('/');
	await page.getByLabel('Name', { exact: true }).fill('nobodyhere');
	await page.getByLabel('Password', { exact: true }).fill('not the password');
	await page.locator('form').getByRole('button', { name: 'Log in' }).click();
	await expect(page.getByRole('alert')).toHaveText('Wrong name or password.');
	await expect(page).toHaveURL(/\/$/);
});

test('the connection returns after the socket is lost', async ({ page }) => {
	// The banner is up for half a second, too short to wait for; count the connections instead
	await page.addInitScript(() => {
		const Original = window.WebSocket;
		(window as unknown as { sockets: number }).sockets = 0;
		window.WebSocket = class extends Original {
			constructor(url: string | URL, protocols?: string | string[]) {
				super(url, protocols);
				(window as unknown as { sockets: number }).sockets++;
			}
		};
	});
	await register(page, playerName());
	await page.getByRole('button', { name: 'Got it' }).click();
	expect(await page.evaluate(() => (window as unknown as { sockets: number }).sockets)).toBe(1);

	// The browser reports a dropped network as code 1006, which a page cannot send itself: close the
	// real socket quietly and hand the page the event it would have got
	await page.evaluate(() => {
		const send = WebSocket.prototype.send;
		WebSocket.prototype.send = function () {
			WebSocket.prototype.send = send;
			const onclose = this.onclose;
			this.onclose = null;
			this.close();
			onclose?.call(this, new CloseEvent('close', { code: 1006 }));
		};
	});
	await command(page, 'look');
	await expect.poll(() => page.evaluate(() => (window as unknown as { sockets: number }).sockets)).toBe(2);
	await expect(page.getByRole('combobox', { name: 'Command' })).toBeEnabled();
	await command(page, 'look');
	await expect(page.getByRole('log')).toContainText('A Worn Path');
});

test('the password command shows each question', async ({ page }) => {
	await register(page, playerName());
	await page.getByRole('button', { name: 'Got it' }).click();
	const log = page.getByRole('log');

	await command(page, 'password');
	await expect(log).toContainText('Current password:');

	const secret = page.locator('input[type="password"]');
	for (const [value, next] of [
		[password, 'New password:'],
		['correct horse 43', 'Repeat the new password:'],
		['correct horse 43', 'Password changed.']
	]) {
		await secret.fill(value);
		await secret.press('Enter');
		await expect(log).toContainText(next);
	}
});

test('the social shortcuts in the room panel run their commands', async ({ page }) => {
	await page.setViewportSize({ width: 1440, height: 900 });
	await register(page, playerName());
	await page.getByRole('button', { name: 'Room', exact: true }).click();
	await page.getByRole('button', { name: 'Who is online' }).click();
	await expect(page.getByRole('log')).toContainText('Online Players');
});

test('the columns, the direction buttons and the shortcut keys on a wide screen', async ({ page }) => {
	await page.setViewportSize({ width: 1536, height: 1024 });
	await register(page, playerName());
	await page.getByRole('button', { name: 'Got it' }).click();
	const log = page.getByRole('log');
	const box = page.getByRole('combobox', { name: 'Command' });

	for (const name of ['Navigation', 'Character']) await expect(page.getByRole('complementary', { name })).toBeVisible();
	// The room panel is a drawer at this width too
	const room = page.getByRole('complementary', { name: 'Room' });
	await expect(room).toBeHidden();
	await page.getByRole('button', { name: 'Room', exact: true }).click();
	await expect(room).toBeVisible();
	await page.keyboard.press('Escape');
	await expect(room).toBeHidden();
	const left = page.getByRole('complementary', { name: 'Navigation' });
	await expect(left.getByRole('button', { name: 'West, no exit' })).toBeDisabled();
	// The repository's settings leave the adventure layer off: no level, HP or experience
	const panel = page.getByRole('complementary', { name: 'Character' });
	await expect(panel).toContainText('Name:');
	await expect(panel).not.toContainText(/Level|HP|Experience|XP|Unhurt|Hurt/);

	// A letter typed on the command line is only a letter
	await box.fill('');
	await box.pressSequentially('h');
	await expect(box).toHaveValue('h');
	await box.fill('');

	// Away from it, it is a shortcut
	await box.blur();
	await page.keyboard.press('i');
	await expect(log).toContainText('> inventory');

	await left.getByRole('button', { name: 'Open the map' }).click();
	await expect(page.getByRole('dialog', { name: 'Map' })).toBeVisible();
	await page.keyboard.press('Escape');

	await left.getByRole('button', { name: 'Go south' }).click();
	await expect(page).not.toHaveTitle('A Worn Path');
	// The village square has a floor plan, so the scene is drawn, and it can be folded away
	const scene = page.getByRole('img', { name: /^Scene: / });
	await expect(scene).toHaveAttribute('data-ready', 'true');
	await page.screenshot({ path: 'test-results/screens/play-mockup-size.png' });
	// The well stands in the middle of the square: Examine gives what "look at well" gives
	const view = (await scene.boundingBox())!;
	const scale = Math.max(0.18, Math.min(view.width / 3840, view.height / 2176));
	await scene.click({ position: { x: view.width / 2, y: (view.height - 2176 * scale) / 2 + (256 + 15 * 64 - 50) * scale } });
	await page.getByRole('menuitem', { name: 'Examine' }).click();
	await expect(log).toContainText('> look at well');
	await expect(log).toContainText('An old stone well');
	await page.getByRole('button', { name: 'Hide the scene' }).click();
	await expect(scene).toBeHidden();
	await page.getByRole('button', { name: 'Show the scene' }).click();
	await expect(scene).toHaveAttribute('data-ready', 'true');
});

test('below three columns the panels are drawers and the exits are under the text', async ({ page }) => {
	await page.setViewportSize({ width: 820, height: 1180 });
	await register(page, playerName());
	await page.getByRole('button', { name: 'Got it' }).click();

	await expect(page.getByRole('complementary', { name: 'Navigation' })).toBeHidden();
	const character = page.getByRole('complementary', { name: 'Character' });
	await expect(character).toBeHidden();
	await page.getByRole('button', { name: 'Character', exact: true }).click();
	await expect(character).toBeVisible();
	await page.keyboard.press('Escape');
	await expect(character).toBeHidden();
	await expect(page.getByRole('button', { name: 'south', exact: true })).toBeVisible();
});

test('a new player gets the dark blue theme, and a choice made earlier stays', async ({ page }) => {
	await page.goto('/');
	await expect(page.locator('html')).toHaveAttribute('data-theme', 'darkblue');
	await page.getByRole('combobox', { name: 'Theme' }).selectOption('daylight');
	await page.reload();
	await expect(page.locator('html')).toHaveAttribute('data-theme', 'daylight');
});


test('the menus work with the keyboard and each choice does something', async ({ page }) => {
	await page.setViewportSize({ width: 1536, height: 1024 });
	await register(page, playerName());
	await page.getByRole('button', { name: 'Got it' }).click();
	const log = page.getByRole('log');
	const item = (name: string) => page.getByRole('menuitem', { name, exact: true });

	// Arrows along the bar and down a menu; Escape gives the focus back to the bar
	await item('File').focus();
	await page.keyboard.press('ArrowRight');
	await page.keyboard.press('ArrowRight');
	await expect(item('Actions')).toBeFocused();
	await page.keyboard.press('ArrowDown');
	await expect(item('Look around')).toBeFocused();
	await page.keyboard.press('ArrowDown');
	// A letter in a menu is no shortcut
	await page.keyboard.press('h');
	await expect(log).not.toContainText('> help');
	await page.keyboard.press('Enter');
	await expect(log).toContainText('> inventory');
	await expect(page.getByRole('menu')).toBeHidden();
	await expect(item('Actions')).toBeFocused();

	await page.keyboard.press('ArrowDown');
	await page.keyboard.press('ArrowRight');
	await expect(item('Welcome guide')).toBeVisible();
	await page.keyboard.press('Escape');
	await expect(page.getByRole('menu')).toBeHidden();
	await expect(item('Help')).toBeFocused();

	// The theme chosen in the menu shows in the list at the side as well
	await item('View').click();
	await page.screenshot({ path: 'test-results/screens/menu-wide.png' });
	await page.getByRole('menuitemradio', { name: 'Dusk' }).click();
	await expect(page.locator('html')).toHaveAttribute('data-theme', 'dusk');
	await expect(page.getByRole('combobox', { name: 'Theme' })).toHaveValue('dusk');

	await item('View').click();
	await item('Map').click();
	await expect(page.getByRole('dialog', { name: 'Map' })).toBeVisible();
	await page.keyboard.press('Escape');

	// A click elsewhere closes a menu
	await item('File').click();
	await log.click();
	await expect(page.getByRole('menu')).toBeHidden();

	await item('File').click();
	await item('Sign out').click();
	await expect(page).toHaveURL(/\/$/);
});

test('on a phone the menus are behind one button', async ({ page }) => {
	await page.setViewportSize({ width: 360, height: 800 });
	await register(page, playerName());
	await page.getByRole('button', { name: 'Got it' }).click();

	await expect(page.getByRole('menubar').getByRole('menuitem')).toHaveCount(1);
	await page.getByRole('menuitem', { name: 'Menu' }).click();
	await page.screenshot({ path: 'test-results/screens/menu-phone.png' });
	await page.getByRole('menuitem', { name: 'Who is online' }).click();
	await expect(page.getByRole('log')).toContainText('Online Players');
});

test('the theme the first client wrote by itself does not count as a choice', async ({ page }) => {
	await page.addInitScript(() => localStorage.setItem('millbrook.theme', 'system'));
	await page.setViewportSize({ width: 1600, height: 900 });
	await page.goto('/');
	await expect(page.locator('html')).toHaveAttribute('data-theme', 'darkblue');

	// The two lists lie in one row
	const theme = await page.getByRole('combobox', { name: 'Theme' }).boundingBox();
	const size = await page.getByRole('combobox', { name: 'Text size' }).boundingBox();
	expect(theme?.y).toBe(size?.y);
	await page.screenshot({ path: 'test-results/screens/landing-wide.png' });
});
