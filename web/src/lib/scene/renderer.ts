// Draws a scene with Pixi. The shapes stand in for the images of the style guide until those are drawn.

// First: without it Pixi builds code at run time, which the content security policy refuses
import 'pixi.js/unsafe-eval';
import { Application, Container, Graphics, ImageSource, Matrix, Rectangle, RenderTexture, Sprite, Text, Texture } from 'pixi.js';
import type { Scene, SceneEntity, ScenePlaced, SceneTile } from '../protocol.ts';
import type { Bubble } from '../scene.ts';
import { cornersOf, footprintOf, inside, loadLibrary, mountOf, exitBy, needsOf, shapeOf, variant, viewOf, wallsOf, type Frame, type Needs, type Wall } from './design.ts';
import { burning, darkness, flicker, phaseOf, sceneResolution } from './lighting.ts';
import { drawOrder, type Footprint } from './order.ts';
import { pickEntity, pickOpening, pickTile, type Picked } from './pick.ts';
import { halfWidth, roomBounds, side, toCell, toScreen } from './projection.ts';
import { wallHeight } from './walls.ts';
import { fogBanks, rainDrops } from './weather.ts';

export interface Tune {
	/** Replaces the darkness of the scene */
	dark?: number;
	radius?: number;
	flicker?: number;
}

export interface Click {
	x: number;
	y: number;
	exit?: string;
	/** Set when something was hit, with the point of the click in the view */
	on?: Picked & { left: number; top: number };
}

/** The cells of what is ringed in; a figure is followed by its id. */
export interface Marked extends Footprint {
	id?: string;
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
// One cell takes as long as one step on the server (WalkService.StepTime)
const stepMs = 250;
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

// A soft round spot, white in the middle and clear at the edge
function spot(): Texture {
	const canvas = document.createElement('canvas');
	canvas.width = canvas.height = 256;
	const c = canvas.getContext('2d')!;
	const fade = c.createRadialGradient(128, 128, 0, 128, 128, 128);
	fade.addColorStop(0, 'white');
	fade.addColorStop(1, 'transparent');
	c.fillStyle = fade;
	c.fillRect(0, 0, 256, 256);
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
}

interface Figure extends Solid {
	entity: SceneEntity;
	/** Where it is on its way to */
	to: { x: number; y: number };
	/** Set when it has left the room and is walking to the door: the cells still ahead */
	path?: { x: number; y: number }[];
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
	let lights: { cut: Sprite; glow: Sprite; radius: number; amplitude: number }[] = [];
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
		const me = markedAt() ?? figuresById.get(scene.you)?.view.position;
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
		const onFace = (picture: Frame) => {
			const sprite = laid(piece(picture, 1 - shape.height / 2), corner, { x: right.x - left.x, y: right.y - left.y }, { x: 0, y: shape.height * side });
			if (w.side === 'w') sprite.tint = 0xbab8c8;
			view.addChild(sprite);
		};
		const frame = frameOf(w.cover, ...at);
		if (frame) onFace(frame);
		else view.addChild(new Graphics().poly(flat(...shape.face)).fill(shade(colourOf(w.cover), w.side === 'w' ? 0.75 : 0.95)));
		// A door and a window are types of wall: their picture lies over the face
		const opening = w.opening && library?.object(w.opening);
		if (opening) onFace(opening);
		view.addChild(longEdges(shape.face, 2, 0.55));

		// The capstones on top
		const [a, b, , d] = shape.top;
		const built = frameOf(w.material, ...at);
		if (built) view.addChild(laid(piece(built, 0, 0.2), a, { x: b.x - a.x, y: b.y - a.y }, { x: d.x - a.x, y: d.y - a.y }));
		else view.addChild(new Graphics().poly(flat(...shape.top)).fill(color));
		view.addChild(new Graphics().poly(flat(...shape.top)).fill({ color: 0xdcd7ff, alpha: 0.16 }));
		view.addChild(longEdges(shape.top, 2.5, 0.8));

		return { ...footprintOf(w), view, wall: w, covers: (at) => inside(at, shape.face) || inside(at, shape.top) };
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
		for (const solid of built) solid.view.destroy({ children: true });
		built = [];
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
			const art = painted(next, tile, x, y, w, d, facing);
			if (art) {
				built.push(art);
				continue;
			}
			const view = new Graphics();
			if (tile.sprite === 'tree') tree(view, x, y, paint(tile));
			else box(view, x, y, w, d, tile.height * 0.8, paint(tile), 0.12);
			built.push({ x, y, w, d, view, tile });
		}
		if (next.design) built.push(...wallsOf(next.design).map(wall));
		for (const solid of built) solids.addChild(solid.view);

		for (const light of lights) {
			light.cut.destroy();
			light.glow.destroy();
		}
		lights = next.lights.map((light) => {
			// The middle of the cell, at the height of the flame
			const at = toScreen(light.x + 0.5, light.y + 0.5, 1);
			const cut = new Sprite(soft);
			cut.anchor.set(0.5);
			cut.blendMode = 'erase';
			const glow = new Sprite(soft);
			glow.anchor.set(0.5);
			glow.blendMode = 'add';
			glow.tint = Number.parseInt(light.color.slice(1), 16);
			glow.alpha = 0.35;
			glow.position.copyFrom(at);
			glows.addChild(glow);
			cuts.addChild(cut);
			return { cut, glow, radius: light.radius * halfWidth, amplitude: light.flicker };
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
			image.close();
		}
	}

	/** Draws the room again when its pictures have come. Until then it stands in plain shapes. */
	function fetchPictures(wanted: Needs): void {
		const coming = library?.load(wanted);
		const turn = ++waiting;
		busy(!!coming);
		void coming?.then(() => {
			if (gone || turn !== waiting || !scene) return;
			buildRoom(scene);
			seen = '';
			camera();
			busy(false);
		});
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
		return { x: entity.x, y: entity.y, w: 1, d: 1, view, entity, to: { x: entity.x, y: entity.y } };
	}

	function label(text: string, size: number): Container {
		const words = new Text({
			text,
			style: { fontFamily: 'Public Sans Variable, Segoe UI, sans-serif', fontSize: size, fill: 0xffffff, wordWrap: true, wordWrapWidth: 320, align: 'center' }
		});
		words.anchor.set(0.5, 1);
		const back = new Graphics().roundRect(-words.width / 2 - 8, -words.height - 4, words.width + 16, words.height + 8, 6).fill({ color: 0x000000, alpha: 0.65 });
		const view = new Container();
		view.addChild(back, words);
		return view;
	}

	const names = new Map<string, Container>();

	// Names and speech keep their size on the screen however small the room is drawn
	function placeSigns(): void {
		const inverse = 1 / world.scale.x;
		for (const [id, sign] of names) {
			const at = figuresById.get(id);
			if (!at) continue;
			sign.scale.set(inverse);
			sign.position.set(at.view.x, at.view.y - side * (at.entity.kind === 'thing' ? 0.6 : 1.5));
		}
		for (const [id, sign] of said) {
			const at = figuresById.get(id);
			sign.visible = !!at;
			if (!at) continue;
			sign.scale.set(inverse);
			sign.position.set(at.view.x, at.view.y - side * 1.5 - 24 * inverse);
		}
	}

	function sort(): void {
		drawOrder<Solid>([...built, ...figuresById.values()]).forEach((solid, i) => (solid.view.zIndex = i));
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
			light.cut.position.copyFrom(world.toGlobal(light.glow.position));
			light.cut.scale.set(size * world.scale.x, size * world.scale.y * 0.7);
			light.glow.scale.set(size * 0.6, size * 0.45);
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
		const step = app.ticker.deltaMS / stepMs;
		let cells = '';
		for (const [id, f] of figuresById) {
			if (f.path && f.x === f.to.x && f.y === f.to.y) {
				const ahead = f.path.shift();
				if (!ahead) {
					remove(id, f);
					continue;
				}
				f.to = ahead;
			}
			const dx = f.to.x - f.x;
			const dy = f.to.y - f.y;
			const far = Math.hypot(dx, dy);
			if (far > 0) {
				const part = still.matches || far <= step ? 1 : step / far;
				f.x = part === 1 ? f.to.x : f.x + dx * part;
				f.y = part === 1 ? f.to.y : f.y + dy * part;
				f.view.position.copyFrom(toScreen(f.x + 0.5, f.y + 0.5));
				moved = true;
			}
			cells += `${Math.round(f.x)},${Math.round(f.y)};`;
		}
		// The order only changes when someone comes to another cell
		if (cells !== seen) {
			seen = cells;
			sort();
		}
		if (moved) camera();
		// Someone walking is drawn as often as the screen can; a flame that only flickers needs far less
		const walking = moved || [...figuresById.values()].some((f) => f.path);
		app.ticker.maxFPS = walking ? 0 : 20;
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

	// The nearest thing under the pointer. A wall in front hides what is behind it
	function hit(screen: { x: number; y: number }, at: { x: number; y: number }): { picked: Picked; x: number; y: number } | null {
		const nearest = [...built, ...figuresById.values()].sort((a, b) => b.view.zIndex - a.view.zIndex);
		for (const solid of nearest) {
			if ('entity' in solid) {
				const figure = solid as Figure;
				// One on the way out is no longer there to be picked
				if (figure.path) continue;
				const sign = names.get(figure.entity.id);
				if (figure.view.getBounds().rectangle.contains(screen.x, screen.y) || sign?.getBounds().rectangle.contains(screen.x, screen.y))
					return { picked: pickEntity(figure.entity, scene!.you), x: figure.entity.x, y: figure.entity.y };
			} else if (solid.covers ? solid.covers(at) : (solid.view as Graphics).containsPoint(at)) {
				const picked = solid.tile ? pickTile(solid.tile) : solid.wall ? pickOpening(solid.wall, scene!.doors) : null;
				return picked && { picked, x: solid.x, y: solid.y };
			}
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
			click({ x: found.x, y: found.y, on: { ...found.picked, left: screen.x, top: screen.y } });
			return;
		}
		const cell = toCell(at.x, at.y);
		if (cell.x < 0 || cell.y < 0 || cell.x >= scene.width || cell.y >= scene.height) return;
		const door = scene.doors.find((d) => d.x === cell.x && d.y === cell.y);
		const hasDoor = door && scene.design && wallsOf(scene.design).some((w) => exitBy(w, scene!.doors)?.exit === door.exit);
		click({ x: cell.x, y: cell.y, exit: hasDoor ? undefined : door?.exit });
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
				if (library) drop(library.keep(before ? [wanted, before] : [wanted]));
				for (const f of figuresById.values()) f.view.destroy({ children: true });
				figuresById.clear();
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
				f.to = { x: entity.x, y: entity.y };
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
			library?.close();
			resize.disconnect();
			dark.destroy(true);
			soft.destroy(true);
			// A room without a floor plan closes the scene and the next one opens a new one: nothing is left behind
			app.destroy({ removeView: true, releaseGlobalResources: true }, { children: true });
		}
	};
}
