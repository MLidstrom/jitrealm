// Choices of the player that live in this browser only.

import { applyTextSize, chooseTheme, savedTextSize, savedTheme, type TextSize, type Theme } from './theme.ts';

const key = 'millbrook.timestamps';

class Settings {
	/** Show the time next to the text, once a minute. */
	timestamps = $state(false);
	theme = $state<Theme>(savedTheme());
	textSize = $state<TextSize>(savedTextSize());

	setTheme(theme: Theme): void {
		this.theme = theme;
		chooseTheme(theme);
	}

	setTextSize(size: TextSize): void {
		this.textSize = size;
		applyTextSize(size);
	}

	load(): void {
		this.timestamps = localStorage.getItem(key) === '1';
	}

	setTimestamps(on: boolean): void {
		this.timestamps = on;
		localStorage.setItem(key, on ? '1' : '0');
	}
}

export const settings = new Settings();
