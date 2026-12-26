<script lang="ts">
	import { onMount } from 'svelte';
	import { t } from '#lib/i18n/index.ts';
	import type { Scene } from '#lib/protocol.ts';
	import type { Click, SceneRenderer, Tune } from '#lib/scene/renderer.ts';
	import type { Bubble } from '#lib/scene.ts';

	let { scene, bubbles = [], tune, click }: { scene: Scene; bubbles?: Bubble[]; tune?: Tune; click: (at: Click) => void } = $props();

	let host: HTMLDivElement;
	let renderer = $state.raw<SceneRenderer | null>(null);
	let failed = $state(false);
	// Speech leaves the scene after a while; it stays in the text
	let now = $state(Date.now());

	onMount(() => {
		let gone = false;
		const clock = setInterval(() => (now = Date.now()), 1000);
		// Pixi is fetched only when a scene is shown
		void import('#lib/scene/renderer.ts')
			.then(({ createScene }) => createScene(host, (at) => click(at)))
			.then((made) => {
				if (gone) made.destroy();
				else renderer = made;
			})
			.catch((error) => {
				console.warn('The scene cannot be drawn', error);
				failed = true;
			});
		return () => {
			gone = true;
			clearInterval(clock);
			renderer?.destroy();
		};
	});

	const speaking = $derived(bubbles.filter((b) => now - b.at < 6000));

	$effect(() => renderer?.show(scene, speaking, tune));
</script>

<!-- Everything the scene offers can also be done with the text and the buttons -->
<div class="scene" bind:this={host} role="img" aria-label={t.sceneOf(scene.room)} data-ready={renderer ? 'true' : undefined}>
	{#if failed}<p>{t.sceneFailed}</p>{/if}
</div>

<style>
	.scene {
		width: 100%;
		height: 100%;
		overflow: hidden;
		background: var(--bg-sunken);
		cursor: pointer;
	}
	p {
		margin: 0;
		padding: 0.5rem 1rem;
	}
</style>
