"""Item icons for the clothes, 64 x 64, cut from the pictures of the figures so that the two always look alike.

python clothes_icons.py   writes to web/static/assets/icons/ and shows them side by side in clothes_icons.png"""
import json, os
import numpy as np
from PIL import Image
from contact import ramp
from dyes import DYES

here = os.path.dirname(os.path.abspath(__file__)); J = os.path.join
assets = J(here, "..", "..", "..", "web", "static", "assets"); game = J(assets, "figures")
F = json.load(open(J(game, "figures.json"), encoding="utf-8"))
ICONS = dict(shirt=("blue",), skirt=("plum",), trousers=("brown",), boots=("leather",), scarf=("red",), belt=(), straw_hat=("straw", "red"),
             apron=("leather",), cloak=("green",), satchel=(), key_belt=(), eyeshade=("green",))
SIZE, EDGE = 64, 3

def icon(name, colours):
    """The garment alone as it is worn by the man standing still, seen from the front."""
    part = F["parts"][name]; order = F["order"]["front"]; w, h = F["frame"]["w"], F["frame"]["h"]
    sheet = np.array(Image.open(J(game, part.get("file") or part["files"]["man_normal"])).convert("RGBA")).astype(float)
    out = Image.new("RGBA", (w, h))
    for r in sorted((r for r in part["rows"] if r["slot"] in order), key=lambda r: order.index(r["slot"])):
        x, y, bw, bh = r["box"]; px = sheet[r["at"]:r["at"]+bh, :bw].copy()
        if r["dye"]:
            dye = colours[1] if r["dye"] == "trim" else colours[0] if r["dye"] == "main" else r["dye"]
            px[..., :3] = ramp(DYES["cloth"][dye])[px[..., 0].astype(int)]
        out.alpha_composite(Image.fromarray(px.round().clip(0, 255).astype(np.uint8)), (x, y))
    out = out.crop(out.getchannel("A").point(lambda a: 255*(a > 20)).getbbox())
    k = (SIZE-2*EDGE)/max(out.size); out = out.convert("RGBa").resize([max(1, round(s*k)) for s in out.size], Image.LANCZOS).convert("RGBA")
    im = Image.new("RGBA", (SIZE, SIZE)); im.alpha_composite(out, ((SIZE-out.width)//2, (SIZE-out.height)//2))
    return im

if __name__ == "__main__":
    show = Image.new("RGBA", (len(ICONS)*80, 80), "#26232a")
    for i, (name, colours) in enumerate(ICONS.items()):
        im = icon(name, colours); im.save(J(assets, "icons", name+".png"), optimize=True); show.alpha_composite(im, (i*80+8, 8))
    show.convert("RGB").save(J(here, "clothes_icons.png"), optimize=True)
