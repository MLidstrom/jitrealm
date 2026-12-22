import type { Command } from './completion';
import { en } from './i18n/en';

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

/** Log in or create an account. Returns what to tell the player when it did not work, else null. */
export async function authenticate(
	action: 'login' | 'register',
	name: string,
	password: string,
	rememberMe: boolean
): Promise<string | null> {
	try {
		const response = await post(`/api/auth/${action}`, { name, password, rememberMe });
		if (response.ok) return null;

		const problem: { error?: string; reason?: string; retryAfterSeconds?: number } = await response.json().catch(() => ({}));
		if (problem.retryAfterSeconds) return en.wait(problem.retryAfterSeconds);
		// What is wrong with a new name or password, in the server's words
		if (problem.reason) return problem.reason;
		return en.errors[problem.error as keyof typeof en.errors] ?? en.errors.other;
	} catch {
		return en.errors.network;
	}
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
