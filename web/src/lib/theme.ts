export const themes = ['darkblue', 'system', 'daylight', 'dusk', 'contrast'] as const;
export type Theme = (typeof themes)[number];

const key = 'millbrook.theme';

export function savedTheme(): Theme {
	const saved = localStorage.getItem(key) as Theme | null;
	return saved && themes.includes(saved) ? saved : 'darkblue';
}

export const textSizes = ['small', 'normal', 'large', 'larger'] as const;
export type TextSize = (typeof textSizes)[number];

const sizeKey = 'millbrook.textSize';

export function savedTextSize(): TextSize {
	const saved = localStorage.getItem(sizeKey) as TextSize | null;
	return saved && textSizes.includes(saved) ? saved : 'normal';
}

export function applyTextSize(size: TextSize): void {
	localStorage.setItem(sizeKey, size);
	document.documentElement.dataset.textSize = size;
}

/** A theme the player picked: remembered, and set on the page. */
export function chooseTheme(theme: Theme): void {
	localStorage.setItem(key, theme);
	applyTheme(theme);
}

/** Set the theme on the page; "system" leaves it to the device. */
export function applyTheme(theme: Theme): void {
	if (theme === 'system') delete document.documentElement.dataset.theme;
	else document.documentElement.dataset.theme = theme;
}
