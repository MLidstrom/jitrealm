// Renders svg files to png at 4x: node render.mjs [from] [to]. Without arguments svg/ to work/, for the cat and the icons.
import { chromium } from '../../../web/node_modules/@playwright/test/index.mjs';
import { readdirSync, readFileSync, mkdirSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import path from 'node:path';
const here = path.dirname(fileURLToPath(import.meta.url));
const from = process.argv[2] ?? path.join(here, 'svg');
const to = process.argv[3] ?? path.join(here, 'work');
mkdirSync(to, { recursive: true });
const browser = await chromium.launch();
const waiting = readdirSync(from).filter((f) => f.endsWith('.svg'));
await Promise.all([1, 2, 3, 4].map(async () => {
 const page = await browser.newPage({ deviceScaleFactor: 4 });
 for (let f; (f = waiting.pop()); ) {
  const svg = readFileSync(path.join(from, f), 'utf8');
  const [, w, h] = svg.match(/width="(\d+)" height="(\d+)"/).map(Number);
  await page.setViewportSize({ width: w, height: h });
  await page.setContent(`<style>*{margin:0}svg{display:block}</style>${svg}`);
  await page.screenshot({ path: path.join(to, f.replace('.svg', '.png')), omitBackground: true });
 }
}));
await browser.close();
