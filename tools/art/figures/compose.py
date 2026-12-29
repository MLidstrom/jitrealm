"""Scales the 4x renders down, builds the walk strips, sheet.png and in_scene.png."""
import os, glob, json
from PIL import Image, ImageDraw, ImageFont, ImageFilter
here = os.path.dirname(os.path.abspath(__file__)); J = os.path.join
mat = J(here, "..", "..", "..", "web", "static", "assets", "materials")
png = J(here, "png"); os.makedirs(png, exist_ok=True)
def down(im, k=4): return im.convert("RGBa").resize((im.width//k, im.height//k), Image.LANCZOS).convert("RGBA")
A = {os.path.basename(f)[:-4]: Image.open(f).convert("RGBA") for f in glob.glob(J(here, "work", "*.png"))}
S = {n: down(i) for n, i in A.items()}
AN = {"villager": (64, 221), "player": (64, 221), "cat": (64, 92)}; V = ("front", "back")
for n, i in S.items():
    if "_walk_" not in n: i.save(J(png, n+".png"), optimize=True)
for c in AN:
    for v in V:
        fr = [S[f"char_{c}_{v}_right_walk_{k}"] for k in range(4)]; w, h = fr[0].size
        st = Image.new("RGBA", (w*4, h))
        for k, f in enumerate(fr): st.paste(f, (k*w, 0))
        st.save(J(png, f"char_{c}_{v}_right_walk.png"), optimize=True)
        json.dump(dict(frames=4, w=w, h=h, fps=8, loop=True), open(J(png, f"char_{c}_{v}_right_walk.json"), "w"))
font = lambda s: ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf", s)
flip = lambda i: i.transpose(Image.FLIP_LEFT_RIGHT)
ICON = ["weapon", "shield", "ring", "light", "coins", "food", "key", "book", "armor", "drink", "item", "bucket"]

# --- sheet
sh = Image.new("RGBA", (1420, 1700), "#26232a"); d = ImageDraw.Draw(sh)
def text(x, y, s, z=15, c="#d8d0c4"): d.text((x, y), s, font=font(z), fill=c)
text(24, 14, "JitRealm: trial art drawn as SVG (100 %)", 22, "#ffffff")
y = 56
for c in ("villager", "player", "cat"):
    for m in (0, 1):
        x = 24; h = S[f"char_{c}_front_right_idle"].height
        for v in V:
            nm = f"{c}, {'down' if v=='front' else 'up'}-{'left (mirrored)' if m else 'right'}"
            text(x, y, nm+": standing | walk 1 to 4")
            for j, n in enumerate(["idle"]+[f"walk_{k}" for k in range(4)]):
                im = S[f"char_{c}_{v}_right_{n}"]; sh.alpha_composite(flip(im) if m else im, (x+j*132+(12 if j else 0), y+24))
            gy = y+24+AN[c][1]; d.line((x, gy, x+5*132+4, gy), fill=(120, 110, 120, 90))
            x += 695
        y += h+36
text(24, y, "Icons, 64 x 64 (100 %)"); 
for i, n in enumerate(ICON): sh.alpha_composite(S["icon_"+n], (24+i*106, y+28)); text(24+i*106, y+98, n, 13)
sh.convert("RGB").crop((0, 0, 1420, y+126)).save(J(here, "sheet.png"), optimize=True)

# --- scene
W, H = 1500, 1180; sc = Image.new("RGBA", (W, H), "#17141a"); OX, OY = 720, 130
fl = Image.open(J(mat, "floor_wood.png")).convert("RGBA"); q = 2
def cell(x, y): return OX+(x-y)*128, OY+(x+y)*64      # top corner of a cell
floor = Image.new("RGBA", (W, H))
for gx in range(5):
    for gy in range(5):
        v = (gx*7+gy*13+gx*gy) % 8; t = fl.crop((2+132*v, 2, 130+132*v, 130)).resize((512, 512), Image.LANCZOS)
        cx, cy = cell(gx, gy)
        # screen (sx,sy) -> texture (u,v): u along x, v along y
        k = 512/256
        im = t.transform((W*1, H*1), Image.AFFINE, (k, 2*k, -k*cx-2*k*cy, -k, 2*k, k*cx-2*k*cy), Image.BICUBIC)
        floor.alpha_composite(im)
sc.alpha_composite(floor)
obj = json.load(open(J(mat, "objects.json")))["objects"]
def shadow(cx, cy, rx, ry, a=120):
    l = Image.new("RGBA", (W, H)); ImageDraw.Draw(l).ellipse((cx-rx, cy-ry, cx+rx, cy+ry), fill=(8, 4, 6, a)); sc.alpha_composite(l.filter(ImageFilter.GaussianBlur(5)))
items = []
def furn(n, x, y, back=False):
    o = obj[n]; f = o["back"] if back else o["frame"]; im = Image.open(J(mat, o["image"])).convert("RGBA").crop((f["x"], f["y"], f["x"]+f["w"], f["y"]+f["h"]))
    cx, cy = cell(x, y); items.append((x+y, im, cx-f["w"]//2, cy+o["base"]-f["h"], (cx, cy+4, f["w"]*.42, f["w"]*.2)))
def fig(c, v, x, y, m=False, n="idle"):
    im = S[f"char_{c}_{v}_right_{n}"]; ax, ay = AN[c]; cx, cy = cell(x, y)
    if m: im = flip(im); ax = im.width-ax
    items.append((x+y, im, cx-ax, cy-ay, (cx, cy, 32 if c != "cat" else 34, 15 if c != "cat" else 13)))
furn("table", 1.7, 1.5); furn("chair", 1.5, 3.5); furn("barrel", 3.5, .6); furn("chest", .6, 3.6)
fig("villager", "front", 2.55, 3.05); fig("cat", "front", 3.5, 2.2); fig("player", "back", 2.4, 4.55); fig("cat", "back", 3.2, 4.4); fig("player", "front", 4.5, 1.6, True); fig("cat", "front", 4.75, 2.9, True, "walk_1")
fig("villager", "front", 4.1, 3.75, False, "walk_0")
for _, im, x, y, s in sorted(items, key=lambda i: i[0]):
    shadow(*s); sc.alpha_composite(im, (int(x), int(y)))
d = ImageDraw.Draw(sc)
d.text((24, 16), "In the scene at art scale (cell 256 x 128). Furniture and floor: existing painted art. Figures: SVG.", font=font(20), fill="#e8e0d4")
y0 = 855
sc.paste("#221f26", (0, y0-12, W, H))
for i, n in enumerate(ICON):
    sc.alpha_composite(S["icon_"+n], (24+i*84, y0+48)); sc.alpha_composite(down(A["icon_"+n], 2), (24+i*122, y0+160))
d.text((24, y0+8), "Icons 100 %", font=font(17), fill="#e8e0d4"); d.text((24, y0+126), "Icons 200 % (redrawn from the SVG)", font=font(17), fill="#e8e0d4")
for i, n in enumerate(["chair", "barrel", "table", "chest"]):
    o = obj[n]; f = o["frame"]; im = Image.open(J(mat, o["image"])).convert("RGBA").crop((0, 0, f["w"], f["h"])); im.thumbnail((64, 64), Image.LANCZOS); sc.alpha_composite(im, (1080+i*84, y0+48+(64-im.height)//2))
d.text((1080, y0+8), "Painted furniture at icon size, to compare", font=font(17), fill="#e8e0d4")
sc.convert("RGB").save(J(here, "in_scene.png"), optimize=True)

# --- walk_preview.gif: figures moved exactly as far as a planted foot moves back (villager 23, cat 8 ground px a frame)
gif = []; pal = sh.convert("RGB").crop((0, 80, 1420, 760)).copy(); pal.paste(floor.convert("RGB").crop((600, 300, 900, 500)), (0, 0)); pal = pal.quantize(255, method=Image.MAXCOVERAGE)
for t in range(12):
    im = floor.crop((180, 200, 1260, 700)).convert("RGBA")
    for c, step, spots in (("villager", 23, (("front", 300, 220, 1), ("back", 400, 480, -1))), ("cat", 8, (("front", 680, 170, 1), ("back", 740, 380, -1)))):
        for v, x, y, sg in spots:
            r = S[f"char_{c}_{v}_right_walk_{t%4}"]; q = step*t*.7071; ax, ay = AN[c]; im.alpha_composite(r, (int(round(x+q-ax)), int(round(y+sg*q/2-ay))))
    gif.append(im.convert("RGB").quantize(palette=pal, dither=Image.NONE))
gif[0].save(J(here, "walk_preview.gif"), save_all=True, append_images=gif[1:], duration=125, loop=0)

# --- on_cobble.png: do the figures read on grey stone? Art scale, and below it half size, about as on screen
cb = Image.open(J(mat, "floor_cobble.png")).convert("RGBA"); W2, H2 = 1100, 560; cob = Image.new("RGBA", (W2, H2))
for gx in range(-3, 9):
    for gy in range(-3, 9):
        t = cb.crop((2+132*((gx*3+gy*5) % 4), 2, 130+132*((gx*3+gy*5) % 4), 130)).resize((512, 512), Image.LANCZOS); cx, cy = 550+(gx-gy)*128, -160+(gx+gy)*64
        cob.alpha_composite(t.transform((W2, H2), Image.AFFINE, (2, 4, -2*cx-4*cy, -2, 4, 2*cx-4*cy), Image.BICUBIC))
sc = cob
W, H = W2, H2
for c, v, m, n, x, y in (("villager", "front", 0, "idle", 130, 290), ("player", "front", 0, "idle", 290, 290), ("player", "back", 0, "walk_0", 450, 290), ("villager", "back", 1, "walk_2", 610, 290),
                         ("cat", "front", 0, "idle", 770, 280), ("cat", "back", 0, "walk_1", 930, 280), ("cat", "front", 1, "walk_2", 230, 450), ("cat", "back", 1, "idle", 420, 450), ("player", "front", 1, "walk_2", 850, 520)):
    shadow(x, y, 32, 14); im = S[f"char_{c}_{v}_right_{n}"]; im = flip(im) if m else im; cob.alpha_composite(im, (x-64, y-AN[c][1]))
o2 = Image.new("RGB", (W2, H2+H2//2), "#17141a"); o2.paste(cob.convert("RGB"), (0, 0)); o2.paste(cob.convert("RGB").resize((W2//2, H2//2), Image.LANCZOS), (0, H2)); o2.save(J(here, "on_cobble.png"), optimize=True)
