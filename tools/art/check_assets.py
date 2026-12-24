#!/usr/bin/env python
"""Automatic checks for game art (tiles and sprites). See docs/style_guide_graphics_2026-12-23.md.

    python -I tools/art/check_assets.py <folder> [--sheet contact.png]

Needs Pillow and numpy. Exit code 1 if any file fails. The checks catch format, geometry,
seams, stray pixels, halos, object width against its size in tiles, character height, animation
strips, front/back pairs, and drift in brightness/saturation. They do NOT judge taste: that stays a human review
(the contact sheet and the light demo), see the guide, section 8.

File names tell the kind: floor_, wall_, wallLow_, wallCap_, door_, window_, decal_, icon_,
char_, fx_, obj_. Wall pieces name their material and side (wall_stone_left_0.png). An object is
obj_<sprite>_<view>.png, and its width must be (width + depth) * 128 px for the size that
World/data/tiles.json gives the sprite; its height is not checked. Animation strips (fx_, and char_ walk cycles) have a JSON next to the PNG:
{"frames": 4, "w": 64, "h": 64, "fps": 8, "loop": true}.
"""
import json, re, sys, os
from collections import deque
import numpy as np
from PIL import Image

# Thresholds. Floor, wall and obj were set from the first accepted set (2026-12-23) and widened for
# outdoor materials. The bands for wallLow, door, window, decal, icon and char are deliberately
# wide because there is no accepted sample yet: until there is, they only catch the obvious.
# Tighten them from real files, never to make a file pass.
SPEC = {
    "floor":   {"size": (256, 128), "lum": (70, 165), "sat": 0.35, "seam_max": 1.25},   # seam: across the seam / change over the same distance inside the tile
    "wall":    {"size": (129, 320), "lum": (35, 100), "sat": 0.30, "seam_max": 6.0, "shape": (256, 64)},
    "wallLow": {"size": (129, 192), "lum": (35, 100), "sat": 0.30, "seam_max": 6.0, "shape": (128, 64)},
    "wallCap": {"size": (256, 128), "lum": (35, 165), "sat": 0.45, "seam_max": 1.25},
    "door":    {"size": (129, 320), "lum": (20, 140), "sat": 0.45, "shape": (256, 64)},
    "window":  {"size": (129, 320), "lum": (20, 140), "sat": 0.45, "shape": (256, 64)},
    "decal":   {"size": (256, 128), "lum": (30, 180), "sat": 0.60},
    "icon":    {"size": (64, 64), "lum": (30, 200), "sat": 0.85},
    "char":    {"lum": (30, 180), "sat": 0.60},
    "fx":      {},
    "obj":     {"lum": (55, 150), "sat": 0.45},
}
TILES_JSON = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "World", "data", "tiles.json")
HALF_TILE = 128                      # an object on b by d tiles is (b + d) * HALF_TILE wide
WALL_NAME = re.compile(r"^(wall|wallLow|door|window)_([a-z0-9]+)_(left|right)_(\d+)\.png$")
CHAR_HEIGHT = 220
HEIGHT_TOL = 0.04
PAIR_WIDTH_TOL = 0.12                # front and back view of the same thing: same width within 12 %
PAIR_HEIGHT_TOL = 0.05
STRIP_ANCHOR_TOL = 3                 # px the feet or base may move between frames
STRIP_HEIGHT_TOL = 0.06
MANIFEST_FIELDS = ("source", "tool", "licence", "created")

def _load(path):
    with open(path, encoding="utf-8") as fh: return json.load(fh)

def kind_of(name):
    for k in SPEC:
        if name.startswith(k + "_"):
            return k
    return None

def sprite_sizes(tiles_path):
    """Sprite name to (width, depth) in tiles, for the things in the catalogue."""
    tiles = _load(tiles_path)["tiles"]
    return {t["sprite"]: tuple(t.get("size", (1, 1))) for t in tiles.values() if t["kind"] in ("object", "decal")}

def flat_sprites(tiles_path):
    """Sprites of the flat things (height 0, such as rugs). They keep the colour bands of a floor decal."""
    return {t["sprite"] for t in _load(tiles_path)["tiles"].values() if t["kind"] in ("object", "decal") and t.get("height", 0) == 0}

def band_of(name, kind, flat):
    m = re.match(r"^obj_(.+)_(front_right|back_right)\.png$", name)
    return SPEC["decal"] if kind == "obj" and m and m.group(1) in flat else SPEC[kind]

def check_object(img, name, width, sizes):
    """A piece of furniture: known in tiles.json and as wide as its tiles."""
    r = check_sprite(img, aspect=(0.2, 5))
    m = re.match(r"^obj_(.+)_(front_right|back_right)\.png$", name)
    if not m:
        r["view_in_name"] = (name, False)
    elif m.group(1) not in sizes:
        r["in_tiles_json"] = (m.group(1), False)
    else:
        want = sum(sizes[m.group(1)]) * HALF_TILE
        r["width_vs_size"] = (width, width == want)
    return r

def lum_sat(rgba):
    a = rgba[:, :, 3] >= 250
    rgb = rgba[:, :, :3][a].astype(float)
    if not len(rgb): return 0, 0
    lum = (0.299 * rgb[:, 0] + 0.587 * rgb[:, 1] + 0.114 * rgb[:, 2])
    mx, mn = rgb.max(axis=1), rgb.min(axis=1)
    sat = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1), 0)
    return float(lum.mean()), float(sat.mean())

def diamond(w, h, grow=0.0):
    y, x = np.mgrid[0:h, 0:w]
    return (np.abs(x + 0.5 - w / 2) / (w / 2) + np.abs(y + 0.5 - h / 2) / (h / 2)) <= 1 + grow

def check_outside_diamond(img):
    a = img[:, :, 3]; h, w = a.shape
    out = (a > 16) & ~diamond(w, h, 0.03)
    return {"outside_diamond": (float(out.mean()), out.mean() <= 0.002)}

def check_floor(img):
    r = check_outside_diamond(img); a = img[:, :, 3]; h, w = a.shape
    inn = (a >= 250)[diamond(w, h, -0.04)]
    r["fills_diamond"] = (float(inn.mean()), inn.mean() >= 0.99)
    rgb = img[:, :, :3].astype(float)
    def at(p): return rgb[int(round(p[1])), int(round(p[0]))]
    def shift_of(s, e): return (128, 64) if s[0] == 128 else (-128, 64)
    def seam(start, end, n_t, n_n):
        d = []
        for t in np.linspace(0.08, 0.92, 40):
            p = np.array(start) + (np.array(end) - np.array(start)) * t
            a1 = at(p + 3 * np.array(n_t))
            d.append((np.abs(a1 - at(p - np.array(shift_of(start, end)) + 3 * np.array(n_n))).mean(),
                      np.abs(a1 - at(p + 9 * np.array(n_t))).mean()))
        d = np.array(d)
        return float(d[:, 0].mean() / max(d[:, 1].mean(), 1.0))
    # lower-right edge against the neighbour at (+128, +64); lower-left edge against (-128, +64)
    s1 = seam((128, 127), (255, 64), (-0.447, -0.894), (0.447, 0.894))
    s2 = seam((0, 64), (127, 127), (0.447, -0.894), (-0.447, 0.894))
    sc = max(s1, s2)
    r["seam_to_neighbours"] = (sc, sc <= SPEC["floor"]["seam_max"])
    return r

def wall_mask(w, h, left, height, slope=64):
    """The parallelogram a wall piece fills. Left piece rises to the right, right piece falls."""
    y, x = np.mgrid[0:h, 0:w]
    yb = ((h - 1) - x * 0.5) if left else ((h - 1 - slope) + x * 0.5)
    return (y <= yb) & (y > yb - height)

def check_wall(img, name, shape):
    r = {}; a = img[:, :, 3]; h, w = a.shape; left = "_left_" in name
    if not left and "_right_" not in name:
        return {"side_in_name": (name, False)}
    height, slope = shape
    m = wall_mask(w, h, left, height, slope)
    out = ((a > 16) & ~m & ~np.roll(m, 1, 0) & ~np.roll(m, -1, 0)).mean()
    inn = (a >= 250)[np.roll(m, 2, 0) & np.roll(m, -2, 0) & m & (np.arange(w) < w - 1)[None, :]].mean()
    r["outside_shape"] = (float(out), out <= 0.002)
    r["fills_shape"] = (float(inn), inn >= 0.99)
    return r

def components(mask):
    h, w = mask.shape; lab = np.zeros((h, w), int); sizes = []
    for y in range(h):
        for x in range(w):
            if mask[y, x] and not lab[y, x]:
                n = len(sizes) + 1; dq = deque([(y, x)]); lab[y, x] = n; c = 0
                while dq:
                    yy, xx = dq.popleft(); c += 1
                    for dy in (-1, 0, 1):
                        for dx in (-1, 0, 1):
                            y2, x2 = yy + dy, xx + dx
                            if 0 <= y2 < h and 0 <= x2 < w and mask[y2, x2] and not lab[y2, x2]:
                                lab[y2, x2] = n; dq.append((y2, x2))
                sizes.append(c)
    return sizes

def bbox(a):
    ys, xs = np.nonzero(a >= 128)
    if not len(ys): return None
    return int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1

def check_sprite(img, want_height=None, one_piece_min=0.9995, aspect=(0.3, 1.3)):
    """One sprite or one frame: height against the table, one piece, no light halo."""
    r = {}; a = img[:, :, 3]; bb = bbox(a)
    if bb is None: return {"not_empty": (0, False)}
    w, h = bb[2] - bb[0], bb[3] - bb[1]
    if want_height:
        r["height_vs_table"] = (h, abs(h - want_height) <= want_height * HEIGHT_TOL)
    sz = components(a >= 128)
    r["one_piece"] = (float(max(sz) / sum(sz)), max(sz) / sum(sz) >= one_piece_min)
    body = a >= 250
    inner = body.copy()
    for _ in range(2):
        inner = inner & np.roll(inner, 1, 0) & np.roll(inner, -1, 0) & np.roll(inner, 1, 1) & np.roll(inner, -1, 1)
    band = body & ~inner
    lum = (0.299 * img[:, :, 0] + 0.587 * img[:, :, 1] + 0.114 * img[:, :, 2]).astype(float)
    if band.any() and inner.any():
        d = lum[band].mean() - lum[inner].mean()
        r["no_light_halo"] = (float(d), d <= 30)
    r["aspect"] = (round(w / h, 2), aspect[0] <= w / h <= aspect[1])
    return r

def load_strip(png, img, folder):
    """Frames of an animation strip, or an error text."""
    js = os.path.join(folder, os.path.splitext(png)[0] + ".json")
    if not os.path.exists(js): return None, "json missing"
    try: m = _load(js)
    except Exception: return None, "json unreadable"
    need = ("frames", "w", "h", "fps", "loop")
    if any(k not in m for k in need): return None, "json fields: " + ",".join(k for k in need if k not in m)
    n, fw, fh = m["frames"], m["w"], m["h"]
    if not (isinstance(n, int) and n >= 2 and 1 <= m["fps"] <= 30): return None, "frames>=2 and fps 1..30"
    if img.shape[1] != n * fw or img.shape[0] != fh: return None, f"size {img.shape[1]}x{img.shape[0]} is not {n}x{fw} by {fh}"
    return [img[:, i * fw:(i + 1) * fw] for i in range(n)], None

def check_strip(frames):
    r = {}; boxes = [bbox(f[:, :, 3]) for f in frames]
    r["frames_not_empty"] = (sum(b is None for b in boxes), all(boxes))
    if not all(boxes): return r
    cx = [(b[0] + b[2]) / 2 for b in boxes]; bot = [b[3] for b in boxes]; hs = [b[3] - b[1] for b in boxes]
    r["anchor_x_moves"] = (round(max(cx) - min(cx), 1), max(cx) - min(cx) <= STRIP_ANCHOR_TOL)
    r["anchor_y_moves"] = (max(bot) - min(bot), max(bot) - min(bot) <= STRIP_ANCHOR_TOL)
    r["height_varies"] = (round((max(hs) - min(hs)) / max(hs), 3), (max(hs) - min(hs)) / max(hs) <= STRIP_HEIGHT_TOL)
    return r

def check_file(f, folder, im, a, k, sizes):
    """All checks for one file that need only the file itself."""
    res = {}
    want = SPEC[k].get("size")
    if want: res["size"] = (im.size, im.size == want)
    sized = (not want) or im.size == want
    if k == "floor" and sized: res.update(check_floor(a))
    elif k == "wallCap" and sized: res.update(check_floor(a))
    elif k == "decal" and sized: res.update(check_outside_diamond(a))
    elif k in ("wall", "wallLow", "door", "window") and sized:
        res.update(check_wall(a, f, SPEC[k]["shape"]))
        if not WALL_NAME.match(f): res["material_and_side_in_name"] = (f, False)
    elif k == "icon" and sized:
        res.update(check_sprite(a, aspect=(0.2, 5), one_piece_min=0.98))
        bb = bbox(a[:, :, 3])
        if bb: res["icon_fills_frame"] = (max(bb[2] - bb[0], bb[3] - bb[1]), max(bb[2] - bb[0], bb[3] - bb[1]) >= 48)
    elif k == "obj":
        res.update(check_object(a, f, im.width, sizes))
    elif k in ("char", "fx"):
        frames, err = load_strip(f, a, folder)
        is_strip = frames is not None
        if k == "fx" and not is_strip: res["strip"] = (err, False)
        elif k == "char" and "_walk" in f and not is_strip: res["strip"] = (err, False)
        else:
            parts = frames if is_strip else [a]
            if is_strip: res.update(check_strip(frames))
            if k == "char":
                for i, fr in enumerate(parts):
                    for key, val in check_sprite(fr, CHAR_HEIGHT).items():
                        if not val[1]: res[f"frame{i}_{key}"] = val
                if all(bbox(fr[:, :, 3]) for fr in parts): res["char_height"] = (max(bbox(fr[:, :, 3])[3] - bbox(fr[:, :, 3])[1] for fr in parts), True)
    return res

def pair_checks(folder, files, out):
    """Front and back view of the same thing must be the same size, or the camera differs."""
    bad = 0
    for f in files:
        if "_front_right" not in f or kind_of(f) not in ("obj", "char"): continue
        g = f.replace("_front_right", "_back_right")
        if g not in files: continue
        def size(name):
            a = np.asarray(Image.open(os.path.join(folder, name)).convert("RGBA"))
            js = os.path.join(folder, os.path.splitext(name)[0] + ".json")
            if os.path.exists(js):
                m = _load(js)
                parts = [a[:, i * m["w"]:(i + 1) * m["w"]] for i in range(m["frames"])]
            else: parts = [a]
            bs = [bbox(p[:, :, 3]) for p in parts if bbox(p[:, :, 3])]
            return max(b[2] - b[0] for b in bs), max(b[3] - b[1] for b in bs)
        (w1, h1), (w2, h2) = size(f), size(g)
        dw, dh = abs(w1 - w2) / max(w1, w2), abs(h1 - h2) / max(h1, h2)
        ok = dw <= PAIR_WIDTH_TOL and dh <= PAIR_HEIGHT_TOL
        bad += (not ok)
        out(("ok   " if ok else "FAIL ") + f"{f} <-> {g}".ljust(30) + f"  width_diff={round(dw, 2)}{'' if dw <= PAIR_WIDTH_TOL else '!'}  height_diff={round(dh, 2)}{'' if dh <= PAIR_HEIGHT_TOL else '!'}")
    return bad

def wall_seams(folder, files, out):
    bad = 0
    runs = {}                            # one run per kind, material and side, in number order
    for f in files:
        m = WALL_NAME.match(f)
        if m and m.group(1) in ("wall", "wallLow"):
            runs.setdefault(m.group(1, 2, 3), []).append((int(m.group(4)), f))
    for (kind, _, side), numbered in sorted(runs.items()):
        parts = [f for _, f in sorted(numbered)]
        for a, b in zip(parts, parts[1:]):
            A = np.asarray(Image.open(os.path.join(folder, a)).convert("RGBA")).astype(float)
            B = np.asarray(Image.open(os.path.join(folder, b)).convert("RGBA")).astype(float)
            if A.shape != B.shape or A.shape[1] != 129: continue
            h = A.shape[0]; off = 64 if side == "left" else -64
            rows = [r for r in range(8, h - 8) if 0 <= r + off < h and A[r, 128, 3] > 250 and B[r + off, 0, 3] > 250]
            d = float(np.mean([np.abs(A[r, 128, :3] - B[r + off, 0, :3]).mean() for r in rows])) if rows else 999
            ok = d <= SPEC[kind]["seam_max"]; bad += (not ok)
            out(("ok   " if ok else "FAIL ") + f"{a} -> {b}".ljust(30) + f"  seam={round(d, 2)}{'' if ok else '!'}")
    return bad

def run(folder, sheet=None, out=print, tiles_path=TILES_JSON):
    """Check every PNG in the folder. Returns the number of files and pairs with problems."""
    man = _load(os.path.join(folder, "manifest.json"))
    sizes = sprite_sizes(tiles_path)
    flat = flat_sprites(tiles_path)
    files = sorted(f for f in os.listdir(folder) if f.endswith(".png"))
    bad = 0; imgs = []
    for f in files:
        k = kind_of(f); res = {}
        im = Image.open(os.path.join(folder, f)); res["rgba"] = (im.mode, im.mode == "RGBA")
        if k is None:
            res["known_kind"] = (f, False)
        else:
            a = np.asarray(im.convert("RGBA")); imgs.append((f, im.convert("RGBA")))
            res.update(check_file(f, folder, im, a, k, sizes))
            if "lum" in SPEC[k]:
                band = band_of(f, k, flat)
                lum, sat = lum_sat(a); lo, hi = band["lum"]
                res["brightness"] = (round(lum), lo <= lum <= hi)
                res["saturation"] = (round(sat, 2), sat <= band["sat"])
        m = man.get(f, {}); miss = [x for x in MANIFEST_FIELDS if not m.get(x)]
        if not (m.get("seed") is not None or m.get("prompt_file")): miss.append("seed/prompt")
        res["manifest"] = (",".join(miss) or "ok", not miss)
        res = {a: b for a, b in res.items() if b is not None}
        fails = [a for a, (v, ok) in res.items() if not ok]
        bad += bool(fails); im.close()
        out(("FAIL " if fails else "ok   ") + f.ljust(30) + "  " + "  ".join(
            f"{a}={v if not isinstance(v, float) else round(v, 3)}{'' if ok else '!'}" for a, (v, ok) in res.items()))
    bad += wall_seams(folder, files, out) + pair_checks(folder, files, out)
    if sheet and imgs:
        cw = max(i.width for _, i in imgs) + 20; chh = max(i.height for _, i in imgs) + 20
        cols = 6; rows = (len(imgs) + cols - 1) // cols
        canvas = Image.new("RGB", (cols * cw, rows * chh * 2), (18, 18, 26))
        for n, (f, i) in enumerate(imgs):
            x, y = (n % cols) * cw + 10, (n // cols) * chh * 2 + 10
            canvas.paste(i, (x, y), i)
            light = Image.new("RGB", i.size, (225, 225, 225)); light.paste(i, (0, 0), i)
            canvas.paste(light, (x, y + chh))
        canvas.save(sheet)
    out("\nRESULT: " + ("FAIL" if bad else "all passed") + f" ({bad} with problems)")
    return bad

def main():
    args = [x for x in sys.argv[1:] if not x.startswith("--")]
    sheet = sys.argv[sys.argv.index("--sheet") + 1] if "--sheet" in sys.argv else None
    if sheet in args: args.remove(sheet)
    sys.exit(1 if run(args[0], sheet) else 0)

if __name__ == "__main__":
    main()
