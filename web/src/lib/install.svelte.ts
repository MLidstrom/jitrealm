// "Add to home screen": the browser offers it with an event, which is kept until the button is pressed.

interface InstallPrompt extends Event {
	prompt(): Promise<void>;
	userChoice: Promise<{ outcome: 'accepted' | 'dismissed' }>;
}

class Install {
	private event = $state.raw<InstallPrompt | null>(null);

	get available(): boolean {
		return this.event !== null;
	}

	listen(): () => void {
		const offered = (e: Event) => {
			e.preventDefault();
			this.event = e as InstallPrompt;
		};
		const done = () => (this.event = null);
		window.addEventListener('beforeinstallprompt', offered);
		window.addEventListener('appinstalled', done);
		return () => {
			window.removeEventListener('beforeinstallprompt', offered);
			window.removeEventListener('appinstalled', done);
		};
	}

	async run(): Promise<void> {
		const event = this.event;
		if (!event) return;
		this.event = null;
		await event.prompt();
		await event.userChoice;
	}
}

export const install = new Install();
