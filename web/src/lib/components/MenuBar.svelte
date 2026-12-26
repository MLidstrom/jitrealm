<script lang="ts">
	import { tick } from 'svelte';
	import { menuMove } from '#lib/controls.ts';
	import { t } from '#lib/i18n/index.ts';
	import type { Menu, MenuItem } from '#lib/menu.ts';

	let { menus }: { menus: Menu[] } = $props();

	/** The open menu, or -1. */
	let open = $state(-1);
	/** The one button of the bar that Tab reaches; the arrows move among them. */
	let current = $state(0);
	let bar: HTMLUListElement;

	const tops = () => [...bar.querySelectorAll<HTMLButtonElement>('.top')];
	const entries = () => [...bar.querySelectorAll<HTMLButtonElement>('[role="menu"] button:not(:disabled)')];
	const reached = $derived(Math.min(current, menus.length - 1));

	async function show(index: number, at: 'first' | 'last' | 'none' = 'first') {
		open = index;
		current = index;
		await tick();
		if (at === 'none') tops()[index].focus();
		else entries().at(at === 'first' ? 0 : -1)?.focus();
	}

	function close() {
		open = -1;
	}

	// Focus goes back to the bar first, so that a dialog the choice opens returns it there
	function choose(item: MenuItem) {
		const from = tops()[open];
		close();
		from.focus();
		item.run();
	}

	function onTop(event: KeyboardEvent, index: number) {
		if (event.key === 'ArrowDown' || event.key === 'Enter' || event.key === ' ') void show(index);
		else if (event.key === 'ArrowUp') void show(index, 'last');
		else {
			const next = menuMove(event.key, index, menus.length, true);
			if (next === null) return;
			current = next;
			if (open >= 0) void show(next, 'none');
			else tops()[next].focus();
		}
		event.preventDefault();
	}

	function onEntry(event: KeyboardEvent) {
		const all = entries();
		const next = menuMove(event.key, all.indexOf(event.currentTarget as HTMLButtonElement), all.length, false);
		if (next !== null) all[next].focus();
		else if (event.key === 'ArrowLeft' || event.key === 'ArrowRight') {
			const to = menuMove(event.key, open, menus.length, true);
			if (to === null || to === open) return;
			void show(to);
		} else return;
		event.preventDefault();
	}

	function onKey(event: KeyboardEvent) {
		if (event.key !== 'Escape' || open < 0) return;
		event.stopPropagation();
		tops()[open].focus();
		close();
	}

	function outside(event: Event) {
		if (open >= 0 && !bar.contains(event.target as Node)) close();
	}
</script>

<svelte:window onpointerdown={outside} onfocusin={outside} />

<!-- The keys are handled by the buttons; here Escape is caught for all of them -->
<!-- svelte-ignore a11y_no_noninteractive_element_interactions -->
<ul class="bar" role="menubar" aria-label={t.menu.bar} bind:this={bar} onkeydown={onKey}>
	{#each menus as menu, index (menu.label)}
		<li role="none">
			<button
				class="top"
				role="menuitem"
				aria-haspopup="menu"
				aria-expanded={open === index}
				tabindex={reached === index ? 0 : -1}
				onclick={() => (open === index ? close() : void show(index))}
				onpointerenter={(e) => open >= 0 && e.pointerType === 'mouse' && void show(index, 'none')}
				onkeydown={(e) => onTop(e, index)}
			>
				{menu.label}
			</button>
			{#if open === index}
				<div class="menu" role="menu" aria-label={menu.label}>
					{#each menu.groups as group, g (group.label ?? g)}
						{#if g > 0}<div class="line" role="separator"></div>{/if}
						<div role="group" aria-label={group.label}>
							{#if group.label}<span class="name" aria-hidden="true">{group.label}</span>{/if}
							{#each group.items as item (item.label)}
								<button
									role={item.radio ? 'menuitemradio' : item.toggle ? 'menuitemcheckbox' : 'menuitem'}
									aria-checked={item.radio || item.toggle ? !!item.checked : undefined}
									aria-keyshortcuts={item.keys}
									tabindex="-1"
									disabled={item.disabled}
									onclick={() => choose(item)}
									onkeydown={onEntry}
								>
									<span class="mark" aria-hidden="true">{item.checked ? '•' : ''}</span>
									<span>{item.label}</span>
									{#if item.keys}<kbd aria-hidden="true">{item.keys.replace('Control', 'Ctrl')}</kbd>{/if}
								</button>
							{/each}
						</div>
					{/each}
				</div>
			{/if}
		</li>
	{/each}
</ul>

<style>
	.bar {
		display: flex;
		list-style: none;
		margin: 0;
		padding: 0;
	}
	li {
		position: relative;
	}
	.top {
		border-color: transparent;
		background: transparent;
	}
	.top[aria-expanded='true'],
	.top:hover {
		border-color: var(--line-strong);
	}
	.menu {
		position: absolute;
		top: 100%;
		left: 0;
		z-index: 2;
		min-width: 15rem;
		max-height: 75dvh;
		overflow-y: auto;
		padding: 0.25rem;
		background: var(--bg-raised);
		border: 1px solid var(--line-strong);
		border-radius: 4px;
	}
	.menu button {
		display: flex;
		align-items: center;
		gap: 0.5rem;
		width: 100%;
		border-color: transparent;
		background: transparent;
		text-align: left;
	}
	.menu button:hover:enabled,
	.menu button:focus-visible {
		background: var(--bg-sunken);
	}
	.mark {
		width: 1rem;
	}
	kbd {
		margin-left: auto;
		font-family: var(--font-game);
		color: var(--ink-muted);
	}
	.line {
		margin: 0.25rem 0;
		border-top: 1px solid var(--line);
	}
	.name {
		display: block;
		padding: 0.25rem 0.5rem;
		color: var(--ink-muted);
		font-size: 0.875rem;
	}
</style>
