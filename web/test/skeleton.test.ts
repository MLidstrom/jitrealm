import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import type { Book } from '../src/lib/scene/figures.ts';
import { joints, rigOf, setOff, sunk, toGround, toSeat, walking, type Drawing, type Piece, type Pose } from '../src/lib/scene/skeleton.ts';

const { bodies, poses } = JSON.parse(readFileSync(new URL('../static/assets/figures/figures.json', import.meta.url), 'utf8')) as Book;
const body = bodies.man_normal;
const views = ['front', 'back'] as const;
const away = (a: number[], b: number[]) => Math.hypot(a[0] - b[0], a[1] - b[1]);
const steps = (from: number, to: number, n = 60) => Array.from({ length: n + 1 }, (_, i) => from + ((to - from) * i) / n);

const drawing = (key: number, box: Drawing['box'], at: [number, number], reach?: Drawing['reach']): Drawing => ({ key, box, at, line: [at[0], at[1] + 300], reach });
const pieces: Piece[] = [
	{ how: 'foot', side: 1, cloth: [], drawings: [drawing(0, [-10, -20, 30, 30], [0, 0])] },
	{ how: 'leg', side: 1, cloth: [], drawings: [drawing(0, [-20, -110, 60, 110], [0, 0], [15, 8, 8])] },
	{ how: 'foot', side: 0, cloth: [], drawings: [drawing(0, [-10, -20, 30, 30], [0, 0])] },
	{ how: 'leg', side: 0, cloth: [], drawings: [drawing(0, [-20, -110, 60, 110], [0, 0], [15, 8, 8])] },
	{ how: 'cloth', side: 0, cloth: ['linen', 'skirt'], drawings: [0, 1, 2, 3].map((key) => drawing(key, [-40, -120, 90, 130], [90 * key, 0])) },
	{ how: 'torso', side: 0, cloth: [], drawings: [drawing(0, [-20, -170, 40, 80], [0, 0])] },
	{ how: 'head', side: 0, cloth: [], drawings: [drawing(0, [-20, -200, 40, 40], [0, 0])] }
];
const sheet = { width: 400, height: 600 };

test('nothing is bent in the pose it is drawn in', () => {
	for (const view of views) {
		const rig = rigOf(body, poses, view, pieces, sheet);
		const to = new Float32Array(rig.size);
		assert.equal(rig.bend(poses.stand, to).key, 0);
		// Then a place in the picture is as far from the first of its piece as it is on the figure
		for (let i = 0; i < rig.size; i += 2) {
			const [u, v] = [rig.uvs[0][i] * sheet.width, rig.uvs[0][i + 1] * sheet.height - (i < rig.size / 2 ? 300 : 0)];
			const box = pieces.map((p) => p.drawings[0].box).some(([x, y]) => away([u + x, v + y], [to[i], to[i + 1]]) < 0.01);
			assert.ok(box, `${view} ${i}`);
		}
	}
});

test('every index points at something, and the legs change places when they pass', () => {
	const rig = rigOf(body, poses, 'front', pieces, sheet);
	for (const order of rig.orders) assert.ok(order.length % 3 === 0 && Math.max(...order) < rig.size / 2);
	assert.deepEqual([...rig.orders[0]].sort(), [...rig.orders[1]].sort());
	const to = new Float32Array(rig.size);
	assert.deepEqual(new Set(steps(0, 4).map((phase) => rig.bend(walking(phase), to).order)), new Set([0, 1]));
});

test('no pose breaks a leg, and nothing jumps on the way', () => {
	const ways: Record<string, Pose[]> = {
		walk: steps(0, 4, 240).map(walking),
		'setting off': steps(0, 1).map((t) => setOff(poses, 1 + t, t)),
		'to the ground': steps(0, 1, 120).map((t) => toGround(poses, t)),
		'to a seat': steps(0, 1, 120).map((t) => toSeat(poses, 0.36, t))
	};
	for (const [name, way] of Object.entries(ways)) for (const who of Object.values(bodies)) for (const view of views) {
		const all = way.map((pose) => joints(who, view, pose));
		all.forEach((j, i) => {
			for (const s of [0, 1] as const) {
				const { kn, an } = j.legs[s];
				assert.ok(Math.abs(away(kn, [0, way[i].hip]) - 51) < 0.1, `${name}: thigh`);
				assert.ok(Math.abs(away(kn, an) - 49) < 6, `${name}: shin ${away(kn, an)}`);
				if (i) for (const joint of ['knee', 'ankle'] as const) assert.ok(away(j.legs[s][joint], all[i - 1].legs[s][joint]) < 5, `${name}: ${joint} at ${i}`);
			}
		});
	}
});

test('the walk begins where it ends, and the ways down begin standing', () => {
	assert.deepEqual(walking(4), walking(0));
	assert.equal(setOff(poses, 1.3, 0), poses.stand);
	for (const start of [toGround(poses, 0), toSeat(poses, 0.36, 0)]) assert.deepEqual([start.hip, start.foot, start.arm, start.key], [poses.stand.hip, poses.stand.foot, poses.stand.arm, 0]);
	assert.deepEqual([toGround(poses, 1).hip, toGround(poses, 1).key, toSeat(poses, 0.36, 1).hip, toSeat(poses, 0.36, 1).key], [poses.ground.hip, 3, poses.sit.hip, 1]);
});

test('the name follows the head down', () => {
	assert.equal(sunk(body, 'front', poses, poses.stand), 0);
	const down = steps(0, 1).map((t) => sunk(body, 'front', poses, toGround(poses, t)));
	assert.ok(down.at(-1)! > 50 && down.at(-1)! < 110);
});
