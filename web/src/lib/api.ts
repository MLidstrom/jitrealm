import type { Command } from './completion';
import { t } from './i18n/index.ts';

export interface Session {
	authenticated: boolean;
	name?: string;
	isWizard?: boolean;
}

export async function getSession(): Promise<Session> {
	const response = await fetch('/api/session');
	if (!response.ok) throw new Error(String(response.status));
	return response.json();
}

function post(path: string, body: object): Promise<Response> {
	return fetch(path, {
		method: 'POST',
		headers: { 'Content-Type': 'application/json' },
		body: JSON.stringify(body)
	});
}

/** What came back, or what to tell the player when it did not work. */
export type Answer<T> = { data: T; problem?: undefined } | { data?: undefined; problem: string };

async function ask<T>(path: string, body: object): Promise<Answer<T>> {
	try {
		const response = await post(path, body);
		const answer = await response.json().catch(() => ({}));
		if (response.ok) return { data: answer };

		const problem: { error?: string; reason?: string; retryAfterSeconds?: number } = answer;
		const text = t.errors[problem.error as keyof typeof t.errors];
		if (problem.retryAfterSeconds && !text) return { problem: t.wait(problem.retryAfterSeconds) };
		// What is wrong with a new name or password, in the server's words
		return { problem: problem.reason ?? text ?? t.errors.other };
	} catch {
		return { problem: t.errors.network };
	}
}

/** Log in. `needsEmail` means that the password was right, but that the player must give an address first. */
export const logIn = (email: string, password: string, rememberMe: boolean) =>
	ask<{ name: string; needsEmail?: boolean }>('/api/auth/login', { email, password, rememberMe });

/** Ask for a new player. Nothing exists until the link in the mail has been used; `id` is for asking for the mail again. */
export const register = (email: string, name: string, password: string) =>
	ask<{ id: string }>('/api/auth/register', { email, name, password });

export const resend = (id: string) => ask<object>('/api/auth/resend', { id });

export const forgotPassword = (email: string) => ask<object>('/api/auth/forgot', { email });

/** What the link in a mail is for. */
export const describeLink = (token: string) =>
	ask<{ kind: 'register' | 'address' | 'password'; name: string }>('/api/auth/link', { token });

/** Use the link. A new address for a player who exists also needs the password. */
export const confirmLink = (token: string, password?: string) => ask<{ name: string }>('/api/auth/confirm', { token, password });

export const resetPassword = (token: string, password: string) => ask<{ name: string }>('/api/auth/reset', { token, password });

/** Ask for another address. `name` is for a player who has none yet, and so is not logged in. */
export const changeEmail = (email: string, password: string, name?: string) =>
	ask<object>('/api/account/email', { email, password, name });

export const deleteAccount = (password: string) => ask<object>('/api/account/delete', { password });

export interface Account {
	name: string;
	email: string | null;
	isWizard: boolean;
}

/** The player's own account, or null when nobody is logged in. */
export async function getAccount(): Promise<Account | null> {
	const response = await fetch('/api/account');
	return response.ok ? response.json() : null;
}

/** The commands the player may use, for completion. Without them the game works all the same. */
export async function getCommands(): Promise<Command[]> {
	try {
		const response = await fetch('/api/commands');
		return response.ok ? await response.json() : [];
	} catch {
		return [];
	}
}

export async function logOut(): Promise<void> {
	await post('/api/auth/logout', {});
}
