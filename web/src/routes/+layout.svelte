<script lang="ts">
	import '../app.css';
	import { onMount } from 'svelte';
	import { install } from '#lib/install.svelte.ts';
	import { applyTextSize, applyTheme, savedTextSize, savedTheme } from '#lib/theme.ts';

	let { children } = $props();

	applyTheme(savedTheme());
	applyTextSize(savedTextSize());

	onMount(() => install.listen());
</script>

{@render children()}
