<script lang="ts">
	import { onMount } from 'svelte';
	import { t } from '#lib/i18n/index.ts';
	import type { Scene } from '#lib/protocol.ts';
	import type { Click, SceneRenderer, Tune } from '#lib/scene/renderer.ts';
	import type { Bubble } from '#lib/scene.ts';

	let {
		scene,
		bubbles = [],
		tune,
		walk,
		send,
		fill
	}: {
		scene: Scene;
		bubbles?: Bubble[];
		tune?: Tune;
		walk: (at: Click) => void;
		send: (line: string) => void;
		fill: (text: string, cursor?: number) => void;
	} = $props();

	let menu = $state.raw<Click | null>(null);
	let list = $state<HTMLDivElement>();
	let width = $state(0);
	let height = $state(0);
	let menuHeight = $state(0);

	function clicked(at: Click) {
		if (at.on) menu = at;
		else {
			menu = null;
			walk(at);
		}
	}

	function choose(run: (at: Click) => void) {
		const at = menu!;
		menu = null;
		run(at);
	}

	// A menu belongs to the room it was opened in
	const room = $derived(scene.room);
	$effect(() => {
		void room;
		menu = null;
	});

	$effect(() => {
		if (menu) list?.querySelector('button')?.focus();
	});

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
			.then(({ createScene }) => createScene(host, clicked))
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

<svelte:window
	onpointerdown={(e) => {
		if (menu && !list?.contains(e.target as Node)) menu = null;
	}}
	onkeydown={(e) => {
		if (e.key === 'Escape') menu = null;
	}}
/>

<div class="frame" bind:clientWidth={width} bind:clientHeight={height}>
	<!-- Everything the scene offers can also be done with the text and the buttons -->
	<div class="scene" bind:this={host} role="img" aria-label={t.sceneOf(scene.room)} data-ready={renderer ? 'true' : undefined}>
		{#if failed}<p>{t.sceneFailed}</p>{/if}
	</div>

	{#if menu?.on}
		<!-- Kept inside the view, whichever corner was clicked -->
		<div
			class="menu"
			role="menu"
			aria-label={menu.on.name}
			bind:this={list}
			bind:offsetHeight={menuHeight}
			style:left="{Math.max(0, Math.min(menu.on.left, width - 160))}px"
			style:top="{Math.max(0, Math.min(menu.on.top, height - menuHeight))}px"
		>
			<p lang="en">{menu.on.name}</p>
			<button role="menuitem" onclick={() => choose((at) => send(`look at ${at.on!.target}`))}>{t.examine}</button>
			{#if menu.on.person}
				<button role="menuitem" onclick={() => choose((at) => fill(`tell ${at.on!.target} `))}>{t.actions.talk}</button>
				<!-- The cursor is left where the item's name goes -->
				<button role="menuitem" onclick={() => choose((at) => fill(`give  to ${at.on!.target}`, 5))}>{t.actions.give}</button>
			{/if}
			{#if menu.on.attackable}
				<button role="menuitem" onclick={() => choose((at) => send(`kill ${at.on!.target}`))}>{t.actions.attack}</button>
			{/if}
			{#if menu.on.reachable}
				<button role="menuitem" onclick={() => choose((at) => walk({ x: at.x, y: at.y }))}>{t.walkHere}</button>
			{/if}
		</div>
	{/if}
</div>

<style>
	.frame {
		position: relative;
		width: 100%;
		height: 100%;
	}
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
	.menu {
		position: absolute;
		z-index: 2;
		display: grid;
		gap: 0.25rem;
		width: 10rem;
		padding: 0.25rem;
		border: 1px solid var(--line-strong);
		border-radius: 6px;
		background: var(--bg-raised);
	}
	.menu p {
		padding: 0.125rem 0.5rem;
		color: var(--ink-muted);
	}
	.menu button {
		text-align: left;
	}
</style>
