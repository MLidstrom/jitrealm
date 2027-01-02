import { spawn, type ChildProcess } from 'node:child_process';
import { existsSync, mkdtempSync, readdirSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';

export const webPort = 8180;
export const gamePort = 4180;

export interface Running {
	process: ChildProcess;
	folder: string;
}

/** The game, with its players, saves and log in a folder of its own, and no database or language model. */
export async function start(): Promise<Running> {
	const repo = resolve(import.meta.dirname, '..', '..');
	const folder = mkdtempSync(join(tmpdir(), 'jitrealm-e2e-'));
	const env = {
		...process.env,
		JITREALM_Server__TelnetEnabled: 'true',
		JITREALM_Server__Port: String(gamePort),
		JITREALM_Web__Port: String(webPort),
		JITREALM_Paths__PlayersDirectory: join(folder, 'players'),
		JITREALM_Paths__SaveDirectory: join(folder, 'save'),
		JITREALM_ServerLog__Path: join(folder, 'server.log'),
		JITREALM_Email__Delivery: 'file',
		JITREALM_Email__OutboxDirectory: join(folder, 'outbox'),
		JITREALM_Email__MaxPerSourcePerDay: '0',
		JITREALM_Email__MaxPerDay: '0',
		JITREALM_Player__MaxRegistrationsPerHour: '10000',
		JITREALM_Memory__Enabled: 'false',
		JITREALM_Llm__Enabled: 'false'
	};
	const child = spawn('dotnet', [join(repo, 'bin', 'Debug', 'net11.0', 'JitRealm.dll'), '--server', '--web'], {
		cwd: repo,
		env,
		stdio: 'ignore'
	});

	const until = Date.now() + 180_000;
	while (Date.now() < until) {
		if (child.exitCode !== null) throw new Error(`the game server stopped at start (exit code ${child.exitCode})`);
		try {
			if ((await fetch(`http://127.0.0.1:${webPort}/api/health`)).ok) return { process: child, folder };
		} catch {
			// not listening yet
		}
		await new Promise((r) => setTimeout(r, 1000));
	}
	child.kill();
	throw new Error('the game server did not start within three minutes');
}

/** The links in the mail to an address, oldest first. The server writes its mail to files and sends none. */
export function linksTo(folder: string, email: string): string[] {
	const outbox = join(folder, 'outbox');
	if (!existsSync(outbox)) return [];
	return readdirSync(outbox)
		.filter((file) => file.endsWith('.txt'))
		.sort()
		.map((file) => readFileSync(join(outbox, file), 'utf8'))
		.filter((mail) => mail.startsWith(`To: ${email.toLowerCase()}\n`))
		.flatMap((mail) => mail.match(/https?:\/\/\S+\/(?:confirm|reset)#\S+/)?.[0] ?? []);
}

/** Wait for the mail that holds link number `count`. Returns its path and secret: the page may be open under another name for this machine. */
export async function linkTo(folder: string, email: string, count = 1): Promise<string> {
	const until = Date.now() + 15_000;
	while (Date.now() < until) {
		const link = linksTo(folder, email)[count - 1];
		if (link) return link.replace(/^https?:\/\/[^/]+/, '');
		await new Promise((r) => setTimeout(r, 50));
	}
	throw new Error(`no mail with a link to ${email}`);
}

export function stop({ process: child, folder }: Running): void {
	child.kill();
	setTimeout(() => rmSync(folder, { recursive: true, force: true }), 2000).unref();
}
