import { expect, type Page } from '@playwright/test';
import { linkTo } from './server.ts';

let counter = 0;

/** A name that is new on every run: 3 to 20 letters and numbers. */
export function playerName(): string {
	return `E2e${Date.now().toString(36)}${counter++}`.slice(0, 20);
}

export const password = 'correct horse 42';

export const emailOf = (name: string) => `${name.toLowerCase()}@example.com`;

/** The path of the link in mail number `count` to a player. */
export const mailedLink = (name: string, count = 1) => linkTo(process.env.JITREALM_E2E_FOLDER!, emailOf(name), count);

export async function logIn(page: Page, name: string, word = password): Promise<void> {
	await page.getByLabel('Email address', { exact: true }).fill(emailOf(name));
	await page.getByLabel('Password', { exact: true }).fill(word);
	await page.locator('form').getByRole('button', { name: 'Log in' }).click();
}

/** A new player, who has said no to choosing their looks unless `choosing`. */
export async function register(page: Page, name: string, choosing = false): Promise<void> {
	await page.goto('/');
	await page.getByRole('button', { name: 'Create an account' }).first().click();
	await page.getByLabel('Email address', { exact: true }).fill(emailOf(name));
	await page.getByLabel('Name', { exact: true }).fill(name);
	await page.getByLabel('Password', { exact: true }).fill(password);
	await page.locator('form').getByRole('button', { name: 'Create an account' }).click();
	await expect(page.getByRole('heading', { name: 'Check your email' })).toBeVisible();
	await page.goto(await mailedLink(name));
	await page.getByRole('button', { name: 'Confirm and play' }).click();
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
