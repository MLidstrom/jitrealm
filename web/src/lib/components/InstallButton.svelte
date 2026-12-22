<script lang="ts">
	import { en } from '#lib/i18n/en.ts';
	import { install } from '#lib/install.svelte.ts';
</script>

{#if install.available}
	<button onclick={() => install.run()}>{en.install}</button>
{/if}
