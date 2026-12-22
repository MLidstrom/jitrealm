import { start } from './server.ts';

export default async function setup() {
	(globalThis as { __game?: unknown }).__game = await start();
	return async () => {
		const { stop } = await import('./server.ts');
		stop((globalThis as { __game?: never }).__game!);
	};
}
