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

def inside(b, name, frame, px):
    """Whether the cloth is painted within what the client bends it by (people.cloth)."""
    F = p.Fig(Doc(p.W, p.H), b, *frame); h = p.hull(F.around(name)); ys, xs = np.where(px[..., 3] > 190); out = np.zeros(len(xs))
    for (x0, y0), (x1, y1) in zip(h, h[1:]+h[:1]): out = np.maximum(out, ((y1-y0)*(xs+.5-x0)-(x1-x0)*(ys+.5-y0))/max(1e-6, np.hypot(x1-x0, y1-y0)))
    return out.max(initial=0)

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
                    r = dict(slot=slot, dye=dye, **({"when": when} if when else {}), **({"keys": list(p.KEYED[slot])} if slot in p.KEYED else {}))
                    # What is drawn in one pose only is empty in the others
                    if key: fr = [g if n//2 in p.KEYED.get(slot, (0,)) else "" for n, g in enumerate(fr)]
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
        fw = p.W if part["on"] == "body" else p.HW; top = 0; n = images[names[0]][0].shape[1]//fw; cols = []
        for i, r in enumerate(part["rows"]):
            seen = np.any([images[f][i].reshape(-1, n, fw, 4)[..., 3].any(1) for f in names], 0); ys, xs = np.where(seen)
            r["box"] = [int(v) for v in (xs.min(), ys.min(), xs.max()+1-xs.min(), ys.max()+1-ys.min())]; r["at"] = top; top += r["box"][3]
            # Next to each other: front and back for each pose that it is drawn in
            cols.append([k*2+v for k in r.get("keys", [0]) for v in (0, 1)] if n > 2 else [0, 1])
        wide = max(r["box"][2]*len(c) for r, c in zip(part["rows"], cols))
        for f in names:
            sheet = np.zeros((top, wide, 4), np.uint8)
            for i, r in enumerate(part["rows"]):
                x, y, w, h = r["box"]
                for j, k in enumerate(cols[i]): sheet[r["at"]:r["at"]+h, j*w:j*w+w] = images[f][i][y:y+h, k*fw+x:k*fw+x+w]
            # what keeps its colours is small and fine; the grey loses nothing to be seen
            how = dict(lossless=True) if any(r["dye"] is None for r in part["rows"]) else dict(quality=90)
            saves.append(pool.submit(Image.fromarray(sheet).save, J(out, f+".webp"), method=6, **how))
    for s in saves: s.result()
    size = sum(os.path.getsize(J(out, f)) for f in os.listdir(out))
    # Everything that the client bends the parts by: the measures of the bodies, the poses, and what the cloth goes round
    two = lambda f: {v: f(v) for v in ("front", "back")}; short = lambda o: round(o, 3) if isinstance(o, float) else {k: short(v) for k, v in o.items()} if isinstance(o, dict) else [short(v) for v in o] if isinstance(o, (list, tuple)) else o
    def body(b):
        figs = {f: p.Fig(Doc(p.W, p.H), b, *f) for f in p.FRAMES}
        return dict(sex=b["sex"], head=two(lambda v: [round(c) for c in figs[v, None].head()]), origin=two(lambda v: [short([figs[v, k].P.ox, figs[v, k].P.oy]) for k in p.KEYS]),
                    **{k: b[k] for k in ("up", "sh", "hl", "arm", "leg")}, cloth=short(p.cloth(b)))
    worst = 0
    for name, part in parts.items():
        for i, r in enumerate(part["rows"]):
            if r["slot"] not in ("hips", "apron", "cape"): continue
            r["cloth"] = p.CLOTH_OF.get(name, name)
            for bn, b in p.BODIES.items():
                for n, f in enumerate(p.FRAMES):
                    if n//2 in r["keys"]: worst = max(worst, inside(b, r["cloth"], f, images[f"{name}_{bn}"][i][:, n*p.W:(n+1)*p.W]))
    print(f"cloth is painted at most {worst:.1f} px outside its shape"); assert worst < 3.5
    man = dict(frame=dict(w=p.W, h=p.H), poses=short(p.poses()), head=dict(w=p.HW, h=p.HH, x=p.HX, y=p.HY), order=p.ORDER, kinds=p.KINDS,
               bodies={bn: body(b) for bn, b in p.BODIES.items()}, parts=parts, dyes=DYES)
    json.dump(man, open(J(out, "figures.json"), "w", encoding="utf-8", newline="\n"), separators=(",", ":"))
    print(len(files), "files,", size//1024, "KB")
    if "--game" in sys.argv:
        for f in os.listdir(out): shutil.copy(J(out, f), game)

if __name__ == "__main__": main()
