<script lang="ts">
	import { onMount } from 'svelte';
	import { turnKeys, type Turn } from '#lib/controls.ts';
	import { t } from '#lib/i18n/index.ts';
	import type { Scene } from '#lib/protocol.ts';
	import { sceneTargets, type Picked, type Target } from '#lib/scene/pick.ts';
	import type { Click, SceneRenderer, Tune } from '#lib/scene/renderer.ts';
	import type { Bubble } from '#lib/scene.ts';

	let {
		scene,
		bubbles = [],
		tune,
		walk,
		sit,
		turn,
		appearance,
		send,
		fill
	}: {
		scene: Scene;
		bubbles?: Bubble[];
		tune?: Tune;
		walk: (at: Click) => void;
		sit: (x: number, y: number) => void;
		turn: (way: Turn) => void;
		/** Opens the box where one chooses one's looks */
		appearance?: () => void;
		send: (line: string) => void;
		fill: (text: string, cursor?: number) => void;
	} = $props();

	let menu = $state.raw<Click | null>(null);
	let list = $state<HTMLDivElement>();
	let width = $state(0);
	let height = $state(0);
	let menuHeight = $state(0);

	// The keyboard goes through what is in the scene: one tab stop, the arrows move within it
	const describes = $props.id();
	const targets = $derived(sceneTargets(scene));
	const resting = $derived(!!scene.entities.find((e) => e.id === scene.you)?.posture);
	let toolbar = $state<HTMLDivElement>();
	let current = $state('');
	let focused = $state.raw<Target | null>(null);
	/** The button a menu was opened with from the keyboard */
	let opener: HTMLElement | null = null;
	const stop = $derived(targets.some((target) => target.key === current) ? current : targets[0]?.key);
	const label = (target: Picked & { exit?: string }) => {
		const exit = target.through?.exit ?? target.exit;
		return target.ground && target.through ? target.through.exit : exit ? t.sceneDoor(exit) : target.name || (scene.outdoors ? t.ground : t.floor);
	};

	function arrows(e: KeyboardEvent, within: HTMLElement) {
		const buttons = [...within.querySelectorAll('button')];
		const at = buttons.indexOf(e.target as HTMLButtonElement);
		const to = { ArrowRight: at + 1, ArrowDown: at + 1, ArrowLeft: at - 1, ArrowUp: at - 1, Home: 0, End: buttons.length - 1 }[e.key];
		if (to === undefined) return;
		e.preventDefault();
		buttons[(to + buttons.length) % buttons.length]?.focus();
	}

	function open(target: Target, button: HTMLElement) {
		if (target.exit) {
			walk({ x: target.x, y: target.y, exit: target.exit });
			return;
		}
		opener = button;
		const point = renderer?.mark(target) ?? { left: 0, top: 0 };
		menu = { x: target.x, y: target.y, on: { ...target, ...point } };
	}

	function menuKey(e: KeyboardEvent) {
		if (e.key === 'Escape') opener?.focus();
		if (e.key === 'Escape' || e.key === 'Tab') menu = null;
		else arrows(e, list!);
	}

	function clicked(at: Click) {
		opener = null;
		menu = at;
	}

	function choose(run: (at: Click) => void) {
		const at = menu!;
		menu = null;
		// Back to the list; a command that is to be finished takes the focus on from there
		opener?.focus();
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
	// Until the pictures of the room have come, it stands in plain shapes
	let loading = $state(true);
	// Speech leaves the scene after a while; it stays in the text
	let now = $state(Date.now());

	onMount(() => {
		let gone = false;
		const clock = setInterval(() => (now = Date.now()), 1000);
		// Pixi is fetched only when a scene is shown
		void import('#lib/scene/renderer.ts')
			.then(({ createScene }) => createScene(host, clicked, (busy) => (loading = busy)))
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
	$effect(() => {
		if (!menu) renderer?.mark(focused);
	});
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
	<div class="scene" bind:this={host} role="img" aria-label={t.sceneOf(scene.room)} aria-describedby={describes} data-ready={renderer && !loading ? 'true' : undefined}>
		{#if failed}<p>{t.sceneFailed}</p>{/if}
	</div>
	<p class="description" id={describes}>{t.sceneHolds(targets.map(label).join(', '))}</p>

	<!-- Out of sight until the keyboard comes to it -->
	<div class="targets" role="toolbar" tabindex="-1" aria-label={t.sceneThings} bind:this={toolbar} onkeydown={(e) => arrows(e, toolbar!)}>
		{#each targets as target (target.key)}
			<button
				tabindex={target.key === stop ? 0 : -1}
				onfocus={() => {
					current = target.key;
					focused = target;
				}}
				onblur={() => (focused = null)}
				onclick={(e) => open(target, e.currentTarget)}>{label(target)}</button
			>
		{/each}
	</div>

	{#if menu?.on}
		<!-- Kept inside the view, whichever corner was clicked -->
		<div
			class="menu"
			role="menu"
			tabindex="-1"
			onkeydown={menuKey}
			aria-label={label(menu.on)}
			bind:this={list}
			bind:offsetHeight={menuHeight}
			style:left="{Math.max(0, Math.min(menu.on.left, width - 160))}px"
			style:top="{Math.max(0, Math.min(menu.on.top, height - menuHeight))}px"
		>
			<p>{label(menu.on)}</p>
			{#if menu.on.target === 'me'}
				<!-- The menu stays, so that one can go on turning -->
				<div class="turns" role="group">
					{#each Object.entries(turnKeys) as [key, way] (key)}
						<button role="menuitem" aria-label={t.turn[way]} aria-keyshortcuts={key.toUpperCase()} title={`${t.turn[way]} (${key.toUpperCase()})`} onclick={() => turn(way)}>
							<span aria-hidden="true">{way === 'left' ? '↺' : '↻'}</span>
						</button>
					{/each}
				</div>
			{/if}
			{#if menu.on.target}
				<button role="menuitem" onclick={() => choose((at) => send(`look at ${at.on!.target}`))}>{t.examine}</button>
			{/if}
			{#if menu.on.through}
				<button role="menuitem" onclick={() => choose((at) => walk(at.on!.through!))}>{t.goThrough}</button>
			{/if}
			{#if menu.on.seat}
				<!-- The list has one chair for all of them: the nearest that is free is taken -->
				<button role="menuitem" onclick={() => choose((at) => (opener ? send(`sit on ${at.on!.target}`) : sit(at.x, at.y)))}>{t.sitDown}</button>
			{/if}
			{#if menu.on.target === 'me'}
				<button role="menuitem" onclick={() => choose(() => send(resting ? 'stand' : 'sit'))}>{resting ? t.standUp : t.sitHere}</button>
			{/if}
			{#if menu.on.target === 'me' && appearance}
				<button role="menuitem" onclick={() => choose(() => appearance())}>{t.appearance.change}</button>
			{/if}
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
			{#if menu.on.ground}
				<button role="menuitem" onclick={() => choose((at) => sit(at.x, at.y))}>{t.sitDown}</button>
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
	.description {
		position: absolute;
		width: 1px;
		height: 1px;
		overflow: hidden;
		clip-path: inset(50%);
		white-space: nowrap;
	}
	.targets {
		position: absolute;
		inset: auto 0 0 0;
		z-index: 1;
		display: flex;
		gap: 0.25rem;
		overflow-x: auto;
		padding: 0.25rem;
		background: var(--bg-raised);
		opacity: 0;
		pointer-events: none;
	}
	.targets:focus-within {
		opacity: 1;
		pointer-events: auto;
	}
	.targets button {
		flex: none;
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
	.turns {
		display: grid;
		grid-template-columns: 1fr 1fr;
		gap: 0.25rem;
	}
	.menu .turns button {
		text-align: center;
	}
</style>
