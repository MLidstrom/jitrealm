// Choices of the player that live in this browser only.

const key = 'millbrook.timestamps';

class Settings {
	/** Show the time next to the text, once a minute. */
	timestamps = $state(false);

	load(): void {
		this.timestamps = localStorage.getItem(key) === '1';
	}

	setTimestamps(on: boolean): void {
		this.timestamps = on;
		localStorage.setItem(key, on ? '1' : '0');
	}
}

export const settings = new Settings();
