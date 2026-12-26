<script lang="ts">
	import { t } from '#lib/i18n/index.ts';
	import { settings } from '#lib/settings.svelte.ts';
	import { textSizes, themes, type TextSize, type Theme } from '#lib/theme.ts';

	let { text = true }: { text?: boolean } = $props();
</script>

<label>
	<span class="sr-only">{t.theme}</span>
	<select value={settings.theme} onchange={(e) => settings.setTheme(e.currentTarget.value as Theme)}>
		{#each themes as option (option)}
			<option value={option}>{t.themes[option]}</option>
		{/each}
	</select>
</label>
{#if text}
<label>
	<span class="sr-only">{t.textSize}</span>
	<select value={settings.textSize} onchange={(e) => settings.setTextSize(e.currentTarget.value as TextSize)}>
		{#each textSizes as option (option)}
			<option value={option}>{t.textSizes[option]}</option>
		{/each}
	</select>
</label>
{/if}
