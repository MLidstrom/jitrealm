<script lang="ts">
	export interface Action {
		label: string;
		run: () => void;
	}

	let { name, detail, actions }: { name: string; detail?: string; actions: Action[] } = $props();
</script>

<!-- A name that opens to what can be done with it -->
<details>
	<summary>
		<span lang="en">{name}</span>
		{#if detail}<small>{detail}</small>{/if}
	</summary>
	<div>
		{#each actions as action (action.label)}
			<button onclick={action.run}>{action.label}</button>
		{/each}
	</div>
</details>

<style>
	summary {
		display: flex;
		align-items: center;
		gap: 0.5rem;
		min-height: 44px;
		cursor: pointer;
	}
	small {
		color: var(--ink-muted);
	}
	div {
		display: flex;
		flex-wrap: wrap;
		gap: 0.25rem;
		margin-bottom: 0.5rem;
	}
</style>
