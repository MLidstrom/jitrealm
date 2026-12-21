import adapter from '@sveltejs/adapter-static';
import { vitePreprocess } from '@sveltejs/vite-plugin-svelte';

/** A single page app that the game server hands out from web/build. */
export default {
	preprocess: vitePreprocess(),
	kit: {
		adapter: adapter({ fallback: 'index.html' }),
		// The start script is inline; the policy carries its hash instead of allowing all inline script
		csp: { mode: 'hash', directives: { 'script-src': ['self'] } }
	}
};
