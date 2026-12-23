#!/usr/bin/env python
"""Automatic checks for game art (tiles and sprites). See docs/style_guide_graphics_2026-12-23.md.

    python -I tools/art/check_assets.py <folder> [--sheet contact.png]

Needs Pillow and numpy. Exit code 1 if any file fails. The checks catch format, geometry,
seams, stray pixels, halos, size against the size table, and drift in brightness/saturation.
They do NOT judge taste or whether the camera angle matches the others: that stays a human
review (the contact sheet and the light demo), see the guide, section 8.
"""
import json, sys, os
from collections import deque
import numpy as np
from PIL import Image

# 2026-12-23: floor brightness band widened to 70 (dark soil) and saturation to 0.35 (grass, dirt)
# when the outdoor tiles were added. Calibrated on stone, grass, dirt, cobble and soil only.
# thresholds. The style bands were set from the first accepted set (2026-12-23, three kinds,
# one stone, one brick, one chair) with a wide margin: treat them as a starting point and
# adjust when the set grows.
SPEC = {
    "floor": {"size": (256, 128), "lum": (70, 165), "sat": 0.35, "seam_max": 1.25},   # floor: across the seam / change over the same distance inside the tile
    "wall":  {"size": (129, 320), "lum": (35, 100), "sat": 0.30, "seam_max": 6.0},
    "obj":   {"lum": (55, 150), "sat": 0.45},
}
OBJ_HEIGHT = {"chair": 140}          # px at double size, from the size table in the guide
OBJ_HEIGHT_TOL = 0.04
MANIFEST_FIELDS = ("source", "tool", "licence", "created")

def kind_of(name):
    for k in SPEC:
        if name.startswith(k + "_"):
            return k
    return None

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

def check_floor(img):
    r = {}; a = img[:, :, 3]; h, w = a.shape
    out = (a > 16) & ~diamond(w, h, 0.03)
    inn = (a >= 250)[diamond(w, h, -0.04)]
    r["outside_diamond"] = (float(out.mean()), out.mean() <= 0.002)
    r["fills_diamond"] = (float(inn.mean()), inn.mean() >= 0.99)
    rgb = img[:, :, :3].astype(float)
    def at(p): return rgb[int(round(p[1])), int(round(p[0]))]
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
    def shift_of(s, e): return (128, 64) if s[0] == 128 else (-128, 64)
    s1 = seam((128, 127), (255, 64), (-0.447, -0.894), (0.447, 0.894))
    s2 = seam((0, 64), (127, 127), (0.447, -0.894), (-0.447, 0.894))
    sc = max(s1, s2)
    r["seam_to_neighbours"] = (sc, sc <= SPEC["floor"]["seam_max"])
    return r

def wall_mask(w, h, left):
    y, x = np.mgrid[0:h, 0:w]
    yb = (319 - x * 0.5) if left else (255 + x * 0.5)
    return (y <= yb) & (y > yb - 256)

def check_wall(img, name):
    r = {}; a = img[:, :, 3]; h, w = a.shape; left = "_left_" in name
    m = wall_mask(w, h, left)
    out = ((a > 16) & ~wall_mask(w, h, left) & ~np.roll(m, 1, 0) & ~np.roll(m, -1, 0)).mean()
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

def check_obj(img, name):
    r = {}; a = img[:, :, 3]; h, w = a.shape
    for key, want in OBJ_HEIGHT.items():
        if key in name:
            ok = abs(h - want) <= want * OBJ_HEIGHT_TOL
            r["height_vs_table"] = (h, ok)
    r["not_in_size_table"] = (0, True) if not any(k in name for k in OBJ_HEIGHT) else None
    sz = components(a >= 128)
    r["one_piece"] = (float(max(sz) / sum(sz)) if sz else 0, bool(sz) and max(sz) / sum(sz) >= 0.9995)
    # halo: pixels in the 2 px band just inside the edge compared with the body
    body = a >= 250
    inner = body.copy()
    for _ in range(2):
        inner = inner & np.roll(inner, 1, 0) & np.roll(inner, -1, 0) & np.roll(inner, 1, 1) & np.roll(inner, -1, 1)
    band = body & ~inner
    lum = (0.299 * img[:, :, 0] + 0.587 * img[:, :, 1] + 0.114 * img[:, :, 2]).astype(float)
    if band.any() and inner.any():
        d = lum[band].mean() - lum[inner].mean()
        r["no_light_halo"] = (float(d), d <= 30)
    r["aspect"] = (round(w / h, 2), 0.3 <= w / h <= 1.3)
    return r

def main():
    args = [x for x in sys.argv[1:] if not x.startswith("--")]
    folder = args[0]
    sheet = sys.argv[sys.argv.index("--sheet") + 1] if "--sheet" in sys.argv else None
    man = json.load(open(os.path.join(folder, "manifest.json"), encoding="utf-8"))
    files = sorted(f for f in os.listdir(folder) if f.endswith(".png"))
    bad = 0; imgs = []
    for f in files:
        k = kind_of(f); res = {}
        im = Image.open(os.path.join(folder, f)); res["rgba"] = (im.mode, im.mode == "RGBA")
        if k is None:
            res["known_kind"] = (f, False)
        else:
            a = np.asarray(im.convert("RGBA")); imgs.append((f, im.convert("RGBA")))
            want = SPEC[k].get("size")
            if want: res["size"] = (im.size, im.size == want)
            if k == "floor" and (not want or im.size == want): res.update(check_floor(a))
            if k == "wall" and im.size == want: res.update(check_wall(a, f))
            if k == "obj": res.update(check_obj(a, f))
            lum, sat = lum_sat(a); lo, hi = SPEC[k]["lum"]
            res["brightness"] = (round(lum), lo <= lum <= hi)
            res["saturation"] = (round(sat, 2), sat <= SPEC[k]["sat"])
        m = man.get(f, {}); miss = [x for x in MANIFEST_FIELDS if not m.get(x)]
        if not (m.get("seed") is not None or m.get("prompt_file")): miss.append("seed/prompt")
        res["manifest"] = (",".join(miss) or "ok", not miss)
        res = {a: b for a, b in res.items() if b is not None}
        fails = [a for a, (v, ok) in res.items() if not ok]
        bad += bool(fails)
        print(("FAIL " if fails else "ok   ") + f.ljust(30) + "  " + "  ".join(
            f"{a}={v if not isinstance(v, float) else round(v, 3)}{'' if ok else '!'}" for a, (v, ok) in res.items()))
    # wall pieces next to each other must match where they touch
    for side in ("left", "right"):
        parts = sorted(f for f in files if f.startswith(f"wall_{side}_"))
        for a, b in zip(parts, parts[1:]):
            A = np.asarray(Image.open(os.path.join(folder, a)).convert("RGBA")).astype(float)
            B = np.asarray(Image.open(os.path.join(folder, b)).convert("RGBA")).astype(float)
            off = 64 if side == "left" else -64
            rows = [r for r in range(8, 312) if 0 <= r + off < 320 and A[r, 128, 3] > 250 and B[r + off, 0, 3] > 250]
            d = float(np.mean([np.abs(A[r, 128, :3] - B[r + off, 0, :3]).mean() for r in rows])) if rows else 999
            ok = d <= SPEC["wall"]["seam_max"]; bad += (not ok)
            print(("ok   " if ok else "FAIL ") + f"{a} -> {b}".ljust(30) + f"  seam={round(d, 2)}{'' if ok else '!'}")
    if sheet and imgs:
        S = 2
        cw = max(i.width for _, i in imgs) + 20; chh = max(i.height for _, i in imgs) + 20
        cols = 6; rows = (len(imgs) + cols - 1) // cols
        canvas = Image.new("RGB", (cols * cw * 1, rows * chh * 2), (18, 18, 26))
        for n, (f, i) in enumerate(imgs):
            x, y = (n % cols) * cw + 10, (n // cols) * chh * 2 + 10
            canvas.paste(i, (x, y), i)
            light = Image.new("RGB", i.size, (225, 225, 225)); light.paste(i, (0, 0), i)
            canvas.paste(light, (x, y + chh))
        canvas.save(sheet)
    print("\nRESULT:", "FAIL" if bad else "all passed", f"({bad} with problems)")
    sys.exit(1 if bad else 0)

if __name__ == "__main__":
    main()
