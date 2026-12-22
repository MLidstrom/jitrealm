import adapter from '@sveltejs/adapter-static';
import { sveltekit } from '@sveltejs/kit/vite';
import { defineConfig } from 'vite';

/** A single page app that the game server hands out from web/build. */
export default defineConfig({
	plugins: [
		sveltekit({
			adapter: adapter({ fallback: 'index.html' }),
			// The start script is inline; the policy carries its hash instead of allowing all inline script
			csp: { mode: 'hash', directives: { 'script-src': ['self'] } }
		})
	],
	server: {
		// The game server, started with: dotnet run -- --server --web
		proxy: {
			'/api': { target: 'http://127.0.0.1:8080', changeOrigin: false },
			'/ws': { target: 'ws://127.0.0.1:8080', ws: true, changeOrigin: false }
		}
	}
});
