import { defineConfig } from '@playwright/test';

/** The tests start their own game server (e2e/server.ts) with its own folders; nothing real is touched. */
export default defineConfig({
	testDir: 'e2e',
	globalSetup: './e2e/global-setup.ts',
	globalTeardown: './e2e/global-teardown.ts',
	workers: 1,
	timeout: 60_000,
	expect: { timeout: 15_000 },
	outputDir: 'test-results',
	reporter: [['list']],
	use: {
		baseURL: 'http://127.0.0.1:8180',
		trace: 'retain-on-failure'
	}
});
