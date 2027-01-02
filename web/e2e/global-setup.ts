import { start } from './server.ts';

export default async function setup() {
	const game = await start();
	(globalThis as { __game?: unknown }).__game = game;
	// The tests run in processes of their own, and read the mail the server writes there
	process.env.JITREALM_E2E_FOLDER = game.folder;
	return async () => {
		const { stop } = await import('./server.ts');
		stop((globalThis as { __game?: never }).__game!);
	};
}
