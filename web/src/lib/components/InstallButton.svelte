<script lang="ts">
	import { t } from '#lib/i18n/index.ts';
	import { install } from '#lib/install.svelte.ts';
</script>

{#if install.available}
	<button onclick={() => install.run()}>{t.install}</button>
{/if}
