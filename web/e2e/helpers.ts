import { expect, type Page } from '@playwright/test';

let counter = 0;

/** A name that is new on every run: 3 to 20 letters and numbers. */
export function playerName(): string {
	return `E2e${Date.now().toString(36)}${counter++}`.slice(0, 20);
}

export const password = 'correct horse 42';

/** A new player, who has said no to choosing their looks unless `choosing`. */
export async function register(page: Page, name: string, choosing = false): Promise<void> {
	await page.goto('/');
	await page.getByRole('button', { name: 'Create an account' }).first().click();
	await page.getByLabel('Name', { exact: true }).fill(name);
	await page.getByLabel('Password', { exact: true }).fill(password);
	await page.locator('form').getByRole('button', { name: 'Create an account' }).click();
	await expect(page).toHaveURL(/\/play$/);
	await expect(page.getByRole('log')).toContainText('Welcome to Millbrook');
	const looks = page.getByRole('dialog', { name: 'Your appearance' });
	await expect(looks).toBeVisible();
	if (choosing) return;
	await looks.getByRole('button', { name: 'Not now' }).click();
	await expect(looks).toBeHidden();
}

export async function command(page: Page, line: string): Promise<void> {
	const box = page.getByRole('combobox', { name: 'Command' });
	await box.fill(line);
	await box.press('Enter');
}
