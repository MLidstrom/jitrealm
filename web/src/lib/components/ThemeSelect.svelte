<script lang="ts">
	import { en } from '#lib/i18n/en.ts';
	import { applyTextSize, applyTheme, savedTextSize, savedTheme, textSizes, themes, type TextSize, type Theme } from '#lib/theme.ts';

	let theme = $state<Theme>(savedTheme());
	let size = $state<TextSize>(savedTextSize());
</script>

<label>
	<span class="sr-only">{en.theme}</span>
	<select bind:value={theme} onchange={() => applyTheme(theme)}>
		{#each themes as option (option)}
			<option value={option}>{en.themes[option]}</option>
		{/each}
	</select>
</label>
<label>
	<span class="sr-only">{en.textSize}</span>
	<select bind:value={size} onchange={() => applyTextSize(size)}>
		{#each textSizes as option (option)}
			<option value={option}>{en.textSizes[option]}</option>
		{/each}
	</select>
</label>
