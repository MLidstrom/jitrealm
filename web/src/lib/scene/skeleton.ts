// A person as a skeleton: where the joints are at any moment, and how the painted parts bend with them.
// Lengths are those of tools/art/figures/people.py: f forward, r to the person's right, u up from the feet.
// The measures, the poses and the shapes of the cloth come from there with the book of parts; what is between two poses,
// and the walk, is worked out here. No browser and no Pixi: renderer.ts makes a mesh of it.

type Point = [number, number];
export type View = 'front' | 'back';
export type Two<T> = [right: T, left: T];

export interface Pose {
	/** Where the heel is, forward and up, and how far the foot is tipped, in degrees */
	foot: Two<[number, number, number]>;
	/** The upper arm from hanging down, and the elbow, in degrees */
	arm: Two<[number, number]>;
	hip: number;
	/** How far apart the feet are */
	lat: number;
	lean: number;
	/** How far before the hips the middle of the cell, or of the seat, is */
	mid: number;
	/** How far the shoulders are turned */
	twist?: number;
	/** 0 when the cloth hangs, 1 when it lies over the thighs */
	lap?: number;
	/** Which drawing of the cloth is nearest: standing, on a seat, on the way to the ground, on it */
	key?: number;
}
export type Poses = Record<'stand' | 'bend' | 'crouch' | 'sit' | 'squat' | 'drop' | 'ground', Pose>;

type Loop = [height: number, sideways: number, forward: number, at?: number];
/** What a loose piece of cloth goes round (people.cloth) */
export interface Cloth {
	rings: { at: Loop; arc?: [number, number] }[];
	hang: { at: Loop; arc?: [number, number]; follow: number; bone: 'thigh' | 'shin'; to: number; r: number }[];
	trail?: { size: [number, number]; low: [number, number]; f: [number, number]; follow: number; ground: number };
	points?: [number, number, number][];
}
export interface Body {
	up: number;
	/** Shoulders and hips to the side */
	sh: number;
	hl: number;
	cloth: Record<string, Cloth>;
}

/** One drawing of a piece: where its picture is, seen from the point between the feet, and in the sheet, with its outline. */
export interface Drawing {
	key: number;
	box: [x: number, y: number, w: number, h: number];
	at: Point;
	line: Point;
	/** How far a limb reaches to the sides, before its first joint and after its last */
	reach?: [half: number, before: number, after: number];
}
export interface Piece {
	how: 'leg' | 'foot' | 'arm' | 'cloth' | 'belt' | 'torso' | 'head';
	/** 0 for the right, 1 for the left */
	side: 0 | 1;
	/** The clothes in it that hang loose */
	cloth: string[];
	drawings: Drawing[];
}

const { SQRT1_2: C, PI } = Math;
/** What a length up is on the canvas */
const rise = 0.866;
const rad = (degrees: number) => (degrees * PI) / 180;
const clamp = (v: number) => Math.max(0, Math.min(1, v));
const mix = (a: number, b: number, t: number) => a + (b - a) * t;
const between = (a: Point, b: Point, t: number): Point => [mix(a[0], b[0], t), mix(a[1], b[1], t)];
const soft = (t: number) => t * t * (3 - 2 * t);
/** From a to b, leaving and arriving at the given speeds */
const curve = (a: number, va: number, b: number, vb: number, t: number) =>
	(2 * t ** 3 - 3 * t ** 2 + 1) * a + (t ** 3 - 2 * t ** 2 + t) * va + (3 * t ** 2 - 2 * t ** 3) * b + (t ** 3 - t ** 2) * vb;

// ---------------------------------------------------------------- poses

/** Works out a pose number by number from the same numbers of others. */
function blend(f: (...n: number[]) => number, ...from: Pose[]): Pose {
	const two = <T extends number[]>(get: (p: Pose) => Two<T>) => [0, 1].map((s) => get(from[0])[s].map((_, i) => f(...from.map((p) => get(p)[s][i])))) as unknown as Two<T>;
	const one = (get: (p: Pose) => number | undefined) => f(...from.map((p) => get(p) ?? 0));
	return { foot: two((p) => p.foot), arm: two((p) => p.arm), hip: one((p) => p.hip), lat: one((p) => p.lat), lean: one((p) => p.lean), mid: one((p) => p.mid), twist: one((p) => p.twist), lap: one((p) => p.lap) };
}

const footLength = 19;
/** How far a planted foot moves back in a quarter of the walk */
const stride = 31;

/** Walking. `phase` goes from 0 to 4 in two steps. */
export function walking(phase: number): Pose {
	const leg = (t: number): [number, number, number] => {
		if (t < 2) {
			// On the ground it goes straight back; it lands on the heel, lies flat, and lifts from the ball
			const h = 24 - stride * t;
			const tip = t < 0.35 ? -16 * (1 - t / 0.35) : t < 1 ? 0 : 34 * (t - 1) ** 1.6;
			return tip > 0 ? [h + footLength * (1 - Math.cos(rad(tip))), footLength * Math.sin(rad(tip)), tip] : [h, 0, tip];
		}
		const [f, u, tip] = [24 - stride * 2 + footLength * (1 - Math.cos(rad(34))), footLength * Math.sin(rad(34)), 34];
		return t < 3
			? [curve(f, -14, -13, 36, t - 2), curve(u, 6, 11, -3, t - 2), curve(tip, 14, 28, -26, t - 2)]
			: [curve(-13, 36, 24, 0, t - 3), curve(11, -3, 0, -6, t - 3), curve(28, -26, -16, -6, t - 3)];
	};
	const arm = (t: number): [number, number] => {
		const q = (t * PI) / 2;
		return [-2.5 - 23.5 * Math.cos(q), 16.5 - 5 * Math.cos(q) - 4 * Math.sin(q)];
	};
	const right = ((phase % 4) + 4) % 4;
	const left = (right + 2) % 4;
	return { foot: [leg(right), leg(left)], arm: [arm(right), arm(left)], hip: 110.5 - 2.9 * Math.cos(PI * right), lat: 9.5, lean: 0, mid: 0, twist: -3 * Math.cos((right * PI) / 2) };
}

/** From standing (0) to walking (1). */
export const setOff = (poses: Poses, phase: number, t: number): Pose => (t <= 0 ? poses.stand : blend((a, b) => mix(a, b, soft(t)), poses.stand, walking(phase)));

/** Through poses that are each reached at a time, without stopping on the way, and softly at both ends. */
function through(keys: Pose[], at: number[], t: number): Pose {
	let i = 0;
	while (i < keys.length - 2 && t >= at[i + 1]) i++;
	const u = clamp((t - at[i]) / (at[i + 1] - at[i]));
	const last = keys.length - 1;
	return blend(
		(p0, p1, p2, p3) => curve(p1, i === 0 ? 0 : (p2 - p0) / 2, p2, i + 1 === last ? 0 : (p3 - p1) / 2, u),
		keys[Math.max(0, i - 1)], keys[i], keys[i + 1], keys[Math.min(last, i + 2)]
	);
}

/** On the way to the ground: 0 on one's feet, 1 sitting. */
export function toGround(poses: Poses, t: number): Pose {
	const pose = through([poses.stand, poses.squat, poses.drop, poses.ground], [0, 0.38, 0.74, 1], t);
	return { ...pose, lap: clamp(t / 0.34), key: t < 0.22 ? 0 : t < 0.62 ? 2 : 3 };
}

/** How far before the middle of the seat one stands who is about to sit down: as far as `before` in seating.ts, in cells */
export const beforeSeat = (cells: number): number => (cells * 128) / (C * 1.36);

/** On the way down to a seat: 0 on one's feet before it, 1 sitting. */
export function toSeat(poses: Poses, before: number, t: number): Pose {
	const stand: Pose = { ...poses.stand, mid: -beforeSeat(before) };
	const pose = through([stand, poses.bend, poses.crouch, poses.sit], [0, 0.35, 0.7, 1], t);
	return { ...pose, lap: clamp((t - 0.15) / 0.45), key: t < 0.42 ? 0 : 1 };
}

// ---------------------------------------------------------------- the joints

interface Leg {
	hip: Point;
	knee: Point;
	ankle: Point;
	heel: Point;
	toe: Point;
	/** Knee and ankle from the side: forward and up */
	kn: Point;
	an: Point;
	/** How near to the one who looks the foot is */
	near: number;
}
export interface Joints {
	at(f: number, r: number, u: number): Point;
	legs: Two<Leg>;
	arms: Two<[Point, Point, Point]>;
}

function kneeOf(hip: Point, ankle: Point): Point {
	const [thigh, shin] = [51, 49];
	const [dx, dy] = [ankle[0] - hip[0], ankle[1] - hip[1]];
	const n = Math.hypot(dx, dy);
	const d = Math.min(n, thigh + shin - 0.05);
	const x = (thigh ** 2 - shin ** 2 + d * d) / (2 * d);
	const h = Math.sqrt(Math.max(0, thigh ** 2 - x * x));
	return [hip[0] + (dx / n) * x - (dy / n) * h, hip[1] + (dy / n) * x + (dx / n) * h];
}

export function joints(body: Body, view: View, pose: Pose): Joints {
	const front = view === 'front';
	const at = (f: number, r: number, u: number): Point => [front ? (f - r) * C : (f + r) * C, (front ? f + r : r - f) * C * 0.5 - u * body.up * rise];
	const leg = (i: 0 | 1): Leg => {
		const s = i ? -1 : 1;
		const [hf, hu, tip] = pose.foot[i];
		const [cos, sin] = [Math.cos(rad(tip)), Math.sin(rad(tip))];
		const on = (x: number, y: number): Point => [hf + cos * x + sin * y, hu - sin * x + cos * y];
		const lat = (pose.lat * body.hl) / 10;
		const an = on(3, 15);
		const kn = kneeOf([0, pose.hip], an);
		const put = ([f, u]: Point, l = lat) => at(f, s * l, u);
		const heel = on(1, 6);
		const middle = (heel[0] + on(footLength - 3, 5)[0]) / 2;
		return { hip: at(0, s * body.hl, pose.hip), knee: put(kn, lat + 0.5), ankle: put(an), heel: put(heel), toe: put(on(footLength + 2, 4)), kn, an, near: front ? middle + s * lat : s * lat - middle };
	};
	const arm = (i: 0 | 1): [Point, Point, Point] => {
		const s = i ? -1 : 1;
		const [upper, lower] = [rad(pose.arm[i][0]), rad(pose.arm[i][0] + pose.arm[i][1])];
		const [sf, su] = [pose.lean * 60.5 - (pose.twist ?? 0) * s, 60.5 + pose.hip];
		const [ef, eu] = [sf + 34 * Math.sin(upper), su - 34 * Math.cos(upper)];
		return [at(sf, s * body.sh, su), at(ef, s * (body.sh + 6), eu), at(ef + 27 * Math.sin(lower), s * (body.sh + 7), eu - 27 * Math.cos(lower))];
	};
	return { at, legs: [leg(0), leg(1)], arms: [arm(0), arm(1)] };
}

// ---------------------------------------------------------------- how each kind of piece bends
// Each gives points in the same order whatever the pose, so that those of the pose it is drawn in say where in the picture they are.

const along = [0, 0.35, 0.7, 0.8, 0.9, 1, 1.1, 1.2, 1.3, 1.65, 2];

/** A place on a limb, from 0 at its first joint to 2 at its last, round the bend at the middle one. */
function onLimb([a, b, c]: [Point, Point, Point], t: number): Point {
	if (t <= 0.7) return between(a, b, t);
	if (t >= 1.3) return between(b, c, t - 1);
	const u = (t - 0.7) / 0.6;
	return between(between(between(a, b, 0.7), b, u), between(b, between(b, c, 0.3), u), u);
}

/** A limb: along two bones. Its thickness never changes. */
function limb(line: [Point, Point, Point], [half, before, after]: [number, number, number]): Point[] {
	const points: Point[] = [];
	const way = (t: number): Point => {
		const [p, q] = [onLimb(line, Math.max(0, t - 0.05)), onLimb(line, Math.min(2, t + 0.05))];
		const n = Math.hypot(q[0] - p[0], q[1] - p[1]) || 1;
		return [(q[0] - p[0]) / n, (q[1] - p[1]) / n];
	};
	const add = ([x, y]: Point, [dx, dy]: Point, further = 0) => points.push([x + dx * further - dy * half, y + dy * further + dx * half], [x + dx * further + dy * half, y + dy * further - dx * half]);
	add(line[0], way(0), -before);
	for (const t of along) add(onLimb(line, t), way(t));
	add(line[2], way(2), after);
	return points;
}
const strip = Array.from({ length: along.length + 1 }, (_, i) => [2 * i, 2 * i + 1, 2 * i + 2, 2 * i + 1, 2 * i + 3, 2 * i + 2]).flat();

/** How far from its bones a limb is painted: `dots` are the painted places. */
export function reachOf(line: [Point, Point, Point], dots: Iterable<Point>): [number, number, number] {
	const [a, , c] = line;
	const n = Math.hypot(c[0] - a[0], c[1] - a[1]);
	const [ux, uy] = [(c[0] - a[0]) / n, (c[1] - a[1]) / n];
	const middle = (line[1][0] - a[0]) * uy - (line[1][1] - a[1]) * ux;
	let [half, before, after] = [0, 0, 0];
	for (const [x, y] of dots) {
		const [px, py] = [x - a[0], y - a[1]];
		const on = px * ux + py * uy;
		const off = px * uy - py * ux;
		half = Math.max(half, Math.abs(off), Math.abs(off - middle));
		before = Math.max(before, -on);
		after = Math.max(after, on - n);
	}
	return [half + 1, before + 1, after + 1];
}

export function hull(points: Point[]): Point[] {
	const sorted = [...points].sort((a, b) => a[0] - b[0] || a[1] - b[1]);
	const half = (all: Point[]) => {
		const kept: Point[] = [];
		for (const q of all) {
			for (let n = kept.length; n > 1 && (kept[n - 1][0] - kept[n - 2][0]) * (q[1] - kept[n - 2][1]) - (kept[n - 1][1] - kept[n - 2][1]) * (q[0] - kept[n - 2][0]) <= 0; n--) kept.pop();
			kept.push(q);
		}
		return kept.slice(0, -1);
	};
	return [...half(sorted), ...half(sorted.reverse())];
}

/** How far forward a leg is at a height. */
function legAt({ kn, an }: Leg, hip: number, u: number): number {
	if (u >= kn[1]) return hip - kn[1] < 1 ? kn[0] : kn[0] * Math.min(1, (hip - u) / (hip - kn[1]));
	return mix(kn[0], an[0], Math.min(1, (kn[1] - u) / Math.max(1, kn[1] - an[1])));
}

/** Everything that some clothes go round in a pose, as `Fig.around` in people.py. */
function around(cloths: Cloth[], body: Body, j: Joints, pose: Pose): Point[] {
	const points: Point[] = [];
	const dz = pose.hip - 113;
	const bent = (u: number) => pose.lean * Math.max(0, u - 113);
	const lap = soft(pose.lap ?? 0);
	const loop = ([u, a, d, f = 0]: Loop, r = 0, [from, to] = [0, 360]): Point[] => {
		const n = to - from === 360 ? 20 : 12;
		return Array.from({ length: n + 1 }, (_, i) => {
			const angle = rad(from + ((to - from) * i) / n);
			return j.at(f + bent(u) + d * Math.sin(angle), r + a * Math.cos(angle), u + dz);
		});
	};
	for (const { rings, hang, trail, points: more = [] } of cloths) {
		for (const ring of rings) points.push(...loop(ring.at, 0, ring.arc));
		for (const [f, r, u] of more) points.push(j.at(f + bent(u), r, u + dz));
		if (trail) {
			const far = Math.min(...j.legs.map((l) => legAt(l, pose.hip, 30 + dz)));
			// Never below the ground
			const floor = trail.ground - pose.hip;
			points.push(...loop([mix(Math.max(trail.low[0], floor), Math.max(trail.low[1], floor), lap), ...trail.size, mix(trail.f[0] + far * trail.follow, trail.f[1], lap)]));
		}
		for (const { at: [u, a, d], arc, follow, bone, to, r } of hang)
			j.legs.forEach((leg, i) => {
				const side = i ? -body.hl : body.hl;
				const f = legAt(leg, pose.hip, u + dz) * follow;
				const middle = j.at(f, side, u + dz);
				const rests = bone === 'thigh' ? between(leg.hip, leg.knee, to) : between(leg.knee, leg.ankle, to);
				// Sitting it lies round the leg on all sides, also what only covers the front
				const hangs = loop([u, a, d, f], side, arc);
				hangs.forEach((q, k) => {
					const [dx, dy] = [q[0] - middle[0], q[1] - middle[1]];
					const n = Math.hypot(dx, dy) || 1;
					const angle = (2 * PI * k) / hangs.length;
					const [x, y] = arc ? [Math.cos(angle), Math.sin(angle)] : [dx / n, dy / n];
					points.push(between(q, [rests[0] + x * r, rests[1] + y * r], lap));
				});
			});
	}
	return points;
}

const spokes = 40;

/** Loose cloth: spokes from its middle to its edge, and on a little for the outline. */
function spread(points: Point[]): Point[] {
	const h = hull(points);
	let [area, cx, cy] = [0, 0, 0];
	let [left, right, top, bottom] = [Infinity, -Infinity, Infinity, -Infinity];
	h.forEach((p, i) => {
		const q = h[(i + 1) % h.length];
		const k = p[0] * q[1] - q[0] * p[1];
		area += k;
		cx += (p[0] + q[0]) * k;
		cy += (p[1] + q[1]) * k;
		[left, right, top, bottom] = [Math.min(left, p[0]), Math.max(right, p[0]), Math.min(top, p[1]), Math.max(bottom, p[1])];
	});
	const c: Point = [cx / area / 3, cy / area / 3];
	const res: Point[] = [c];
	const edge: Point[] = [];
	for (let i = 0; i < spokes; i++) {
		// Spread as the cloth is, so that a corner of it stays a corner
		const [sx, sy] = [(right - left) * Math.cos((i * 2 * PI) / spokes), (bottom - top) * Math.sin((i * 2 * PI) / spokes)];
		const n = Math.hypot(sx, sy);
		const [dx, dy] = [sx / n, sy / n];
		let far = 0;
		for (let k = 0; k < h.length; k++) {
			const [p, q] = [h[k], h[(k + 1) % h.length]];
			const [ex, ey] = [q[0] - p[0], q[1] - p[1]];
			const det = dx * ey - dy * ex;
			if (Math.abs(det) < 1e-9) continue;
			const [px, py] = [p[0] - c[0], p[1] - c[1]];
			const t = (px * ey - py * ex) / det;
			const u = (px * dy - py * dx) / det;
			if (t > far && u >= -1e-6 && u <= 1 + 1e-6) far = t;
		}
		res.push([c[0] + dx * far, c[1] + dy * far]);
		edge.push([c[0] + dx * (far + 4), c[1] + dy * (far + 4)]);
	}
	return [...res, ...edge];
}
const fan = Array.from({ length: spokes }, (_, i) => {
	const [a, b] = [1 + i, 1 + ((i + 1) % spokes)];
	return [0, a, b, a, a + spokes, b, b, a + spokes, b + spokes];
}).flat();

const corners = ([x, y, w, h]: Drawing['box']): Point[] => [[x, y], [x + w, y], [x, y + h], [x + w, y + h]];
const quad = [0, 1, 2, 1, 3, 2];
const indicesOf = (piece: Piece) => (piece.how === 'leg' || piece.how === 'arm' ? strip : piece.how === 'cloth' ? fan : quad);

/** The poses that things are drawn in, by key: KEYS in people.py */
const drawnIn = ({ stand, sit, squat, ground }: Poses): Pose[] => [stand, { ...sit, lap: 1, key: 1 }, { ...squat, lap: 1, key: 2 }, { ...ground, lap: 1, key: 3 }];
/** Which drawing to take for a key that a piece is not drawn in: the first of these that there is */
const nearest = [[0], [1, 2, 0], [2, 1, 0], [3, 2, 0]];
export const drawingFor = (piece: Piece, key: number): Drawing => nearest[key].flatMap((k) => piece.drawings.find((d) => d.key === k) ?? [])[0];

/** The points of a piece in a pose, bent from the drawing of it. */
function shape(piece: Piece, drawing: Drawing, body: Body, j: Joints, pose: Pose, from: Pose, rest: Joints): Point[] {
	const { how, side } = piece;
	if (how === 'leg') return limb([j.legs[side].hip, j.legs[side].knee, j.legs[side].ankle], drawing.reach!);
	if (how === 'arm') return limb(j.arms[side], drawing.reach!);
	if (how === 'cloth') return spread(around(piece.cloth.flatMap((name) => body.cloth[name] ?? []), body, j, pose));
	if (how === 'foot') {
		// Heel, toe and ankle say where all of the foot is
		const [p, q] = [rest.legs[side], j.legs[side]];
		const [ax, ay, bx, by] = [p.toe[0] - p.heel[0], p.toe[1] - p.heel[1], p.ankle[0] - p.heel[0], p.ankle[1] - p.heel[1]];
		const det = ax * by - ay * bx;
		return corners(drawing.box).map(([x, y]) => {
			const [dx, dy] = [x - p.heel[0], y - p.heel[1]];
			const [s, t] = [(dx * by - dy * bx) / det, (ax * dy - ay * dx) / det];
			return [q.heel[0] + (q.toe[0] - q.heel[0]) * s + (q.ankle[0] - q.heel[0]) * t, q.heel[1] + (q.toe[1] - q.heel[1]) * s + (q.ankle[1] - q.heel[1]) * t];
		});
	}
	// The trunk and what is on it lean from the hips; the head follows and stays upright
	const zero = j.at(0, 0, 0);
	return corners(drawing.box).map(([x, y]) => {
		const high = how === 'head' ? 96 : -y / (rise * body.up) - from.hip;
		const [dx, dy] = j.at((pose.lean - from.lean) * high, 0, pose.hip - from.hip);
		return [x + dx - zero[0], y + dy - zero[1]];
	});
}

/** The box a drawing needs in the sheet: all that its points take in, so that nothing of the picture next to it is seen. */
export function roomFor(piece: Piece, drawing: Drawing, body: Body, poses: Poses, view: View): Drawing['box'] {
	const drawn = drawnIn(poses);
	const from = drawn[drawing.key];
	const points = [...corners(drawing.box), ...shape(piece, drawing, body, joints(body, view, from), from, from, joints(body, view, poses.stand))];
	const [xs, ys] = [points.map(([x]) => x), points.map(([, y]) => y)];
	// Whole pixels from where the picture is, which itself may lie between two
	const [x, y] = [drawing.box[0] - Math.ceil(drawing.box[0] - Math.min(...xs)), drawing.box[1] - Math.ceil(drawing.box[1] - Math.min(...ys))];
	return [x, y, Math.ceil(Math.max(...xs) - x), Math.ceil(Math.max(...ys) - y)];
}

// ---------------------------------------------------------------- all of it together

export interface Rig {
	/** Two numbers for each point: first the outlines of all the pieces, then the pieces */
	size: number;
	/** Where in the sheet the points are, from 0 to 1, for each key */
	uvs: Float32Array[];
	/** What to draw, from the back to the front, with the right leg nearest and with the left */
	orders: Two<Uint32Array>;
	/** Writes where the points are in a pose. The middle of the cell, or of the floor under the seat, is at 0, 0 */
	bend(pose: Pose, to: Float32Array): { key: number; order: 0 | 1 };
}

/** Everything that does not change while a person moves. `pieces` are those of one view, from the back to the front. */
export function rigOf(body: Body, poses: Poses, view: View, pieces: Piece[], sheet: { width: number; height: number }): Rig {
	const drawn = drawnIn(poses);
	const drawnJoints = drawn.map((pose) => joints(body, view, pose));
	const parts: { piece: Piece; first: number; indices: number[]; inside: { at: Point; line: Point; points: Point[] }[] }[] = [];
	let count = 0;
	for (const piece of pieces) {
		const inside = drawn.map((_, key) => {
			const drawing = drawingFor(piece, key);
			const [x0, y0] = drawing.box;
			const from = drawn[drawing.key];
			const points = shape(piece, drawing, body, drawnJoints[drawing.key], from, from, drawnJoints[0]);
			return { at: drawing.at, line: drawing.line, points: points.map(([x, y]): Point => [x - x0, y - y0]) };
		});
		parts.push({ piece, first: count, indices: indicesOf(piece), inside });
		count += inside[0].points.length;
	}
	const uvs = drawn.map((_, key) => new Float32Array((['line', 'at'] as const).flatMap((which) => parts.flatMap(({ inside }) => inside[key].points.flatMap(([x, y]) => [(inside[key][which][0] + x) / sheet.width, (inside[key][which][1] + y) / sheet.height])))));
	// The legs pass each other; all else keeps its order
	const isLeg = ({ piece }: (typeof parts)[number]) => piece.how === 'leg' || piece.how === 'foot';
	const legs = parts.filter(isLeg);
	const start = Math.max(0, parts.findIndex(isLeg));
	const order = (far: 0 | 1) => {
		const all = [...parts.slice(0, start), ...legs.filter((p) => p.piece.side === far), ...legs.filter((p) => p.piece.side !== far), ...parts.slice(start + legs.length)];
		return new Uint32Array([0, count].flatMap((from) => all.flatMap((p) => p.indices.map((i) => from + p.first + i))));
	};
	return {
		size: count * 4,
		uvs,
		orders: [order(1), order(0)],
		bend(pose, to) {
			const j = joints(body, view, pose);
			const [ox, oy] = j.at(-pose.mid, 0, 0);
			const key = pose.key ?? 0;
			for (const { piece, first } of parts) {
				const drawing = drawingFor(piece, key);
				shape(piece, drawing, body, j, pose, drawn[drawing.key], drawnJoints[0]).forEach(([x, y], i) => {
					const at = (first + i) * 2;
					to[at] = to[at + count * 2] = x + ox;
					to[at + 1] = to[at + count * 2 + 1] = y + oy;
				});
			}
			return { key, order: j.legs[0].near >= j.legs[1].near ? 0 : 1 };
		}
	};
}

/** How far the head of someone in a pose is below that of one who stands on the same spot, on the canvas. */
export const sunk = (body: Body, view: View, poses: Poses, pose: Pose): number => {
	const { at } = joints(body, view, pose);
	return at(pose.lean * 96 - pose.mid, 0, pose.hip)[1] - at(0, 0, poses.stand.hip)[1];
};
