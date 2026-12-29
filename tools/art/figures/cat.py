"""The cat: orange tabby with a white patch on the chest and a nick in one ear, on the same kind of skeleton as the villager."""
import math
from lib import *

W, H, AX, AY = 128, 112, 64, 92
FUR, FUR_D, FUR_L = "#d07f34", "#431a12", "#ffdc9c"
STR = "#7c3413"; WHITE, WHITE_D = "#ece2cf", "#5d4a4a"
PAW = "#e9bd85"
STEP = 8

def cat(view, frame):
    D = Doc(W, H, 1.1); P = Cam(view, AX, AY); front = view == "front"
    bob = 0 if frame is None else (.8 if frame % 2 else 0)
    # lateral sequence walk: every paw is down for three frames, moving back STEP each, and up for one
    off = {("h", -1): 0, ("f", -1): 1, ("h", 1): 2, ("f", 1): 3}
    paw = {}
    for (e, s), o in off.items():
        b = 21 if e == "f" else -21
        if frame is None: paw[e, s] = (b+(2 if s > 0 else -2), 0, 0)
        else:
            k = (frame-o) % 4
            paw[e, s] = (b+(1-k)*STEP, 0, 0) if k < 3 else (b+3, 8, 1)
    def leg(e, s):
        f, lift, up = paw[e, s]; lat = s*7.5
        if e == "f":
            a, b, c = (20, lat, 36+bob), (18+(f-21)*.3-(0 if not up else -5), lat, 20+lift*.7), (f-1, lat, 5+lift)
            r = (8, 5, 3.8)
        else:
            a, b, c = (-20, lat, 36+bob), (-15+(f+21)*.45+(4 if up else 0), lat, 21+lift*.5), (f-6, lat, 12+lift)
            r = (10.5, 7, 4)
        A, B, Cc = P(*a), P(*b), P(*c); heel, toe = P(f-1, lat, 4+lift), P(f+5, lat, 3.4+lift*.8)
        limb = tube([(*A, r[0]), (*B, r[1]), (*Cc, r[2]), (*heel, 4)])
        bars = "".join(line(smooth([(lerp(B, Cc, t)[0]-7, lerp(B, Cc, t)[1]-1), (lerp(B, Cc, t)[0]+7, lerp(B, Cc, t)[1]+1)]), STR, 1.8, .6) for t in (.0, .5))
        g = D.part(limb, FUR, bars, d=5.5, dark=FUR_D, light=FUR_L, hi=.34, ink=0, ao=.62)
        g += D.part(poly(hull(circ(heel, 4.2)+circ(toe, 4.1))), PAW, line(smooth([(toe[0]+.6, toe[1]), (toe[0]+1.4, toe[1]+4)]), WHITE_D, .8, .8)+line(smooth([(toe[0]-1.6, toe[1]+.6), (toe[0]-1.4, toe[1]+4)]), WHITE_D, .8, .7), d=3.4, dark=WHITE_D, light="#fff8e6", ink=.45, ao=.35)
        return P.depth(f, lat), g
    # body as spheres along the spine
    b = [(-27, 40, 10.5), (-19, 40, 13), (-6, 38, 12.8), (8, 38.5, 12.8), (20, 41, 12.2), (27, 45, 9.5)]
    pr = [(*P(f, 0, u+bob), r) for f, u, r in b]
    det = ""
    for f in (-25, -18, -11, -4, 3, 10, 17):
        top = P(f, 0, 53+bob); s1 = P(f+2, 9 , 46+bob); s2 = P(f+4, 12.5, 35+bob); o1 = P(f+1, -8, 49+bob)
        det += line(smooth([o1, top, s1, s2]), STR, 2.5, .62)
    det += line(smooth([P(f, 0, 53.5+bob) for f in (-30, -10, 10, 26)]), STR, 3, .55)
    bel = [P(f, 9, 27+bob) for f in (-12, 0, 12)]
    det += line(smooth(bel), "#f0c48c", 5, .4)
    body = D.part(tube(pr), FUR, det, d=8, dark=FUR_D, light=FUR_L, hi=.42, ink=0, ao=.55)
    # tail
    sw = 0 if frame is None else (3, 0, -3, 0)[frame]
    tl = [P(-31, 0, 44+bob), P(-41, sw*.5, 43+bob), P(-49, sw, 53+bob), P(-50, sw*1.5, 67+bob), P(-45, sw*2, 75+bob)]
    rr = (5, 4.6, 4.4, 4.2, 3.4)
    tdet = ""
    for i in (1, 2, 3):
        for t in (.0, .5):
            p, q = lerp(tl[i], tl[min(4, i+1)], t), tl[min(4, i+1)]
            dx, dy = q[0]-tl[i][0], q[1]-tl[i][1]; n = math.hypot(dx, dy); nx, ny = -dy/n*6, dx/n*6
            tdet += line(poly([(p[0]-nx, p[1]-ny), (p[0]+nx, p[1]+ny)], False), STR, 2.4, .65)
    tdet += f'<circle cx="{tl[4][0]}" cy="{tl[4][1]}" r="5" fill="{STR}" opacity=".85"/>'
    tail = D.part(tube([(*p, r) for p, r in zip(tl, rr)]), FUR, tdet, d=4.5, dark=FUR_D, light=FUR_L, ink=0, ao=.5)

    legs = {k: leg(*k) for k in off}
    hc = P(37, 0, 61+bob*.6); neck = D.part(tube([(*P(22, 0, 45+bob), 10.5), (*lerp(P(22, 0, 45+bob), hc, .7), 9)]), FUR, d=6, dark=FUR_D, light=FUR_L, ink=0, ao=0, hi=.25)
    hd = cathead(D, hc, front)
    far, nearl = [("f", -1), ("h", -1)], [("f", 1), ("h", 1)]
    if front:
        chest = D.part(smooth([(hc[0]-8, hc[1]+8), (hc[0]+6, hc[1]+8), (hc[0]+4.6, hc[1]+18), (hc[0]-2, hc[1]+25), (hc[0]-9, hc[1]+18)], True), WHITE, d=5, dark=WHITE_D, light="#fff8e6", ink=0, ao=0)
        for x in [tail]+[legs[k][1] for k in [("h", -1), ("f", -1)]]+[body, haunch(D, P, bob), legs["h", 1][1], legs["f", 1][1], neck, chest, hd]: D.add(x)
    else:
        for x in [hd if False else "", legs["f", -1][1], legs["h", -1][1], neck, hd, body, legs["f", 1][1], legs["h", 1][1], tail]: D.add(x)
    return D.svg()

def haunch(D, P, bob): return ""

def cathead(D, c, front):
    X, Y = c
    def T(p, close=True): return smooth([(X+x, Y+y) for x, y in p], close)
    def Q(p): return poly([(X+x, Y+y) for x, y in p])
    g = ""; k = dict(dark=FUR_D, light=FUR_L)
    if front:
        g += D.part(T([(4.5, -9), (9.6, -19), (12.8, -7), (9, -4)]), FUR, path(T([(7, -9), (9.6, -15.5), (11, -7)]), "#a8695a"), d=3, ink=.6, **k)
        g += D.part(T([(-11.5, -3), (-9.8, -17.5), (-6.4, -14.8), (-6.6, -12.2), (-4.2, -12.8), (-1, -9.6), (-4, -4)]), FUR, path(T([(-8.6, -5), (-8.4, -13.5), (-3, -8.8)]), "#a8695a"), d=3, ink=.6, **k)
        d = "".join(line(T(p, False), STR, 1.7, .75) for p in ([(1, -12), (2, -6)], [(-3, -11), (-1.4, -6)], [(5, -11.5), (5, -6.4)], [(-13, 1), (-8, 2.6)], [(-12, 5), (-7.4, 5.6)]))
        d += path(T([(1, 3), (5, .6), (9.4, 3), (11, 8), (6, 12.5), (-1, 11), (-3, 7)]), "#f3d9b0")
        g += D.part(T([(-12.5, 0), (-10, -7.5), (-3, -11.4), (5, -11.4), (11, -7), (13, 0), (11, 7), (5.6, 11.4), (-2, 11.4), (-9.6, 7.4)]), FUR, d, d=5.5, hi=.4, ink=.6, **k)
        for x, w in ((-2.6, 3.1), (8.6, 2.5)):
            g += path(T([(x-w, .4), (x, -2.4), (x+w, .2), (x, 2.4)]), "#b9b04a", stroke="#1a1010", stroke_width="1.1")+f'<ellipse cx="{X+x+.3:.2f}" cy="{Y:.2f}" rx=".95" ry="2.1" fill="#130b0a"/><circle cx="{X+x-.7:.2f}" cy="{Y-.9:.2f}" r=".6" fill="#fff"/>'
        g += path(T([(2.8, 3.8), (6.6, 3.7), (4.9, 6)]), "#a85f55", stroke="#3a1a18", stroke_width=".6")
        g += line(T([(4.9, 6), (4.6, 7.8), (2.6, 8.7), (.8, 7.6)], False), "#3a2422", .9)+line(T([(4.6, 7.8), (6.6, 8.6), (8, 7.4)], False), "#3a2422", .9)
    else:
        g += D.part(T([(6, -7), (12, -16), (13.4, -3), (9, 0)]), FUR, d=3, ink=.6, **k)
        g += D.part(T([(-9.6, -3), (-6.2, -18), (-3.4, -14.4), (-4, -12), (-1.8, -11.6), (1, -8), (-3, -2)]), FUR, d=3, ink=.6, **k)
        d = "".join(line(T(p, False), STR, 2, .7) for p in ([(1, -12), (0, 6)], [(-4, -11), (-6, 5)], [(6, -11), (7, 3)]))
        g += D.part(T([(-12, 0), (-9.6, -7.5), (-3, -11.4), (5, -11.4), (11, -7.4), (13.4, 0), (12, 6), (6, 10.5), (-2, 11), (-9.6, 7)]), FUR, d, d=5.5, hi=.4, ink=.6, **k)
    return g
