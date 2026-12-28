// Sprite maps: many materials in one picture, with a list of where each piece is (the spritesheet
// format that PixiJS reads).

const SIZES = { floor: [128, 128], wall: [128, 256], cover: [128, 256] };
const PADDING = 2; // repeated edge around a piece, so that its neighbour does not show at the seams
const ACROSS = 8;

const idOf = (text) => text.toLowerCase().replace(/[^a-z0-9]+/g, '_').replace(/^_+|_+$/g, '').slice(0, 40);

export function setupSheets({ $, api, library, catalog, reload }) {
	let items = [];
	let loaded = false; // the list shows a saved sprite map
	const status = (text, bad = false) => {
		$('status').textContent = text;
		$('status').classList.toggle('bad', bad);
	};

	/** The pieces of a material, each in the size of its kind. */
	function pieces(item) {
		const [w, h] = SIZES[item.kind];
		const sources = item.pieces ?? [];
		if (!item.pieces) {
			const cw = item.image.width / item.columns;
			const ch = item.image.height / item.rows;
			const inset = item.inset;
			for (let row = 0; row < item.rows; row++)
				for (let column = 0; column < item.columns; column++)
					sources.push({
						image: item.image,
						x: column * cw + inset, y: row * ch + inset,
						w: Math.max(1, cw - 2 * inset), h: Math.max(1, ch - 2 * inset)
					});
		}
		return sources.map((s) => {
			const canvas = document.createElement('canvas');
			canvas.width = w;
			canvas.height = h;
			canvas.getContext('2d').drawImage(s.image, s.x, s.y, s.w, s.h, 0, 0, w, h);
			return canvas;
		});
	}

	function colourOf(canvas) {
		const small = document.createElement('canvas');
		small.width = small.height = 1;
		const g = small.getContext('2d', { willReadFrequently: true });
		g.drawImage(canvas, 0, 0, 1, 1);
		return `#${[...g.getImageData(0, 0, 1, 1).data.slice(0, 3)].map((v) => v.toString(16).padStart(2, '0')).join('')}`;
	}

	/** The picture and the list of the sprite map. */
	function pack(name) {
		const sheet = { frames: {}, meta: { app: 'JitRealm room editor', image: `${name}.png`, scale: '1' } };
		const materials = {};
		const placed = [];
		let y = 0;
		for (const kind of ['floor', 'wall', 'cover']) {
			const [w, h] = SIZES[kind];
			let column = 0;
			for (const item of items.filter((i) => i.kind === kind)) {
				const id = idOf(item.id);
				const frames = [];
				const made = pieces(item);
				made.forEach((canvas, i) => {
					const x = column * (w + 2 * PADDING);
					const frame = `${id}_${i}`;
					placed.push({ canvas, x: x + PADDING, y: y + PADDING });
					sheet.frames[frame] = {
						frame: { x: x + PADDING, y: y + PADDING, w, h },
						sourceSize: { w, h },
						spriteSourceSize: { x: 0, y: 0, w, h }
					};
					frames.push(frame);
					column = (column + 1) % ACROSS;
					if (column === 0) y += h + 2 * PADDING;
				});
				materials[id] = { name: item.name, kind, tile: item.tile, color: colourOf(made[0]), atlas: name, frames };
			}
			if (column) y += h + 2 * PADDING;
		}
		const picture = document.createElement('canvas');
		picture.width = ACROSS * (128 + 2 * PADDING);
		picture.height = Math.max(1, y);
		const g = picture.getContext('2d');
		for (const p of placed) {
			g.drawImage(p.canvas, p.x - PADDING, p.y - PADDING, p.canvas.width + 2 * PADDING, p.canvas.height + 2 * PADDING);
			g.clearRect(p.x, p.y, p.canvas.width, p.canvas.height);
			g.drawImage(p.canvas, p.x, p.y);
		}
		sheet.meta.size = { w: picture.width, h: picture.height };
		return { picture, sheet, materials };
	}

	function preview() {
		const canvas = $('sheet-preview');
		if (!items.length) return canvas.getContext('2d').clearRect(0, 0, canvas.width, canvas.height);
		const { picture } = pack('preview');
		canvas.width = picture.width;
		canvas.height = picture.height;
		canvas.getContext('2d').drawImage(picture, 0, 0);
	}

	function field(label, value, onChange, attributes = {}) {
		const wrap = document.createElement('label');
		const input = Object.assign(document.createElement('input'), attributes);
		input.value = value;
		input.onchange = () => onChange(input.value);
		wrap.append(`${label} `, input);
		return wrap;
	}

	function select(label, value, options, onChange) {
		const wrap = document.createElement('label');
		const element = document.createElement('select');
		element.append(...options.map((o) => new Option(o, o)));
		element.value = value;
		element.onchange = () => onChange(element.value);
		wrap.append(`${label} `, element);
		return wrap;
	}

	const tilesOf = (kind) => catalog().tiles.filter((t) => t.kind === (kind === 'cover' ? 'wall' : kind) && t.name !== 'void').map((t) => t.name);

	function list() {
		$('sheet-items').replaceChildren(...items.map((item) => {
			const row = document.createElement('div');
			row.className = 'item';
			const made = pieces(item);
			const strip = document.createElement('canvas');
			const [w, h] = SIZES[item.kind];
			strip.width = Math.min(made.length, ACROSS) * (w / 2 + 4);
			strip.height = h / 2;
			made.slice(0, ACROSS).forEach((c, i) => strip.getContext('2d').drawImage(c, i * (w / 2 + 4), 0, w / 2, h / 2));
			const update = (key, value) => {
				item[key] = value;
				list();
			};
			row.append(
				strip,
				field('Name', item.name, (v) => update('name', v)),
				field('Id', item.id, (v) => update('id', idOf(v) || item.id)),
				select('Kind', item.kind, ['floor', 'wall', 'cover'], (v) => {
					item.tile = tilesOf(v)[0];
					update('kind', v);
				}),
				select('Counts as', item.tile, tilesOf(item.kind), (v) => update('tile', v))
			);
			if (!item.pieces) {
				const number = (label, key, min, max) =>
					field(label, item[key], (v) => update(key, Math.min(max, Math.max(min, Math.round(Number(v)) || min))), { type: 'number', min, max });
				row.append(number('Columns', 'columns', 1, 16), number('Rows', 'rows', 1, 16), number('Trim px', 'inset', 0, 200));
			}
			row.append(`${made.length} variant${made.length === 1 ? '' : 's'}`);
			const remove = document.createElement('button');
			remove.textContent = 'Remove';
			remove.onclick = () => {
				items = items.filter((i) => i !== item);
				list();
			};
			row.append(remove);
			return row;
		}));
		preview();
	}

	/** What a saved sprite map holds, so that it can be added to. */
	function open(name) {
		const added = items.filter((i) => !i.pieces); // pictures not saved yet stay
		items = Object.entries(catalog().materials)
			.filter(([, m]) => m.atlas === name)
			.map(([id, m]) => ({
				id, name: m.name ?? id, kind: m.kind, tile: m.tile,
				pieces: library.frames(id).map((f) => ({ image: f.image, x: f.x, y: f.y, w: f.w, h: f.h }))
			}));
		loaded = items.length > 0;
		items.push(...added);
		list();
		if (loaded) status(`Editing sprite map "${name}". Saving replaces it.`);
	}

	$('sheet-name').onchange = () => {
		const name = idOf($('sheet-name').value);
		const saved = Object.values(catalog().materials).some((m) => m.atlas === name);
		// Another name is another sprite map: what belongs to the one shown does not come along
		if (loaded) items = items.filter((i) => !i.pieces);
		loaded = false;
		if (saved) open(name);
		else list();
	};

	$('sheet-files').onchange = async (event) => {
		for (const file of event.target.files) {
			const image = new Image();
			image.src = URL.createObjectURL(file);
			try {
				await image.decode();
			} catch {
				status(`${file.name} is not a picture.`, true);
				continue;
			}
			const name = file.name.replace(/\.[^.]+$/, '').replaceAll('_', ' ');
			items.push({ id: idOf(name) || `material_${items.length + 1}`, name, kind: 'floor', tile: tilesOf('floor')[0], columns: 1, rows: 1, inset: 0, image });
		}
		event.target.value = '';
		list();
	};

	$('sheet-save').onclick = async () => {
		const name = idOf($('sheet-name').value);
		const ids = items.map((i) => idOf(i.id));
		if (!name || !items.length) return status('Give the sprite map a name and add at least one picture.', true);
		if (new Set(ids).size !== ids.length) return status('Two materials have the same id.', true);
		const elsewhere = ids.filter((id) => (catalog().materials[id]?.atlas ?? name) !== name);
		if (elsewhere.length && !confirm(`${elsewhere.join(', ')} is in another sprite map. Move it here?`)) return;
		try {
			const { picture, sheet, materials } = pack(name);
			const png = picture.toDataURL('image/png').split(',')[1];
			await api('/api/atlas', { method: 'POST', body: JSON.stringify({ name, png, sheet, materials }) });
			await reload();
			open(name);
			status(`Saved sprite map "${name}" with ${ids.length} materials.`);
		} catch (e) {
			status(e.message, true);
		}
	};

	return {
		show() {
			if (!items.length) open(idOf($('sheet-name').value));
		}
	};
}
