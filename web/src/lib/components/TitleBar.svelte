<script lang="ts">
	import { t } from '#lib/i18n/index.ts';

	let { place }: { place: string } = $props();
</script>

<div class="title">
	<strong>{t.name}</strong>
	<span lang="en">{place}</span>
</div>

<style>
	.title {
		display: flex;
		align-items: center;
		gap: 0.75rem;
		padding: 0.25rem 1rem;
		padding-top: max(0.25rem, env(safe-area-inset-top));
		border-bottom: 1px solid var(--line);
	}
	strong {
		font-family: var(--font-display);
	}
	span {
		flex: 1;
		min-width: 0;
		/* Keeps its line before the first room is known, so that nothing moves when it arrives */
		min-height: 1.5em;
		overflow: hidden;
		white-space: nowrap;
		text-overflow: ellipsis;
		color: var(--ink-muted);
	}
</style>
