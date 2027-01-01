"""Packs the painted textures and furniture into the sprite maps of the room editor and the game."""
import json, os, random
import numpy as np
from PIL import Image, ImageDraw
import perspective
from long_table import long_table
from tall_door import tall_door
from torch_back import torch_back

here = os.path.dirname(os.path.abspath(__file__))
source = os.path.join(here, "source")
work = os.path.join(here, "work")    # what cut.py makes
lib = os.path.join(here, "..", "..", "..", "web", "static", "assets", "materials")
rng = random.Random(3)
load = lambda n: np.array(Image.open(os.path.join(source, n + ".png")).convert("RGB")).astype(float)

def resize(a, w, h):
    return np.array(Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).resize((w, h), Image.LANCZOS)).astype(float)

def hued(a, colour):
    """The picture in the hue of the colour, as light or dark as it was."""
    mean = a.reshape(-1, 3).mean(axis=0)
    colour = np.array(colour, float)
    return np.clip(a * (colour * mean.mean() / colour.mean() / mean), 0, 255)

def lines(profile, about):
    """Where the dark joints are: the darkest place near each expected one."""
    found = [0]
    count = round(len(profile) / about)
    for i in range(1, count):
        mid = round(i * len(profile) / count)
        found.append(mid - 20 + int(np.argmin(profile[mid - 20:mid + 21])))
    return found + [len(profile)]

def blurred(a, sigma):
    r = int(3 * sigma)
    k = np.exp(-0.5 * (np.arange(-r, r + 1) / sigma) ** 2)
    k /= k.sum()
    for axis in (0, 1):
        pad = [(r, r) if i == axis else (0, 0) for i in range(a.ndim)]
        p = np.pad(a, pad, mode="symmetric")
        a = np.apply_along_axis(lambda v: np.convolve(v, k, mode="valid"), axis, p)
    return a

def even_light(a, sigma, mean=None):
    mean = a.reshape(-1, 3).mean(axis=0) if mean is None else mean
    return np.clip(a - blurred(a, sigma) + mean, 0, 255)

STONE = (102, 100, 124)   # floor and wall: the same hue

# floor: sixteen painted flagstones, four to a tile
f = load("floor")
xs, ys = lines(f.mean(axis=2).mean(axis=0), 256), lines(f.mean(axis=2).mean(axis=1), 256)
stones = [resize(f[ys[r] + 9:ys[r + 1] - 9, xs[c] + 9:xs[c + 1] - 9], 232, 232) for r in range(len(ys) - 1) for c in range(len(xs) - 1)]
stones = [hued(s, STONE) for s in stones]
level = np.mean([s.mean() for s in stones])
colour = np.mean([s.reshape(-1, 3).mean(axis=0) for s in stones], axis=0)
stones = [even_light(s, 30, colour) for s in stones]
joint = np.mean([s.reshape(-1, 3).mean(axis=0) for s in stones], axis=0) * 0.68

def stone_floor(i):
    group = [stones[i]] + rng.sample([s for k, s in enumerate(stones) if k != i], 3)
    rng.shuffle(group)
    square = np.empty((512, 512, 3))
    square[:] = joint
    for s, (r, c) in zip(group, ((0, 0), (0, 1), (1, 0), (1, 1))):
        square[r * 256 + 12:r * 256 + 244, c * 256 + 12:c * 256 + 244] = s
    return resize(square, 128, 128)

# wall: the painted blocks, laid again so that every panel meets every other one
w = load("wall")
lum = w.mean(axis=2)
rows = [y for y in range(1, 1023) if lum[y].mean() < lum.mean() * 0.62]
bands, start = [], 0
for y in rows + [1024]:
    if y - start > 50:
        bands.append((start, y))
    start = y + 1
blocks = []
for top, bottom in bands:
    column = lum[top + 8:bottom - 8].mean(axis=0)
    cuts = [x for x in range(1024) if column[x] < lum.mean() * 0.62]
    left = 0
    for x in cuts + [1024]:
        if x - left > 150:
            blocks.append(w[top + 2:bottom - 2, left + 2:x - 2])
        left = x + 1
assert len(blocks) > 12, len(blocks)
blocks = [hued(b, STONE) * 0.86 for b in blocks]
tone = np.mean([b.reshape(-1, 3).mean(axis=0) for b in blocks], axis=0)
blocks = [even_light(b, 14, tone) for b in blocks]
mortar = joint * 0.8
COURSE = 51

def block(width):
    return resize(rng.choice(blocks), width - 3, COURSE - 3)

shared = [block(72) for _ in range(3)]

def stone_wall(i):
    panel = np.empty((256, 128, 3))
    panel[:] = mortar
    for course in range(5):
        top = course * COURSE + 2
        if course % 2 == 0:
            split = rng.randrange(52, 77)
            for x0, x1 in ((0, split), (split, 128)):
                panel[top:top + COURSE - 3, x0 + 2:x1 - 1] = block(x1 - x0)
        else:
            s = shared[course // 2]
            panel[top:top + COURSE - 3, 0:34] = s[:, -34:]
            panel[top:top + COURSE - 3, 94:128] = s[:, :34]
            panel[top:top + COURSE - 3, 37:91] = block(57)
    return panel

def seam(error):
    """The row for each column, along which two pictures differ the least."""
    h, w = error.shape
    cost = error.copy()
    for x in range(1, w):
        prev = cost[:, x - 1]
        best = np.minimum(prev, np.minimum(np.r_[prev[1:], np.inf], np.r_[np.inf, prev[:-1]]))
        cost[:, x] += best
    path = np.zeros(w, int)
    path[-1] = int(np.argmin(cost[:, -1]))
    for x in range(w - 2, -1, -1):
        y = path[x + 1]
        low = max(0, y - 1)
        path[x] = low + int(np.argmin(cost[low:y + 2, x]))
    return path

def wraps(a, over):
    """Shorter by the overlap in both directions, and repeats without a seam: cut, not faded."""
    for _ in range(2):
        a = a.transpose(1, 0, 2)
        head, tail, rest = a[:over], a[-over:], a[over:-over]
        path = seam(((head - tail) ** 2).sum(axis=2))
        joined = np.where((np.arange(over)[:, None] < path[None, :])[..., None], tail, head)
        a = np.concatenate([joined, rest])
    return a

def within(base, patch, near=3, far=30):
    """The patch inside, the base all round the edge, so that every variant meets every other one."""
    keep = np.zeros(base.shape[:2], bool)
    b, p = base, patch
    for turn in range(4):
        rb, rp = np.rot90(b, turn), np.rot90(p, turn)
        path = near + seam(((rb[near:far] - rp[near:far]) ** 2).sum(axis=2))
        mask = np.arange(rb.shape[0])[:, None] < path[None, :]
        keep |= np.rot90(mask, -turn)
    soft = blurred(keep.astype(float)[..., None], 0.7)
    soft[0], soft[-1], soft[:, 0], soft[:, -1] = 1, 1, 1, 1
    return base * soft + patch * (1 - soft)

def quarter(name, which):
    a = load(name)
    r, c = divmod(which, 2)
    return a[r * 512 + 4:r * 512 + 508, c * 512 + 4:c * 512 + 508]

def family(a, size, sigma=14, to=(128, 128), over=20):
    """Four variants of a ground that runs on over the cells, evenly lit and of one colour."""
    h, w, _ = a.shape
    whole = to[0] + over, to[1] + over
    bigger = round(size * whole[0] / to[0])
    bigger_h = round(size * to[1] / to[0] * whole[1] / to[1])
    places = [(0, 0), (h - bigger_h, w - bigger), (0, w - bigger), (h - bigger_h, 0)]
    colour = a.reshape(-1, 3).mean(axis=0)
    cuts = [even_light(resize(a[y:y + bigger_h, x:x + bigger], *whole), sigma, colour) for y, x in places]
    base = wraps(cuts[0], over)
    return [base] + [within(base, c[over // 2:over // 2 + to[1], over // 2:over // 2 + to[0]]) for c in cuts[1:]]

def pieces(a, dark, least=150, margin=3):
    """The boards of a painted wooden surface, between its dark joints."""
    lum = a.mean(axis=2)
    limit = lum.mean() * dark
    bands, start = [], 0
    for y in [y for y in range(len(lum)) if lum[y].mean() < limit] + [len(lum)]:
        if y - start > 30:
            bands.append((start, y))
        start = y + 1
    out = []
    for top, bottom in bands:
        column = lum[top + margin:bottom - margin].mean(axis=0)
        left = 0
        for x in [x for x in range(a.shape[1]) if column[x] < limit] + [a.shape[1]]:
            if x - left > least:
                out.append(a[top + margin:bottom - margin, left + margin:x - margin])
            left = x + 1
    return out

wood = quarter("floors_more", 0)
boards = pieces(wood, 0.62)
assert len(boards) > 3, len(boards)
timber = np.mean([b.reshape(-1, 3).mean(axis=0) for b in boards], axis=0)
boards = [even_light(b, 14, timber * rng.uniform(0.96, 1.04)) for b in boards]

def board(length, width):
    b = rng.choice(boards)
    return resize(b[::rng.choice((1, -1))], length, width)

# floor boards: four rows to a cell, the board over the edge the same in every variant
ROW = 32
over_edge = [board(64, ROW - 2) for _ in range(4)]

def plank_floor(i):
    tile = np.empty((128, 128, 3))
    tile[:] = timber * 0.45
    for row in range(4):
        top = row * ROW + 1
        first = over_edge[row]
        tile[top:top + ROW - 2, :31] = first[:, -31:]
        tile[top:top + ROW - 2, 97:] = first[:, :31]
        if rng.random() < 0.5:
            split = rng.randrange(54, 74)
            tile[top:top + ROW - 2, 33:split] = board(split - 33, ROW - 2)
            tile[top:top + ROW - 2, split + 2:95] = board(95 - split - 2, ROW - 2)
        else:
            tile[top:top + ROW - 2, 33:95] = board(62, ROW - 2)
    return tile

def plank_wall(i):
    """Upright boards, with a joint on each side of the panel."""
    panel = np.empty((256, 128, 3))
    panel[:] = timber * 0.4
    for n in range(4):
        x = n * 32 + 1
        end = rng.randrange(40, 216)
        for y0, y1 in ((0, end - 1), (end + 1, 256)):
            panel[y0:y1, x:x + 30] = np.rot90(board(y1 - y0, 30))
    return panel * 0.9

# brick: cut out of the painted wall, laid with the brick over the edge the same in every variant
clay = load("floors_extra")[520:1020, 516:1020]
red = clay[..., 0] - clay[..., 2]
joint_like = red < np.percentile(red, 25)
fired = []
rows_at = [y for y in range(len(red)) if joint_like[y].mean() > 0.6] + [len(red)]
start = 0
for y in rows_at:
    if y - start > 25:
        column = joint_like[start + 2:y - 2].mean(axis=0)
        left = 0
        for x in [x for x in range(red.shape[1]) if column[x] > 0.6] + [red.shape[1]]:
            if x - left > 60:
                fired.append(clay[start + 2:y - 2, left + 3:x - 3])
            left = x + 1
    start = y + 1
assert len(fired) > 10, len(fired)
burnt = np.mean([b.reshape(-1, 3).mean(axis=0) for b in fired], axis=0)
fired = [even_light(b, 10, burnt * rng.uniform(0.95, 1.05)) for b in fired]
mortar_clay = clay[joint_like].mean(axis=0) * 0.85
brick_over = [resize(rng.choice(fired), 62, 23) for _ in range(10)]

def brick_wall(i):
    panel = np.empty((256, 128, 3))
    panel[:] = mortar_clay
    for course in range(10):
        top = round(course * 25.6) + 1
        tall = 23
        if course % 2 == 0:
            for x in (1, 65):
                panel[top:top + tall, x:x + 62] = resize(rng.choice(fired), 62, tall)
        else:
            b = brick_over[course]
            panel[top:top + tall, :31] = b[:, -31:]
            panel[top:top + tall, 97:] = b[:, :31]
            panel[top:top + tall, 33:95] = resize(rng.choice(fired), 62, tall)
    return panel

plaster_source = hued(load("floors_extra")[0:504, 0:504], (172, 156, 132)) * 0.82
plaster = family(plaster_source, 320, sigma=10, to=(128, 256))

# Indoor wall covers: painted flat, and every pattern comes a whole number of times in the 128 pixels
# of a panel, so that the panels meet without a seam
def drawn(paint):
    big = 4
    im = Image.new("RGB", (128 * big, 256 * big))
    paint(ImageDraw.Draw(im), lambda *v: [n * big for n in v])
    return np.asarray(im.resize((128, 256), Image.LANCZOS)).astype(float)

def striped(d, s):
    d.rectangle(s(0, 0, 128, 256), fill=(82, 106, 88))
    for x in range(0, 128, 32):
        d.rectangle(s(x + 8, 0, x + 23, 256), fill=(99, 124, 102))
        for line in (x + 4, x + 27):
            d.rectangle(s(line, 0, line + 1, 256), fill=(150, 136, 92))

def damask(d, s):
    d.rectangle(s(0, 0, 128, 256), fill=(108, 52, 60))
    for row in range(9):
        for column in range(5):
            x, y = column * 32 - (16 if row % 2 else 0) + 16, row * 32
            d.polygon(s(x, y - 13, x + 9, y, x, y + 13, x - 9, y), fill=(132, 70, 74))
            d.ellipse(s(x - 3, y - 3, x + 3, y + 3), fill=(166, 120, 90))
            for dx, dy in ((-13, 0), (13, 0)):
                d.ellipse(s(x + dx - 2, y + dy - 2, x + dx + 2, y + dy + 2), fill=(132, 70, 74))

def flowers(d, s):
    d.rectangle(s(0, 0, 128, 256), fill=(76, 90, 124))
    for row in range(9):
        for column in range(5):
            x, y = column * 32 - (16 if row % 2 else 0) + 8, row * 32 + 12
            d.line(s(x, y + 4, x + 6, y + 14), fill=(108, 132, 104), width=8)
            for dx, dy in ((0, -5), (5, -1), (3, 5), (-3, 5), (-5, -1)):
                d.ellipse(s(x + dx - 3.5, y + dy - 3.5, x + dx + 3.5, y + dy + 3.5), fill=(196, 176, 168))
            d.ellipse(s(x - 2.5, y - 2.5, x + 2.5, y + 2.5), fill=(190, 140, 70))

def wainscot(d, s):
    d.rectangle(s(0, 0, 128, 256), fill=(160, 144, 118))
    d.rectangle(s(0, 160, 128, 256), fill=(92, 62, 42))
    for x in range(0, 128, 32):
        d.rectangle(s(x + 5, 176, x + 27, 236), fill=(56, 36, 26))
        d.rectangle(s(x + 7, 178, x + 27, 236), fill=(108, 74, 50))
    d.rectangle(s(0, 152, 128, 164), fill=(122, 84, 56))
    d.rectangle(s(0, 164, 128, 167), fill=(56, 36, 26))
    d.rectangle(s(0, 244, 128, 256), fill=(66, 44, 30))

library = [
    ("floor_stone", "Stone floor", "floor", "floor_stone", [stone_floor(i) for i in range(16)]),
    ("floor_wood", "Plank floor", "floor", "floor_wood", [plank_floor(i) * 0.92 for i in range(8)]),
    ("floor_grass", "Grass", "floor", "floor_grass", [t * 0.9 for t in family(quarter("floors_more", 1), 320)]),
    ("floor_dirt", "Dirt", "floor", "floor_dirt", family(quarter("floors_more", 2), 320, sigma=16)),
    ("floor_cobble", "Cobblestones", "floor", "floor_cobble", family(quarter("floors_more", 3), 320, sigma=22)),
    ("floor_sand", "Sand", "floor", "floor_sand", [t * 0.85 for t in family(quarter("floors_extra", 0), 320, sigma=10)]),
    ("floor_water", "Water", "floor", "floor_water", [t * 0.72 for t in family(quarter("floors_extra", 1), 320, sigma=10)]),
    ("floor_field", "Field", "floor", "floor_field", family(quarter("floors_extra", 2), 256, sigma=20)),
    ("wall_stone", "Stone wall", "wall", "wall_stone", [stone_wall(i) for i in range(8)]),
    ("wall_wood", "Plank wall", "wall", "wall_wood", [plank_wall(i) for i in range(8)]),
    ("wall_brick", "Brick wall", "wall", "wall_brick", [brick_wall(i) for i in range(8)]),
    ("wall_plaster", "Plaster", "wall", "wall_wood", plaster),
    ("cover_stripes", "Striped wallpaper", "cover", "wall_wood", [drawn(striped)]),
    ("cover_damask", "Damask wallpaper", "cover", "wall_wood", [drawn(damask)]),
    ("cover_flowers", "Flowered wallpaper", "cover", "wall_wood", [drawn(flowers)]),
    ("cover_wainscot", "Wood panelling", "cover", "wall_wood", [drawn(wainscot)]),
]

PAD, ACROSS = 2, 8

def dump(name, value):
    with open(f"{lib}/{name}", "w", encoding="utf-8", newline="\n") as fh:
        json.dump(value, fh, indent=2)

# One sprite map to a material, so that the game fetches only what a room is made of
materials = {}
for kind, h in (("floor", 128), ("wall", 256), ("cover", 256)):
    for mid, name, k, tile, variants in library:
        if k != kind:
            continue
        across = min(ACROSS, len(variants))
        down = (len(variants) + across - 1) // across
        sheet = np.zeros((down * (h + 2 * PAD), across * (128 + 2 * PAD), 3), np.uint8)
        frames, names = {}, []
        for i, a in enumerate(variants):
            x, top = i % across * (128 + 2 * PAD), i // across * (h + 2 * PAD)
            a = np.clip(a, 0, 255).astype(np.uint8)
            sheet[top:top + h + 2 * PAD, x:x + 128 + 2 * PAD] = np.pad(a, ((PAD, PAD), (PAD, PAD), (0, 0)), mode="edge")
            frames[f"{mid}_{i}"] = {"frame": {"x": x + PAD, "y": top + PAD, "w": 128, "h": h}, "sourceSize": {"w": 128, "h": h},
                                    "spriteSourceSize": {"x": 0, "y": 0, "w": 128, "h": h}}
            names.append(f"{mid}_{i}")
        Image.fromarray(sheet).save(f"{lib}/{mid}.png", optimize=True)
        dump(f"{mid}.json", {"frames": frames, "meta": {"app": "JitRealm room editor", "image": f"{mid}.png", "scale": "1",
                                                        "size": {"w": sheet.shape[1], "h": sheet.shape[0]}}})
        colour = np.mean([np.asarray(v).reshape(-1, 3).mean(axis=0) for v in variants], axis=0).astype(int)
        materials[mid] = {"name": name, "kind": kind, "tile": tile, "color": "#%02x%02x%02x" % tuple(colour),
                          "atlas": mid, "frames": names}
dump("materials.json", {"materials": materials})

# furniture, in the units of the game: a cell is 256 wide and 128 high
# name: width of the picture, cells along x and y, how far below the middle of its cells it reaches,
# whether the picture is the other way round from the unturned thing
FURNITURE = {
    "table": (378, (2, 1), None, True), "chair": (164, (1, 1), None, False), "bookshelf": (340, (1, 2), None, False),
    "chest": (184, (1, 1), None, False), "barrel": (140, (1, 1), None, False), "plant": (130, (1, 1), 30, False),
    "torch_wall": (64, (1, 1), 0, False), "fireplace": (264, (1, 1), None, True), "wardrobe": (256, (1, 1), None, False),
    "bar": (256, (1, 1), None, False), "bed": (350, (1, 2), None, False), "bench": (344, (2, 1), None, False),
    "anvil": (164, (1, 1), None, False), "well": (240, (1, 1), None, False), "tree": (420, (1, 1), 54, False),
    "signpost": (170, (1, 1), 24, False), "banner": (120, (1, 1), 0, False), "armor": (120, (1, 1), 34, False), "lantern_post": (276, (1, 1), 29, False), "bones": (180, (1, 1), 44, False),
}
# What was painted with its edges in another perspective than that of the rooms, and is set right here. What is
# round has no such edges. The numbers are for a picture whose own edges are too faint to measure
LEVEL = {"table": None, "chair": None, "bookshelf": None, "chest": None, "fireplace": None, "wardrobe": None, "bar": None,
         "bed": None, "bench": None, "anvil": None, "signpost": None, "lantern_post": None, "signpost_back": (0.555, 0.555)}
# What one can sit on: how high above the middle of its cell the seat is, and the parts of the picture from
# behind, as it was painted and 150 wide, that are in front of whoever sits there: the posts and the boards of the back
SEATS = {
    "chair": (68, [[(0, 0), (22, 0), (22, 192), (0, 192)], [(64, 30), (85.5, 30), (85.5, 226), (64, 226)],
                   [(14, 18), (25, 18), (66, 40), (66, 80), (22, 59), (14, 54)], [(15, 76), (24, 76), (66, 102), (66, 126), (15, 100)]]),
    "bench": (66, None),
}
TABLE = 96, 20   # how much longer it gets and how much taller its legs, in a picture of 356
FOOT_OF_LANTERN = 131 / 190   # the post stands this far across its picture

def centred(im, at):
    """With room added on one side, so that the point this far across is the middle of the picture."""
    left, right = at * im.width, (1 - at) * im.width
    out = Image.new("RGBA", (round(2 * max(left, right)), im.height))
    out.alpha_composite(im, (round(max(left, right) - left), 0))
    return out

def well_roof(im):
    """The roof of the well slopes less than the rooms do. It is set right; the round wall under it is as it was."""
    k = im.width / 240
    room = round(8 * k)   # the far end of the ridge comes up
    im = im.crop((0, -room, im.width, im.height))
    y, x = np.mgrid[-room:im.height - room, 0:im.width].astype(float)
    roof = np.clip((190 * k - y) / (40 * k), 0, 1)   # all of it down to the eaves, nothing at the rim
    a = np.asarray(im.convert("RGBa")).astype(float)
    back = np.clip(y + room - 0.045 * (x - im.width / 2) * roof, 0, im.height - 1.001)
    top = back.astype(int)
    part = (back - top)[..., None]
    columns = x.astype(int)
    out = a[top, columns] * (1 - part) + a[top + 1, columns] * part
    return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGBa").convert("RGBA")

pictures = {}
SOURCE_WIDTH = {}
moved = {}   # where a point of a picture from behind, as painted, has gone
for name, (width, (cw, cd), base, mirrored) in FURNITURE.items():
    im = Image.open(os.path.join(work, name + ".png")).convert("RGBA")
    if name in LEVEL:
        im, _ = perspective.level(im, LEVEL[name])
    if name == "table":
        im = long_table(im, name, *TABLE)
    if name == "well":
        im = well_roof(im)
    if name == "lantern_post":
        im = centred(im, FOOT_OF_LANTERN)
    size = (width, round(im.height * width / im.width))
    pictures[name] = im.convert("RGBa").resize(size, Image.LANCZOS).convert("RGBA")
for name, size in (("rug", (384, 256)),):
    im = Image.open(os.path.join(work, name + ".png")).convert("RGBA")
    pictures[name] = im.convert("RGBa").resize(size, Image.LANCZOS).convert("RGBA")

# A door and a window are types of wall: nothing but the thing and its frame, so that the material or
# cover of the wall shows around it
def panel(name, size, at):
    out = Image.new("RGBA", (128, 256))
    im = Image.open(os.path.join(work, name + ".png")).convert("RGBA")
    out.alpha_composite(im.convert("RGBa").resize(size, Image.LANCZOS).convert("RGBA"), at)
    return out

# The door is painted for the whole height of a wall, three times 128, and is drawn over all of it
door = tall_door(Image.open(os.path.join(work, "door.png")))
size = (124, round(door.height * 124 / door.width))
pictures["door"] = Image.new("RGBA", (128, 384))
pictures["door"].alpha_composite(door.convert("RGBa").resize(size, Image.LANCZOS).convert("RGBA"), (2, 384 - size[1]))
pictures["window"] = panel("window", (104, 162), (12, 22))

# what the things look like from behind, facing up and to the right
def cut_back(name):
    a = np.array(Image.open(os.path.join(source, name + "_back.png")).convert("RGB")).astype(float)
    background = np.median(np.concatenate([a[:8].reshape(-1, 3), a[-8:].reshape(-1, 3)]), axis=0)
    alpha = np.clip((np.sqrt(((a - background) ** 2).sum(axis=2)) - 60) / 70, 0, 1)
    if background[1] < background[0] and background[1] < background[2]:   # magenta: take the pink out of the edges
        spill = np.clip(np.minimum(a[..., 0], a[..., 2]) - a[..., 1], 0, None)
        spill *= spill > 30
        a[..., 0] -= spill
        a[..., 2] -= spill
    else:   # turquoise: wood is never greener or bluer than it is red
        a[..., 1] = np.minimum(a[..., 1], a[..., 0])
        a[..., 2] = np.minimum(a[..., 2], a[..., 0])
    im = Image.fromarray(np.dstack([np.clip(a, 0, 255), alpha * 255]).astype(np.uint8), "RGBA")
    return im.crop(im.getchannel("A").point(lambda v: 255 if v > 60 else 0).getbbox())

BACKS = ["chair", "bookshelf", "chest", "fireplace", "wardrobe", "bed", "armor", "table", "anvil", "signpost"]
for name in BACKS:
    im = cut_back(name)
    width = pictures[name].width
    SOURCE_WIDTH[name] = im.width
    im, moved[name] = perspective.level(im, LEVEL.get(name + "_back")) if name in LEVEL else (im, None)
    if name == "table":
        im = long_table(im, "table_back", *TABLE)
    pictures[name + "_back"] = im.convert("RGBa").resize((width, round(im.height * width / im.width)), Image.LANCZOS).convert("RGBA")
torch = torch_back(Image.open(os.path.join(work, "torch_wall.png")).convert("RGBA"))
pictures["torch_wall_back"] = torch.convert("RGBa").resize(pictures["torch_wall"].size, Image.LANCZOS).convert("RGBA")

# One picture to a thing, its front and what it looks like from behind side by side
os.makedirs(os.path.join(lib, "objects"), exist_ok=True)
objects = {}
for name, p in pictures.items():
    if name.endswith("_back"):
        continue
    back = pictures.get(name + "_back")
    out = Image.new("RGBA", (p.width + (back.width + 4 if back else 0), max(p.height, back.height if back else 0)), (0, 0, 0, 0))
    out.paste(p, (0, 0))
    entry = {"image": f"objects/{name}.png", "frame": {"x": 0, "y": 0, "w": p.width, "h": p.height}}
    if name in FURNITURE:
        width, (cw, cd), base, mirrored = FURNITURE[name]
        if base is None:
            base = round(min(1, width / ((cw + cd) * 128)) * (cw + cd) * 32)
        entry.update(base=base, mirrored=mirrored)
        if name in ("torch_wall", "banner"):
            entry["mounted"] = True
        if name == "banner":
            entry["hangs"] = True
    if name in SEATS:
        entry["seat"], over = SEATS[name]
        if over:
            source_scale, now = SOURCE_WIDTH[name] / 150, back.width / SOURCE_WIDTH[name]
            over = [[tuple(v * now for v in moved[name](x * source_scale, y * source_scale)) for x, y in piece] for piece in over]
            mask = Image.new("L", back.size)
            for piece in over:
                ImageDraw.Draw(mask).polygon(piece, fill=255)
            wider = Image.new("RGBA", (out.width + back.width + 4, out.height), (0, 0, 0, 0))
            wider.paste(back, (out.width + 4, 0), mask)
            entry["over"] = {"x": out.width + 4, "y": 0, "w": back.width, "h": back.height}
            wider.paste(p, (0, 0))
            out = wider
    if back:
        out.paste(back, (p.width + 4, 0))
        entry["back"] = {"x": p.width + 4, "y": 0, "w": back.width, "h": back.height}
    out.save(f"{lib}/objects/{name}.png", optimize=True)
    objects[name] = entry
dump("objects.json", {"objects": objects})
print(len(materials), "materials,", len(objects), "things", len(blocks), "wall blocks")
