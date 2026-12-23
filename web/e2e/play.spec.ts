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
	await page.getByRole('button', { name: 'south', exact: true }).click();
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
	await page.getByLabel('Name').fill(name);
	await page.getByLabel('Password', { exact: true }).fill(password);
	await page.locator('form').getByRole('button', { name: 'Log in' }).click();
	await expect(page).toHaveURL(/\/play$/);
	await expect(page.getByRole('combobox', { name: 'Command' })).toBeEnabled();

	// The welcome card does not come back
	await expect(page.getByRole('heading', { name: 'Welcome to Millbrook' })).toBeHidden();
});

test('a wrong password is refused with a message', async ({ page }) => {
	await page.goto('/');
	await page.getByLabel('Name').fill('nobodyhere');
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
	await page.getByRole('button', { name: 'Who is online' }).click();
	await expect(page.getByRole('log')).toContainText('Online Players');
});
