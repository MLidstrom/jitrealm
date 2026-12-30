"""The door for a wall three units high, put together from the painted one without stretching it: the arch, the
stones and the iron are as they were painted, there are more stones in the posts, and the planks are longer."""
import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter

# Places in work/door.png, 326x475
SPRING, FOOT = 158, 391                                 # below the arch; above the lowest stones
STONES = {"a": (158, 239), "b": (239, 317), "c": (317, 391)}
POSTS = ["a", "A", "b", "B", "a", "c", "C"]             # a capital is the stone of the other post, mirrored
LEFT, RIGHT = 55, 270                                   # the planks are between the posts
HINGES, RING = (192, 445, 697), 515                     # heights of their middles in the new door

def _mask(size, paint, big=4):
    im = Image.new("L", (size[0] * big, size[1] * big))
    paint(ImageDraw.Draw(im), lambda points: [(x * big, y * big) for x, y in points])
    return im.resize(size, Image.LANCZOS)

def _hinge(d, s):
    d.polygon(s([(51, 168), (67, 168), (67, 176.5), (186, 179), (183.5, 167), (195, 168.5), (201.5, 180), (212, 181.5), (224, 192),
                 (212, 200), (201.5, 203.5), (195, 214), (185, 217), (183.5, 210), (187, 203.5), (67, 207.5), (67, 217), (51, 217)]), fill=255)

def _ring(d, s):
    d.ellipse(s([(219.5, 279.5), (259.5, 319.5)]), fill=255)
    d.ellipse(s([(227.5, 287.5), (251.5, 311.5)]), fill=0)
    d.polygon(s([(223, 272), (239, 261), (255, 272), (255, 281), (223, 281)]), fill=255)
    d.rectangle(s([(234.5, 274), (244, 293)]), fill=255)

def _blend(a, b, n):
    """One piece below another, the last n rows of the first fading into the first n of the second."""
    k = np.linspace(0, 1, n)[:, None, None]
    return np.concatenate([a[:-n], a[-n:] * (1 - k) + b[:n] * k, b[n:]])

def _longer(a, factor):
    im = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))
    return np.asarray(im.resize((im.width, round(im.height * factor)), Image.BICUBIC)).astype(float)

def _planks(rgb, rows):
    """Planks without iron. The grain runs along them, so they can be drawn out; every other piece is turned over."""
    hinged = _longer(rgb[220:354], 1.9)                 # between the hinges
    above, below = _longer(rgb[208:257], 3.4), _longer(rgb[327:367], 4.2)   # above and below the ring
    left, right = hinged, above
    for i in range(1, 6):
        left = _blend(left, hinged[::-1] if i % 2 else hinged, 40)
        right = _blend(right, (below, above[::-1], below[::-1], above, below)[i - 1], 40)
    k = np.clip((np.arange(rgb.shape[1]) - 211) / 7, 0, 1)[None, :, None]      # within the plank left of the ring
    return left[:rows] * (1 - k) + right[:rows] * k

def tall_door(painted):
    a = np.asarray(painted.convert("RGBA")).astype(float)
    # The old hinges reach in over the left post; the right one is clean
    a[SPRING:FOOT + 20, 47:LEFT + 1] = a[SPRING:FOOT + 20, ::-1][:, 47:LEFT + 1]
    turned = a[:, ::-1]
    # The posts, stone by stone, between the arch and the foot as they are painted
    middle = np.concatenate([(a if n.islower() else turned)[slice(*STONES[n.lower()])] for n in POSTS])
    out = np.concatenate([a[:SPRING], middle, a[FOOT:]])
    height, shift = len(out), len(middle) - (FOOT - SPRING)

    # The leaf: the painted planks under the arch, long ones, and the painted lower ends
    top, end = 130, 418
    planks = _planks(a[..., :3], end + shift - top + 60)
    leaf = _blend(a[:SPRING, :, :3], planks, 28)[:end + shift + 28]
    leaf = _blend(leaf, a[end:, :, :3], 28)
    k = np.clip(np.minimum(np.arange(326) - LEFT, RIGHT - np.arange(326)) / 2 + 0.5, 0, 1)[None, :, None]
    rows = slice(SPRING - 28, end + shift + 28)
    out[rows, :, :3] = out[rows, :, :3] * (1 - k) + leaf[rows] * k

    door = Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGBA")
    for paint, at, heights in ((_hinge, 192, HINGES), (_ring, 290, (RING,))):
        mask = _mask(painted.size, paint)
        for y in heights:
            full = Image.new("L", door.size)
            full.paste(mask, (0, y - at))
            shade = ImageChops.offset(full, 1, 5).filter(ImageFilter.GaussianBlur(2)).point(lambda v: v * 0.45)
            door.paste((38, 20, 16), (0, 0), ImageChops.multiply(shade, door.getchannel("A")))
            iron = Image.new("RGBA", door.size)
            iron.paste(painted.convert("RGBA"), (0, y - at))
            door.paste(iron, (0, 0), full)
    return door
