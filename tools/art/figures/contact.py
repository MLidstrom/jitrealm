"""Puts people together from out/ as the game does, and lays them out to look at:
contact.png (walk, front and back), combinations.png (what a new character can be made of: no hats, those are bought in the shop) and floors.png."""
import json, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont
here = os.path.dirname(os.path.abspath(__file__)); J = os.path.join
F = json.load(open(J(here, "out", "figures.json"), encoding="utf-8")); pics = {}
INK = np.array([15, 10, 9], float)
rgb = lambda h: np.array([int(h[i:i+2], 16) for i in (1, 3, 5)], float)

def ramp(dye):
    dark, mid, light = map(rgb, dye); x = [0, 14, 38, 140, 232, 255]; y = [INK*.6, INK, dark, mid, light, light+(255-light)*.4]
    return np.stack([np.interp(np.arange(256), x, [c[k] for c in y]) for k in range(3)], 1)

def picture(f):
    if f not in pics: pics[f] = np.array(Image.open(J(here, "out", f)).convert("RGBA")).astype(float)
    return pics[f]

def compose(look):
    """look: body, skin, face, hair (style, colour), and for each kind of garment (part, main, trim). Gives the frames in a row."""
    b = F["bodies"][look["body"]]; w, h = F["frame"]["w"], F["frame"]["h"]; H = F["head"]
    worn = [("body", None, None), (f"face_{b['sex']}_{look.get('face', 1)}", None, None)]
    hair = look.get("hair"); worn += [(hair[0], None, None)] if hair else []
    worn += [(look["beard"], None, None)] if look.get("beard") else []
    worn += [(*g, "linen")[:3] for g in look["wear"]]
    hat = any(F["parts"][n]["kind"] == "hat" for n, *_ in worn); todo = []
    for name, main, trim in worn:
        part = F["parts"][name]
        for i, r in enumerate(part["rows"]):
            if r.get("when") not in (None, "hat" if hat else "bare"): continue
            dye = {"skin": F["dyes"]["skin"][look["skin"]], "hair": F["dyes"]["hair"][hair[1] if hair else look.get("brows", "grey")],
                   "main": main and F["dyes"]["cloth"][main], "trim": trim and F["dyes"]["cloth"][trim], "linen": F["dyes"]["cloth"]["linen"], None: None}[r["dye"]]
            todo.append((part, i, r["slot"], dye))
    out = np.zeros((h, w*len(b["head"]), 4))        # premultiplied
    for k in range(len(b["head"])):
        view = "front" if k < 5 or k in (10, 12, 13, 16, 17, 18) else "back"; order = F["order"][view]
        for part, i, slot, dye in sorted((t for t in todo if t[2] in order), key=lambda t: (order.index(t[2]), F["kinds"].index(t[0]["kind"]))):
            head = part["on"] == "head"; bx, by, bw, bh = part["rows"][i]["box"]; n = k if not head else int(view == "back")
            src = picture(part["file"] if head else part["files"][look["body"]])[part["rows"][i]["at"]:][:bh, n*part["wide"]:n*part["wide"]+bw]
            x, y = (b["head"][k][0]-H["x"]+bx, b["head"][k][1]-H["y"]+by) if head else (bx, by)
            sx, sy = max(0, -x), max(0, -y); src = src[sy:h-y, sx:w-x]; ch, cw = src.shape[:2]
            c = ramp(dye)[src[..., 0].astype(int)] if dye else src[..., :3]; a = src[..., 3:]/255
            to = out[max(0, y):max(0, y)+ch, k*w+max(0, x):k*w+max(0, x)+cw]
            to[..., :3] = c*a+to[..., :3]*(1-a); to[..., 3:] = a*255+to[..., 3:]*(1-a)
    # soft shadows outside the figure go, and a dark line is drawn round the whole of it
    a = out[..., 3:]/255; cut = np.clip(a*3.2-2.2, 0, 1); col = np.where(a > 0, out[..., :3]/np.maximum(a, 1e-6), 0); line = np.zeros_like(a)
    for dx, dy, s in [(0, 0, 1), (1, 0, 1), (-1, 0, 1), (0, 1, 1), (0, -1, 1), (1, 1, .75), (1, -1, .75), (-1, 1, .75), (-1, -1, .75), (2, 0, .3), (-2, 0, .3), (0, 2, .3), (0, -2, .3)]:
        line = np.maximum(line, s*np.roll(cut, (dy, dx), (0, 1)))
    alpha = cut+line*(1-cut); c = (col*cut+np.array([19, 11.5, 10])*line*(1-cut))/np.maximum(alpha, 1e-6)
    return Image.fromarray(np.dstack([c, alpha*255]).clip(0, 255).astype(np.uint8), "RGBA")

PEOPLE = {
    "farmer in parts": dict(body="man_normal", skin="tan", hair=("short", "brown"), beard="full_beard", wear=[("trousers", "brown"), ("boots", "leather"), ("tunic", "green"), ("belt",None), ("scarf", "red")]),
    "man, shirt, no beard": dict(body="man_normal", skin="fair", hair=("short", "blond"), wear=[("trousers", "grey"), ("boots", "leather"), ("shirt", "linen"), ("belt", None)]),
    "hat from the shop, man": dict(body="man_normal", skin="tan", face=2, hair=("short", "brown"), beard="full_beard", wear=[("trousers", "brown"), ("boots", "leather"), ("tunic", "green"), ("belt", None), ("straw_hat", "straw", "leather")]),
    "Greta": dict(body="woman_stout", skin="tan", face=2, hair=('cropped', 'grey'), beard=None, wear=[("trousers","brown"),("boots","leather"),("rolled_shirt","grey"),("apron","leather")]),
    "Bertram": dict(body="man_stout", skin="fair", face=3, hair=('short', 'red'), beard='braided_beard', wear=[("trousers","brown"),("boots","leather"),("rolled_shirt","linen"),("apron","leather")]),
    "Barnaby": dict(body="man_stout", skin="fair", face=3, hair=('balding', 'grey'), beard='mustache', wear=[("trousers","grey"),("boots","leather"),("shirt","blue"),("apron","leather"),("round_glasses",None)]),
    "Cornelius": dict(body="man_slim", skin="pale", face=4, hair=('balding', 'white'), beard=None, wear=[("trousers","grey"),("boots","brown"),("shirt","linen"),("round_glasses",None),("eyeshade","green")]),
    "Maren": dict(body="woman_slim", skin="fair", face=2, hair=('braid', 'grey'), beard=None, wear=[("skirt","brown"),("boots","leather"),("shirt","grey"),("key_belt",None),("cloak","green")]),
    "woman, satchel, curly hair": dict(body="woman_normal", skin="olive", face=3, hair=('curly', 'black'), beard=None, wear=[("skirt","plum"),("boots","leather"),("shirt","linen"),("satchel",None)]),
    "woman, stout, bun": dict(body="woman_stout", skin="dark", face=4, hair=('bun', 'sandy'), beard=None, wear=[("skirt","red"),("boots","leather"),("shirt","yellow"),("belt",None)]),
    "man, slim, stubble": dict(body="man_slim", skin="brown", face=1, hair=('curly', 'brown'), beard='stubble', wear=[("trousers","blue"),("boots","leather"),("tunic","plum"),("satchel",None)]),
    "man, bald": dict(body="man_normal", skin="brown", wear=[("trousers", "grey"), ("boots", "leather"), ("shirt", "blue")]),
    "woman, loose hair": dict(body="woman_normal", skin="fair", hair=("loose", "auburn"), wear=[("skirt", "blue"), ("boots", "leather"), ("shirt", "linen")]),
    "woman, braid": dict(body="woman_normal", skin="brown", hair=("braid", "black"), wear=[("skirt", "red"), ("boots", "brown"), ("shirt", "yellow")]),
    "woman, trousers, tunic": dict(body="woman_normal", skin="tan", face=2, hair=("short", "grey"), wear=[("trousers", "grey"), ("boots", "leather"), ("tunic", "plum"), ("belt", None)]),
    "hat from the shop, woman": dict(body="woman_normal", skin="dark", hair=("loose", "black"), wear=[("skirt", "green"), ("boots", "leather"), ("shirt", "linen"), ("straw_hat", "straw", "red")]),
}
if __name__ == "__main__":
    font = ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf", 15); rows = list(PEOPLE.items())
    im = Image.new("RGBA", (1300, 266*(len(rows)+1)), "#4b4744"); d = ImageDraw.Draw(im)
    old = [Image.open(J(here, "png", f"char_villager_{v}_right_{m}.png")).convert("RGBA") for v in ("front", "back") for m in ("idle", "walk")]
    d.text((8, 2), "the farmer before, drawn whole", font=font, fill="white")
    for x, o in zip((0, 128, 640, 768), old): im.alpha_composite(o, (x+8, 22))
    for i, (n, l) in enumerate(rows): d.text((8, 266*(i+1)+2), n, font=font, fill="white"); im.alpha_composite(compose(l), (8, 266*(i+1)+22))
    im.convert("RGB").save(J(here, "contact.png"), optimize=True)

    # every combination, standing, from the front and from behind
    font = ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf", 13); from itertools import product
    im = Image.new("RGBA", (6*200, 4*250), "#4b4744"); d = ImageDraw.Draw(im); hues = ["auburn", "blond", "black"]
    for n, (body, top, low, hair) in enumerate(product(("man_normal", "woman_normal"), ("shirt", "tunic"), ("trousers", "skirt"), ("short", "loose", "braid"))):
        i, j = n % 6, n//6; l = dict(body=body, skin=["fair", "tan", "brown", "dark"][n % 4], hair=(hair, hues[n % 3]), face=1+n//3 % 2, beard="full_beard" if n % 5 == 0 else None,
            wear=[(low, "grey" if top == "tunic" else "blue"), ("boots", "leather"), (top, "red" if top == "tunic" else "linen")])
        s = compose(l); d.text((i*200+6, j*250), f"{body[:-7]} {top} {low} {hair}", font=font, fill="white")
        for q, k in enumerate((0, 5)): im.alpha_composite(s.crop((k*128+14, 0, k*128+114, 240)), (i*200+q*98, j*250+10))
    im.convert("RGB").save(J(here, "combinations.png"), optimize=True)
    # on cobbles and on planks, in all four directions, at the size of the game (1.36)
    mat = J(here, "..", "..", "..", "web", "static", "assets", "materials"); W, Hh = 1500, 860; im = Image.new("RGBA", (W, Hh))
    for q, floor in enumerate(("floor_cobble", "floor_wood")):
        sheet = Image.open(J(mat, floor+".png")).convert("RGBA"); half = Image.new("RGBA", (W, Hh//2)); n = 4 if q == 0 else 8
        for x in range(-6, 14):
            for y in range(-6, 14):
                t = sheet.crop((2+132*((x*3+y*5) % n), 2, 130+132*((x*3+y*5) % n), 130)).resize((512, 512), Image.LANCZOS); cx, cy = W//2+(x-y)*128, -260+(x+y)*64
                if -300 < cx < W+300 and -200 < cy < Hh//2+50: half.alpha_composite(t.transform((W, Hh//2), Image.AFFINE, (2, 4, -2*cx-4*cy, -2, 4, 2*cx-4*cy), Image.BICUBIC))
        for i, l in enumerate(PEOPLE.values()):
            k = (0, 5, 1, 6, 0, 3, 5)[(i+q) % 7]; f = compose(l).crop((k*128, 0, k*128+128, 240)); f = f.transpose(Image.FLIP_LEFT_RIGHT) if (i+q) % 2 else f
            sh = Image.new("RGBA", half.size); ImageDraw.Draw(sh).ellipse((110+i*205-50, 350, 110+i*205+50, 398), fill=(0, 0, 0, 90)); half.alpha_composite(sh)
            half.alpha_composite(f.resize((174, 326), Image.LANCZOS), (110+i*205-87, 374-300))
        im.alpha_composite(half, (0, q*Hh//2))
    im.convert("RGB").save(J(here, "floors.png"), optimize=True)
