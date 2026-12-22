<script lang="ts">
	import { target } from '#lib/completion.ts';
	import ActionList, { type Action } from '#lib/components/ActionList.svelte';
	import { en } from '#lib/i18n/en.ts';
	import type { GameState, Present } from '#lib/protocol.ts';

	let {
		world,
		send,
		fill
	}: { world: GameState; send: (line: string) => void; fill: (text: string, cursor?: number) => void } = $props();

	function actions(present: Present): Action[] {
		const name = target(present.name);
		const look = { label: en.actions.look, run: () => send(`look ${name}`) };
		if (present.kind === 'thing') return [look, { label: en.actions.get, run: () => send(`get ${name}`) }];
		return [
			look,
			{ label: en.actions.talk, run: () => fill(`tell ${name} `) },
			// The cursor is left where the item's name goes
			{ label: en.actions.give, run: () => fill(`give  to ${name}`, 5) }
		];
	}

	function friendActions(name: string): Action[] {
		return [
			{ label: en.whisper, run: () => fill(`whisper ${name} `) },
			{ label: en.join, run: () => send(`join ${name}`) }
		];
	}

	const social = $derived(world.social);
</script>

<section>
	<h3>{en.inTheRoom}</h3>
	<ul>
		{#each world.room?.present ?? [] as present (present.id)}
			<li><ActionList name={present.name} detail={present.note} actions={actions(present)} /></li>
		{:else}
			<li>{en.nobody}</li>
		{/each}
	</ul>
</section>

{#if social && social.friendsOnline.length > 0}
	<section>
		<h3>{en.friendsOnline}</h3>
		<ul>
			{#each social.friendsOnline as friend (friend.name)}
				<li><ActionList name={friend.name} detail={friend.place ?? undefined} actions={friendActions(friend.name)} /></li>
			{/each}
		</ul>
	</section>
{/if}

{#if social?.party}
	<section>
		<h3>{en.groupMembers}</h3>
		<ul>
			{#each social.party.members as member (member)}
				<li>{member}{#if member === social.party.leader} <small>({en.leader})</small>{/if}</li>
			{/each}
		</ul>
	</section>
{/if}

<section>
	<h3>{en.social}</h3>
	{#if social?.reputation}<p>{en.standing} {social.reputation.title}.</p>{/if}
	<ul class="social">
		{#each [['who', 'who'], ['friends', 'friends'], ['group', 'group'], ['reputation', 'reputation']] as [key, line] (key)}
			<li><button onclick={() => send(line)}>{en.socialCommands[key as keyof typeof en.socialCommands]}</button></li>
		{/each}
	</ul>
</section>

<style>
	section {
		margin-bottom: 1.5rem;
	}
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
