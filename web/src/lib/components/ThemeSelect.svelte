<script lang="ts">
	import { t } from '#lib/i18n/index.ts';
	import { applyTextSize, chooseTheme, savedTextSize, savedTheme, textSizes, themes, type TextSize, type Theme } from '#lib/theme.ts';

	let theme = $state<Theme>(savedTheme());
	let size = $state<TextSize>(savedTextSize());
</script>

<label>
	<span class="sr-only">{t.theme}</span>
	<select bind:value={theme} onchange={() => chooseTheme(theme)}>
		{#each themes as option (option)}
			<option value={option}>{t.themes[option]}</option>
		{/each}
	</select>
</label>
<label>
	<span class="sr-only">{t.textSize}</span>
	<select bind:value={size} onchange={() => applyTextSize(size)}>
		{#each textSizes as option (option)}
			<option value={option}>{t.textSizes[option]}</option>
		{/each}
	</select>
</label>
