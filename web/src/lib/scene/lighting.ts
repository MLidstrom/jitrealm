// How dark a room is and how a flame moves. The drawing is in renderer.ts.

/** The strength of a light at time <code>t</code> in seconds. An amplitude of 0.05 gives about 5 % either way. */
export function flicker(t: number, phase: number, amplitude: number): number {
	const wave = 0.025 * Math.sin(7 * t + phase) + 0.015 * Math.sin(17 * t + 2 * phase) + 0.008 * Math.sin(31 * t + 3 * phase);
	return 1 + wave * (amplitude / 0.05);
}

/** The strength of a light from its flame (0) to where it ends (1): it thins out slowly, and has no edge. */
export const falloff = (far: number) => (1 - far) ** 2 * (1 + 2 * far);

/** A phase of its own for each light, so that no two move together. */
export const phaseOf = (index: number) => index * 2.399;

/** How much of the dark lies over the scene, 0 to 1. Indoors it is dim at any hour; outdoors it follows the sky. */
export function darkness(outdoors: boolean, ambient: number): number {
	const night = Math.max(0, Math.min(1, 1 - ambient));
	return outdoors ? night * 0.85 : 0.55 + night * 0.25;
}

/** How many lights burn at once: each one is drawn again in every frame. */
export const mostLights = 8;

/** The indices of the lights that burn: those nearest to the one who looks. */
export function burning(lights: { x: number; y: number }[], from: { x: number; y: number }, most = mostLights): Set<number> {
	const far = (i: number) => Math.hypot(lights[i].x - from.x, lights[i].y - from.y);
	return new Set([...lights.keys()].sort((a, b) => far(a) - far(b)).slice(0, most));
}

/** Pixels per point of the canvas: never more than two, and one on a device with very little to work with. */
export function sceneResolution(ratio: number, cores?: number, gigabytes?: number): number {
	const weak = (cores !== undefined && cores <= 2) || (gigabytes !== undefined && gigabytes <= 2);
	return weak ? 1 : Math.min(ratio, 2);
}
