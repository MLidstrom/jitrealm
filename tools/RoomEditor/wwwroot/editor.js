// The room editor: build tools as in The Sims, on top of the view in view.js.
import { createView, paintOf, sizeOf, shade, FACINGS } from './view.js';
import { setupSheets } from './atlas.js';

const $ = (id) => document.getElementById(id);

const TOOLS = [
	['select', 'Move', 'V', 'Drag furniture, exits and spots. R turns a quarter, Delete removes.'],
	['wall', 'Wall', 'W', 'Pick a type and a material, then drag from grid corner to grid corner, or click a wall to change it. Shift: rectangle. Ctrl: remove.'],
	['room', 'Room', 'M', 'Drag a rectangle to get walls and floor in one go. Ctrl: remove.'],
	['floor', 'Floor', 'F', 'Click or drag a rectangle. Shift+click: the whole room. Ctrl: remove.'],
	['paint', 'Wall cover', 'P', 'Click or drag over wall faces. Shift+click: all walls of the room. Ctrl: bare, as the wall is built.'],
	['object', 'Furniture', 'O', 'Click to place. R or right click turns a quarter, also one already placed. Ctrl: remove.'],
	['exit', 'Exit', 'T', 'Click the cell where an exit of the room is.'],
	['spot', 'Spot', 'S', 'Where players start and where characters and items appear. Ctrl: remove.'],
	['hammer', 'Sledgehammer', 'X', 'Click or drag to knock down walls and remove things.'],
	['dropper', 'Eyedropper', 'I', 'Click something to use the same material or thing.']
];

const state = {
	catalog: null,
	path: null,
	room: null,
	saved: '',
	undo: [],
	redo: [],
	tool: 'wall',
	wallType: '',
	floor: null,
	wall: null,
	object: null,
	quarter: null, // turns of the thing in hand from the way its tile faces; null until it is turned
	exit: null,
	spot: 'start',
	walls: 'cutaway',
	pointer: null,
	drag: null,
	keys: { shift: false, ctrl: false, space: false }
};

const sheets = new Map(); // atlas name -> { image, frames }
let furniture = { images: new Map(), objects: {} };
const library = {
	object(name) {
		const found = name && furniture.objects[name];
		const image = found && furniture.images.get(found.image);
		return image ? { ...found, image } : null;
	},
	frames(id) {
		const material = state.catalog?.materials[id];
		const sheet = material && sheets.get(material.atlas);
		if (!sheet) return [];
		return material.frames
			.map((name) => sheet.frames[name]?.frame)
			.filter(Boolean)
			.map((f) => ({ image: sheet.image, ...f }));
	},
	colour: (id) => state.catalog?.materials[id]?.color ?? '#77707a',
	countsAs: (id) => state.catalog?.materials[id]?.tile
};

const view = createView($('view'), library);
const tiles = () => state.catalog.tilesByName;

function say(text, bad = false) {
	$('status').textContent = text;
	$('status').classList.toggle('bad', bad);
}

async function api(url, options = {}) {
	const response = await fetch(url, {
		...options,
		headers: { 'X-Room-Editor': '1', 'Content-Type': 'application/json', ...options.headers }
	});
	const body = await response.json().catch(() => ({}));
	if (!response.ok) throw new Error((body.errors ?? [body.detail ?? `${response.status} ${response.statusText}`]).join('\n'));
	return body;
}

// ---- The catalogue and the materials ----

const loadImage = (src) => new Promise((resolve, reject) => {
	const image = new Image();
	image.onload = () => resolve(image);
	image.onerror = () => reject(new Error(`The picture ${src} could not be loaded.`));
	image.src = src;
});

async function loadCatalog() {
	const catalog = await api('/api/catalog');
	catalog.tilesByName = Object.fromEntries(catalog.tiles.map((t) => [t.name, t]));
	sheets.clear();
	const stamp = Date.now();
	for (const atlas of new Set(Object.values(catalog.materials).map((m) => m.atlas).filter(Boolean))) {
		try {
			const sheet = await (await fetch(`/materials/${atlas}.json?v=${stamp}`)).json();
			sheets.set(atlas, { image: await loadImage(`/materials/${sheet.meta.image}?v=${stamp}`), frames: sheet.frames });
		} catch (e) {
			say(`Sprite map "${atlas}": ${e.message}`, true);
		}
	}
	try {
		const list = await (await fetch(`/materials/objects.json?v=${stamp}`)).json();
		const images = new Map(await Promise.all(Object.values(list.objects).map(async (o) => [o.image, await loadImage(`/materials/${o.image}?v=${stamp}`)])));
		furniture = { objects: list.objects, images };
	} catch (e) {
		say(`The furniture pictures could not be loaded: ${e.message}`, true);
	}
	state.catalog = catalog;
	const first = (kind) => Object.keys(catalog.materials).find((id) => catalog.materials[id].kind === kind);
	const keep = (id, kind, preferred) =>
		catalog.materials[id]?.kind === kind ? id : catalog.materials[preferred] ? preferred : (first(kind) ?? preferred);
	state.floor = keep(state.floor, 'floor', 'floor_stone');
	state.wall = keep(state.wall, 'wall', 'wall_stone');
	state.cover = catalog.materials[state.cover] ? state.cover : state.wall;
	state.object ??= catalog.tiles.find((t) => t.kind === 'object')?.name;
}

// ---- The room ----

const wallKey = (w) => `${w.x},${w.y},${w.side}`;
const wallAt = (x, y, side) => state.room.walls.find((w) => w.x === x && w.y === y && w.side === side);
const inRoom = (x, y) => x >= 0 && y >= 0 && x < state.room.width && y < state.room.height;
const snapshot = () => JSON.stringify(state.room);
const dirty = () => state.room && snapshot() !== state.saved;

/** Runs a change and remembers what was there before, if it changed anything. */
function change(action) {
	const before = snapshot();
	action();
	if (snapshot() !== before) {
		state.undo.push(before);
		if (state.undo.length > 200) state.undo.shift();
		state.redo.length = 0;
	}
	refresh();
}

function step(from, to) {
	if (!from.length) return;
	to.push(snapshot());
	state.room = JSON.parse(from.pop());
	refresh();
}

const cellsOf = (thing) => {
	const [w, d] = sizeOf(tiles()[thing.tile], thing.facing);
	const cells = [];
	for (let dy = 0; dy < d; dy++) for (let dx = 0; dx < w; dx++) cells.push([thing.x + dx, thing.y + dy]);
	return cells;
};
const isFlat = (thing) => tiles()[thing.tile]?.height === 0;
const covers = (thing, x, y) => cellsOf(thing).some(([cx, cy]) => cx === x && cy === y);
const solidAt = (x, y) => state.room.objects.find((o) => !isFlat(o) && covers(o, x, y));
const thingAt = (x, y) => solidAt(x, y) ?? state.room.objects.find((o) => covers(o, x, y));
const markAt = (x, y) => [...state.room.exits, ...state.room.spots].find((m) => m.x === x && m.y === y);

function splitsThing(wall) {
	const other = wall.side === 'n' ? [wall.x, wall.y - 1] : [wall.x - 1, wall.y];
	return state.room.objects.some((o) => !isFlat(o) && covers(o, wall.x, wall.y) && covers(o, ...other));
}

const NAMES = { s: 'south', w: 'west', n: 'north', e: 'east' };
const turnedFrom = (facing, quarters) => FACINGS[(FACINGS.indexOf(facing) + quarters + 4) % 4];

/** The thing as it would be placed. Until it is turned, one that hangs on a wall turns its back to a wall of its cell. */
function inHand(x, y) {
	const tile = tiles()[state.object];
	const thing = { tile: state.object, x, y, facing: turnedFrom(tile.facing, state.quarter ?? 0) };
	if (state.quarter === null && library.object(thing.tile)?.mounted) {
		const walled = { s: wallAt(x, y, 'n'), e: wallAt(x, y, 'w'), n: wallAt(x, y + 1, 'n'), w: wallAt(x + 1, y, 'w') };
		if (!walled[thing.facing]) thing.facing = Object.keys(walled).find((f) => walled[f]) ?? thing.facing;
	}
	return thing;
}

/** Turns a thing to the next way it can stand, or to the next wall it can hang on. */
function turn(thing) {
	const was = thing.facing;
	for (let quarters = 1; quarters < 4; quarters++) {
		thing.facing = turnedFrom(was, quarters);
		if (fits(thing)) return;
	}
	thing.facing = was;
}

/** Whether a thing can stand where it is. */
function fits(thing) {
	const cells = cellsOf(thing);
	const flat = isFlat(thing);
	for (const [x, y] of cells) {
		if (!inRoom(x, y) || !state.room.floor[y][x]) return false;
		if (state.room.objects.some((o) => o !== thing && isFlat(o) === flat && covers(o, x, y))) return false;
		if (!flat && markAt(x, y)) return false;
	}
	return flat || !state.room.walls.some((w) => {
		const other = w.side === 'n' ? [w.x, w.y - 1] : [w.x - 1, w.y];
		return [[w.x, w.y], other].every(([x, y]) => cells.some(([cx, cy]) => cx === x && cy === y));
	});
}

function addWall(wall) {
	const existing = wallAt(wall.x, wall.y, wall.side);
	if (!existing && !splitsThing(wall)) state.room.walls.push({ ...wall });
}

const removeWalls = (walls) => {
	const gone = new Set(walls.map(wallKey));
	state.room.walls = state.room.walls.filter((w) => !gone.has(wallKey(w)));
};

function setFloor(x, y, material) {
	if (!inRoom(x, y)) return;
	state.room.floor[y][x] = material;
	if (material) return;
	const off = (m) => m.x !== x || m.y !== y;
	state.room.exits = state.room.exits.filter(off);
	state.room.spots = state.room.spots.filter(off);
	state.room.objects = state.room.objects.filter((o) => !covers(o, x, y));
}

const newWall = (x, y, side) => ({ x, y, side, near: state.wall, far: state.wall, opening: state.wallType, material: state.wall });

/** Gives a wall the chosen type and material. A face that is covered keeps its cover. */
function rebuild(wall) {
	for (const face of ['near', 'far']) if (wall[face] === wall.material) wall[face] = state.wall;
	wall.material = state.wall;
	wall.opening = state.wallType;
}

/** The walls of a straight drag from corner to corner. */
function line(from, to) {
	const walls = [];
	const { width: W, height: H } = state.room;
	const clamp = (v, max) => Math.min(max, Math.max(0, v));
	const a = { x: clamp(from.x, W), y: clamp(from.y, H) };
	const b = { x: clamp(to.x, W), y: clamp(to.y, H) };
	if (Math.abs(b.x - a.x) >= Math.abs(b.y - a.y))
		for (let x = Math.min(a.x, b.x); x < Math.max(a.x, b.x); x++) walls.push(newWall(x, a.y, 'n'));
	else
		for (let y = Math.min(a.y, b.y); y < Math.max(a.y, b.y); y++) walls.push(newWall(a.x, y, 'w'));
	return walls;
}

function rectangle(from, to) {
	const [x0, x1] = [from.x, to.x].sort((a, b) => a - b);
	const [y0, y1] = [from.y, to.y].sort((a, b) => a - b);
	if (x0 === x1 || y0 === y1) return line(from, to);
	return [
		...line({ x: x0, y: y0 }, { x: x1, y: y0 }), ...line({ x: x0, y: y1 }, { x: x1, y: y1 }),
		...line({ x: x0, y: y0 }, { x: x0, y: y1 }), ...line({ x: x1, y: y0 }, { x: x1, y: y1 })
	];
}

const cellRectangle = (a, b) => {
	const cells = [];
	for (let y = Math.min(a.y, b.y); y <= Math.max(a.y, b.y); y++)
		for (let x = Math.min(a.x, b.x); x <= Math.max(a.x, b.x); x++) if (inRoom(x, y)) cells.push([x, y]);
	return cells;
};

/** The cells that can be reached without passing a wall. margin lets the outside count too. */
function enclosed(x, y, margin = 0) {
	const { width: W, height: H } = state.room;
	const walls = new Set(state.room.walls.map(wallKey));
	const seen = new Set();
	const cells = [];
	const queue = [[x, y]];
	while (queue.length) {
		const [cx, cy] = queue.pop();
		if (cx < -margin || cy < -margin || cx >= W + margin || cy >= H + margin || seen.has(`${cx},${cy}`)) continue;
		seen.add(`${cx},${cy}`);
		cells.push([cx, cy]);
		if (!walls.has(`${cx},${cy},n`)) queue.push([cx, cy - 1]);
		if (!walls.has(`${cx},${cy + 1},n`)) queue.push([cx, cy + 1]);
		if (!walls.has(`${cx},${cy},w`)) queue.push([cx - 1, cy]);
		if (!walls.has(`${cx + 1},${cy},w`)) queue.push([cx + 1, cy]);
	}
	return cells;
}

function paintRoom(wall, near, coverOf) {
	const start = near ? [wall.x, wall.y] : wall.side === 'n' ? [wall.x, wall.y - 1] : [wall.x - 1, wall.y];
	for (const [x, y] of enclosed(...start, 1)) {
		for (const [wx, wy, side, face] of [[x, y, 'n', 'near'], [x, y + 1, 'n', 'far'], [x, y, 'w', 'near'], [x + 1, y, 'w', 'far']]) {
			const found = wallAt(wx, wy, side);
			if (found) found[face] = coverOf(found);
		}
	}
}

// ---- The pointer ----

function where(event) {
	const box = $('view').getBoundingClientRect();
	const px = event.clientX - box.left;
	const py = event.clientY - box.top;
	const g = view.toGrid(px, py);
	const cell = { x: Math.floor(g.x), y: Math.floor(g.y) };
	const within = (value, max) => Math.min(max, Math.max(0, Math.round(value)));
	const corner = { x: within(g.x, state.room.width), y: within(g.y, state.room.height) };
	const fx = g.x - cell.x;
	const fy = g.y - cell.y;
	const nearest = Math.min(fx, 1 - fx, fy, 1 - fy);
	const edge = nearest === fy ? { x: cell.x, y: cell.y, side: 'n' }
		: nearest === 1 - fy ? { x: cell.x, y: cell.y + 1, side: 'n' }
		: nearest === fx ? { x: cell.x, y: cell.y, side: 'w' }
		: { x: cell.x + 1, y: cell.y, side: 'w' };
	return { px, py, cell, corner, edge };
}

/** The wall the pointer is on: the face it sees, else the edge of the grid it is close to. */
function wallUnder(at) {
	const hit = view.hit(at.px, at.py, ['wall']);
	if (hit) return { wall: wallAt(hit.wall.x, hit.wall.y, hit.wall.side), near: hit.near };
	const wall = wallAt(at.edge.x, at.edge.y, at.edge.side);
	return wall ? { wall, near: true } : null;
}

function thingUnder(at) {
	const hit = view.hit(at.px, at.py, ['thing']);
	return hit ? hit.thing : thingAt(at.cell.x, at.cell.y);
}

function markUnder(at) {
	const hit = view.hit(at.px, at.py, ['mark']);
	return hit ? hit.mark : markAt(at.cell.x, at.cell.y);
}

function remove(item) {
	for (const list of ['objects', 'exits', 'spots']) state.room[list] = state.room[list].filter((i) => i !== item);
}

function knock(at) {
	const wall = view.hit(at.px, at.py, ['wall']);
	const other = view.hit(at.px, at.py, ['thing', 'mark']);
	if (other) remove(other.thing ?? other.mark);
	else if (wall) removeWalls([wall.wall]);
}

function use(at, event) {
	const { x, y } = at.cell;
	switch (state.tool) {
		case 'paint': {
			const found = wallUnder(at);
			if (!found) return;
			const coverOf = (wall) => (event.ctrlKey ? wall.material : state.cover);
			if (event.shiftKey) paintRoom(found.wall, found.near, coverOf);
			else found.wall[found.near ? 'near' : 'far'] = coverOf(found.wall);
			return;
		}
		case 'object': {
			if (event.ctrlKey) return remove(thingUnder(at));
			const thing = inHand(x, y);
			if (fits(thing)) state.room.objects.push(thing);
			return;
		}
		case 'exit': {
			if (event.ctrlKey) return remove(markUnder(at));
			if (!state.exit) return say('This room has no exits yet. Add one in the file or with dig/link in the game.', true);
			if (!inRoom(x, y) || !state.room.floor[y][x] || solidAt(x, y)) return;
			const taken = markAt(x, y);
			if (taken) remove(taken);
			state.room.exits = [...state.room.exits.filter((e) => e.exit !== state.exit), { x, y, exit: state.exit }];
			return;
		}
		case 'spot': {
			if (event.ctrlKey) return remove(markUnder(at));
			if (!inRoom(x, y) || !state.room.floor[y][x] || solidAt(x, y)) return;
			const taken = markAt(x, y);
			if (taken) remove(taken);
			if (state.spot === 'start') state.room.spots = state.room.spots.filter((s) => s.blueprint !== 'start');
			state.room.spots.push({ x, y, blueprint: state.spot });
			return;
		}
		case 'hammer':
			return knock(at);
	}
}

function pick(at) {
	const thing = view.hit(at.px, at.py, ['thing']);
	const wall = view.hit(at.px, at.py, ['wall']);
	if (thing) {
		state.object = thing.thing.tile;
		state.quarter = (FACINGS.indexOf(thing.thing.facing) - FACINGS.indexOf(tiles()[thing.thing.tile].facing) + 4) % 4;
		choose('object');
	} else if (wall) {
		const face = wall.near ? wall.wall.near : wall.wall.far;
		if (face === wall.wall.material) {
			state.wall = wall.wall.material;
			state.wallType = wall.wall.opening;
			choose('wall');
		} else {
			state.cover = face;
			choose('paint');
		}
	} else if (inRoom(at.cell.x, at.cell.y) && state.room.floor[at.cell.y][at.cell.x]) {
		state.floor = state.room.floor[at.cell.y][at.cell.x];
		choose('floor');
	}
}

function down(event) {
	if (!state.room) return;
	const at = where(event);
	$('view').setPointerCapture(event.pointerId);
	if (event.button === 1 || event.button === 2 || state.keys.space) {
		state.drag = { pan: true, x: event.clientX, y: event.clientY, moved: false, button: event.button };
		return;
	}
	if (event.button !== 0) return;
	if (state.tool === 'dropper') return pick(at);

	state.drag = { from: at, to: at, before: snapshot(), event: { ctrlKey: event.ctrlKey, shiftKey: event.shiftKey } };
	if (state.tool === 'select') {
		const hit = view.hit(at.px, at.py, ['thing', 'mark']);
		const item = hit ? (hit.thing ?? hit.mark) : (markAt(at.cell.x, at.cell.y) ?? thingAt(at.cell.x, at.cell.y));
		if (item) state.drag.item = { item, dx: item.x - at.cell.x, dy: item.y - at.cell.y };
	} else if (['paint', 'object', 'exit', 'spot', 'hammer'].includes(state.tool)) {
		use(at, event);
	} else if (state.tool === 'floor' && event.shiftKey) {
		if (inRoom(at.cell.x, at.cell.y))
			for (const [x, y] of enclosed(at.cell.x, at.cell.y)) setFloor(x, y, event.ctrlKey ? null : state.floor);
		state.drag.done = true;
	}
	refresh();
}

function move(event) {
	if (!state.room) return;
	const at = where(event);
	state.pointer = at;
	state.keys.shift = event.shiftKey;
	state.keys.ctrl = event.ctrlKey;
	const drag = state.drag;
	if (drag?.pan) {
		const [dx, dy] = [event.clientX - drag.x, event.clientY - drag.y];
		drag.moved ||= Math.abs(dx) + Math.abs(dy) > 3;
		view.pan(dx, dy);
		drag.x = event.clientX;
		drag.y = event.clientY;
	} else if (drag) {
		drag.to = at;
		drag.event = { ctrlKey: event.ctrlKey, shiftKey: event.shiftKey };
		if (drag.item) {
			const { item, dx, dy } = drag.item;
			const old = { x: item.x, y: item.y };
			item.x = at.cell.x + dx;
			item.y = at.cell.y + dy;
			const fine = item.tile ? fits(item)
				: inRoom(item.x, item.y) && state.room.floor[item.y][item.x] && !solidAt(item.x, item.y)
					&& [...state.room.exits, ...state.room.spots].every((m) => m === item || m.x !== item.x || m.y !== item.y);
			if (!fine) Object.assign(item, old);
		} else if (['paint', 'hammer'].includes(state.tool) && !event.shiftKey) {
			use(at, event);
		}
	}
	draw();
}

function up(event) {
	const drag = state.drag;
	state.drag = null;
	if (!drag) return;
	if (drag.pan) {
		// A right click that did not move turns the thing in hand
		if (!drag.moved && drag.button === 2) turnThing();
		return draw();
	}
	const { from, to } = drag;
	const removing = event.ctrlKey;
	if (state.tool === 'wall') {
		const walls = (event.shiftKey ? rectangle : line)(from.corner, to.corner);
		const clicked = !walls.length && wallUnder(from);
		if (removing) removeWalls(clicked ? [clicked.wall] : walls);
		else if (clicked) rebuild(clicked.wall);
		else
			for (const wall of walls) {
				const existing = wallAt(wall.x, wall.y, wall.side);
				if (existing) rebuild(existing);
				else addWall(wall);
			}
	} else if (state.tool === 'room') {
		const walls = rectangle(from.corner, to.corner);
		const [x0, x1] = [from.corner.x, to.corner.x].sort((a, b) => a - b);
		const [y0, y1] = [from.corner.y, to.corner.y].sort((a, b) => a - b);
		if (x0 !== x1 && y0 !== y1) {
			for (let y = y0; y < y1; y++) for (let x = x0; x < x1; x++) setFloor(x, y, removing ? null : state.floor);
			// Removing takes the walls inside the rectangle too, not only those around it
			if (removing) removeWalls(state.room.walls.filter((w) => w.x >= x0 && w.y >= y0
				&& (w.side === 'n' ? w.x < x1 && w.y <= y1 : w.x <= x1 && w.y < y1)));
			else walls.forEach(addWall);
		}
	} else if (state.tool === 'floor' && !drag.done) {
		for (const [x, y] of cellRectangle(from.cell, to.cell)) setFloor(x, y, removing ? null : state.floor);
	}
	if (snapshot() !== drag.before) {
		state.undo.push(drag.before);
		state.redo.length = 0;
	}
	refresh();
}

// ---- What is shown ----

function overlay() {
	const at = state.pointer;
	const drag = state.drag && !state.drag.pan ? state.drag : null;
	if (!at) return {};
	const remove = state.keys.ctrl || state.tool === 'hammer';
	const cursor = { remove };
	if (state.tool === 'wall' || state.tool === 'room') {
		cursor.corner = at.corner;
		if (drag) {
			const shape = state.tool === 'room' || state.keys.shift ? rectangle : line;
			cursor.walls = shape(drag.from.corner, at.corner);
		} else if (state.tool === 'wall' && !remove) {
			const found = wallUnder(at);
			if (found) {
				const ghost = { ...found.wall };
				rebuild(ghost);
				cursor.walls = [ghost];
			}
		}
	} else if (state.tool === 'floor') {
		cursor.cells = drag && !drag.done ? cellRectangle(drag.from.cell, at.cell) : inRoom(at.cell.x, at.cell.y) ? [[at.cell.x, at.cell.y]] : [];
	} else if (state.tool === 'object' && !drag && !remove) {
		cursor.thing = inHand(at.cell.x, at.cell.y);
		cursor.bad = !fits(cursor.thing);
	} else if (state.tool === 'paint') {
		const found = wallUnder(at);
		if (found) {
			const ghost = { ...found.wall };
			ghost[found.near ? 'near' : 'far'] = remove ? ghost.material : state.cover;
			cursor.walls = [ghost];
			cursor.remove = false;
		}
	} else if (inRoom(at.cell.x, at.cell.y)) {
		cursor.cells = [[at.cell.x, at.cell.y]];
	}
	return cursor;
}

let drawing = false;
function draw() {
	if (drawing || !state.room || $('build').hidden) return;
	drawing = true;
	requestAnimationFrame(() => {
		drawing = false;
		view.draw(state.room, state.walls, tiles(), overlay());
	});
}

function refresh() {
	draw();
	$('undo').disabled = !state.undo.length;
	$('redo').disabled = !state.redo.length;
	$('save').disabled = !state.room;
	document.title = `${dirty() ? '● ' : ''}${state.path ?? 'Room editor'} – JitRealm room editor`;
	if (state.room) {
		$('width').value = state.room.width;
		$('height').value = state.room.height;
	}
}

function thumbnail(paint) {
	const canvas = document.createElement('canvas');
	canvas.width = canvas.height = 80;
	paint(canvas.getContext('2d'));
	return canvas;
}

function entry(label, chosen, paint, pickIt) {
	const button = document.createElement('button');
	button.classList.toggle('on', chosen);
	if (paint) button.append(thumbnail(paint));
	button.append(label);
	button.onclick = () => {
		pickIt();
		showLibrary();
		draw();
	};
	return button;
}

function materialPicture(id) {
	return (g) => {
		const frame = library.frames(id)[0];
		g.fillStyle = library.colour(id);
		if (!frame) g.fillRect(0, 0, 80, 80);
		else {
			const h = Math.min(frame.h, frame.w);
			g.drawImage(frame.image, frame.x, frame.y + frame.h - h, frame.w, h, 0, 0, 80, 80);
		}
	};
}

function thingPicture(name) {
	return (g) => {
		const picture = library.object(name);
		if (picture) {
			const f = picture.frame;
			const scale = Math.min(76 / f.w, 76 / f.h);
			g.drawImage(picture.image, f.x, f.y, f.w, f.h, 40 - (f.w * scale) / 2, 40 - (f.h * scale) / 2, f.w * scale, f.h * scale);
			return;
		}
		const tile = tiles()[name];
		const [w, d] = sizeOf(tile, tile.facing);
		const unit = 56 / (w + d);
		const height = tile.height * 14;
		const point = (x, y, z) => [40 + (x - y) * unit - ((w - d) * unit) / 2, 40 - ((w + d) * unit) / 4 + ((x + y) * unit) / 2 + height / 2 - z];
		const shape = (points, colour) => {
			g.beginPath();
			points.forEach((p) => g.lineTo(...p));
			g.closePath();
			g.fillStyle = colour;
			g.fill();
		};
		const colour = paintOf(tile);
		shape([point(0, d, 0), point(w, d, 0), point(w, d, height), point(0, d, height)], shade(colour, 0.7));
		shape([point(w, 0, 0), point(w, d, 0), point(w, d, height), point(w, 0, height)], shade(colour, 0.55));
		shape([point(0, 0, height), point(w, 0, height), point(w, d, height), point(0, d, height)], colour);
	};
}

function showLibrary() {
	const box = $('library');
	box.replaceChildren();
	const materials = (kinds, key) => Object.entries(state.catalog.materials)
		.filter(([, m]) => kinds.split(' ').includes(m.kind))
		.forEach(([id, m]) => box.append(entry(m.name ?? id, state[key] === id, materialPicture(id), () => (state[key] = id))));
	const heading = (text) => box.append(Object.assign(document.createElement('h3'), { textContent: text }));
	const title = (text) => ($('library-title').textContent = text);

	if (state.tool === 'floor') {
		title('Floors');
		materials('floor', 'floor');
	} else if (state.tool === 'wall') {
		title('Walls');
		heading('Type');
		for (const [type, label] of [['', 'Wall'], ['door', 'Door'], ['window', 'Window']])
			box.append(entry(label, state.wallType === type, type ? thingPicture(type) : materialPicture(state.wall), () => (state.wallType = type)));
		heading('Material');
		materials('wall', 'wall');
	} else if (state.tool === 'paint') {
		title('Wall coverings');
		materials('wall cover', 'cover');
	} else if (state.tool === 'room') {
		title('Floor and walls');
		materials('floor', 'floor');
		materials('wall', 'wall');
	} else if (state.tool === 'object') {
		title('Furniture');
		for (const tile of state.catalog.tiles.filter((t) => t.kind === 'object'))
			box.append(entry(tile.name.replaceAll('_', ' '), state.object === tile.name, thingPicture(tile.name), () => ((state.object = tile.name), (state.quarter = null))));
	} else if (state.tool === 'exit') {
		title('Exits of this room');
		const hidden = state.room?.hiddenExits ?? [];
		for (const name of (state.room?.roomExits ?? []).filter((e) => !hidden.includes(e))) {
			const placed = state.room.exits.some((e) => e.exit === name);
			box.append(entry(placed ? `${name} ✓` : name, state.exit === name, null, () => (state.exit = name)));
		}
		if (!box.children.length) box.append('This room has no exits.');
	} else if (state.tool === 'spot') {
		title('Spots');
		for (const blueprint of ['start', ...state.catalog.blueprints])
			box.append(entry(blueprint === 'start' ? 'Players start' : blueprint.split('/').pop().replace('.cs', '').replaceAll('_', ' '),
				state.spot === blueprint, null, () => (state.spot = blueprint)));
	} else title('');
}

function choose(tool) {
	state.tool = tool;
	for (const button of $('tools').children) button.classList.toggle('on', button.dataset.tool === tool);
	$('hint').textContent = TOOLS.find((t) => t[0] === tool)[3];
	showLibrary();
	draw();
}

function turnThing() {
	const at = state.pointer;
	// The thing whose picture is pointed at, else the one on the cell: one on a wall is drawn above its cell
	const over = at && (view.hit(at.px, at.py, ['thing'])?.thing ?? thingAt(at.cell.x, at.cell.y));
	if (over && (state.tool === 'select' || (state.tool === 'object' && isFlat(over) === isFlat({ tile: state.object })))) {
		change(() => turn(over));
		say(`${over.tile.replaceAll('_', ' ')} faces ${NAMES[over.facing]}.`);
	} else if (state.tool === 'object') {
		// On from the way it is shown now
		const tile = tiles()[state.object];
		const shown = at ? inHand(at.cell.x, at.cell.y).facing : turnedFrom(tile.facing, state.quarter ?? 0);
		state.quarter = (FACINGS.indexOf(shown) - FACINGS.indexOf(tile.facing) + 5) % 4;
		say(`Facing ${NAMES[turnedFrom(tile.facing, state.quarter)]}.`);
	}
	draw();
}

// ---- Files ----

async function listRooms() {
	const rooms = await api('/api/rooms');
	$('room').replaceChildren(new Option('Open a room…', ''), ...rooms.map((r) => new Option(r, r)));
	$('room').value = state.path ?? '';
}

const mayLeave = () => !dirty() || confirm('The room has changes that are not saved. Leave them?');

async function open(path) {
	try {
		const room = await api(`/api/room?path=${encodeURIComponent(path)}`);
		state.path = path;
		state.room = room;
		state.saved = snapshot();
		state.undo = [];
		state.redo = [];
		state.exit = room.roomExits?.[0] ?? null;
		view.refit();
		say(`Opened ${path}.`);
	} catch (e) {
		say(e.message, true);
	}
	$('room').value = state.path ?? '';
	showLibrary();
	refresh();
}

async function save() {
	if (!state.room) return;
	try {
		const sent = snapshot();
		await api(`/api/room?path=${encodeURIComponent(state.path)}`, { method: 'PUT', body: sent });
		state.saved = sent;
		say(`Saved ${state.path}.`);
	} catch (e) {
		say(e.message, true);
	}
	refresh();
}

async function create() {
	if (!mayLeave()) return;
	let name = prompt('File name of the new room, for example cellar.cs');
	if (!name) return;
	name = name.trim().toLowerCase();
	if (!name.endsWith('.cs')) name += '.cs';
	try {
		await api(`/api/room?path=${encodeURIComponent(name)}`, { method: 'POST' });
		await listRooms();
		await open(name);
	} catch (e) {
		say(e.message, true);
	}
}

function resize() {
	if (!state.room) return;
	const size = (input, old) => Math.min(32, Math.max(3, Math.round(Number(input.value)) || old));
	const width = size($('width'), state.room.width);
	const height = size($('height'), state.room.height);
	change(() => {
		const room = state.room;
		room.floor = Array.from({ length: height }, (_, y) => Array.from({ length: width }, (_, x) => room.floor[y]?.[x] ?? null));
		room.width = width;
		room.height = height;
		room.walls = room.walls.filter((w) => (w.side === 'n' ? w.x < width && w.y <= height : w.x <= width && w.y < height));
		room.objects = room.objects.filter((o) => cellsOf(o).every(([x, y]) => x < width && y < height));
		room.exits = room.exits.filter((m) => m.x < width && m.y < height);
		room.spots = room.spots.filter((m) => m.x < width && m.y < height);
	});
	view.refit();
	draw();
}

// ---- Wiring ----

const WALL_MODES = ['up', 'cutaway', 'down'];
function cycleWalls() {
	state.walls = WALL_MODES[(WALL_MODES.indexOf(state.walls) + 1) % WALL_MODES.length];
	$('walls').textContent = `Walls: ${state.walls}`;
	draw();
}

const turnView = (by) => {
	view.turn(by);
	draw();
};

for (const [id, label, key] of TOOLS) {
	const button = document.createElement('button');
	button.dataset.tool = id;
	const hint = document.createElement('kbd');
	hint.textContent = key;
	button.append(label, hint);
	button.onclick = () => choose(id);
	$('tools').append(button);
}

$('room').onchange = () => {
	const path = $('room').value;
	if (path && mayLeave()) open(path);
	else $('room').value = state.path ?? '';
};
$('new-room').onclick = create;
$('save').onclick = save;
$('undo').onclick = () => step(state.undo, state.redo);
$('redo').onclick = () => step(state.redo, state.undo);
$('turn-left').onclick = () => turnView(-1);
$('turn-right').onclick = () => turnView(1);
$('walls').onclick = cycleWalls;
$('width').onchange = resize;
$('height').onchange = resize;

const canvas = $('view');
canvas.addEventListener('pointerdown', down);
canvas.addEventListener('pointermove', move);
canvas.addEventListener('pointerup', up);
canvas.addEventListener('pointercancel', () => (state.drag = null));
canvas.addEventListener('pointerleave', () => {
	if (state.drag) return;
	state.pointer = null;
	draw();
});
canvas.addEventListener('contextmenu', (e) => e.preventDefault());
canvas.addEventListener('wheel', (e) => {
	e.preventDefault();
	const box = canvas.getBoundingClientRect();
	view.zoom(e.deltaY < 0 ? 1.15 : 1 / 1.15, e.clientX - box.left, e.clientY - box.top);
	draw();
}, { passive: false });
new ResizeObserver(() => draw()).observe($('stage'));

window.addEventListener('keydown', (event) => {
	if ($('build').hidden || event.target.matches('input, select, textarea')) return;
	const key = event.key.toLowerCase();
	state.keys.shift = event.shiftKey;
	state.keys.ctrl = event.ctrlKey;
	if (event.ctrlKey || event.metaKey) {
		const action = { s: save, z: () => step(state.undo, state.redo), y: () => step(state.redo, state.undo) }[key];
		if (action) {
			event.preventDefault();
			action();
		}
		return draw();
	}
	const tool = TOOLS.find((t) => t[2].toLowerCase() === key);
	if (tool) choose(tool[0]);
	else if (key === 'q' || key === ',') turnView(-1);
	else if (key === 'e' || key === '.') turnView(1);
	else if (key === 'r') turnThing();
	else if (key === 'home') cycleWalls();
	else if (key === ' ') {
		state.keys.space = true;
		event.preventDefault();
	} else if (key.startsWith('arrow')) {
		view.pan(key === 'arrowleft' ? 40 : key === 'arrowright' ? -40 : 0, key === 'arrowup' ? 40 : key === 'arrowdown' ? -40 : 0);
		event.preventDefault();
	} else if ((key === 'delete' || key === 'backspace') && state.pointer && state.room) {
		const { x, y } = state.pointer.cell;
		change(() => remove(markAt(x, y) ?? thingAt(x, y)));
	}
	draw();
});
window.addEventListener('keyup', (event) => {
	state.keys.shift = event.shiftKey;
	state.keys.ctrl = event.ctrlKey;
	if (event.key === ' ') state.keys.space = false;
	draw();
});
window.addEventListener('beforeunload', (event) => {
	if (dirty()) event.preventDefault();
});

const sheetPage = setupSheets({ $, api, library, catalog: () => state.catalog, reload: async () => {
	await loadCatalog();
	showLibrary();
} });

for (const [tab, page] of [['tab-build', 'build'], ['tab-sheets', 'sheets']]) {
	$(tab).onclick = () => {
		$('build').hidden = page !== 'build';
		$('sheets').hidden = page !== 'sheets';
		$('tab-build').classList.toggle('on', page === 'build');
		$('tab-sheets').classList.toggle('on', page === 'sheets');
		document.querySelector('header .build-only').hidden = page !== 'build';
		if (page === 'sheets') sheetPage.show();
		else refresh();
	};
}

try {
	await loadCatalog();
	await listRooms();
	choose('wall');
	refresh();
	const wanted = new URLSearchParams(location.search).get('room');
	if (wanted) await open(wanted);
	else say('Open a room, or make a new one.');
} catch (e) {
	say(e.message, true);
}
