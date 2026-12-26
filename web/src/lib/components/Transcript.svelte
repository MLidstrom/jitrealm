<script lang="ts">
	import { tick } from 'svelte';
	import type { Span } from '#lib/ansi.ts';
	import { t } from '#lib/i18n/index.ts';
	import { settings } from '#lib/settings.svelte.ts';
	import type { Entry } from '#lib/transcript.ts';

	let { entries, pending = [] }: { entries: Entry[]; pending?: Span[] } = $props();

	// The page holds the latest lines only; a long visit must not grow without end
	const shown = $derived(entries.slice(-400));

	const clock = new Intl.DateTimeFormat([], { hour: '2-digit', minute: '2-digit' });

	// The time is written when the minute changes, not on every line
	const times = $derived.by(() => {
		const labels = new Map<number, string>();
		let last = '';
		for (const entry of shown) {
			if (entry.kind === 'postmark') continue;
			const label = clock.format(entry.at);
			if (label !== last) labels.set(entry.id, label);
			last = label;
		}
		return labels;
	});

	let box: HTMLDivElement;
	let atBottom = true;
	let unread = $state(false);

	function scrolled() {
		atBottom = box.scrollHeight - box.scrollTop - box.clientHeight < 40;
		if (atBottom) unread = false;
	}

	export function toBottom() {
		box.scrollTop = box.scrollHeight;
		atBottom = true;
		unread = false;
	}

	// Follow the text, unless the player has scrolled up to read
	$effect(() => {
		if (shown.length === 0 && pending.length === 0) return;
		void tick().then(() => {
			if (atBottom) toBottom();
			else unread = true;
		});
	});
</script>

<div class="wrap">
	<!-- A scrolling region must be reachable with the keyboard, so that the text can be read without a mouse -->
	<!-- svelte-ignore a11y_no_noninteractive_tabindex -->
	<div class="log" bind:this={box} onscroll={scrolled} role="log" aria-live="polite" aria-relevant="additions" aria-label={t.gameText} tabindex="0">
		<div lang="en">
		{#each shown as entry (entry.id)}
			{#if entry.kind === 'postmark'}
				<div class="postmark">
					<h2>{entry.room}</h2>
					{#if entry.sky}<p>{entry.sky}</p>{/if}
				</div>
			{:else if entry.kind === 'echo'}
				<div class="line echo">{#if settings.timestamps && times.has(entry.id)}<time class="at">{times.get(entry.id)}</time>{/if}&gt; {entry.text}</div>
			{:else}
				<div class="line">{#if settings.timestamps && times.has(entry.id)}<time class="at">{times.get(entry.id)}</time>{/if}{#each entry.spans as span, i (i)}<span class={span.classes}>{span.text}</span>{:else}&nbsp;{/each}</div>
			{/if}
		{:else}
			<p class="empty" lang="sv">{t.emptyTranscript}</p>
		{/each}
		{#if pending.length}
			<div class="line">{#each pending as span, i (i)}<span class={span.classes}>{span.text}</span>{/each}</div>
		{/if}
		</div>
	</div>
	{#if unread}
		<button class="unread" onclick={toBottom}>{t.newMessages}</button>
	{/if}
</div>

<style>
	.wrap {
		position: relative;
		flex: 1;
		min-height: 0;
		display: flex;
	}
	.log {
		flex: 1;
		overflow-y: auto;
		padding: 1rem;
		font-family: var(--font-game);
		font-size: 0.9375rem;
		line-height: 1.6;
	}
	.line {
		white-space: pre-wrap;
		overflow-wrap: anywhere;
		max-width: 72ch;
		margin-inline: auto;
	}
	.at {
		margin-right: 0.75rem;
		color: var(--ink-faint);
		font-size: 0.8125rem;
	}
	.echo,
	.empty {
		color: var(--ink-faint);
	}
	.empty {
		text-align: center;
	}
	.postmark {
		max-width: 72ch;
		margin: 1rem auto 0.5rem;
		border: 2px solid var(--accent);
		border-radius: 4px;
		padding: 0.5rem 0.75rem;
		background: var(--bg-raised);
	}
	.postmark h2 {
		font-size: 1.3rem;
		font-weight: 600;
	}
	.postmark p {
		margin: 0.25rem 0 0;
		color: var(--time);
		font-family: var(--font-ui);
		font-size: 0.875rem;
	}
	.unread {
		position: absolute;
		bottom: 0.5rem;
		left: 50%;
		transform: translateX(-50%);
	}
</style>
