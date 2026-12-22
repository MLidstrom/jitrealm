// Keeps the app shell so that Millbrook starts at once and says so plainly when there is no
// connection. The game itself (/api, /ws) is never cached: it is the server's, and private.
import { assets, immutable } from '$app/manifest';
import { self } from '$app/service-worker';

// Each address once, written the same way: addAll refuses a list in which one appears twice
const offline = '/offline.html';
const shell = [...new Set([...immutable, ...assets].map((f) => '/' + f.path.replace(/^\//, '')).concat(offline))];
// A new build has new file names, so a new cache name
const cache = `millbrook-${shell.join('|').length}-${shell.slice(0, 3).join('|')}`;
self.addEventListener('install', (event) => {
	event.waitUntil(
		caches
			.open(cache)
			.then((c) => c.addAll(shell))
			.then(() => self.skipWaiting())
	);
});

self.addEventListener('activate', (event) => {
	event.waitUntil(
		caches
			.keys()
			.then((names) => Promise.all(names.filter((n) => n !== cache).map((n) => caches.delete(n))))
			.then(() => self.clients.claim())
	);
});

self.addEventListener('fetch', (event) => {
	const request = event.request;
	const url = new URL(request.url);
	if (request.method !== 'GET' || url.origin !== location.origin) return;
	if (url.pathname.startsWith('/api') || url.pathname === '/ws') return;

	if (request.mode === 'navigate') {
		// The page is always asked for fresh; the offline page only stands in when that fails
		event.respondWith(fetch(request).catch(async () => (await caches.match(offline)) ?? Response.error()));
		return;
	}

	// Built files never change under their name
	event.respondWith(caches.match(request).then((hit) => hit ?? fetch(request)));
});
