import { expect, test } from '@playwright/test';
import { command, password, playerName, register } from './helpers.ts';

test('a new player registers, plays, walks, signs out and signs in again', async ({ page }) => {
	const name = playerName();
	await register(page, name);

	// The first visit shows the welcome card once
	await expect(page.getByRole('heading', { name: 'Välkommen till Millbrook' })).toBeVisible();
	await page.getByRole('button', { name: 'Jag förstår' }).click();
	await expect(page.getByRole('heading', { name: 'Välkommen till Millbrook' })).toBeHidden();

	await command(page, 'look');
	await expect(page.getByRole('log')).toContainText('A Worn Path');
	await expect(page).toHaveTitle('A Worn Path');

	// An exit button walks
	await page.getByRole('button', { name: 'Gå söder' }).click();
	await expect(page).not.toHaveTitle('A Worn Path');

	// The command palette puts a command on the line
	await page.keyboard.press('Control+k');
	await page.getByRole('combobox', { name: 'Sök kommando' }).fill('inv');
	await page.keyboard.press('Enter');
	await expect(page.getByRole('combobox', { name: 'Kommando' })).toHaveValue(/^inventory /);

	// A reload keeps the session
	await page.reload();
	await expect(page).toHaveURL(/\/play$/);
	await expect(page.getByRole('combobox', { name: 'Kommando' })).toBeEnabled();

	// Sign out, then in again with the same name
	await page.getByRole('button', { name: 'Inställningar' }).click();
	await page.getByRole('button', { name: 'Logga ut' }).click();
	await expect(page).toHaveURL(/\/$/);
	await page.getByLabel('Namn').fill(name);
	await page.getByLabel('Lösenord', { exact: true }).fill(password);
	await page.locator('form').getByRole('button', { name: 'Logga in' }).click();
	await expect(page).toHaveURL(/\/play$/);
	await expect(page.getByRole('combobox', { name: 'Kommando' })).toBeEnabled();

	// The welcome card does not come back
	await expect(page.getByRole('heading', { name: 'Välkommen till Millbrook' })).toBeHidden();
});

test('a wrong password is refused with a message', async ({ page }) => {
	await page.goto('/');
	await page.getByLabel('Namn').fill('nobodyhere');
	await page.getByLabel('Lösenord', { exact: true }).fill('not the password');
	await page.locator('form').getByRole('button', { name: 'Logga in' }).click();
	await expect(page.getByRole('alert')).toHaveText('Fel namn eller lösenord.');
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
	await page.getByRole('button', { name: 'Jag förstår' }).click();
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
	await expect(page.getByRole('combobox', { name: 'Kommando' })).toBeEnabled();
	await command(page, 'look');
	await expect(page.getByRole('log')).toContainText('A Worn Path');
});

test('the password command shows each question', async ({ page }) => {
	await register(page, playerName());
	await page.getByRole('button', { name: 'Jag förstår' }).click();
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
	await page.getByRole('button', { name: 'Rum', exact: true }).click();
	await page.getByRole('button', { name: 'Vilka är inne' }).click();
	await expect(page.getByRole('log')).toContainText('Online Players');
});

test('the columns, the direction buttons and the shortcut keys on a wide screen', async ({ page }) => {
	await page.setViewportSize({ width: 1536, height: 1024 });
	await register(page, playerName());
	await page.getByRole('button', { name: 'Jag förstår' }).click();
	const log = page.getByRole('log');
	const box = page.getByRole('combobox', { name: 'Kommando' });

	for (const name of ['Navigering', 'Karaktär']) await expect(page.getByRole('complementary', { name })).toBeVisible();
	// The room panel is a drawer at this width too
	const room = page.getByRole('complementary', { name: 'Rum' });
	await expect(room).toBeHidden();
	await page.getByRole('button', { name: 'Rum', exact: true }).click();
	await expect(room).toBeVisible();
	await page.keyboard.press('Escape');
	await expect(room).toBeHidden();
	const left = page.getByRole('complementary', { name: 'Navigering' });
	await expect(left.getByRole('button', { name: 'Väster, ingen utgång' })).toBeDisabled();
	await expect(page.getByRole('complementary', { name: 'Karaktär' })).toContainText(/Oskadad|Skadad/);

	// A letter typed on the command line is only a letter
	await box.fill('');
	await box.pressSequentially('h');
	await expect(box).toHaveValue('h');
	await box.fill('');

	// Away from it, it is a shortcut
	await box.blur();
	await page.keyboard.press('i');
	await expect(log).toContainText('> inventory');

	await left.getByRole('button', { name: 'Öppna kartan' }).click();
	await expect(page.getByRole('dialog', { name: 'Karta' })).toBeVisible();
	await page.keyboard.press('Escape');

	await left.getByRole('button', { name: 'Gå söder' }).click();
	await expect(page).not.toHaveTitle('A Worn Path');
	// The village square has a floor plan, so the scene is drawn, and it can be folded away
	const scene = page.getByRole('img', { name: /^Scen: / });
	await expect(scene).toHaveAttribute('data-ready', 'true');
	await page.screenshot({ path: 'test-results/screens/play-mockup-size.png' });
	// The well stands in the middle of the square: Examine gives what "look at well" gives
	const view = (await scene.boundingBox())!;
	const scale = Math.max(0.18, Math.min(view.width / 3840, view.height / 2176));
	await scene.click({ position: { x: view.width / 2, y: (view.height - 2176 * scale) / 2 + (256 + 15 * 64 - 50) * scale } });
	await page.getByRole('menuitem', { name: 'Undersök' }).click();
	await expect(log).toContainText('> look at well');
	await expect(log).toContainText('An old stone well');
	await page.getByRole('button', { name: 'Dölj scenen' }).click();
	await expect(scene).toBeHidden();
	await page.getByRole('button', { name: 'Visa scenen' }).click();
	await expect(scene).toHaveAttribute('data-ready', 'true');
});

test('below three columns the panels are drawers and the exits are under the text', async ({ page }) => {
	await page.setViewportSize({ width: 820, height: 1180 });
	await register(page, playerName());
	await page.getByRole('button', { name: 'Jag förstår' }).click();

	await expect(page.getByRole('complementary', { name: 'Navigering' })).toBeHidden();
	const character = page.getByRole('complementary', { name: 'Karaktär' });
	await expect(character).toBeHidden();
	await page.getByRole('button', { name: 'Karaktär', exact: true }).click();
	await expect(character).toBeVisible();
	await page.keyboard.press('Escape');
	await expect(character).toBeHidden();
	await expect(page.getByRole('button', { name: 'south', exact: true })).toBeVisible();
});

test('a new player gets the dark blue theme, and a choice made earlier stays', async ({ page }) => {
	await page.goto('/');
	await expect(page.locator('html')).toHaveAttribute('data-theme', 'darkblue');
	await page.getByRole('combobox', { name: 'Tema' }).selectOption('daylight');
	await page.reload();
	await expect(page.locator('html')).toHaveAttribute('data-theme', 'daylight');
});


test('the menus work with the keyboard and each choice does something', async ({ page }) => {
	await page.setViewportSize({ width: 1536, height: 1024 });
	await register(page, playerName());
	await page.getByRole('button', { name: 'Jag förstår' }).click();
	const log = page.getByRole('log');
	const item = (name: string) => page.getByRole('menuitem', { name, exact: true });

	// Arrows along the bar and down a menu; Escape gives the focus back to the bar
	await item('Arkiv').focus();
	await page.keyboard.press('ArrowRight');
	await page.keyboard.press('ArrowRight');
	await expect(item('Handlingar')).toBeFocused();
	await page.keyboard.press('ArrowDown');
	await expect(item('Se dig omkring')).toBeFocused();
	await page.keyboard.press('ArrowDown');
	// A letter in a menu is no shortcut
	await page.keyboard.press('h');
	await expect(log).not.toContainText('> help');
	await page.keyboard.press('Enter');
	await expect(log).toContainText('> inventory');
	await expect(page.getByRole('menu')).toBeHidden();
	await expect(item('Handlingar')).toBeFocused();

	await page.keyboard.press('ArrowDown');
	await page.keyboard.press('ArrowRight');
	await expect(item('Välkomstguiden')).toBeVisible();
	await page.keyboard.press('Escape');
	await expect(page.getByRole('menu')).toBeHidden();
	await expect(item('Hjälp')).toBeFocused();

	// The theme chosen in the menu shows in the list at the side as well
	await item('Visa').click();
	await page.screenshot({ path: 'test-results/screens/menu-wide.png' });
	await page.getByRole('menuitemradio', { name: 'Skymning' }).click();
	await expect(page.locator('html')).toHaveAttribute('data-theme', 'dusk');
	await expect(page.getByRole('combobox', { name: 'Tema' })).toHaveValue('dusk');

	await item('Visa').click();
	await item('Karta').click();
	await expect(page.getByRole('dialog', { name: 'Karta' })).toBeVisible();
	await page.keyboard.press('Escape');

	// A click elsewhere closes a menu
	await item('Arkiv').click();
	await log.click();
	await expect(page.getByRole('menu')).toBeHidden();

	await item('Arkiv').click();
	await item('Logga ut').click();
	await expect(page).toHaveURL(/\/$/);
});

test('on a phone the menus are behind one button', async ({ page }) => {
	await page.setViewportSize({ width: 360, height: 800 });
	await register(page, playerName());
	await page.getByRole('button', { name: 'Jag förstår' }).click();

	await expect(page.getByRole('menubar').getByRole('menuitem')).toHaveCount(1);
	await page.getByRole('menuitem', { name: 'Meny' }).click();
	await page.screenshot({ path: 'test-results/screens/menu-phone.png' });
	await page.getByRole('menuitem', { name: 'Vilka är inne' }).click();
	await expect(page.getByRole('log')).toContainText('Online Players');
});

test('the theme the first client wrote by itself does not count as a choice', async ({ page }) => {
	await page.addInitScript(() => localStorage.setItem('millbrook.theme', 'system'));
	await page.setViewportSize({ width: 1600, height: 900 });
	await page.goto('/');
	await expect(page.locator('html')).toHaveAttribute('data-theme', 'darkblue');

	// The two lists lie in one row
	const theme = await page.getByRole('combobox', { name: 'Tema' }).boundingBox();
	const size = await page.getByRole('combobox', { name: 'Textstorlek' }).boundingBox();
	expect(theme?.y).toBe(size?.y);
	await page.screenshot({ path: 'test-results/screens/landing-wide.png' });
});
