// Draws a scene with Pixi. The shapes stand in for the images of the style guide until those are drawn.

// First: without it Pixi builds code at run time, which the content security policy refuses
import 'pixi.js/unsafe-eval';
import { AlphaFilter, Application, Container, Graphics, ImageSource, Matrix, Mesh, MeshGeometry, Rectangle, RenderTexture, Sprite, Text, Texture } from 'pixi.js';
import type { Scene, SceneEntity, ScenePlaced, SceneTile } from '../protocol.ts';
import type { Bubble } from '../scene.ts';
import { cornersOf, NORTH, SOUTH, WEST, cutBehind, footprintOf, inside, loadLibrary, mountOf, personArt, plainSeat, exitBy, figureArt, figureScale, fringeAlpha, fringesOf, maxLooks, needsOf, shapeOf, variant, viewOf, walkFrames, wallBehind, wallsOf, type Frame, type Needs, type Picture, type Wall } from './design.ts';
import type { Person } from './figures.ts';
import { setOff, sunk, toGround, toSeat, type Pose, type View } from './skeleton.ts';
import { advance, stepMs } from './moving.ts';
import { before as beforeSeat, cellBefore, hipsAt, lowering, poseOf, sitting } from './seating.ts';
import { burning, darkness, falloff, flicker, phaseOf, sceneResolution } from './lighting.ts';
import { drawOrder, type Footprint } from './order.ts';
import { pickEntity, pickGround, pickOpening, pickTile, type Picked } from './pick.ts';
import { halfWidth, roomBounds, side, toCell, toScreen } from './projection.ts';
import { fadeStep, inTheWay, sightPoints } from './sight.ts';
import { glide, liftsOf } from './signs.ts';
import { course, wallHeight } from './walls.ts';
import { fogBanks, rainDrops } from './weather.ts';

export interface Tune {
	/** Replaces the darkness of the scene */
	dark?: number;
	radius?: number;
	flicker?: number;
	/** Milliseconds between the frames of a walk */
	pace?: number;
	/** Holds everyone who sits this far down (seating.ts), to look at */
	down?: number;
}

export interface Click {
	x: number;
	y: number;
	exit?: string;
	/** What was clicked, with the point of the click in the view */
	on?: Picked & { left: number; top: number };
}

/** The cells of what is ringed in; a figure is followed by its id. */
export interface Marked extends Footprint {
	id?: string;
	/** Clicked, and so in view already: the view stays where it is */
	clicked?: boolean;
}

export interface SceneRenderer {
	show(scene: Scene, bubbles: Bubble[], tune?: Tune): void;
	/** Rings in what the keyboard is on, brings it into view and says where in the view it is */
	mark(target: Marked | null): { left: number; top: number } | null;
	destroy(): void;
}

// Colours of the placeholder graphics, by sprite name; the interface colours are in app.css
const paints: Record<string, number> = {
	floor_stone: 0x6b6f7a,
	floor_wood: 0x8a6238,
	floor_grass: 0x4f7a3a,
	floor_dirt: 0x7a5c3e,
	floor_cobble: 0x767069,
	floor_field: 0x8d8a3c,
	floor_sand: 0xc2a870,
	floor_water: 0x2f6690,
	wall_stone: 0x8b8f99,
	wall_wood: 0x6e4a2a,
	wall_brick: 0x93503c,
	table: 0xa97b45,
	bar: 0x7d5430,
	chair: 0x946a3d,
	bookshelf: 0x5f3d22,
	wardrobe: 0x684427,
	barrel: 0x80562f,
	chest: 0x9c6b2f,
	well: 0x8b8f99,
	plant: 0x4d8a46,
	rug: 0x8e2f33,
	fireplace: 0x777b85,
	anvil: 0x3f434d,
	torch_wall: 0x4a4e57,
	lantern_post: 0x4a4e57,
	tree: 0x2f5d34,
	bed: 0x8c6f8f,
	bench: 0x9a7448,
	bones: 0xcfc7b0
};
// Between the frames of a walk. At 58 the feet of a person would stand still on the ground, but the legs whirl
const pace = { person: 75, other: 100 };
/** How long it takes to fall into step, and to stop */
const fallIn = 130;
/** How high the seat is that the poses are drawn for: SEAT in tools/art/figures/people.py, on the canvas */
const seatHeight = 63 * 0.866;
const figures = { player: 0xd9a441, living: 0x86b7e8, thing: 0x7cc08f };
const paint = (tile: SceneTile) => paints[tile.sprite] ?? (tile.kind === 'floor' ? 0x6b6f7a : 0x8a7560);

// The same colour, lighter or darker, for the sides of a box
function shade(color: number, factor: number): number {
	const channel = (shift: number) => Math.min(255, Math.round(((color >> shift) & 255) * factor));
	return (channel(16) << 16) | (channel(8) << 8) | channel(0);
}

const flat = (...points: { x: number; y: number }[]) => points.flatMap((p) => [p.x, p.y]);

/** The top of a rectangle of cells at a height, drawn in <code>inset</code> from its edges. */
function top(x: number, y: number, w: number, d: number, z: number, inset = 0): number[] {
	return flat(
		toScreen(x + inset, y + inset, z),
		toScreen(x + w - inset, y + inset, z),
		toScreen(x + w - inset, y + d - inset, z),
		toScreen(x + inset, y + d - inset, z)
	);
}

function box(g: Graphics, x: number, y: number, w: number, d: number, z: number, color: number, inset = 0): void {
	const [x0, y0, x1, y1] = [x + inset, y + inset, x + w - inset, y + d - inset];
	// The south face and the east face are the ones the camera sees
	g.poly(flat(toScreen(x0, y1, 0), toScreen(x1, y1, 0), toScreen(x1, y1, z), toScreen(x0, y1, z))).fill(shade(color, 0.75));
	g.poly(flat(toScreen(x1, y0, 0), toScreen(x1, y1, 0), toScreen(x1, y1, z), toScreen(x1, y0, z))).fill(shade(color, 0.55));
	g.poly(top(x, y, w, d, z, inset)).fill(color).stroke({ width: 3, color: shade(color, 0.45) });
}

// A trunk and a round crown, so that a wood does not look like a stack of crates
function tree(g: Graphics, x: number, y: number, color: number): void {
	box(g, x, y, 1, 1, 0.9, 0x5a4028, 0.38);
	const crown = toScreen(x + 0.5, y + 0.5, 1.4);
	g.circle(crown.x, crown.y, side * 0.5)
		.fill(color)
		.stroke({ width: 4, color: shade(color, 0.55) })
		.circle(crown.x - side * 0.12, crown.y - side * 0.14, side * 0.22)
		.fill(shade(color, 1.25));
}

// A soft round spot, white in the middle and clear at the edge. A strong one fades less near the middle
function spot(strength = (far: number) => 1 - far): Texture {
	const canvas = document.createElement('canvas');
	canvas.width = canvas.height = 256;
	const c = canvas.getContext('2d')!;
	const picture = c.createImageData(256, 256);
	for (let i = 0; i < 256 * 256; i++) {
		const far = Math.hypot((i % 256) - 127.5, Math.floor(i / 256) - 127.5) / 128;
		picture.data.fill(255, i * 4, i * 4 + 3);
		picture.data[i * 4 + 3] = 255 * strength(Math.min(1, far));
	}
	c.putImageData(picture, 0, 0);
	return Texture.from(canvas);
}

interface Solid extends Footprint {
	view: Container;
	/** The furniture it is, if it is furniture */
	tile?: SceneTile;
	/** The wall it is, if it is a wall of a design */
	wall?: Wall;
	/** Set for a wall of a design, which is more than one shape */
	covers?: (at: { x: number; y: number }) => boolean;
	/** The wall it hangs on, which it fades with */
	hangsOn?: Wall;
	/** Set while it is faded, because the player is behind it */
	faded?: AlphaFilter;
}

interface Figure extends Solid {
	entity: SceneEntity;
	/** Where it is on its way to */
	to: { x: number; y: number };
	/** The cells after that, for one who has fallen behind: it goes the way it was told, and cuts no corners */
	trail: { x: number; y: number }[];
	/** Set when it has left the room and is walking to the door: the cells still ahead */
	path?: { x: number; y: number }[];
	/** The painted figure, once its pictures are here; until then the plain shape stands in */
	painted?: Sprite;
	/** The same for a person, who is bent and not shown in frames */
	doll?: Doll;
	/** The look it is shown in, which stays until a new one is made */
	wearing?: string;
	body: Graphics;
	/** From 0 standing to 1 walking */
	stride: number;
	/** Where in the walk the legs are, 4 to two steps */
	phase: number;
	/** How fast it goes (moving.ts) */
	speed: number;
	/** How much lower than standing its head is */
	sunk: number;
	/** Which way it last went */
	back: boolean;
	mirrored: boolean;
	/** What it sits on, or is getting onto or up from, with its place there, the way it faces and how far down it is (seating.ts) */
	seat?: ScenePlaced;
	place: { x: number; y: number };
	facing: number;
	down: number;
	/** How far down to the ground it is, from 0 to 1 (seating.ts) */
	low: number;
	/** The parts of its seat that are in front of it */
	over?: Container;
	/** The whole seat, for one who is still behind it */
	before?: Sprite;
	/** What of the seat hides the legs of one who sits, as a mask */
	legs?: Graphics;
}

/** A person as meshes, one from the front and one from behind. */
interface Doll {
	view: Container;
	of: Person;
	show(view: View, pose: Pose): void;
}

/** `busy` says whether pictures of the room shown are still on their way. */
export async function createScene(host: HTMLElement, click: (at: Click) => void, busy: (loading: boolean) => void): Promise<SceneRenderer> {
	const still = window.matchMedia('(prefers-reduced-motion: reduce)');
	const app = new Application();
	const resolution = sceneResolution(window.devicePixelRatio, navigator.hardwareConcurrency, (navigator as { deviceMemory?: number }).deviceMemory);
	await app.init({
		width: Math.max(1, host.clientWidth),
		height: Math.max(1, host.clientHeight),
		backgroundAlpha: 0,
		antialias: true,
		autoDensity: true,
		resolution
	});
	host.appendChild(app.canvas);

	const world = new Container();
	const floors = new Container();
	const ground = new Graphics();
	const solids = new Container({ sortableChildren: true });
	const glows = new Container();
	const signs = new Container();
	world.addChild(floors, ground, solids);
	const soft = spot();
	const flameLight = spot(falloff);

	// The dark lies over the room; the lights are cut out of it
	const darkRoot = new Container();
	const veil = new Graphics();
	const cuts = new Container();
	darkRoot.addChild(veil, cuts);
	const dark = RenderTexture.create({ width: app.screen.width, height: app.screen.height, resolution });
	const overlay = new Sprite(dark);
	// Rain and fog lie over the dark, under the names
	const weather = new Graphics();
	const fog = new Container();
	// Soft spots, so that a bank has no edge
	const banks = fogBanks(0, 1, 1).map(() => {
		const bank = new Sprite(soft);
		bank.anchor.set(0.5);
		bank.tint = 0xc4ccd8;
		bank.alpha = 0.3;
		fog.addChild(bank);
		return bank;
	});
	const front = new Container();
	const ring = new Graphics();
	front.addChild(glows, ring, signs);
	app.stage.addChild(world, overlay, weather, fog, front);

	let scene: Scene | null = null;
	let tune: Tune = {};
	let layout = '';
	let built: Solid[] = [];
	const figuresById = new Map<string, Figure>();
	const said = new Map<string, Container>();
	let lights: { cut: Sprite; glow: Sprite; at: { x: number; y: number }; radius: number; amplitude: number }[] = [];
	/** The room was just built: what is in the way is faded from the start */
	let fresh = true;
	let seen = '';
	let marked: Marked | null = null;

	/** Where the marked thing is now: the middle of its cells, in the world. */
	function markedAt(): { x: number; y: number; area: Footprint } | null {
		if (!marked) return null;
		const area = (marked.id ? figuresById.get(marked.id) : undefined) ?? marked;
		return { ...toScreen(area.x + area.w / 2, area.y + area.d / 2), area };
	}

	// Dark under light, so that it shows on any floor
	function drawRing(): void {
		ring.clear();
		const at = markedAt();
		if (!at) return;
		const outline = top(at.area.x, at.area.y, at.area.w, at.area.d, 0, 0.02);
		ring.poly(outline).stroke({ width: 4 / world.scale.x + 4, color: 0x000000 });
		ring.poly(outline).stroke({ width: 2 / world.scale.x + 2, color: 0xffd76a });
	}

	function camera(): void {
		if (!scene) return;
		const bounds = roomBounds(scene.width, scene.height);
		const fit = Math.min(app.screen.width / bounds.width, app.screen.height / bounds.height);
		// A large room is not shrunk past reading; the view then follows the player
		const scale = Math.min(1, Math.max(fit, 0.18));
		const me = (marked?.clicked ? null : markedAt()) ?? figuresById.get(scene.you)?.view.position;
		const place = (start: number, size: number, view: number, mine: number | undefined) => {
			const room = size * scale;
			if (room <= view || mine === undefined) return (view - room) / 2 - start * scale;
			return Math.min(-start * scale, Math.max(view - (start + size) * scale, view / 2 - mine * scale));
		};
		world.scale.set(scale);
		world.position.set(
			place(bounds.x, bounds.width, app.screen.width, me?.x),
			place(bounds.y, bounds.height, app.screen.height, me?.y)
		);
		front.scale.copyFrom(world.scale);
		front.position.copyFrom(world.position);
	}

	// Without the sprite maps the room is drawn in plain shapes
	const library = await loadLibrary().catch((error) => {
		console.warn('No material library:', error);
		return null;
	});
	const sources = new Map<ImageBitmap, ImageSource>();
	const cut = new Map<string, Texture>();

	/** A piece of a sprite map, between two shares of its height. */
	function piece(frame: Frame, from = 0, to = 1): Texture {
		let source = sources.get(frame.image);
		if (!source) sources.set(frame.image, (source = new ImageSource({ resource: frame.image, alphaMode: 'premultiplied-alpha' })));
		const key = `${source.uid}:${frame.x},${frame.y},${from},${to}`;
		let texture = cut.get(key);
		if (!texture) {
			const skip = Math.round(frame.h * from);
			cut.set(key, (texture = new Texture({ source, frame: new Rectangle(frame.x, frame.y + skip, frame.w, Math.round(frame.h * to) - skip) })));
		}
		return texture;
	}

	/** Meshes that show a person in any pose. The texture belongs to the library, the points to the doll. */
	function dollOf(of: Person): Doll {
		const texture = piece({ image: of.image, x: 0, y: 0, w: of.image.width, h: of.image.height });
		const view = new Container();
		const sides = {} as Record<View, { mesh: Mesh<MeshGeometry>; key: number; order: number }>;
		for (const side of ['front', 'back'] as const) {
			const { size, uvs, orders } = of.rigs[side];
			const geometry = new MeshGeometry({ positions: new Float32Array(size), uvs: uvs[0].slice(), indices: orders[0].slice() });
			// Drawn together with the sprites round it, also with this many points. On its own it would hold on to a sheet that is let go
			geometry.batchMode = 'batch';
			const mesh = new Mesh({ geometry, texture });
			mesh.on('destroyed', () => geometry.destroy());
			view.addChild(mesh);
			sides[side] = { mesh, key: 0, order: 0 };
		}
		let shown = '';
		return {
			view,
			of,
			show(side, pose) {
				// Whoever keeps still costs nothing
				const now = side + JSON.stringify(pose);
				if (now === shown) return;
				shown = now;
				sides.front.mesh.visible = side === 'front';
				sides.back.mesh.visible = side === 'back';
				const s = sides[side];
				const { geometry } = s.mesh;
				const { key, order } = of.rigs[side].bend(pose, geometry.positions);
				geometry.getBuffer('aPosition').update();
				if (key !== s.key) {
					geometry.uvs.set(of.rigs[side].uvs[key]);
					geometry.getBuffer('aUV').update();
				}
				if (order !== s.order) {
					geometry.indices.set(of.rigs[side].orders[order]);
					geometry.getIndex().update();
				}
				Object.assign(s, { key, order });
			}
		};
	}

	const fringed = new Map<ImageBitmap, Map<string, Texture>>();

	/** A floor picture that fades out from one side, to lie over the cell next to its own. */
	function fringe(frame: Frame, side: number): Texture {
		let made = fringed.get(frame.image);
		if (!made) fringed.set(frame.image, (made = new Map()));
		const key = `${frame.x},${frame.y},${side}`;
		let texture = made.get(key);
		if (!texture) {
			const canvas = document.createElement('canvas');
			canvas.width = frame.w;
			canvas.height = frame.h;
			const c = canvas.getContext('2d', { willReadFrequently: true })!;
			c.drawImage(frame.image, frame.x, frame.y, frame.w, frame.h, 0, 0, frame.w, frame.h);
			const pixels = c.getImageData(0, 0, frame.w, frame.h);
			for (let py = 0; py < frame.h; py++)
				for (let px = 0; px < frame.w; px++) pixels.data[(py * frame.w + px) * 4 + 3] *= fringeAlpha(px, py, side, frame.w);
			c.putImageData(pixels, 0, 0);
			made.set(key, (texture = Texture.from(canvas, true)));
		}
		return texture;
	}

	function dropFringes(image: ImageBitmap): void {
		for (const texture of fringed.get(image)?.values() ?? []) texture.destroy(true);
		fringed.delete(image);
	}

	/** A picture laid on the parallelogram at origin with the sides ex and ey. */
	function laid(texture: Texture, origin: { x: number; y: number }, ex: { x: number; y: number }, ey: { x: number; y: number }): Sprite {
		const sprite = new Sprite(texture);
		const w = texture.width;
		const h = texture.height;
		// A hair larger than the place, so that no gap shows between neighbours
		sprite.setFromMatrix(new Matrix((ex.x / w) * 1.004, (ex.y / w) * 1.004, (ey.x / h) * 1.004, (ey.y / h) * 1.004, origin.x, origin.y));
		return sprite;
	}

	const frameOf = (material: string, x: number, y: number): Frame | null => {
		const frames = library?.frames(material) ?? [];
		return frames.length ? frames[variant(x, y, frames.length)] : null;
	};
	const colourOf = (material: string) => library?.colour(material) ?? 0x77707a;

	function floorCell(x: number, y: number, material: string): void {
		const frame = frameOf(material, x, y);
		if (!frame) {
			ground.poly(top(x, y, 1, 1, 0)).fill(colourOf(material)).stroke({ width: 2, color: shade(colourOf(material), 0.7) });
			return;
		}
		floors.addChild(laid(piece(frame), toScreen(x, y), toScreen(1, 0), toScreen(0, 1)));
	}

	/** The two long edges of a face: a line down its ends would show a seam between each pair of cells. */
	const longEdges = ([a, b, c, d]: { x: number; y: number }[], width: number, alpha: number) =>
		new Graphics().moveTo(a.x, a.y).lineTo(b.x, b.y).moveTo(d.x, d.y).lineTo(c.x, c.y).stroke({ width, color: 0x0c0814, alpha });

	function wall(w: Wall): Solid {
		const shape = shapeOf(w);
		const view = new Container();
		// The face shows what it is covered with; the end and the top show what the wall is built of
		const color = colourOf(w.material);
		const at = [w.x * 2 + (w.side === 'n' ? 0 : 1), w.y] as const;
		view.addChild(new Graphics().poly(flat(...shape.end)).fill(shade(color, 0.6)));

		const [left, right, , corner] = shape.face;
		// A part of a picture between two heights of the face
		const onFace = (picture: Frame, low: number, high: number, from = 0, to = 1) => {
			const at = { x: corner.x, y: corner.y + (shape.height - high) * side };
			const sprite = laid(piece(picture, from, to), at, { x: right.x - left.x, y: right.y - left.y }, { x: 0, y: (high - low) * side });
			if (w.side === 'w') sprite.tint = 0xbab8c8;
			view.addChild(sprite);
		};
		const frame = frameOf(w.cover, ...at);
		// A low wall shows the foot of the picture, a tall one the picture and the top of it once more above
		const cut = Math.max(0, 1 - shape.height / course);
		if (frame) {
			onFace(frame, 0, Math.min(shape.height, course), cut);
			if (shape.height > course) onFace(frame, course, shape.height, 0, (shape.height - course) / course);
		} else view.addChild(new Graphics().poly(flat(...shape.face)).fill(shade(colourOf(w.cover), w.side === 'w' ? 0.75 : 0.95)));
		// A door and a window are types of wall: their picture lies over the face
		const opening = w.opening && library?.object(w.opening);
		// A door reaches as high as the wall. A window keeps its shape and sits a bit up on a tall wall
		if (opening && w.opening === 'door') onFace(opening, 0, shape.height);
		else if (opening && shape.height > course) onFace(opening, 0.4, course + 0.4);
		else if (opening) onFace(opening, 0, shape.height, cut);
		view.addChild(longEdges(shape.face, 2, 0.55));

		// The capstones on top
		const [a, b, , d] = shape.top;
		const built = frameOf(w.material, ...at);
		if (built) view.addChild(laid(piece(built, 0, 0.2), a, { x: b.x - a.x, y: b.y - a.y }, { x: d.x - a.x, y: d.y - a.y }));
		else view.addChild(new Graphics().poly(flat(...shape.top)).fill(color));
		view.addChild(new Graphics().poly(flat(...shape.top)).fill({ color: 0xdcd7ff, alpha: 0.16 }));
		view.addChild(longEdges(shape.top, 2.5, 0.8));

		return { ...footprintOf(w), view, wall: w, covers: (at) => inside(at, shape.face) || inside(at, shape.top) || inside(at, shape.end) };
	}

	/** The shadow where a wall meets the floor, in steps that fade out. */
	function shadeWall(w: Wall, design: NonNullable<Scene['design']>): void {
		const [ax, ay] = w.side === 'n' ? [1, 0] : [0, 1];
		const [ox, oy] = w.side === 'n' ? [0, 1] : [1, 0];
		for (const way of [1, -1]) {
			const [cx, cy] = way > 0 ? [w.x, w.y] : [w.x - ox, w.y - oy];
			if ((design.floor[cy]?.[cx] ?? -1) < 0) continue;
			const at = (t: number, o: number) => toScreen(w.x + ax * t + ox * o * way, w.y + ay * t + oy * o * way);
			for (const reach of [0.25, 0.38, 0.52]) ground.poly(flat(at(0, 0), at(1, 0), at(1, reach), at(0, reach))).fill({ color: 0x080514, alpha: 0.13 });
		}
	}

	/** A painted piece of furniture, or nothing when there is no picture of it. */
	function painted(next: Scene, tile: SceneTile, x: number, y: number, w: number, d: number, facing: number): Solid | null {
		const art = library?.object(tile.sprite);
		if (!art) return null;
		const view = new Container();
		const { frame, flip } = viewOf(art, facing);
		const sprite = new Sprite(piece(frame));
		const centre = toScreen(x + w / 2, y + d / 2);
		let mirror = flip;
		let at = { x: centre.x - frame.w / 2, y: centre.y + art.base - frame.h };
		const on = art.mounted && next.design ? mountOf(x, y, facing) : null;
		if (on) {
			mirror = on.x > centre.x;
			at = { x: on.x - art.w / 2, y: on.y - art.h * 0.65 };
		} else if (!art.mounted && tile.height > 0)
			view.addChild(new Graphics().ellipse(centre.x, centre.y + 8, Math.min(art.w * 0.45, (w + d) * halfWidth * 0.4), Math.min(art.w * 0.2, (w + d) * 23)).fill({ color: 0x080514, alpha: 0.3 }));

		if (on && art.hangs) {
			const slope = mirror ? 0.5 : -0.5;
			sprite.setFromMatrix(new Matrix(1, slope, 0, 1, at.x, at.y - (slope * art.w) / 2));
		} else {
			sprite.scale.x = mirror ? -1 : 1;
			sprite.position.set(mirror ? at.x + frame.w : at.x, at.y);
		}
		view.addChild(sprite);
		const covers = (p: { x: number; y: number }) => p.x >= at.x && p.x <= at.x + frame.w && p.y >= at.y && p.y <= at.y + frame.h;
		return { x, y, w, d, view, tile, covers };
	}

	function buildRoom(next: Scene): void {
		ground.clear();
		for (const sprite of floors.removeChildren()) sprite.destroy();
		for (const solid of built) {
			solid.view.destroy({ children: true });
			solid.faded?.destroy();
		}
		built = [];
		fresh = true;
		// A way out with a door in the wall is taken through the door; any other is marked on the floor
		const walls = next.design ? wallsOf(next.design) : [];
		const doored = new Set(walls.map((w) => exitBy(w, next.doors)?.exit));
		const doors = new Set(next.doors.filter((d) => !doored.has(d.exit)).map((d) => `${d.x},${d.y}`));

		for (let y = 0; y < next.height; y++)
			for (let x = 0; x < next.width; x++) {
				const tile = next.tiles[next.cells[y][x]];
				if (next.design) {
					const material = next.design.floor[y][x];
					if (material >= 0) floorCell(x, y, next.design.materials[material]);
					if (doors.has(`${x},${y}`)) ground.poly(top(x, y, 1, 1, 0, 0.15)).stroke({ width: 8, color: figures.player });
				} else if (doors.has(`${x},${y}`)) {
					ground.poly(top(x, y, 1, 1, 0)).fill(0x2a1c10).poly(top(x, y, 1, 1, 0, 0.15)).stroke({ width: 8, color: figures.player });
				} else if (tile?.kind === 'wall') {
					const view = new Graphics();
					box(view, x, y, 1, 1, wallHeight(x, y, next.width, next.height, tile.height), paint(tile));
					built.push({ x, y, w: 1, d: 1, view });
				} else if (tile) {
					ground.poly(top(x, y, 1, 1, 0)).fill(shade(paint(tile), (x + y) % 2 ? 1 : 0.93)).stroke({ width: 2, color: shade(paint(tile), 0.7) });
				}
			}

		if (next.design)
			for (const { x, y, side, material } of fringesOf(next.design, (id) => library?.countsAs(id))) {
				const frame = frameOf(material, x, y);
				if (frame) floors.addChild(laid(fringe(frame, side), toScreen(x, y), toScreen(1, 0), toScreen(0, 1)));
			}

		if (next.design) for (const w of wallsOf(next.design)) shadeWall(w, next.design);

		for (const [index, x, y, w, d, facing] of next.flat) {
			const tile = next.tiles[index];
			const art = library?.object(tile.sprite);
			if (art) {
				const [a, b, c] = cornersOf(x, y, w, d, facing);
				floors.addChild(laid(piece(art), a, { x: b.x - a.x, y: b.y - a.y }, { x: c.x - a.x, y: c.y - a.y }));
				continue;
			}
			ground.poly(top(x, y, w, d, 0, 0.1)).fill(paint(tile)).stroke({ width: 8, color: shade(paint(tile), 1.4) });
		}

		for (const [index, x, y, w, d, facing] of next.things as ScenePlaced[]) {
			const tile = next.tiles[index];
			// What hangs on a wall that is cut down is not drawn; it still gives its light
			if (library?.object(tile.sprite)?.mounted && cutBehind(walls, x, y, facing)) continue;
			const art = painted(next, tile, x, y, w, d, facing);
			if (art) {
				if (library?.object(tile.sprite)?.mounted) art.hangsOn = wallBehind(walls, x, y, facing);
				built.push(art);
				continue;
			}
			const view = new Graphics();
			if (tile.sprite === 'tree') tree(view, x, y, paint(tile));
			else box(view, x, y, w, d, tile.height * 0.8, paint(tile), 0.12);
			built.push({ x, y, w, d, view, tile });
		}
		if (next.design) built.push(...walls.map(wall));
		for (const solid of built) solids.addChild(solid.view);

		for (const light of lights) {
			light.cut.destroy();
			light.glow.destroy();
		}
		lights = next.lights.map((light) => {
			// The middle of the cell, at the height of the flame
			const at = toScreen(light.x + 0.5, light.y + 0.5, 1);
			// The halo of a torch sits at its flame on the wall; what it lights stays round its cell
			const torch = next.design && next.things.find(([index, x, y, , , facing]) => x === light.x && y === light.y && library?.object(next.tiles[index].sprite)?.mounted && !cutBehind(walls, x, y, facing));
			const flame = torch ? mountOf(light.x, light.y, torch[5]) : at;
			const cut = new Sprite(flameLight);
			cut.anchor.set(0.5);
			cut.blendMode = 'erase';
			const glow = new Sprite(flameLight);
			glow.anchor.set(0.5);
			glow.blendMode = 'add';
			glow.tint = Number.parseInt(light.color.slice(1), 16);
			glow.alpha = 0.35;
			glow.position.copyFrom(flame);
			glows.addChild(glow);
			cuts.addChild(cut);
			return { cut, glow, at, radius: light.radius * halfWidth, amplitude: light.flicker };
		});
	}

	// The room left and the room entered keep their pictures, so that stepping back costs nothing
	let needs: Needs | null = null;
	let before: Needs | null = null;
	let waiting = 0;
	let gone = false;

	/** Takes the pictures no longer used out of memory and off the graphics card. Call when nothing shows them. */
	function drop(images: ImageBitmap[]): void {
		for (const image of images) {
			const source = sources.get(image);
			if (source) {
				for (const [key, texture] of cut)
					if (texture.source === source) {
						texture.destroy();
						cut.delete(key);
					}
				source.destroy();
				sources.delete(image);
			}
			dropFringes(image);
			image.close();
		}
	}

	/** Draws the room again when its pictures have come. Until then it stands in plain shapes. */
	function fetchPictures(wanted: Needs): void {
		const room = library?.load({ materials: wanted.materials, objects: wanted.objects });
		const people = library?.load({ materials: [], objects: [], figures: wanted.figures, looks: wanted.looks });
		const turn = ++waiting;
		const current = () => !gone && turn === waiting && scene;
		busy(!!(room || people));
		void room?.then(() => {
			if (!current()) return;
			buildRoom(scene!);
			seen = '';
			camera();
		});
		// The figures change by themselves; the room need not be built again for them
		if (room || people)
			void Promise.all([room, people]).then(() => {
				if (!current()) return;
				if (people) changeClothes();
				busy(false);
			});
	}

	/** What is held on to: this room, what is on the figures now, and the room before if there is space. */
	function inUse(wanted: Needs): Needs[] {
		const all = [...figuresById.values()];
		const shown = { materials: [], objects: [], figures: all.flatMap((f) => figureArt[f.entity.sprite]?.art ?? []), looks: all.flatMap((f) => f.wearing ?? []) };
		return [wanted, shown, ...(before ? [{ ...before, looks: before.looks?.slice(0, maxLooks - (wanted.looks?.length ?? 0)) }] : [])];
	}

	/** Puts the new looks on, and lets go of the old ones. */
	function changeClothes(): void {
		for (const f of figuresById.values()) dress(f, false);
		if (needs) drop(library!.keep(inUse(needs)));
	}

	function figure(entity: SceneEntity): Figure {
		const view = new Container();
		const color = figures[entity.kind] ?? figures.thing;
		const body = new Graphics().ellipse(0, 0, side * 0.45, side * 0.22).fill({ color: 0x000000, alpha: 0.35 });
		if (entity.kind === 'thing') body.circle(0, -side * 0.2, side * 0.2).fill(color).stroke({ width: 4, color: shade(color, 0.5) });
		else
			body
				.roundRect(-side * 0.25, -side * 0.95, side * 0.5, side * 0.9, side * 0.25)
				.fill(color)
				.stroke({ width: 4, color: shade(color, 0.5) })
				.circle(0, -side * 1.15, side * 0.25)
				.fill(shade(color, 1.15))
				.stroke({ width: 4, color: shade(color, 0.5) });
		view.addChild(body);
		const at = toScreen(entity.x + 0.5, entity.y + 0.5);
		view.position.copyFrom(at);
		solids.addChild(view);
		return { x: entity.x, y: entity.y, w: 1, d: 1, view, entity, to: { x: entity.x, y: entity.y }, trail: [], place: { x: entity.x, y: entity.y }, facing: SOUTH, down: 0, low: entity.onGround ? 1 : 0, stride: 0, phase: 0, speed: 0, sunk: 0, body, back: false, mirrored: false };
	}

	/** The size of its picture. People are all in one frame. */
	const kindOf = (f: Figure) => (f.entity.look ? personArt : figureArt[f.entity.sprite]);

	/** The chair or bench that someone is to sit on, once the next cell is on it. Sitting on the floor there is none. */
	const seatOf = ({ entity, path, trail, to }: Figure): ScenePlaced | undefined =>
		entity.posture && !path && !trail.length ? (scene?.things as ScenePlaced[])?.find(([index, x, y, w, d]) => scene!.tiles[index].seat && to.x >= x && to.x < x + w && to.y >= y && to.y < y + d) : undefined;

	/** Is to sit on the ground, and is where it is to sit. */
	const onGround = (f: Figure): boolean => !!f.entity.onGround && !f.seat && !f.path && !f.trail.length && same(f, f.to);

	/** Lets a figure down on the ground or up from it. Until it is on its feet it goes nowhere. */
	function crouch(f: Figure, ms: number): void {
		const staying = onGround(f);
		f.low = still.matches ? Number(staying) : lowering(f.low, staying, ms);
		if (staying && tune.down !== undefined) f.low = tune.down / 2;
	}

	const same = (a: { x: number; y: number }, b: { x: number; y: number }) => a.x === b.x && a.y === b.y;

	function leaveSeat(f: Figure): void {
		f.seat = undefined;
		f.over?.destroy({ children: true });
		f.over = f.before = f.legs = undefined;
	}

	/** Moves a figure onto its seat or up from it. Says whether it is doing either; anyone else walks. */
	function settle(f: Figure, ms: number): boolean {
		const goal = seatOf(f);
		if (!f.seat) {
			if (!goal) return false;
			const facing = f.entity.facing ?? goal[5];
			const there = same(f, f.to) || still.matches;
			// From anywhere but the cell before it, one first walks there
			if (!there && !same(f, cellBefore(f.to, facing))) return false;
			Object.assign(f, { seat: goal, place: f.to, facing, down: there ? 2 : 0 });
		}
		const staying = !!goal && same(f.place, f.to);
		const from = f.down;
		if (staying) {
			f.seat = goal;
			const facing = f.entity.facing ?? goal[5];
			if (facing !== f.facing) {
				f.over?.destroy({ children: true });
				f.over = f.before = f.legs = undefined;
				f.facing = facing;
			}
		} else if (same(f.place, f.to) && f.trail.length) f.to = f.trail.shift()!;
		f.down = still.matches ? (staying ? 2 : 0) : sitting(f.down, staying, ms);
		if (staying && tune.down !== undefined) f.down = tune.down;
		// Up on one's feet and bound elsewhere than straight ahead, one goes from where one stands
		const off = !staying && (f.down === 0 || (f.down <= 1 && !same(f.to, cellBefore(f.place, f.facing))));
		Object.assign(f, hipsAt(f.place, f.facing, off && f.down > 0 ? 1 : f.down));
		f.view.position.copyFrom(toScreen(f.x + 0.5, f.y + 0.5));
		f.back = f.facing === WEST || f.facing === NORTH;
		f.mirrored = f.facing === WEST || f.facing === SOUTH;
		if (off) leaveSeat(f);
		return from !== f.down;
	}

	/** Where the middle of the seat is, seen from the figure, which is not over it until it sits. */
	const seatFrom = (f: Figure) => {
		const at = toScreen(f.place.x + 0.5, f.place.y + 0.5);
		return { x: at.x - f.view.x, y: at.y - f.view.y };
	};

	/** What of a seat is in front of the one who sits there: its back, seen from behind, and what the legs hang behind. */
	function inFront(f: Figure, chair: Picture, [, x, y, w, d, facing]: ScenePlaced): Container {
		const all = new Container();
		const from = toScreen(f.place.x + 0.5, f.place.y + 0.5);
		const middle = toScreen(x + w / 2, y + d / 2);
		const add = (picture: Picture) => {
			const { frame, flip } = viewOf(picture, facing);
			const sprite = new Sprite(piece(frame));
			sprite.scale.x = flip ? -1 : 1;
			sprite.position.set(middle.x - from.x + ((flip ? 1 : -1) * frame.w) / 2, middle.y - from.y + chair.base - frame.h);
			all.addChild(sprite);
			return sprite;
		};
		if (f.back) {
			// Under the thighs, which lie along the floor's own slope, and out from the knees
			const way = f.mirrored ? -1 : 1;
			const [knee, far, under] = [26, 170, 14 - (chair.seat ?? plainSeat)];
			const legs = new Graphics().poly([way * 12, under + 12, way * knee, under - knee / 2, way * far, under - far / 2, way * far, 100, way * 12, 100]).fill(0xffffff);
			all.addChild(legs);
			add(chair).mask = legs;
			// Until one is over the seat one stands behind the whole of it
			f.before = add(chair);
			f.legs = legs;
		}
		if (chair.over && (facing === WEST || facing === NORTH)) add({ ...chair, back: chair.over });
		return all;
	}

	/** The plain shape goes when the painted figure comes; its shadow stays. */
	function undress(f: Figure): void {
		f.body.clear().ellipse(0, 0, side * 0.45, side * 0.22).fill({ color: 0x000000, alpha: 0.35 });
	}

	/** Shows the figure as it is at this moment. */
	function dress(f: Figure, walking: boolean): void {
		if (f.entity.look && library?.look(f.entity.look)) f.wearing = f.entity.look;
		else if (!f.entity.look) f.wearing = undefined;
		const person = f.wearing ? library?.look(f.wearing) : null;
		if (person) pose(f, person, walking);
		else if (!f.entity.look) picture(f, walking);
		if (!f.seat || !(f.doll || f.painted)) return;
		const chair = library?.object(scene!.tiles[f.seat[0]].sprite);
		// The shadow goes when one is off the feet
		f.body.visible = f.down < 2;
		if (chair && !f.over) f.view.addChild((f.over = inFront(f, chair, f.seat)));
		f.over?.position.copyFrom(seatFrom(f));
		const how = poseOf(f.down);
		if (f.before) f.before.visible = how === 'stands' || how === 0;
		// Almost down the thighs are higher, and the cloth hangs nearer
		const left = how === 'sits' ? 0 : Math.min(1, (2 - f.down) / 0.3);
		if (f.legs) f.legs.position.set((f.mirrored ? 10 : -10) * left, -9 * left);
	}

	const frameNow = (every: number, frames: number) => (performance.now() / every) % frames;

	/** Bends a person the way it stands, walks or sits. */
	function pose(f: Figure, person: Person, walking: boolean): void {
		if (f.doll?.of !== person) {
			if (!f.doll && !f.painted) undress(f);
			f.painted?.destroy();
			f.painted = undefined;
			f.doll?.view.destroy({ children: true });
			f.doll = dollOf(person);
			// Behind what of a seat is in front of it
			f.view.addChildAt(f.doll.view, 1);
		}
		const { view } = f.doll;
		const sinking = f.seat ? Math.max(0, f.down - 1) : 0;
		const at = sinking ? toSeat(person.poses, beforeSeat, sinking) : f.low > 0 ? toGround(person.poses, f.low) : still.matches ? person.poses.stand : setOff(person.poses, f.phase, f.stride);
		const from = f.back ? 'back' : 'front';
		f.doll.show(from, at);
		view.scale.set(f.mirrored ? -figureScale : figureScale, figureScale);
		// On the way to a seat all is seen from the middle of it, and from its height, which is not that of the poses for every chair
		const place = sinking ? seatFrom(f) : { x: 0, y: 0 };
		const chair = f.seat && library?.object(scene!.tiles[f.seat[0]].sprite);
		const lift = sinking * ((chair?.seat ?? plainSeat) - seatHeight * person.body.up * figureScale);
		view.position.set(place.x, place.y - lift);
		f.sunk = sunk(person.body, from, person.poses, at) * figureScale - lift + place.y;
		f.body.visible = true;
	}

	/** Shows the frame of a figure that is drawn whole. */
	function picture(f: Figure, walking: boolean): void {
		const kind = figureArt[f.entity.sprite];
		const pictures = kind && library?.figure(kind.art);
		if (!pictures) return;
		if (!f.painted) {
			undress(f);
			f.doll?.view.destroy({ children: true });
			f.doll = undefined;
			f.view.addChildAt((f.painted = new Sprite()), 1);
		}
		const { walk, idle } = f.back ? pictures.back : pictures.front;
		const step = walking && !still.matches ? Math.floor(frameNow(tune.pace ?? pace.other, walkFrames)) : 0;
		f.painted.texture = piece({ image: walking ? walk : idle, x: step * kind.w, y: 0, w: kind.w, h: kind.h });
		f.painted.scale.set(f.mirrored ? -figureScale : figureScale, figureScale);
		f.painted.position.set((f.mirrored ? 1 : -1) * (kind.w / 2) * figureScale, -(kind.h - kind.foot) * figureScale);
	}

	/** How high above its feet the name of a figure stands. */
	const tallness = (f: Figure) => {
		const kind = kindOf(f);
		if (kind && (f.doll || f.painted)) return (kind.h - kind.foot) * figureScale + 8 - (f.doll ? f.sunk : 0);
		return side * (f.entity.kind === 'thing' ? 0.6 : 1.5);
	};

	/** The size of a sign on the screen */
	const sizes = new WeakMap<Container, { width: number; height: number }>();
	/** How far names (by id) and speech (by its sign) are lifted off those they would lie on */
	const lifts = new Map<string | Container, number>();

	function label(text: string, size: number): Container {
		const words = new Text({
			text,
			style: { fontFamily: 'Public Sans Variable, Segoe UI, sans-serif', fontSize: size, fill: 0xffffff, wordWrap: true, wordWrapWidth: 320, align: 'center' }
		});
		words.anchor.set(0.5, 1);
		const back = new Graphics().roundRect(-words.width / 2 - 8, -words.height - 4, words.width + 16, words.height + 8, 6).fill({ color: 0x000000, alpha: 0.65 });
		const view = new Container();
		view.addChild(back, words);
		sizes.set(view, { width: words.width + 16, height: words.height + 8 });
		return view;
	}

	const names = new Map<string, Container>();

	// Names and speech keep their size on the screen however small the room is drawn
	function placeSigns(): void {
		const inverse = 1 / world.scale.x;
		const placed: { key: string | Container; sign: Container; x: number; bottom: number; width: number; height: number }[] = [];
		const place = (key: string | Container, sign: Container, at: Figure, up: number) =>
			placed.push({ key, sign, x: at.view.x / inverse, bottom: (at.view.y - tallness(at)) / inverse - up, ...sizes.get(sign)! });
		for (const [id, sign] of names) {
			const at = figuresById.get(id);
			if (at) place(id, sign, at, 0);
		}
		// The one in front keeps its name where it is
		placed.sort((a, b) => b.bottom - a.bottom);
		// The last thing said is lowest, and what was said before goes up, as in a chat
		for (const [id, sign] of [...said].reverse()) {
			const at = figuresById.get(id);
			sign.visible = !!at;
			if (at) place(sign, sign, at, 24);
		}
		const goals = liftsOf(placed);
		const before = new Map(lifts);
		lifts.clear();
		placed.forEach(({ key, sign, x, bottom }, i) => {
			const lift = still.matches ? goals[i] : glide(before.get(key) ?? goals[i], goals[i], app.ticker.deltaMS);
			lifts.set(key, lift);
			sign.scale.set(inverse);
			sign.position.set(x * inverse, (bottom - lift) * inverse);
		});
	}

	function sort(): void {
		// Whoever sits takes the place of the seat, and comes after it as things that stand alike keep their order
		const people = [...figuresById.values()]
			.sort((a, b) => a.x + a.y - b.x - b.y)
			.map((f) => (f.seat ? { x: f.seat[1], y: f.seat[2], w: f.seat[3], d: f.seat[4], view: f.view } : f));
		drawOrder<Solid>([...built, ...people]).forEach((solid, i) => (solid.view.zIndex = i));
	}

	const coversOf = (solid: Solid) => solid.covers ?? ((at: { x: number; y: number }) => (solid.view as Graphics).containsPoint(at));

	/** Fades what the player is behind, and brings back the rest. Says whether something is still on its way. */
	function clearSight(ms: number): boolean {
		const me = scene && figuresById.get(scene.you);
		const points = me ? sightPoints(me.view, tallness(me) - 8) : [];
		const hiding = new Set(built.filter((solid) => me && solid.view.zIndex > me.view.zIndex && inTheWay(coversOf(solid), points)));
		const walls = new Set([...hiding].flatMap((solid) => solid.wall ?? []));
		let going = false;
		for (const solid of built) {
			const hidden = hiding.has(solid) || (!!solid.hangsOn && walls.has(solid.hangsOn));
			if (!hidden && !solid.faded) continue;
			const alpha = fadeStep(solid.faded?.alpha ?? 1, hidden, fresh || still.matches ? Infinity : ms);
			if (alpha === 1) {
				solid.view.filters = [];
				solid.faded?.destroy();
				solid.faded = undefined;
				continue;
			}
			// A filter fades it as one picture; alpha on the view would show the wall through its own door
			if (!solid.faded) solid.view.filters = [(solid.faded = new AlphaFilter({ alpha: 1, resolution: 'inherit', antialias: 'inherit' }))];
			going ||= alpha !== solid.faded.alpha;
			solid.faded.alpha = alpha;
		}
		fresh = false;
		return going;
	}

	function paintDark(time: number): void {
		if (!scene) return;
		const strength = still.matches ? 0 : (tune.flicker ?? 1);
		const me = figuresById.get(scene.you) ?? { x: scene.width / 2, y: scene.height / 2 };
		const lit = burning(scene.lights, me);
		lights.forEach((light, i) => {
			light.cut.visible = light.glow.visible = lit.has(i);
			if (!light.cut.visible) return;
			const live = flicker(time, phaseOf(i), light.amplitude * strength);
			const size = (light.radius * (tune.radius ?? 1) * live) / 128;
			// The cut lives in screen space, the glow in the world
			light.cut.position.copyFrom(world.toGlobal(light.at));
			light.cut.scale.set(size * world.scale.x, size * world.scale.y * 0.7);
			light.glow.scale.set(size * 0.35, size * 0.26);
		});
		veil.clear().rect(0, 0, app.screen.width, app.screen.height).fill({ color: 0x05070f, alpha: tune.dark ?? darkness(scene.outdoors, scene.ambient) });
		app.renderer.render({ container: darkRoot, target: dark, clear: true });
	}

	function paintWeather(time: number): void {
		weather.clear();
		fog.visible = scene?.weather === 'fog';
		if (!scene || !scene.weather || scene.weather === 'clear') return;
		const { width, height } = app.screen;
		const at = still.matches ? 0 : time;
		if (scene.weather === 'rain') {
			for (const drop of rainDrops(at, width, height)) weather.moveTo(drop.x, drop.y).lineTo(drop.x - 3, drop.y + 12);
			weather.stroke({ width: 1.5, color: 0xaec6e8, alpha: 0.55 });
			return;
		}
		weather.rect(0, 0, width, height).fill({ color: 0xc4ccd8, alpha: 0.16 });
		fogBanks(at, width, height).forEach((bank, i) => {
			banks[i].position.set(bank.x, bank.y);
			banks[i].setSize(bank.rx * 3, bank.ry * 4);
		});
	}

	function remove(id: string, f: Figure): void {
		f.view.destroy({ children: true });
		figuresById.delete(id);
		names.get(id)?.destroy({ children: true });
		names.delete(id);
	}

	function frame(): void {
		if (!scene) return;
		let moved = false;
		// Someone moves on the spot
		let stirring = false;
		let cells = '';
		for (const [id, f] of figuresById) {
			const wasLow = f.low;
			if (!f.seat) crouch(f, app.ticker.deltaMS);
			stirring ||= wasLow !== f.low;
			const down = f.low > 0;
			const settling = !down && settle(f, app.ticker.deltaMS);
			moved ||= settling;
			const free = !f.seat && !down;
			if (free && f.path && !f.path.length && !f.trail.length && same(f, f.to)) {
				remove(id, f);
				continue;
			}
			const from = { x: f.x, y: f.y };
			// Without motion one is there at once
			const far = free ? advance(f, still.matches ? 60_000 : app.ticker.deltaMS, () => f.trail.shift() ?? f.path?.shift(), f.trail.length) : 0;
			if (far > 0) {
				// Towards the cell ahead, or past a corner the way one came
				const dx = f.to.x - f.x || f.x - from.x;
				const dy = f.to.y - f.y || f.y - from.y;
				// East and south face the camera; west and south are the pictures turned round
				const east = Math.abs(dx) >= Math.abs(dy);
				f.back = east ? dx < 0 : dy < 0;
				f.mirrored = east ? dx < 0 : dy > 0;
				f.view.position.copyFrom(toScreen(f.x + 0.5, f.y + 0.5));
				moved = true;
			} else if (!f.seat && !f.path && !f.trail.length && f.entity.facing !== undefined) {
				// On the spot one faces the way the server says
				f.back = f.entity.facing === WEST || f.entity.facing === NORTH;
				f.mirrored = f.entity.facing === WEST || f.entity.facing === SOUTH;
			}
			const going = far > 0 || (settling && f.down < 1);
			// The legs go as far as the body does, and backwards to a seat
			f.phase += (far * stepMs + (settling && f.down < 1 ? (seatOf(f) ? -1 : 1) * app.ticker.deltaMS : 0)) / (tune.pace ?? pace.person);
			const stride = Math.max(0, Math.min(1, f.stride + (going ? 1 : -1) * (app.ticker.deltaMS / fallIn)));
			stirring ||= stride !== f.stride;
			f.stride = stride;
			dress(f, going);
			cells += `${Math.round(f.x)},${Math.round(f.y)}${f.seat ? 's' : ''};`;
		}
		// The order only changes when someone comes to another cell
		if (cells !== seen) {
			seen = cells;
			sort();
		}
		if (moved) camera();
		// Someone walking is drawn as often as the screen can; a flame that only flickers needs far less
		const walking = moved || [...figuresById.values()].some((f) => f.path);
		const fading = clearSight(app.ticker.deltaMS);
		app.ticker.maxFPS = walking || stirring || fading ? 0 : 20;
		placeSigns();
		drawRing();
		paintDark(performance.now() / 1000);
		paintWeather(performance.now() / 1000);
	}
	app.ticker.add(frame);

	const resize = new ResizeObserver(() => {
		if (host.clientWidth < 1 || host.clientHeight < 1) return;
		app.renderer.resize(host.clientWidth, host.clientHeight);
		dark.resize(host.clientWidth, host.clientHeight);
		camera();
	});
	resize.observe(host);

	// The nearest thing under the pointer. A wall in front hides what is behind it, but through one that is faded a figure can be reached
	function hit(screen: { x: number; y: number }, at: { x: number; y: number }): { picked: Picked; x: number; y: number; id?: string } | null {
		const nearest = [...built, ...figuresById.values()].sort((a, b) => b.view.zIndex - a.view.zIndex);
		let first: Solid | undefined;
		for (const solid of nearest) {
			if ('entity' in solid) {
				const figure = solid as Figure;
				// One on the way out is no longer there to be picked
				if (figure.path) continue;
				const sign = names.get(figure.entity.id);
				if (figure.view.getBounds().rectangle.contains(screen.x, screen.y) || sign?.getBounds().rectangle.contains(screen.x, screen.y))
					return { picked: pickEntity(figure.entity, scene!.you), x: figure.entity.x, y: figure.entity.y, id: figure.entity.id };
			} else if (coversOf(solid)(at)) {
				first ??= solid;
				if (!solid.faded) break;
			}
		}
		if (first) {
			const picked = first.tile ? pickTile(first.tile) : first.wall ? pickOpening(first.wall, scene!.doors) : null;
			if (!picked?.seat) return picked && { picked, x: first.x, y: first.y };
			// Which place on the bench: the cell under the point, seen at the height of the seat
			const on = toCell(at.x, at.y + plainSeat);
			const within = (n: number, from: number, size: number) => Math.min(from + size - 1, Math.max(from, n));
			return { picked, x: within(on.x, first.x, first.w), y: within(on.y, first.y, first.d) };
		}
		const cell = toCell(at.x, at.y);
		for (const [index, x, y, w, d] of [...scene!.flat].reverse())
			if (cell.x >= x && cell.x < x + w && cell.y >= y && cell.y < y + d)
				return { picked: pickTile(scene!.tiles[index]), x: cell.x, y: cell.y };
		return null;
	}

	app.canvas.addEventListener('click', (e: MouseEvent) => {
		if (!scene) return;
		const screen = { x: e.offsetX, y: e.offsetY };
		const at = world.toLocal(screen);
		const found = hit(screen, at);
		if (found) {
			marked = found.id ? { x: found.x, y: found.y, w: 1, d: 1, id: found.id } : null;
			drawRing();
			click({ x: found.x, y: found.y, on: { ...found.picked, left: screen.x, top: screen.y } });
			return;
		}
		const cell = toCell(at.x, at.y);
		if (cell.x < 0 || cell.y < 0 || cell.x >= scene.width || cell.y >= scene.height) return;
		const door = scene.doors.find((d) => d.x === cell.x && d.y === cell.y);
		const hasDoor = door && scene.design && wallsOf(scene.design).some((w) => exitBy(w, scene!.doors)?.exit === door.exit);
		const ground = pickGround(scene, cell.x, cell.y, hasDoor ? undefined : door?.exit);
		if (!ground) return;
		marked = { x: cell.x, y: cell.y, w: 1, d: 1, clicked: true };
		drawRing();
		click({ x: cell.x, y: cell.y, on: { ...ground, left: screen.x, top: screen.y } });
	});

	return {
		show(next, bubbles, options = {}) {
			tune = options;
			const key = JSON.stringify([next.room, next.width, next.height, next.cells, next.tiles, next.things, next.flat, next.doors, next.lights, next.design]);
			const wanted = needsOf(next);
			if (key !== layout) {
				if (scene && scene.room !== next.room) before = needs;
				layout = key;
				buildRoom(next);
				for (const f of figuresById.values()) f.view.destroy({ children: true });
				figuresById.clear();
				if (library) drop(library.keep(inUse(wanted)));
				for (const sign of names.values()) sign.destroy({ children: true });
				names.clear();
			}
			scene = next;
			needs = wanted;
			fetchPictures(wanted);

			const present = new Set(next.entities.map((e) => e.id));
			for (const [id, f] of figuresById)
				if (!present.has(id) && !f.path) {
					const way = still.matches ? undefined : next.leaving?.find((l) => l.id === id);
					if (way) f.path = way.path.map(([x, y]) => ({ x, y }));
					else remove(id, f);
				}
			for (const entity of next.entities) {
				let f = figuresById.get(entity.id);
				if (!f) figuresById.set(entity.id, (f = figure(entity)));
				f.entity = entity;
				f.path = undefined;
				const cell = { x: entity.x, y: entity.y };
				if (still.matches || f.trail.length > 6 || (same(f, f.to) && !f.trail.length)) {
					f.trail = [];
					f.to = cell;
				} else if (!same(f.trail.at(-1) ?? f.to, cell)) f.trail.push(cell);
				if (entity.kind !== 'thing' && !names.has(entity.id)) {
					const sign = label(entity.name, 12);
					names.set(entity.id, sign);
					signs.addChild(sign);
				}
			}

			for (const sign of said.values()) sign.destroy({ children: true });
			said.clear();
			for (const bubble of bubbles) {
				const sign = label(bubble.text.length > 140 ? bubble.text.slice(0, 137) + '...' : bubble.text, 14);
				said.set(bubble.actorId, sign);
				signs.addChild(sign);
			}

			seen = '';
			camera();
		},
		mark(target) {
			marked = target;
			camera();
			drawRing();
			const at = markedAt();
			if (!at) return null;
			const point = world.toGlobal(at);
			return { left: point.x, top: point.y };
		},
		destroy() {
			for (const texture of cut.values()) texture.destroy();
			for (const source of sources.values()) source.destroy();
			gone = true;
			for (const image of [...fringed.keys()]) dropFringes(image);
			library?.close();
			resize.disconnect();
			dark.destroy(true);
			soft.destroy(true);
			flameLight.destroy(true);
			// A room without a floor plan closes the scene and the next one opens a new one: nothing is left behind
			app.destroy({ removeView: true, releaseGlobalResources: true }, { children: true });
		}
	};
}
