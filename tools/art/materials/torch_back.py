"""The wall torch from behind, put together from the painted one: the torch itself looks the same from
every side, the plate and its arm are painted anew on the side nearest to the viewer."""
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageOps

K = 8   # painted this much larger, then made smaller for soft edges
DARK = (24, 10, 22, 255)


def torch_back(front):
    """front: the cut-out torch, 97 x 258, with its plate to the left."""
    w, h = front.size
    rng = np.random.default_rng(3)

    up = lambda points: [(x * K, y * K) for x, y in points]

    def cut(picture, points):
        mask = Image.new("L", (picture.width * K, picture.height * K), 0)
        ImageDraw.Draw(mask).polygon(up(points), fill=255)
        mask = np.array(mask.resize(picture.size, Image.LANCZOS))
        picture = picture.copy()
        picture.putalpha(Image.fromarray(np.minimum(mask, np.array(picture.getchannel("A")))))
        return picture

    # Flame and cup, the shaft above the ring and the shaft below it, each free from plate and arm
    out = cut(front, [(0, 0), (w, 0), (w, 150), (80, 163), (43, 163), (34, 158), (34, 143), (27, 143), (27, 100), (0, 100)])
    out.alpha_composite(ImageOps.mirror(cut(front.crop((79, 145, 96, 163)), [(0, 0), (17, 0), (17, 5), (1, 18), (0, 18)])), (27, 145))
    shaft = cut(front.crop((44, 160, 80, 182)), [(2, 0), (34, 0), (33, 22), (3, 22)])
    under = Image.new("RGBA", (w, h))
    under.alpha_composite(shaft.resize((36, 48), Image.LANCZOS), (44, 158))
    foot = cut(front, [(44, 220), (76, 220), (76, h), (44, h)])
    under.alpha_composite(foot)
    under.paste(front.crop((44, 221, 76, 225)).resize((32, 16)), (44, 206))
    under.alpha_composite(out)
    out = under

    # The ring goes round the torch: its clean right half, and the same turned over on the left
    middle = 61
    half = front.crop((middle, 184, 83, 219))
    ring = Image.new("L", (half.width * K, half.height * K), 0)
    ImageDraw.Draw(ring).polygon([(x * K, y * K) for x, y in [(0, 14), (8, 12), (14, 8), (16, 5), (22, 7), (22, 27), (12, 34), (0, 35)]], fill=255)
    ring = ring.resize(half.size, Image.LANCZOS)
    half.putalpha(Image.fromarray(np.minimum(np.array(ring), np.array(half.getchannel("A")))))
    out.alpha_composite(half, (middle, 184))
    out.alpha_composite(ImageOps.mirror(half), (middle - half.width, 184))

    # Arm and plate
    big = Image.new("RGBA", (w * K, h * K))
    draw = ImageDraw.Draw(big)

    def face(points, colour, line=2.2):
        draw.polygon(up(points), fill=colour + (255,))
        draw.line(up(points + points[:2]), fill=DARK, width=round(line * K), joint="curve")

    face([(26, 199), (50, 191), (56, 195), (32, 208)], (176, 104, 62), 1.8)
    face([(32, 208), (56, 195), (56, 212), (32, 225)], (92, 56, 52), 1.8)
    near = [(4, 178), (28, 188), (34, 196), (34, 244), (27, 254), (4, 244)]
    far = [(x + 8, y - 4) for x, y in near]
    draw.line(up(far + far[:2]), fill=DARK, width=5 * K, joint="curve")
    draw.line(up(near + near[:2]), fill=DARK, width=5 * K, joint="curve")
    draw.polygon(up([near[0], far[0], far[1], near[1]]), fill=(214, 134, 74, 255))
    draw.polygon(up([near[1], far[1], far[2], near[2]]), fill=(196, 116, 66, 255))
    draw.polygon(up([near[2], far[2], far[3], near[3]]), fill=(134, 78, 58, 255))
    draw.polygon(up([near[3], far[3], far[4], near[4]]), fill=(88, 52, 50, 255))
    draw.polygon(up(near), fill=(86, 58, 60, 255))
    # planks and grain on the back, which lies in shadow
    for x in np.arange(6, 33, 2.4):
        top, low = 178 + (x - 4) * 0.42 + 3, 244 + (x - 4) * 0.42 - 3
        a, b = sorted(rng.uniform(top, low, 2))
        tone = (70, 46, 52, 255) if rng.random() < 0.6 else (108, 74, 70, 255)
        draw.line(up([(x, a), (x, b)]), fill=tone, width=round(0.9 * K))
    draw.line(up([(18, 185), (18, 249)]), fill=(48, 28, 38, 255), width=round(1.4 * K))
    draw.line(up([(5, 180), (28, 189.5), (33, 196)]), fill=(150, 96, 72, 255), width=round(1.2 * K))
    big = big.filter(ImageFilter.GaussianBlur(K * 0.45))
    out.alpha_composite(big.convert("RGBa").resize((w, h), Image.LANCZOS).convert("RGBA"))
    return out
