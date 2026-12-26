import { expect, type Page } from '@playwright/test';

let counter = 0;

/** A name that is new on every run: 3 to 20 letters and numbers. */
export function playerName(): string {
	return `E2e${Date.now().toString(36)}${counter++}`.slice(0, 20);
}

export const password = 'correct horse 42';

export async function register(page: Page, name: string): Promise<void> {
	await page.goto('/');
	await page.getByRole('button', { name: 'Skapa konto' }).first().click();
	await page.getByLabel('Namn').fill(name);
	await page.getByLabel('Lösenord', { exact: true }).fill(password);
	await page.locator('form').getByRole('button', { name: 'Skapa konto' }).click();
	await expect(page).toHaveURL(/\/play$/);
	await expect(page.getByRole('log')).toContainText('Welcome to Millbrook');
}

export async function command(page: Page, line: string): Promise<void> {
	const box = page.getByRole('combobox', { name: 'Kommando' });
	await box.fill(line);
	await box.press('Enter');
}
