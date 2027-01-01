"""Puts the painted furniture in the perspective of the rooms.

A floor cell is twice as wide as it is high, so an edge along a wall falls or rises by 0.5 to 1. The
furniture was painted in true isometric view, where it is about 0.58. Here the slopes of a picture are
measured and the picture is laid over to 0.5: what is upright stays upright, and the width is the same.
"""
import numpy as np
from PIL import Image

SLOPE = 0.5


def smooth(v, kernel):
    for axis in (0, 1):
        v = np.apply_along_axis(lambda line: np.convolve(line, kernel, "same"), axis, v)
    return v


def slopes(im):
    """How steep the straight edges of a picture are: those that fall to the right and those that rise."""
    a = np.asarray(im.convert("RGBA")).astype(float)
    alpha = a[..., 3] / 255
    grey = smooth(a[..., :3].mean(axis=2) * alpha + 128 * (1 - alpha), np.array([1, 4, 6, 4, 1]) / 16)
    gy, gx = np.gradient(grey)
    xx, yy, xy = (smooth(v, np.ones(9) / 9) for v in (gx * gx, gy * gy, gx * gy))
    angle = np.degrees(0.5 * np.arctan2(2 * xy, xx - yy)) % 180 - 90
    straight = np.hypot(xx - yy, 2 * xy) / (xx + yy + 1e-6) > 0.9
    weight = np.sqrt(xx + yy) * straight * np.where(alpha < 0.1, 0.5, 1)
    found = []
    for way in (1, -1):
        near = (angle * way > 12) & (angle * way < 42) & (weight > 3)
        count, edges = np.histogram(angle[near] * way, bins=120, range=(12, 42), weights=weight[near])
        peak = edges[np.convolve(count, np.ones(9) / 9, "same").argmax()] + 0.125
        near &= abs(angle * way - peak) < 3
        found.append(float(np.tan(np.radians(np.average(angle[near] * way, weights=weight[near])))))
    return tuple(found)


def warp(im, matrix, size):
    """The picture through x' = a x + b y + c, y' = d x + e y + f, given the way back."""
    return im.convert("RGBa").transform(size, Image.AFFINE, matrix, Image.BICUBIC).convert("RGBA")


def level(im, known=None):
    """The picture with its edges at the slope of the rooms, and where a point of the old one is in it.
    known: the slopes it has, for one whose edges are too faint to measure."""
    k, m = 0.0, 1.0
    out = im
    for _ in range(1 if known else 3):   # measured again each time, as the measure is a little off far from the goal
        falls, rises = known or slopes(out)
        m2 = 2 * SLOPE / (falls + rises)
        k, m = SLOPE - m2 * falls + m2 * k, m2 * m
        top = min(0, k * im.width)
        height = int(np.ceil(m * im.height + abs(k) * im.width))
        out = warp(im, (1, 0, 0, -k / m, 1 / m, top / m), (im.width, height))
    box = out.getchannel("A").point(lambda v: 255 if v > 60 else 0).getbbox()
    out = out.crop((0, box[1], im.width, box[3]))
    return out, lambda x, y: (x, k * x + m * y - top - box[1])
