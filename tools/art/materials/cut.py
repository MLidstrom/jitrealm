"""Cuts the furniture out of its magenta sheets."""
from collections import deque
import numpy as np
from PIL import Image, ImageFilter
import os

here = os.path.dirname(os.path.abspath(__file__))
source = os.path.join(here, "source")
out = os.path.join(here, "work")
os.makedirs(out, exist_ok=True)

def keyed(name):
    im = np.array(Image.open(os.path.join(out if name == "bed_only" else source, name + ".png")).convert("RGB")).astype(float)
    r, g, b = im[..., 0], im[..., 1], im[..., 2]
    magenta = np.minimum(r, b) - g                      # how much of the background is in a pixel
    alpha = np.clip((150 - magenta) / 90, 0, 1)
    spill = np.clip(magenta, 0, None) * (magenta > 30)  # take the pink out of the edges
    im[..., 0] -= spill
    im[..., 2] -= spill
    return np.dstack([np.clip(im, 0, 255), alpha * 255]).astype(np.uint8)

def pieces(name):
    """The separate objects of a sheet, row by row from the left."""
    rgba = keyed(name)
    solid = Image.fromarray((rgba[..., 3] > 40).astype(np.uint8) * 255)
    near = np.array(solid.resize((solid.width // 4, solid.height // 4)).filter(ImageFilter.MaxFilter(5))) > 0
    h, w = near.shape
    seen = np.zeros_like(near)
    found = []
    for y in range(h):
        for x in range(w):
            if not near[y, x] or seen[y, x]:
                continue
            queue, cells = deque([(y, x)]), []
            seen[y, x] = True
            while queue:
                cy, cx = queue.popleft()
                cells.append((cy, cx))
                for ny, nx in ((cy + 1, cx), (cy - 1, cx), (cy, cx + 1), (cy, cx - 1)):
                    if 0 <= ny < h and 0 <= nx < w and near[ny, nx] and not seen[ny, nx]:
                        seen[ny, nx] = True
                        queue.append((ny, nx))
            if len(cells) < 120:
                continue
            mask = np.zeros_like(near)
            mask[tuple(zip(*cells))] = True
            big = np.array(Image.fromarray(mask.astype(np.uint8) * 255).resize(solid.size, Image.NEAREST)) > 0
            piece = rgba.copy()
            piece[..., 3] = np.where(big, piece[..., 3], 0)
            image = Image.fromarray(piece, "RGBA")
            box = image.getchannel("A").point(lambda a: 255 if a > 60 else 0).getbbox()
            found.append((box, image.crop(box)))
    middle = solid.height / 2
    found.sort(key=lambda f: ((f[0][1] + f[0][3]) / 2 > middle and name.startswith("objects"), f[0][0]))
    return [f[1] for f in found]

wanted = {
    "objects_a": ["table", "chair", "bookshelf", "chest", "barrel", "plant"],
    "objects_b": ["torch_wall", "fireplace", "wardrobe", None, None, "bench"],
    "objects_c": ["anvil", "well", "tree", None, "signpost", "lantern_post", "bones", None],
    "flat": ["rug", "door", "window"],
    "bar": ["bar"],
}
made = []
for sheet, names in wanted.items():
    got = pieces(sheet)
    print(sheet, len(got), [p.size for p in got])
    for name, piece in zip(names, got):
        if name:
            piece.save(os.path.join(out, name + ".png"))
            made.append(name)

# the bed touches its neighbour in the sheet: cut from its own part of it
Image.open(os.path.join(source, "objects_b.png")).convert("RGB").crop((455, 420, 920, 760)).save(os.path.join(out, "bed_only.png"))
bed = max(pieces("bed_only"), key=lambda p: p.width * p.height)
bed.save(os.path.join(out, "bed.png"))
made.append("bed")

for name in ("banner", "armor"):
    max(pieces(name + "_only"), key=lambda p: p.width * p.height).save(os.path.join(out, name + ".png"))
    made.append(name)

contact = Image.new("RGBA", (1800, 4 * 260), (40, 44, 60, 255))
for i, name in enumerate(made):
    p = Image.open(os.path.join(out, name + ".png"))
    p.thumbnail((280, 240))
    contact.alpha_composite(p, ((i % 6) * 300 + 10, (i // 6) * 260 + 10))
contact.save(os.path.join(out, "contact_cut.png"))
