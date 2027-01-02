import { expect, test } from '@playwright/test';
import { emailOf, logIn, mailedLink, password, playerName, register } from './helpers.ts';

test('the mail can be sent again, and its link works once', async ({ page }) => {
	const name = playerName();
	await page.goto('/');
	await page.getByRole('button', { name: 'Create an account' }).first().click();
	await page.getByLabel('Email address', { exact: true }).fill(emailOf(name));
	await page.getByLabel('Name', { exact: true }).fill(name);
	await page.getByLabel('Password', { exact: true }).fill(password);
	await page.locator('form').getByRole('button', { name: 'Create an account' }).click();
	const first = await mailedLink(name);

	await page.getByRole('button', { name: 'Send the mail again' }).click();
	await expect(page.getByText('Sent again.')).toBeVisible();
	const second = await mailedLink(name, 2);

	await page.goto(first);
	await expect(page.getByRole('alert')).toContainText('This link has been used or is too old.');

	await page.goto(second);
	await page.reload();
	await expect(page.getByText(`Your player will be called ${name}.`)).toBeVisible();
	await page.getByRole('button', { name: 'Confirm and play' }).click();
	await expect(page).toHaveURL(/\/play$/);

	await page.goto(second);
	await page.reload();
	await expect(page.getByRole('alert')).toContainText('This link has been used or is too old.');
});

test('a forgotten password is replaced through the mail', async ({ page }) => {
	const name = playerName();
	await register(page, name);
	await page.context().clearCookies();
	await page.goto('/');
	await page.getByRole('button', { name: 'Forgot your password?' }).click();
	await page.getByLabel('Email address', { exact: true }).fill(emailOf(name));
	await page.getByRole('button', { name: 'Send the link' }).click();
	await expect(page.getByText('a mail is on its way')).toBeVisible();

	await page.goto(await mailedLink(name, 2));
	await page.getByLabel('New password', { exact: true }).fill('a new horse 43');
	await page.getByRole('button', { name: 'Save and play' }).click();
	await expect(page).toHaveURL(/\/play$/);
	await expect(page.getByRole('combobox', { name: 'Command' })).toBeEnabled();

	await page.context().clearCookies();
	await page.goto('/');
	await logIn(page, name);
	await expect(page.getByRole('alert')).toHaveText('Wrong email address or password.');
	await logIn(page, name, 'a new horse 43');
	await expect(page).toHaveURL(/\/play$/);
});

test('a player changes address and then deletes the account', async ({ page }) => {
	const name = playerName();
	const moved = `${name}moved`;
	await register(page, name);
	await page.getByRole('button', { name: 'Got it' }).click();
	await page.getByRole('button', { name: 'Settings' }).click();
	await page.getByRole('link', { name: 'Account' }).click();
	await expect(page.getByText(`You log in with ${emailOf(name)}.`)).toBeVisible();

	await page.getByLabel('New email address', { exact: true }).fill(emailOf(moved));
	await page.getByLabel('Password', { exact: true }).first().fill(password);
	await page.getByRole('button', { name: 'Send the mail' }).click();
	await expect(page.getByText(`We have sent a mail to ${emailOf(moved)}.`)).toBeVisible();

	await page.goto(await mailedLink(moved));
	await page.getByLabel('Password', { exact: true }).fill(password);
	await page.getByRole('button', { name: 'Confirm and play' }).click();
	await expect(page).toHaveURL(/\/play$/);

	await page.goto('/account');
	await expect(page.getByText(`You log in with ${emailOf(moved)}.`)).toBeVisible();
	await page.getByLabel('Password', { exact: true }).last().fill(password);
	await page.getByLabel(`Yes, delete ${name} for good`).check();
	await page.getByRole('button', { name: 'Delete my account' }).click();
	await expect(page.getByText('Your account is deleted.')).toBeVisible();

	await page.goto('/');
	await logIn(page, moved);
	await expect(page.getByRole('alert')).toHaveText('Wrong email address or password.');
});

test('the password can be shown, and a failed login says how older players log in', async ({ page }) => {
	await page.goto('/');
	const field = page.getByLabel('Password', { exact: true });
	await page.getByRole('button', { name: 'Show password' }).click();
	await expect(field).toHaveAttribute('type', 'text');
	await page.getByRole('button', { name: 'Hide password' }).click();
	await expect(field).toHaveAttribute('type', 'password');

	const hint = page.getByText('An older player without an email address logs in with the name.');
	await expect(hint).toBeHidden();
	await logIn(page, playerName());
	await expect(page.getByRole('alert')).toHaveText('Wrong email address or password.');
	await expect(hint).toBeVisible();
});
