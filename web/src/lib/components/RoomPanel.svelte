<script lang="ts">
	import { target } from '#lib/completion.ts';
	import ActionList, { type Action } from '#lib/components/ActionList.svelte';
	import { t } from '#lib/i18n/index.ts';
	import type { GameState, Present } from '#lib/protocol.ts';

	let {
		world,
		send,
		fill
	}: { world: GameState; send: (line: string) => void; fill: (text: string, cursor?: number) => void } = $props();

	function actions(present: Present): Action[] {
		const name = target(present.name);
		const look = { label: t.actions.look, run: () => send(`look ${name}`) };
		if (present.kind === 'thing') return [look, { label: t.actions.get, run: () => send(`get ${name}`) }];
		return [
			look,
			{ label: t.actions.talk, run: () => fill(`tell ${name} `) },
			// The cursor is left where the item's name goes
			{ label: t.actions.give, run: () => fill(`give  to ${name}`, 5) }
		];
	}

	function friendActions(name: string): Action[] {
		return [
			{ label: t.whisper, run: () => fill(`whisper ${name} `) },
			{ label: t.join, run: () => send(`join ${name}`) }
		];
	}

	const social = $derived(world.social);
</script>

<section class="panel">
	<h3>{t.inTheRoom}</h3>
	<ul>
		{#each world.room?.present ?? [] as present (present.id)}
			<li><ActionList name={present.name} detail={present.note} actions={actions(present)} /></li>
		{:else}
			<li>{t.nobody}</li>
		{/each}
	</ul>
</section>

{#if social && social.friendsOnline.length > 0}
	<section class="panel">
		<h3>{t.friendsOnline}</h3>
		<ul>
			{#each social.friendsOnline as friend (friend.name)}
				<li><ActionList name={friend.name} detail={friend.place ?? undefined} actions={friendActions(friend.name)} /></li>
			{/each}
		</ul>
	</section>
{/if}

{#if social?.party}
	<section class="panel">
		<h3>{t.groupMembers}</h3>
		<ul>
			{#each social.party.members as member (member)}
				<li><span lang="en">{member}</span>{#if member === social.party.leader} <small>({t.leader})</small>{/if}</li>
			{/each}
		</ul>
	</section>
{/if}

<section class="panel">
	<h3>{t.social}</h3>
	<ul class="social">
		{#each [['who', 'who'], ['friends', 'friends'], ['group', 'group'], ['reputation', 'reputation']] as [key, line] (key)}
			<li><button onclick={() => send(line)}>{t.socialCommands[key as keyof typeof t.socialCommands]}</button></li>
		{/each}
	</ul>
</section>

<style>
	.social {
		display: flex;
		flex-wrap: wrap;
		gap: 0.5rem;
	}
	ul {
		list-style: none;
		margin: 0.5rem 0;
		padding: 0;
	}
</style>
