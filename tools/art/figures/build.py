"""Draws every part of people.py, and writes the picture files and figures.json for the game.

python build.py           draws and writes to out/
python build.py --game    also copies to web/static/assets/figures/"""
import json, os, shutil, subprocess, sys
import numpy as np
from PIL import Image
import people as p
from concurrent.futures import ThreadPoolExecutor
from lib import Doc
from dyes import DYES

here = os.path.dirname(os.path.abspath(__file__)); J = os.path.join
svg, work, out = J(here, "work", "parts_svg"), J(here, "work", "parts_png"), J(here, "out")
game = J(here, "..", "..", "..", "web", "static", "assets", "figures")
HAT_LINE = -13          # above this hair is under the hat

def strip(frames, w, h, defs, clip=None):
    """The frames side by side, each in a box of its own so that nothing runs over into the next."""
    body = "".join(f'<g transform="translate({i*w} 0)"><g clip-path="url(#{"hatline" if clip else "box"})">{g}</g></g>' for i, g in enumerate(frames))
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{w*len(frames)}" height="{h}" viewBox="0 0 {w*len(frames)} {h}"><defs>'
            f'<clipPath id="box"><rect width="{w}" height="{h}"/></clipPath><clipPath id="hatline"><rect y="{p.HY+HAT_LINE}" width="{w}" height="{h}"/></clipPath>{"".join(defs.values())}</defs>{body}</svg>')

def layers(draw, frames, w, h):
    """{slot: strip} of one drawing function over all frames."""
    D = Doc(w, h); got = [draw(D, f) for f in frames]
    return {s: [g.get(s, "") for g in got] for s in dict.fromkeys(s for g in got for s in g)}, D.defs

def main():
    for d in (svg, work, out): shutil.rmtree(d, ignore_errors=True); os.makedirs(d)
    files, parts = {}, {}
    def add(name, file, kind, fns, frames, w, h, call, key=None):
        rows = []
        for n, (fn, dye) in enumerate(fns):
            strips, defs = layers(lambda D, f: call(fn, D, f), frames, w, h)
            for slot, fr in strips.items():
                for when in (("bare", "hat") if kind == "hair" else (None,)):
                    r = dict(slot=slot, dye=dye, **({"when": when} if when else {}))
                    open(J(svg, f"{file}.{len(rows):02}.svg"), "w", encoding="utf-8", newline="\n").write(strip(fr, w, h, defs, when == "hat"))
                    rows.append(r)
        files[file] = (rows, w*len(frames), h)
        e = parts.setdefault(name, dict(kind=kind, on="body" if key else "head", rows=rows))
        assert e["rows"] == rows, f"{file}: other rows than the same part on another body"
        if key: e.setdefault("files", {})[key] = file+".webp"
        else: e["file"] = file+".webp"
    for bn, b in p.BODIES.items():
        for name, (kind, fns) in p.ON_BODY.items():
            add(name, f"{name}_{bn}", kind, fns, p.FRAMES, p.W, p.H, lambda fn, D, f: fn(p.Fig(D, b, *f)), bn)
    for name, (kind, fns) in p.ON_HEAD.items():
        add(name, name, kind, fns, (True, False), p.HW, p.HH, lambda fn, D, f: fn(D, f))
    subprocess.run(["node", J(here, "render.mjs"), svg, work], check=True)

    # what each row of a part covers, over all its frames and all bodies: only that is saved
    def read(job):
        file, i, dye, w, h = job
        im = Image.open(J(work, f"{file}.{i:02}.png")).convert("RGBA").convert("RGBa").resize((w, h), Image.LANCZOS).convert("RGBA")
        if dye: a = im.getchannel("A"); g = im.convert("L"); im = Image.merge("RGBA", (g, g, g, a))
        px = np.array(im); px[px[..., 3] < 4] = 0; return px
    jobs = [(file, i, r["dye"], w, h) for file, (rows, w, h) in files.items() for i, r in enumerate(rows)]
    images = {file: [] for file in files}; saves = []; pool = ThreadPoolExecutor(6)
    for job, px in zip(jobs, pool.map(read, jobs)): images[job[0]].append(px)
    for part in parts.values():
        names = [f[:-5] for f in (part["files"].values() if part["on"] == "body" else [part["file"]])]
        fw = p.W if part["on"] == "body" else p.HW; top = 0; n = images[names[0]][0].shape[1]//fw
        for i, r in enumerate(part["rows"]):
            seen = np.any([images[f][i].reshape(-1, n, fw, 4)[..., 3].any(1) for f in names], 0); ys, xs = np.where(seen)
            r["box"] = [int(v) for v in (xs.min(), ys.min(), xs.max()+1-xs.min(), ys.max()+1-ys.min())]; r["at"] = top; top += r["box"][3]
        wide = max(r["box"][2] for r in part["rows"])
        for f in names:
            sheet = np.zeros((top, wide*n, 4), np.uint8)
            for i, r in enumerate(part["rows"]):
                x, y, w, h = r["box"]
                for k in range(n): sheet[r["at"]:r["at"]+h, k*wide:k*wide+w] = images[f][i][y:y+h, k*fw+x:k*fw+x+w]
            # what keeps its colours is small and fine; the grey loses nothing to be seen
            how = dict(lossless=True) if any(r["dye"] is None for r in part["rows"]) else dict(quality=90)
            saves.append(pool.submit(Image.fromarray(sheet).save, J(out, f+".webp"), method=6, **how))
        part["wide"] = wide
    for s in saves: s.result()
    size = sum(os.path.getsize(J(out, f)) for f in os.listdir(out))
    heads = {bn: [[round(c) for c in p.Fig(Doc(p.W, p.H), b, *f).head()] for f in p.FRAMES] for bn, b in p.BODIES.items()}
    man = dict(frame=dict(w=p.W, h=p.H, foot=p.H-p.AY, seat=p.seat_at("front", "sit"),
             lowering={v: [p.seat_at(v, k) for k in ("bend", "crouch")] for v in ("front", "back")}, ground={v: [p.ground_at(v, k) for k in p.GROUND] for v in ("front", "back")}), head=dict(w=p.HW, h=p.HH, x=p.HX, y=p.HY), order=p.ORDER, kinds=p.KINDS,
               bodies={bn: dict(sex=b["sex"], head=heads[bn]) for bn, b in p.BODIES.items()}, parts=parts, dyes=DYES)
    json.dump(man, open(J(out, "figures.json"), "w", encoding="utf-8", newline="\n"), separators=(",", ":"))
    print(len(files), "files,", size//1024, "KB")
    if "--game" in sys.argv:
        for f in os.listdir(out): shutil.copy(J(out, f), game)

if __name__ == "__main__": main()
