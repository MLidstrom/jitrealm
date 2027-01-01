<script lang="ts">
	import { tick } from 'svelte';
	import { choose, coloursTaken, dye, readLook, writeLook, type Chosen } from '#lib/appearance.ts';
	import { t } from '#lib/i18n/index.ts';
	import type { AppearanceChoices, AppearancePart } from '#lib/protocol.ts';
	import type { Book } from '#lib/scene/figures.ts';

	let { disabled, save, skip }: { disabled: boolean; save: (look: string) => void; skip: () => void } = $props();

	let dialog: HTMLDialogElement;
	let canvas = $state<HTMLCanvasElement>();
	let choices = $state.raw<AppearanceChoices | null>(null);
	let chosen = $state.raw<Chosen>({});
	let book = $state.raw<Book | null>(null);
	let failed = $state(false);
	let saved = false;

	const look = $derived(choices ? writeLook(chosen, choices.parts) : '');
	const words = (part: string, option: string) => t.appearance.options[part]?.[option] ?? option.replaceAll('_', ' ');
	const colourWords = (colour: string) => t.appearance.colours[colour] ?? colour.replaceAll('_', ' ');

	export function show(to: AppearanceChoices): void {
		// After a lost connection the server asks again; what is being chosen stays
		if (dialog.open) return;
		choices = to;
		chosen = readLook(to.look);
		saved = false;
		failed = false;
		void tick().then(() => {
			dialog.showModal();
			// Or the part that scrolls would get the focus
			dialog.querySelector<HTMLInputElement>('input:checked')?.focus();
		});
	}

	// Escape and a click outside come here too
	function closed(): void {
		if (!saved && choices?.first) skip();
		choices = null;
	}

	function done(): void {
		saved = true;
		save(look);
		dialog.close();
	}

	// The same composition as in the scene. While one picture is made only the last choice waits for its turn
	const kit = async () => {
		const figures = await import('#lib/scene/figures.ts');
		return { make: figures.figureMaker(), portrait: figures.portrait, book: await figures.readBook() };
	};
	let ready: ReturnType<typeof kit> | undefined;
	let busy = false;

	async function draw(): Promise<void> {
		if (busy) return;
		busy = true;
		let drawn = '';
		try {
			while (look && look !== drawn) {
				drawn = look;
				const { make, portrait, book: list } = await (ready ??= kit());
				book = list;
				const person = await make(drawn);
				const { w, h } = list.frame;
				const c = canvas?.getContext('2d');
				if (canvas && c) {
					canvas.width = w * 2;
					canvas.height = h;
					const [x, y] = list.bodies[drawn.split(';')[0]].origin.front[0];
					portrait(c, person, 'front', x, y);
					portrait(c, person, 'back', w + x, y);
				}
				person.image.close();
				failed = false;
			}
		} catch (error) {
			console.warn('The figure cannot be shown', error);
			ready = undefined;
			failed = true;
		} finally {
			busy = false;
		}
	}

	$effect(() => {
		if (look) void draw();
	});

	const dyesOf = (key: string): Record<string, string[]> | undefined => book?.dyes[key === 'skin' ? 'skin' : key === 'hair' ? 'hair' : 'cloth'];
</script>

{#snippet swatches(key: string, label: string, heading: string, name: string, colours: string[], at: string, pick: (colour: string) => void, word: (colour: string) => string)}
	<div class="colours" role="radiogroup" aria-label={label}>
		<span class="now" aria-hidden="true">{heading}{word(at)}</span>
		{#each colours as colour (colour)}
			<label class="swatch" title={word(colour)}>
				<input class="sr-only" type="radio" {name} checked={at === colour} onchange={() => pick(colour)} />
				<!-- The middle tone of the paint itself, so that it is the same as on the figure -->
				<span class="dot" style:background-color={dyesOf(key)?.[colour]?.[1]}></span>
				<span class="sr-only">{word(colour)}</span>
			</label>
		{/each}
	</div>
{/snippet}

{#snippet group(part: AppearancePart, label: string, [option, ...colours]: string[])}
	<fieldset>
		<legend>{label}</legend>
		{#if part.key === 'skin'}
			{@render swatches('skin', label, '', 'look-skin', part.options.map((o) => o.name), option, (name) => (chosen = choose(chosen, part, name)), (name) => words('skin', name))}
		{:else if part.options.length > 1}
			<div class="options">
				{#each part.options as { name } (name)}
					<label class="option">
						<input class="sr-only" type="radio" name="look-{part.key}" checked={option === name} onchange={() => (chosen = choose(chosen, part, name))} />
						<span>{words(part.key, name)}</span>
					</label>
				{/each}
			</div>
		{/if}
		{#each { length: coloursTaken(part, option) }, i}
			{@render swatches(
				part.key,
				i ? t.appearance.secondColourOf(label) : t.appearance.colourOf(label),
				`${i ? t.appearance.secondColour : t.appearance.colour}: `,
				`look-${part.key}-${i}`,
				part.colours,
				colours[i],
				(colour) => (chosen = dye(chosen, part.key, i, colour)),
				colourWords
			)}
		{/each}
	</fieldset>
{/snippet}

<dialog bind:this={dialog} aria-labelledby="appearance-title" onclose={closed} onclick={(e) => e.target === dialog && dialog.close()}>
	{#if choices}
		<div class="box">
			<h2 id="appearance-title">{t.appearance.title}</h2>
			<div class="preview">
				<div class={{ failed }} role="img" aria-label={t.appearance.preview}><canvas bind:this={canvas} width="256" height="240"></canvas></div>
				{#if failed}<p>{t.appearance.noPreview}</p>{/if}
			</div>
			<div class="choices">
				{#if choices.first}<p>{t.appearance.first}</p>{/if}
				{#each choices.parts as part (part.key)}
					{@render group(part, t.appearance.parts[part.key] ?? part.key, chosen[part.key])}
				{/each}
				<p class="hint">{t.appearance.hats}</p>
			</div>
			<div class="buttons">
				<button onclick={() => dialog.close()}>{choices.first ? t.appearance.skip : t.appearance.cancel}</button>
				<button class="primary" {disabled} onclick={done}>{t.appearance.save}</button>
			</div>
		</div>
	{/if}
</dialog>

<style>
	dialog {
		width: min(44rem, 96vw);
		max-width: none;
		max-height: 94dvh;
		padding: 0;
		border: 1px solid var(--line);
		background: var(--bg-raised);
		color: var(--ink);
	}
	dialog::backdrop {
		background: var(--scrim);
	}
	/* The figure and the buttons stay in sight while the choices scroll */
	.box {
		display: grid;
		grid-template: auto minmax(0, 1fr) auto / 16rem minmax(0, 1fr);
		grid-template-areas: 'title title' 'preview choices' 'buttons buttons';
		max-height: calc(94dvh - 2px);
	}
	h2 {
		grid-area: title;
		padding: 0.75rem 1rem 0.5rem;
		font-size: 1.1rem;
	}
	.preview {
		grid-area: preview;
		display: grid;
		place-items: center;
		background: var(--bg-sunken);
		border-top: 1px solid var(--line);
	}
	canvas {
		display: block;
		max-width: 100%;
		max-height: 60dvh;
	}
	.failed {
		display: none;
	}
	.choices {
		grid-area: choices;
		position: relative;
		overflow-y: auto;
		padding: 0.5rem 1rem;
		border-top: 1px solid var(--line);
	}
	p {
		margin: 0 0 0.5rem;
	}
	.hint {
		color: var(--ink-muted);
	}
	fieldset {
		margin: 0 0 0.75rem;
		padding: 0;
		border: 0;
		min-width: 0;
	}
	legend {
		padding: 0;
		font-weight: 600;
	}
	.options,
	.colours {
		display: flex;
		flex-wrap: wrap;
		align-items: center;
		gap: 0.25rem;
	}
	.option,
	.swatch {
		position: relative;
		cursor: pointer;
	}
	.option > span:last-child {
		display: flex;
		align-items: center;
		min-height: 44px;
		padding: 0 0.75rem;
		border: 1px solid var(--line-strong);
		border-radius: 4px;
	}
	.option input:checked + span {
		background: var(--accent);
		border-color: var(--accent);
		color: var(--on-accent);
	}
	.swatch {
		display: grid;
		place-items: center;
		width: 44px;
		height: 44px;
	}
	.dot {
		width: 32px;
		height: 32px;
		border: 1px solid var(--line-strong);
		border-radius: 50%;
	}
	.swatch input:checked + .dot {
		outline: 3px solid var(--accent);
		outline-offset: 2px;
	}
	.option input:focus-visible + span,
	.swatch input:focus-visible + .dot {
		outline: 3px solid var(--focus);
		outline-offset: 3px;
	}
	.now {
		flex-basis: 100%;
		color: var(--ink-muted);
	}
	.buttons {
		grid-area: buttons;
		display: flex;
		justify-content: flex-end;
		gap: 0.5rem;
		padding: 0.5rem 1rem;
		border-top: 1px solid var(--line);
	}
	@media (max-width: 699px) {
		.box {
			grid-template: auto auto minmax(0, 1fr) auto / minmax(0, 1fr);
			grid-template-areas: 'title' 'preview' 'choices' 'buttons';
		}
		canvas {
			height: min(11rem, 26dvh);
		}
	}
</style>
