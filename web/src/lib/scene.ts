// The scene around the player, kept up to date from scene, scene_update and bubble
import type { Scene, SceneUpdate } from './protocol.ts';

export interface Bubble {
	actorId: string;
	text: string;
	at: number;
}

/** The scene after a change. A change that arrives without a scene is dropped. */
export function applySceneUpdate(scene: Scene | null, update: SceneUpdate): Scene | null {
	if (!scene) return null;

	const gone = new Set(update.left ?? []);
	const changed = new Map((update.changed ?? []).map((e) => [e.id, e]));
	const moved = new Map((update.moved ?? []).map((m) => [m.id, m]));
	const entities = scene.entities
		.filter((e) => !gone.has(e.id))
		.map((e) => {
			const next = changed.get(e.id) ?? e;
			const to = moved.get(e.id);
			return to ? { ...next, x: to.x, y: to.y, facing: to.facing ?? next.facing } : next;
		});

	return {
		...scene,
		sky: update.sky ?? scene.sky,
		ambient: update.ambient ?? scene.ambient,
		weather: update.weather ?? scene.weather,
		entities: [...entities, ...(update.entered ?? [])],
		leaving: update.leaving
	};
}

/** One bubble per speaker, the newest; those older than <code>lifetime</code> milliseconds are gone. */
export function addBubble(bubbles: Bubble[], bubble: Bubble, lifetime = 6000): Bubble[] {
	return [...bubbles.filter((b) => b.actorId !== bubble.actorId && bubble.at - b.at < lifetime), bubble];
}
