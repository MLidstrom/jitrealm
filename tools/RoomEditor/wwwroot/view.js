// Draws the room in 2:1 isometric, from one of four sides, and says what is under the pointer.

const HW = 64; // half a cell across the screen
const HH = 32;
export const SIDE = 64; // one cube side up the screen
const TALL = 3 * SIDE; // high enough for a door that a figure can walk through, as in the game
const COURSE = 2 * SIDE; // what one wall picture covers; higher up it begins again
const LOW = 0.5 * SIDE;
const MOUNT = 1.8 * SIDE; // where a torch hangs, above the heads, as in the game
const THICK = 0.26; // of a cell
const SPRITE = HW / 128; // the pictures of furniture are in the units of the game, twice these
const LIGHTS = { torch_wall: [5.25, '255,170,80'], fireplace: [6, '255,150,60'], lantern_post: [4.5, '255,200,120'] };

const paints = {
	table: '#a97b45', bar: '#7d5430', chair: '#946a3d', bookshelf: '#5f3d22', wardrobe: '#684427', barrel: '#80562f',
	chest: '#9c6b2f', well: '#8b8f99', plant: '#4d8a46', rug: '#8e2f33', fireplace: '#777b85', anvil: '#3f434d',
	torch_wall: '#c9772e', lantern_post: '#8d8a5a', tree: '#2f5d34', bed: '#8c6f8f', bench: '#9a7448', bones: '#cfc7b0'
};

export const paintOf = (tile) => paints[tile.sprite] ?? '#8a7560';

export function shade(hex, factor) {
	const n = parseInt(hex.slice(1), 16);
	const c = (shift) => Math.min(255, Math.round(((n >> shift) & 255) * factor));
	return `rgb(${c(16)},${c(8)},${c(0)})`;
}

/** The ways a thing can face, a quarter turn at a time. North is up on the plan. */
export const FACINGS = ['s', 'w', 'n', 'e'];
const ahead = { s: [0, 1], w: [-1, 0], n: [0, -1], e: [1, 0] };

/** Whether a thing that faces this way takes up depth by width instead of width by depth. */
export const turnedBy = (tile, facing) => (FACINGS.indexOf(facing) - FACINGS.indexOf(tile.facing)) % 2 !== 0;
export const sizeOf = (tile, facing) => (turnedBy(tile, facing) ? [tile.depth, tile.width] : [tile.width, tile.depth]);

/** Where a thing on a wall hangs: on the edge of its cell that it turns its back to, wall or not. */
export function mountEdge(thing) {
	const { x, y, facing } = thing;
	const at = { s: [x + 0.5, y + THICK / 2], e: [x + THICK / 2, y + 0.5], n: [x + 0.5, y + 1 - THICK / 2], w: [x + 1 - THICK / 2, y + 0.5] };
	return { at: at[facing] };
}

// Grounds that run into each other out of doors: the higher number reaches in over the lower. As in the
// game (web/src/lib/scene/design.ts)
const grounds = { floor_water: 0, floor_cobble: 1, floor_field: 2, floor_dirt: 3, floor_sand: 4, floor_grass: 5 };

function fringeAlpha(px, py, side, size) {
	const inward = [py, size - 1 - px, size - 1 - py, px][side];
	const along = (side % 2 ? py : px) / size;
	const depth = (size / 128) * (20 + 8 * Math.sin(2 * Math.PI * 3 * along) + 5 * Math.sin(2 * Math.PI * 7 * along + 1));
	return Math.max(0, Math.min(1, (depth * 1.3 - inward) / (depth * 0.8)));
}

const fringed = new WeakMap(); // picture -> pieces that fade out from one side

function fringe(frame, side) {
	let made = fringed.get(frame.image);
	if (!made) fringed.set(frame.image, (made = new Map()));
	const key = `${frame.x},${frame.y},${side}`;
	let piece = made.get(key);
	if (!piece) {
		const image = document.createElement('canvas');
		image.width = frame.w;
		image.height = frame.h;
		const c = image.getContext('2d', { willReadFrequently: true });
		c.drawImage(frame.image, frame.x, frame.y, frame.w, frame.h, 0, 0, frame.w, frame.h);
		const pixels = c.getImageData(0, 0, frame.w, frame.h);
		for (let py = 0; py < frame.h; py++)
			for (let px = 0; px < frame.w; px++) pixels.data[(py * frame.w + px) * 4 + 3] *= fringeAlpha(px, py, side, frame.w);
		c.putImageData(pixels, 0, 0);
		made.set(key, (piece = { image, x: 0, y: 0, w: frame.w, h: frame.h }));
	}
	return piece;
}

// A stable choice of variant for a place, so that a floor does not change when it is drawn again
export const variant = (x, y, count) => ((((x * 73856093) ^ (y * 19349663) ^ (x * y * 83492791)) >>> 3) % count);

export function createView(canvas, library) {
	const ctx = canvas.getContext('2d');
	const camera = { turn: 0, zoom: 1, x: 0, y: 0, fitted: false };
	let room = null;
	let faces = []; // what can be hit, furthest first

	const turnPoint = (gx, gy) => {
		const { width: W, height: H } = room;
		return [[gx, gy], [H - gy, gx], [W - gx, H - gy], [gy, W - gx]][camera.turn];
	};
	const turnNormal = (x, y) => [[x, y], [-y, x], [-x, -y], [y, -x]][camera.turn];

	/** The screen point of a point of the grid, z pixels above the floor, before zoom. */
	const project = (gx, gy, z = 0) => {
		const [u, v] = turnPoint(gx, gy);
		return { x: (u - v) * HW, y: (u + v) * HH - z };
	};

	/** The point of the grid under a point of the canvas. */
	function toGrid(px, py) {
		const x = (px - camera.x) / camera.zoom;
		const y = (py - camera.y) / camera.zoom;
		const u = (y / HH + x / HW) / 2;
		const v = (y / HH - x / HW) / 2;
		const { width: W, height: H } = room;
		const [gx, gy] = [[u, v], [v, H - u], [W - u, H - v], [W - v, u]][camera.turn];
		return { x: gx, y: gy };
	}

	function fit() {
		const corners = [project(0, 0), project(room.width, 0), project(0, room.height), project(room.width, room.height)];
		const xs = corners.map((c) => c.x);
		const ys = corners.map((c) => c.y);
		const w = Math.max(...xs) - Math.min(...xs);
		const h = Math.max(...ys) - Math.min(...ys) + TALL;
		camera.zoom = Math.min(1.5, Math.max(0.2, Math.min((canvas.clientWidth - 40) / w, (canvas.clientHeight - 60) / h)));
		camera.x = canvas.clientWidth / 2 - ((Math.max(...xs) + Math.min(...xs)) / 2) * camera.zoom;
		camera.y = canvas.clientHeight / 2 - ((Math.max(...ys) + Math.min(...ys) - TALL) / 2) * camera.zoom;
		camera.fitted = true;
	}

	const path = (points) => {
		ctx.beginPath();
		points.forEach((p, i) => (i ? ctx.lineTo(p.x, p.y) : ctx.moveTo(p.x, p.y)));
		ctx.closePath();
	};
	const fill = (points, style) => {
		path(points);
		ctx.fillStyle = style;
		ctx.fill();
	};
	const stroke = (points, style, width = 1) => {
		path(points);
		ctx.strokeStyle = style;
		ctx.lineWidth = width;
		ctx.stroke();
	};

	/** A picture laid on the parallelogram at origin with the sides ex and ey. */
	function texture(frame, origin, ex, ey, from = 0, to = 1) {
		const h = frame.h * (to - from);
		ctx.save();
		ctx.transform(ex.x / frame.w, ex.y / frame.w, ey.x / h, ey.y / h, origin.x, origin.y);
		ctx.drawImage(frame.image, frame.x, frame.y + frame.h * from, frame.w, h, 0, 0, frame.w + 0.6, h + 0.6);
		ctx.restore();
	}

	const frameOf = (material, x, y) => {
		const frames = library.frames(material);
		return frames.length ? frames[variant(x, y, frames.length)] : null;
	};

	function drawFloor(x, y, material) {
		const origin = project(x, y);
		const a = project(x + 1, y);
		const b = project(x, y + 1);
		const corners = [origin, a, project(x + 1, y + 1), b];
		const frame = frameOf(material, x, y);
		if (!frame) fill(corners, library.colour(material));
		else texture(frame, origin, { x: a.x - origin.x, y: a.y - origin.y }, { x: b.x - origin.x, y: b.y - origin.y });
	}

	/** The neighbouring grounds that run in over a cell, unless a wall stands between. */
	function drawFringes(x, y) {
		const rankAt = (cx, cy) => grounds[library.countsAs(room.floor[cy]?.[cx])];
		const own = rankAt(x, y);
		if (own === undefined) return;
		const walled = (wx, wy, side) => room.walls.some((w) => w.x === wx && w.y === wy && w.side === side);
		const over = [[0, -1, x, y, 'n'], [1, 0, x + 1, y, 'w'], [0, 1, x, y + 1, 'n'], [-1, 0, x, y, 'w']]
			.map(([dx, dy, wx, wy, edge], side) => ({ side, rank: walled(wx, wy, edge) ? undefined : rankAt(x + dx, y + dy), material: room.floor[y + dy]?.[x + dx] }))
			.filter((n) => n.rank > own)
			.sort((a, b) => a.rank - b.rank);
		const origin = project(x, y);
		const a = project(x + 1, y);
		const b = project(x, y + 1);
		for (const { side, material } of over) {
			const frame = frameOf(material, x, y);
			if (frame) texture(fringe(frame, side), origin, { x: a.x - origin.x, y: a.y - origin.y }, { x: b.x - origin.x, y: b.y - origin.y });
		}
	}

	/** Which face of a wall the camera sees, and whether it is cut low. */
	function wallSight(wall, mode) {
		const [nx, ny] = wall.side === 'n' ? [0, 1] : [1, 0];
		const [u, v] = turnNormal(nx, ny);
		const near = u + v > 0;
		const own = [wall.x, wall.y];
		const other = wall.side === 'n' ? [wall.x, wall.y - 1] : [wall.x - 1, wall.y];
		const [hx, hy] = near ? other : own; // the cell that the wall hides
		const hidesFloor = !!room.floor[hy]?.[hx];
		return { near, low: mode === 'down' || (mode === 'cutaway' && hidesFloor) };
	}

	function drawWall(wall, mode, ghost) {
		const { near, low } = wallSight(wall, mode);
		// A door is a kind of wall and takes its place. It keeps its full height where walls are cut down
		const height = low && wall.opening !== 'door' ? LOW : TALL;
		const along = wall.side === 'n' ? [1, 0] : [0, 1];
		const across = wall.side === 'n' ? [0, 1] : [1, 0];
		const out = (near ? 0.5 : -0.5) * THICK;
		const point = (t, o, z) => project(wall.x + along[0] * t + across[0] * o, wall.y + along[1] * t + across[1] * o, z);

		// At an end of a row of walls it reaches out to close the corner
		const next = (by) => room.walls.some((w) => w.side === wall.side && w.x === wall.x + along[0] * by && w.y === wall.y + along[1] * by);
		const from = next(-1) ? 0 : -THICK / 2;
		const to = next(1) ? 1 : 1 + THICK / 2;

		let [t0, t1] = [from, to];
		if (point(from, out, 0).x > point(to, out, 0).x) [t0, t1] = [to, from];
		// From the left of the screen to the right
		const left = (a, z) => point(t0 + (t1 - t0) * a, out, z);
		const face = (a, b, z0, z1) => [left(a, z0), left(b, z0), left(b, z1), left(a, z1)];
		const whole = face(0, 1, 0, height);
		const rising = whole[1].y < whole[0].y;
		// The face shows what it is covered with; the end and the top show what the wall is built of
		const at = [wall.x * 2 + (wall.side === 'n' ? 0 : 1), wall.y];
		const cover = near ? wall.near : wall.far;
		const frame = frameOf(cover, ...at);
		const built = frameOf(wall.material, ...at);
		const colour = library.colour(wall.material);
		// A door and a window are types of wall: their picture lies over the face
		const picture = wall.opening ? library.object(wall.opening) : null;

		ctx.save();
		if (ghost) ctx.globalAlpha = 0.55;
		// The end that looks towards the camera
		const [au, av] = turnNormal(along[0], along[1]);
		const end = au + av > 0 ? to : from;
		const endFace = [point(end, -0.5 * THICK, 0), point(end, 0.5 * THICK, 0), point(end, 0.5 * THICK, height), point(end, -0.5 * THICK, height)];
		fill(endFace, shade(colour, 0.6));

		const origin = whole[3];
		// A part of a picture between two heights of the face
		const onFace = (picture, lower, upper, from = 0, to = 1) =>
			texture(picture, { x: origin.x, y: origin.y + height - upper }, { x: whole[2].x - origin.x, y: whole[2].y - origin.y }, { x: 0, y: upper - lower }, from, to);
		const cut = Math.max(0, 1 - height / COURSE);
		if (frame) {
			onFace(frame, 0, Math.min(height, COURSE), cut);
			if (height > COURSE) onFace(frame, COURSE, height, 0, (height - COURSE) / COURSE);
		} else fill(whole, shade(library.colour(cover), rising ? 0.8 : 0.95));
		const opening = picture && { ...picture, ...picture.frame };
		if (opening && wall.opening === 'door') onFace(opening, 0, height);
		else if (opening && height > COURSE) onFace(opening, 0.4 * SIDE, COURSE + 0.4 * SIDE);
		else if (opening) onFace(opening, 0, height, cut);
		if (rising) fill(whole, 'rgba(10,8,30,0.28)');
		// Only along the wall: a line down the ends would show a seam between each pair of cells
		const longEdges = ([a, b, c, d], style, width) => { stroke([a, b], style, width); stroke([d, c], style, width); };
		longEdges(whole, 'rgba(12,8,20,0.55)');

		// The capstones on top
		const top = [point(from, -0.5 * THICK, height), point(to, -0.5 * THICK, height), point(to, 0.5 * THICK, height), point(from, 0.5 * THICK, height)];
		if (built) texture({ ...built, h: built.h / 5 }, top[0], { x: top[1].x - top[0].x, y: top[1].y - top[0].y }, { x: top[3].x - top[0].x, y: top[3].y - top[0].y });
		else fill(top, colour);
		fill(top, 'rgba(220,215,255,0.16)');
		longEdges(top, 'rgba(12,8,20,0.8)', 1.2);
		ctx.restore();
		const shapes = [whole, top];
		if (!ghost) faces.push({ kind: 'wall', wall, near, shapes });
	}

	/** The shadow where a wall meets the floor. */
	function shadeWall(wall) {
		const across = wall.side === 'n' ? [0, 1] : [1, 0];
		const along = wall.side === 'n' ? [1, 0] : [0, 1];
		for (const way of [1, -1]) {
			const at = (t, o) => project(wall.x + along[0] * t + across[0] * o * way, wall.y + along[1] * t + across[1] * o * way);
			const cell = way > 0 ? [wall.x, wall.y] : [wall.x - across[0], wall.y - across[1]];
			if (!room.floor[cell[1]]?.[cell[0]]) continue;
			const a = at(0.5, 0.1);
			const b = at(0.5, 0.6);
			const fade = ctx.createLinearGradient(a.x, a.y, b.x, b.y);
			fade.addColorStop(0, 'rgba(8,5,20,0.45)');
			fade.addColorStop(1, 'rgba(8,5,20,0)');
			fill([at(0, 0), at(1, 0), at(1, 0.6), at(0, 0.6)], fade);
		}
	}

	function drawThing(thing, tile, ghost, bad) {
		const [w, d] = sizeOf(tile, thing.facing);
		const picture = library.object(tile.name);
		ctx.save();
		if (ghost) ctx.globalAlpha = 0.65;
		if (ghost || bad) {
			const area = [project(thing.x, thing.y), project(thing.x + w, thing.y), project(thing.x + w, thing.y + d), project(thing.x, thing.y + d)];
			fill(area, bad ? 'rgba(230,70,70,0.45)' : 'rgba(90,170,255,0.3)');
		}
		if (!picture) {
			drawBlock(thing, tile, ghost, bad, w, d);
		} else if (tile.name === 'rug') {
			const origin = project(thing.x, thing.y);
			const x1 = project(thing.x + w, thing.y);
			const y1 = project(thing.x, thing.y + d);
			const toX = { x: x1.x - origin.x, y: x1.y - origin.y };
			const toY = { x: y1.x - origin.x, y: y1.y - origin.y };
			// The corners of the picture, turned with the rug
			const corners = [origin, x1, project(thing.x + w, thing.y + d), y1];
			const first = FACINGS.indexOf(thing.facing);
			const corner = (i) => corners[(first + i) % 4];
			const [a, b, c] = [corner(0), corner(1), corner(3)];
			texture({ image: picture.image, ...picture.frame }, a, { x: b.x - a.x, y: b.y - a.y }, { x: c.x - a.x, y: c.y - a.y });
			if (!ghost) faces.push({ kind: 'thing', thing, shapes: [[origin, x1, project(thing.x + w, thing.y + d), y1]] });
		} else {
			// Which picture, and which way round, from where the camera sees the thing
			const [u, v] = turnNormal(...ahead[thing.facing]);
			const back = (u < 0 || v < 0) && picture.back;
			const f = back || picture.frame;
			const width = f.w * SPRITE;
			const height = f.h * SPRITE;
			const centre = project(thing.x + w / 2, thing.y + d / 2);
			let mirror = (u !== 0) !== picture.mirrored;
			let x = centre.x - width / 2;
			let y = centre.y + picture.base * SPRITE - height;
			const mount = picture.mounted && mountEdge(thing);
			if (mount) {
				const on = project(...mount.at, MOUNT);
				mirror = on.x > centre.x;
				x = on.x - width / 2;
				y = on.y - height * 0.65;
			} else if (!picture.mounted && tile.height > 0) {
				ctx.fillStyle = 'rgba(8,5,20,0.3)';
				ctx.beginPath();
				ctx.ellipse(centre.x, centre.y + 4, Math.min(width * 0.45, (w + d) * HW * 0.4), Math.min(width * 0.2, (w + d) * HH * 0.36), 0, 0, Math.PI * 2);
				ctx.fill();
			}
			if (mount && picture.hangs) {
				// Cloth follows the wall: down to the right on a north wall, up on a west wall
				const slope = mirror ? 0.5 : -0.5;
				ctx.translate(x + width / 2, y);
				ctx.transform(1, slope, 0, 1, 0, 0);
				ctx.drawImage(picture.image, f.x, f.y, f.w, f.h, -width / 2, 0, width, height);
			} else if (mirror) {
				ctx.translate(x + width, y);
				ctx.scale(-1, 1);
				ctx.drawImage(picture.image, f.x, f.y, f.w, f.h, 0, 0, width, height);
			} else ctx.drawImage(picture.image, f.x, f.y, f.w, f.h, x, y, width, height);
			if (!ghost) faces.push({ kind: 'thing', thing, shapes: [[{ x, y }, { x: x + width, y }, { x: x + width, y: y + height }, { x, y: y + height }]] });
		}
		ctx.restore();
	}

	/** A plain block, for a thing that has no picture. */
	function drawBlock(thing, tile, ghost, bad, w, d) {
		const colour = paintOf(tile);
		const height = tile.height === 0 ? 0 : Math.max(0.35, tile.height * 0.8) * SIDE;
		const at = (dx, dy, z) => project(thing.x + dx, thing.y + dy, z);
		const top = [at(0.14, 0.14, height), at(w - 0.14, 0.14, height), at(w - 0.14, d - 0.14, height), at(0.14, d - 0.14, height)];
		fill(top, bad ? '#c03a3a' : colour);
		stroke(top, shade(colour, 0.45), 1.5);
		const middle = at(w / 2, d / 2, height);
		ctx.fillStyle = '#fff';
		ctx.font = '11px system-ui';
		ctx.textAlign = 'center';
		ctx.fillText(tile.name.replace('_', ' '), middle.x, middle.y + 4);
		if (!ghost) faces.push({ kind: 'thing', thing, shapes: [top] });
	}

	/** The warm light of fires, laid over the room. */
	function drawLights(tiles) {
		ctx.save();
		ctx.globalCompositeOperation = 'lighter';
		for (const thing of room.objects) {
			const light = tiles[thing.tile] && LIGHTS[thing.tile];
			if (!light) continue;
			const [reach, colour] = light;
			const mount = library.object(thing.tile)?.mounted && mountEdge(thing);
			const at = mount ? project(...mount.at, MOUNT + SIDE * 0.2) : project(thing.x + 0.5, thing.y + 0.5, SIDE * 0.5);
			const radius = reach * HW * 0.8;
			const glow = ctx.createRadialGradient(at.x, at.y, 0, at.x, at.y, radius);
			glow.addColorStop(0, `rgba(${colour},0.4)`);
			glow.addColorStop(0.45, `rgba(${colour},0.17)`);
			glow.addColorStop(1, `rgba(${colour},0)`);
			ctx.fillStyle = glow;
			ctx.fillRect(at.x - radius, at.y - radius, radius * 2, radius * 2);
		}
		ctx.restore();
	}

	function drawMark(mark, colour, text) {
		const at = (dx, dy) => project(mark.x + dx, mark.y + dy);
		const shape = [at(0.12, 0.12), at(0.88, 0.12), at(0.88, 0.88), at(0.12, 0.88)];
		ctx.save();
		ctx.globalAlpha = 0.85;
		fill(shape, colour);
		ctx.globalAlpha = 1;
		ctx.fillStyle = '#10131f';
		ctx.font = 'bold 12px system-ui';
		ctx.textAlign = 'center';
		const middle = at(0.5, 0.5);
		ctx.fillText(text, middle.x, middle.y + 4);
		ctx.restore();
		faces.push({ kind: 'mark', mark, shapes: [shape] });
	}

	// What is drawn before what, as in the game client
	function order(items) {
		const behind = (a, b) => a.u + a.w <= b.u + 1e-6 || a.v + a.d <= b.v + 1e-6;
		const overlaps = (a, b) => a.u - (a.v + a.d) < b.u + b.w - b.v && b.u - (b.v + b.d) < a.u + a.w - a.v;
		const depth = (f) => f.u + f.w / 2 + f.v + f.d / 2;
		const sorted = [...items].sort((a, b) => depth(a) - depth(b));
		const waits = sorted.map(() => 0);
		const after = sorted.map(() => []);
		sorted.forEach((a, i) => sorted.forEach((b, j) => {
			if (i !== j && overlaps(a, b) && behind(a, b) && !behind(b, a)) {
				after[i].push(j);
				waits[j]++;
			}
		}));
		const done = sorted.map(() => false);
		const result = [];
		while (result.length < sorted.length) {
			let next = waits.findIndex((n, i) => n === 0 && !done[i]);
			if (next < 0) next = done.indexOf(false);
			done[next] = true;
			result.push(sorted[next]);
			for (const j of after[next]) waits[j]--;
		}
		return result;
	}

	function footprint(x, y, w, d) {
		const a = turnPoint(x, y);
		const b = turnPoint(x + w, y + d);
		return { u: Math.min(a[0], b[0]), v: Math.min(a[1], b[1]), w: Math.abs(a[0] - b[0]), d: Math.abs(a[1] - b[1]) };
	}

	/**
	 * Draws the room. walls: 'up', 'cutaway' or 'down'. overlay holds what is being drawn or placed:
	 * cells, walls, a thing and whether it fits, and the cell or edge under the pointer.
	 */
	function draw(next, walls, tiles, overlay = {}) {
		room = next;
		const ratio = window.devicePixelRatio || 1;
		if (canvas.width !== Math.round(canvas.clientWidth * ratio) || canvas.height !== Math.round(canvas.clientHeight * ratio)) {
			canvas.width = Math.round(canvas.clientWidth * ratio);
			canvas.height = Math.round(canvas.clientHeight * ratio);
		}
		if (!camera.fitted) fit();
		ctx.setTransform(1, 0, 0, 1, 0, 0);
		ctx.clearRect(0, 0, canvas.width, canvas.height);
		ctx.setTransform(ratio * camera.zoom, 0, 0, ratio * camera.zoom, ratio * camera.x, ratio * camera.y);
		faces = [];

		for (let y = 0; y < room.height; y++)
			for (let x = 0; x < room.width; x++)
				if (room.floor[y][x]) drawFloor(x, y, room.floor[y][x]);
		for (let y = 0; y < room.height; y++)
			for (let x = 0; x < room.width; x++)
				if (room.floor[y][x]) drawFringes(x, y);
		// The grid, faint so that the floor is seen as it is
		for (let y = 0; y <= room.height; y++) stroke([project(0, y), project(room.width, y)], 'rgba(160,175,230,0.09)');
		for (let x = 0; x <= room.width; x++) stroke([project(x, 0), project(x, room.height)], 'rgba(160,175,230,0.09)');
		for (const wall of room.walls) shadeWall(wall);

		const flat = room.objects.filter((o) => tiles[o.tile]?.height === 0);
		for (const thing of flat) drawThing(thing, tiles[thing.tile]);
		for (const exit of room.exits) drawMark(exit, '#ffc857', exit.exit);
		for (const spot of room.spots) drawMark(spot, '#86d0a0', spot.blueprint.split('/').pop().replace('.cs', ''));

		for (const [x, y] of overlay.cells ?? []) {
			const shape = [project(x, y), project(x + 1, y), project(x + 1, y + 1), project(x, y + 1)];
			fill(shape, overlay.remove ? 'rgba(230,80,80,0.4)' : 'rgba(90,170,255,0.35)');
		}

		const items = [];
		for (const wall of room.walls) {
			const [w, d] = wall.side === 'n' ? [1, 0] : [0, 1];
			items.push({ ...footprint(wall.x, wall.y, w, d), draw: () => drawWall(wall, walls) });
		}
		for (const thing of room.objects) {
			const tile = tiles[thing.tile];
			if (!tile || tile.height === 0) continue;
			const [w, d] = sizeOf(tile, thing.facing);
			items.push({ ...footprint(thing.x, thing.y, w, d), draw: () => drawThing(thing, tile) });
		}
		for (const item of order(items)) item.draw();
		drawLights(tiles);

		for (const wall of overlay.walls ?? []) {
			if (overlay.remove) {
				const to = wall.side === 'n' ? [wall.x + 1, wall.y] : [wall.x, wall.y + 1];
				stroke([project(wall.x, wall.y), project(...to)], '#ff5a5a', 6);
			} else drawWall(wall, walls, true);
		}
		if (overlay.thing) drawThing(overlay.thing, tiles[overlay.thing.tile], true, overlay.bad);
		if (overlay.corner) {
			const p = project(overlay.corner.x, overlay.corner.y);
			ctx.fillStyle = '#4aa8ff';
			ctx.beginPath();
			ctx.arc(p.x, p.y, 6, 0, Math.PI * 2);
			ctx.fill();
		}
	}

	const inside = (p, shape) => {
		let hit = false;
		for (let i = 0, j = shape.length - 1; i < shape.length; j = i++) {
			const a = shape[i];
			const b = shape[j];
			if (a.y > p.y !== b.y > p.y && p.x < ((b.x - a.x) * (p.y - a.y)) / (b.y - a.y) + a.x) hit = !hit;
		}
		return hit;
	};

	/** The nearest wall, thing or mark under a point of the canvas. */
	function hit(px, py, kinds) {
		const p = { x: (px - camera.x) / camera.zoom, y: (py - camera.y) / camera.zoom };
		for (let i = faces.length - 1; i >= 0; i--)
			if ((!kinds || kinds.includes(faces[i].kind)) && faces[i].shapes.some((s) => inside(p, s))) return faces[i];
		return null;
	}

	return {
		draw,
		hit,
		toGrid,
		refit: () => (camera.fitted = false),
		turn(by) {
			camera.turn = (camera.turn + by + 4) % 4;
			camera.fitted = false;
		},
		pan(dx, dy) {
			camera.x += dx;
			camera.y += dy;
		},
		zoom(factor, px, py) {
			const next = Math.min(3, Math.max(0.2, camera.zoom * factor));
			const real = next / camera.zoom;
			camera.x = px - (px - camera.x) * real;
			camera.y = py - (py - camera.y) * real;
			camera.zoom = next;
		}
	};
}
