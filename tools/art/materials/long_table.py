"""The painted table made to fit its two cells.

It is painted one and a fifth by one and a half cells. Here it is made longer where nothing stands on
it, along the grain of its boards, and given longer legs, so that it can be drawn smaller and still
come up to the chairs. Points are in the picture of 356 across, set level by perspective.py.
"""
import numpy as np
from PIL import Image

ACROSS = 156   # the short side of the table top, as wide as it is on the screen
LEGS = ((8, 46), (136, 176), (314, 350))   # from and to, left, front and right
# Where the top is cut, as (along the short side, along the long side), clear of what stands on it
CUTS = {"table": [(0, 30), (156, 30)], "table_back": [(-20, 93), (4, 78), (12, 69), (19, 61), (30, 52), (50, 45), (80, 35), (156, 33)]}


def sampled(a, x, y):
    """The picture at points between its pixels."""
    h, w, _ = a.shape
    x, y = np.clip(x, 0, w - 1.001), np.clip(y, 0, h - 1.001)
    left, top = x.astype(int), y.astype(int)
    fx, fy = (x - left)[..., None], (y - top)[..., None]
    row = lambda r: a[r, left] * (1 - fx) + a[r, left + 1] * fx
    return row(top) * (1 - fy) + row(top + 1) * fy


def long_table(im, name, longer, legs):
    """longer: how much wider it gets on the screen. legs: how much taller."""
    k = im.width / 356
    a = np.asarray(im.convert("RGBa")).astype(float)
    solid = a[..., 3] > 128
    # The left corner of the top: the highest solid point at the left edge
    corner_y = int(np.argmax(solid[:, round(3 * k)]))
    grow, rise = round(longer * k), round(longer * k / 2)
    h, w = im.height + rise, im.width + grow
    y, x = np.mgrid[0:h, 0:w].astype(float)
    y -= rise
    dx, dy = x, y - corner_y
    short = (dx + 2 * dy) / 2
    along = np.where(short > ACROSS * k, dx - ACROSS * k, (dx - 2 * dy) / 2)
    cut = np.interp(short / k, *zip(*CUTS[name])) * k
    # Before the cut as it was, after it moved along; between them the boards go on, there and back again
    piece = 5 * k
    past = np.clip(along - cut, 0, grow)
    wave = piece - np.abs((past % (2 * piece)) - piece)
    within = (past > 0) & (past < grow)
    back = np.where(within, past + wave, past)
    out = sampled(a, x - back, y + back / 2)
    outside = (y + back / 2 < 0) | (x - back < 0)
    out[outside] = 0
    if legs:
        more = round(legs * k)
        taller = np.zeros((h + more, w, 4))
        taller[:h] = out
        for i, (x0, x1) in enumerate(LEGS):
            x0, x1 = (round(v * k) + (grow if i == 2 else 0) for v in (x0, x1))
            column = out[:, x0:x1]
            foot = int(np.nonzero((column[..., 3] > 128).any(axis=1))[0].max())
            middle = foot - round(34 * k)   # upright wood, between the frame and the foot
            span = round(10 * k)
            strip = Image.fromarray(np.clip(column[middle - span:middle], 0, 255).astype(np.uint8), "RGBa")
            strip = np.asarray(strip.resize((x1 - x0, span + more), Image.BICUBIC)).astype(float)
            taller[middle - span:middle + more, x0:x1] = strip
            taller[middle + more:, x0:x1] = out[middle:, x0:x1]
        out = taller
    done = Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGBa").convert("RGBA")
    return done.crop(done.getchannel("A").point(lambda v: 255 if v > 60 else 0).getbbox())
