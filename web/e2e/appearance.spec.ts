import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Page } from '@playwright/test';
import { command, playerName, register } from './helpers.ts';

const box = (page: Page) => page.getByRole('dialog', { name: 'Your appearance' });

// How many of the pixels of the preview are painted, and a number that changes with their colours
const painted = (page: Page) =>
	page.locator('dialog canvas').evaluate((canvas: HTMLCanvasElement) => {
		const { data } = canvas.getContext('2d')!.getImageData(0, 0, canvas.width, canvas.height);
		let [solid, sum] = [0, 0];
		for (let i = 0; i < data.length; i += 4) {
			if (data[i + 3]) solid++;
			sum = (sum * 31 + data[i] + data[i + 1] * 256 + data[i + 2] * 65536) % 1_000_000_007;
		}
		return { solid, sum };
	});

test('a new player chooses their looks, sees them in the preview and is not asked again', async ({ page }) => {
	const looks: string[] = [];
	page.on('websocket', (socket) =>
		socket.on('framereceived', ({ payload }) => {
			const m = JSON.parse(String(payload));
			for (const e of [...(m.scene?.entities ?? []), ...(m.changed ?? [])]) if (e.id === 'player' || e.kind === 'player') looks.push(e.look);
		})
	);
	await register(page, playerName(), true);
	await expect.poll(async () => (await painted(page)).solid).toBeGreaterThan(5000);
	const before = await painted(page);

	// The inputs are out of sight, so what is clicked is what is seen
	await box(page).getByText('Woman', { exact: true }).click();
	await box(page).getByText('Braid', { exact: true }).click();
	await box(page).getByRole('radiogroup', { name: 'Hair, colour' }).getByTitle('Auburn').click();
	await box(page).getByRole('radiogroup', { name: 'Top, second colour' }).getByTitle('Plum').click();
	await expect.poll(async () => (await painted(page)).sum).not.toBe(before.sum);

	await box(page).getByRole('button', { name: 'Save' }).click();
	await expect(box(page)).toBeHidden();
	await expect(page.getByRole('log')).toContainText('Your appearance is saved.');
	await expect.poll(() => looks.at(-1)).toBe('woman_normal;skin=tan;face=1;hair=braid/auburn;beard=none;glasses=none;top=tunic/blue/plum;bottom=trousers/grey;feet=boots/leather');

	await page.reload();
	await expect(page.getByRole('log')).toContainText('Welcome to JitRealm');
	await command(page, 'appearance');
	await expect(page.getByRole('log')).toContainText('braid, auburn');
	await expect(box(page)).toBeHidden();

	// From the menu it opens with what was chosen, and Cancel changes nothing
	await page.getByRole('button', { name: 'Got it' }).click();
	await page.getByRole('menuitem', { name: 'Actions', exact: true }).click();
	await page.getByRole('menuitem', { name: 'Change appearance' }).click();
	await expect(box(page).getByRole('radio', { name: 'Woman', exact: true })).toBeChecked();
	await box(page).getByText('Man', { exact: true }).click();
	await box(page).getByRole('button', { name: 'Cancel' }).click();
	await command(page, 'appearance body');
	await expect(page.getByRole('log')).toContainText('Your body: woman normal');
});

test('a bald head is whole from behind too', async ({ page }) => {
	await register(page, playerName(), true);
	// Painted pixels above the shoulders, from the front and from behind
	const heads = () =>
		page.locator('dialog canvas').evaluate((canvas: HTMLCanvasElement) =>
			[0, 128].map((x) => canvas.getContext('2d')!.getImageData(x, 0, 128, 60).data.filter((v, i) => i % 4 === 3 && v > 128).length)
		);
	for (const body of ['Man', 'Woman']) {
		await box(page).getByText(body, { exact: true }).click();
		await box(page).getByText('Short', { exact: true }).click();
		await expect.poll(async () => (await heads())[0]).toBeGreaterThan(1000);
		const [haired] = await heads();
		await box(page).getByText('Bald', { exact: true }).click();
		await expect.poll(async () => (await heads())[0]).toBeLessThan(haired);
		const [front, back] = await heads();
		expect(back / front, body).toBeGreaterThan(0.85);
		await page.locator('dialog canvas').screenshot({ path: `test-results/screens/bald-${body}.png` });
	}
});

test('the box can be used with the keyboard alone, and Escape is no', async ({ page }) => {
	await register(page, playerName(), true);
	await expect(box(page).getByRole('radio', { name: 'Man', exact: true })).toBeFocused();
	await page.keyboard.press('ArrowRight');
	await expect(box(page).getByRole('radio', { name: 'Slim man' })).toBeChecked();
	await page.keyboard.press('Tab');
	await expect(box(page).getByRole('radio', { name: 'Tanned' })).toBeFocused();
	await page.keyboard.press('Escape');
	await expect(box(page)).toBeHidden();

	await page.reload();
	await expect(page.getByRole('log')).toContainText('Welcome to JitRealm');
	await command(page, 'appearance body');
	await expect(page.getByRole('log')).toContainText('Your body: man normal');
	await expect(box(page)).toBeHidden();
});

for (const [name, width, height] of [['desktop', 1440, 900], ['small-phone', 360, 800], ['lying-phone', 740, 360]] as const)
	test(`the box fits and has no accessibility violations, ${name}`, async ({ page }) => {
		await page.setViewportSize({ width, height });
		await register(page, playerName(), true);
		await expect.poll(async () => (await painted(page)).solid).toBeGreaterThan(5000);
		for (const button of ['Not now', 'Save']) await expect(box(page).getByRole('button', { name: button })).toBeInViewport({ ratio: 1 });
		expect(await box(page).evaluate((d) => [...d.querySelectorAll('*')].filter((e) => !e.closest('.sr-only') && e.scrollWidth > e.clientWidth + 1 && getComputedStyle(e).overflowX === 'auto').length)).toBe(0);
		await page.screenshot({ path: `test-results/screens/appearance-${name}.png` });
		const { violations } = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa']).analyze();
		expect(violations.map((v) => `${v.id}: ${v.nodes[0]?.target.join(' ')}`)).toEqual([]);
		// The last choice can be reached
		await box(page).getByRole('radiogroup', { name: 'Shoes, colour' }).getByTitle('Plum').click();
		await expect(box(page).getByRole('radiogroup', { name: 'Shoes, colour' }).getByRole('radio', { name: 'Plum' })).toBeChecked();
	});
