"""Item icons, 64 x 64."""
import math
from lib import *

STEEL, STEEL_D = "#8b929c", "#1c1f2c"
WOOD, WOOD_D = "#7a4a28", "#1f0f0c"
GOLD, GOLD_D = "#c08f38", "#3b1d0c"
L = "#ffeec0"

def ell(cx, cy, rx, ry, t0=0, t1=360, n=40): return [(cx+rx*math.cos(math.radians(t0+(t1-t0)*i/n)), cy+ry*math.sin(math.radians(t0+(t1-t0)*i/n))) for i in range(n+1)]
def cyl(cx, cy, rx, ry, h): return poly(ell(cx, cy, rx, ry, 180, 360)+ell(cx, cy+h, rx, ry, 0, 180))

def icons():
    o = {}
    # sword: drawn upright, turned 45 degrees; the light side of the blade faces up-left
    D = Doc(64, 64, 1.1)
    def R(pts):
        c = math.sqrt(.5); return [(32+(x*c-y*c), 32+(x*c+y*c)) for x, y in pts]
    bl = R([(-4.6, 13), (-4.4, -27), (0, -36), (4.4, -27), (4.6, 13)])
    dt = path(poly(R([(0, -38), (6, -27), (6, 14), (0, 14)])), "#565d6b")+path(poly(R([(-6, 14), (-6, -27), (0, -38), (0, 14)])), "#aab2ba")
    dt += line(poly(R([(0, 11), (0, -24)]), False), "#363b49", 1.8)+line(poly(R([(-1.3, 11), (-1.3, -24)]), False), "#dfe5e6", .8, .8)
    dt += line(poly(R([(-4, -26), (-4, 10)]), False), "#f4f6f0", 1, .75)
    D.add(D.part(poly(bl), STEEL, dt, d=2, dark=STEEL_D, light="#fff", hi=.3, grain=.3))
    D.add(D.part(tube([(*p, 3.1) for p in R([(0, 16), (0, 31)])]), "#5f331c", "".join(line(poly(R([(-4, y+2), (4, y-1)]), False), WOOD_D, 1.3, .8) for y in range(18, 32, 3)), d=3, dark=WOOD_D, light=L))
    D.add(D.part(circ(R([(0, 35)])[0], 4.6) and poly(circ(R([(0, 35)])[0], 4.6)), GOLD, d=3.4, dark=GOLD_D, light=L, hi=.7))
    D.add(D.part(tube([(*p, r) for p, r in zip(R([(-13, 11.5), (-6, 14.4), (0, 14.6), (6, 14.4), (13, 11.5)]), (3.2, 2.6, 3.2, 2.6, 3.2))]), GOLD, d=3, dark=GOLD_D, light=L, hi=.7))
    o["weapon"] = D.svg()

    # round shield, slightly turned
    D = Doc(64, 64, 1.1)
    D.add(D.part(poly(ell(33.5, 33, 26.5, 27.5)), "#4d525e", d=5, dark=STEEL_D, light="#dfe8f0"))
    D.add(D.part(poly(ell(31, 31.5, 26, 27)), STEEL, "".join(f'<circle cx="{31+23.4*math.cos(a)}" cy="{31.5+24.3*math.sin(a)}" r="1.5" fill="#d8dee0" stroke="#22242e" stroke-width=".7"/>' for a in [math.radians(15+30*i) for i in range(12)]), d=5, dark=STEEL_D, light="#f2f8fa", hi=.6, ao=.2))
    pl = "".join(line(f"M{x},4V60", WOOD_D, 1.4, .85)+line(f"M{x+1.3},4V60", "#c9854c", .8, .6) for x in (17.5, 26.5, 36, 45))
    pl += "".join(line(smooth(p), WOOD_D, .8, .5) for p in ([(13, 20), (14, 30), (13, 40)], [(22, 14), (21, 24), (23, 34), (22, 46)], [(31, 13), (32, 22)], [(40, 40), (41, 48)], [(48, 22), (49, 34), (48, 42)], [(31, 42), (30, 52)]))
    D.add(D.part(poly(ell(31, 31.5, 20.6, 21.6)), "#87502a", path("M31,8 V55", "none")+path("M8,26H54V37H8Z", "#7e2f24", opacity=".9")+pl, d=7, dark=WOOD_D, light="#ffcf90", hi=.35, ao=.5))
    D.add(D.part(poly(ell(31, 31.5, 9.4, 9.8)), "#6b717d", d=3, dark=STEEL_D, light="#eef4f6", hi=.6))
    D.add(D.part(poly(ell(30.6, 30.8, 6.6, 6.9)), STEEL, f'<ellipse cx="28.4" cy="28.2" rx="2" ry="1.6" fill="#fff" opacity=".8"/>', d=4.5, dark=STEEL_D, light="#fff", hi=.5, ao=.3))
    o["shield"] = D.svg()

    # ring
    D = Doc(64, 64, 1.1)
    ring = poly(ell(32, 40, 20, 18.5))+poly(ell(32.4, 39, 14, 12.6)[::-1])
    back = poly(ell(32, 40, 20, 18.5, 180, 360)+ell(32.6, 42.6, 14.4, 13, 360, 180))
    D.add(D.part(ring, GOLD, line(poly(ell(32, 40, 17.4, 15.8, 95, 175), False), "#ffeaa6", 1.7, .85)+line(poly(ell(32, 40.4, 14.8, 13.4, 200, 340), False), GOLD_D, 2.2, .6)+line(poly(ell(32, 40, 18.6, 17.2, 10, 70), False), "#e9b860", 1.1, .7), d=4.5, dark=GOLD_D, light="#fff0b4", hi=.75))
    D.add(D.part("M22,20 L42,20 L38.5,28 L25.5,28Z", GOLD, d=3, dark=GOLD_D, light=L, hi=.6))
    gem = "M23,12.5 L28,7 L37,7 L42,12.5 L38.5,21.5 L32.4,24.6 L26,21.5Z"
    fac = path("M23,12.5L28,7L29,13Z", "#e2705c")+path("M28,7H37L35.6,13H29Z", "#d14a3c")+path("M37,7L42,12.5L35.6,13Z", "#8f1f22")+path("M23,12.5L29,13L32.4,24.6L26,21.5Z", "#b32c2a")+path("M29,13H35.6L32.4,24.6Z", "#8c1d22")+path("M35.6,13L42,12.5L38.5,21.5L32.4,24.6Z", "#541017")
    fac += line("M23,12.5L29,13H35.6L42,12.5M29,13L32.4,24.6L35.6,13", "#3a0a10", .6, .6)+path("M27.4,9.4L30,8.2L29.6,10.8Z", "#fff", opacity=".9")
    D.add(D.part(gem, "#a3262a", fac, d=1.6, dark="#2a0610", light="#ffc0a8", hi=.3, grain=.12))
    for x, y in ((24.4, 19.5), (40, 19.5)): D.add(D.part(poly(circ((x, y), 2.1)), GOLD, d=1.6, dark=GOLD_D, light=L, hi=.7, ao=.3))
    o["ring"] = D.svg()

    # candle in a holder, seen from 30 degrees above like the scene
    D = Doc(64, 64, 1.1)
    D.add(D.part(poly(ell(53, 48, 6.6, 5))+poly(ell(53, 48, 3.4, 2.3)[::-1]), "#5d626d", d=2.6, dark=STEEL_D, light="#dfe8f0"))
    D.add(D.part(cyl(30, 49, 20, 9, 4), "#5d626d", d=5, dark=STEEL_D, light="#dfe8f0", hi=.5))
    D.add(D.part(poly(ell(30, 48.4, 17, 7.2)), "#444954", d=3, dark=STEEL_D, light="#aab4c0", ink=.3, ao=0))
    D.add(D.part(cyl(30, 42, 9.6, 4.4, 6), "#6f7480", d=4, dark=STEEL_D, light="#eef4f6", hi=.55))
    D.add(D.part([cyl(30, 23, 7, 3.2, 20), tube([(24.6, 24, 2.2), (24.2, 32, 2), (24.4, 36, 2.4)]), tube([(34, 25, 2), (34.6, 29, 2.3)])], "#d8c59a", line("M27,26V41", "#fff6d8", 2, .55), d=5, dark="#5a3a26", light="#fff8dc", hi=.6, grain=.2))
    D.add(D.part(poly(ell(30, 23, 6.8, 3.1)), "#ecdcae", path(poly(ell(30, 23.2, 3.6, 1.6)), "#c89a52"), d=2, dark="#8a5a30", light="#fffbe8", ink=.3, ao=0))
    D.add(line("M30,23.4C30.2,21 29.8,20 30.2,18", "#1c100c", 1.5))
    fl = "M30,21C25.4,20.6 24.2,15.6 26.8,11.6C28.4,9 29.8,7.4 30.2,3.4C33.4,7.4 36,11.2 35.6,15.6C35.3,19 33,21.2 30,21Z"
    D.add(D.part(fl, "#e8862c", path("M30,20.6C26.8,20 26.6,16 28.4,13.2C29.4,11.4 30.2,10.4 30.4,8C32.4,11 34,13.4 33.6,16.4C33.3,19 32,20.6 30,20.6Z", "#f9c74e")+path("M30.2,20.4C28.4,19.6 28.6,17 30.2,14.4C32,16.8 32.2,19.4 30.2,20.4Z", "#fff4c4"), d=.9, dark="#a03a14", light="#ffd070", hi=.2, grain=0, ink=.3, ao=0))
    o["light"] = D.svg()

    # coins: two stacks and a loose one
    D = Doc(64, 64, 1.1)
    def coin(cx, cy, rx=12.5, ry=6.2, h=3.4):
        D.add(D.part(cyl(cx, cy, rx, ry, h), "#a87628", "".join(line(f"M{cx-rx+i*2.1},{cy}v14", GOLD_D, .7, .5) for i in range(13)), d=4, dark=GOLD_D, light=L, hi=.5, ink=.7, ao=.45))
        D.add(D.part(poly(ell(cx, cy, rx-.4, ry-.3)), "#d2a044", line(poly(ell(cx, cy, rx-2.8, ry-1.7)), GOLD_D, .9, .65)+line(poly(ell(cx+.3, cy+.7, rx-2.8, ry-1.7, 10, 150), False), "#ffeaa6", .7, .8)
                     + path(poly([(cx-3.6, cy+1.5), (cx-4, cy-1.8), (cx-1.6, cy-.2), (cx, cy-2.6), (cx+1.6, cy-.2), (cx+4, cy-1.8), (cx+3.6, cy+1.5)]), GOLD_D, opacity=".75"), d=2.2, dark="#7a4614", light="#fff2bc", hi=.7, ink=.2, ao=0))
    for i in range(6): coin(40+(.9, -.6, .5, -.8, .7, 0)[i], 43-i*4.3)
    for i in range(3): coin(19+(0, 1, -.6)[i], 47-i*4.3)
    coin(37.5, 53.5)
    o["coins"] = D.svg()

    # food: a round loaf and a wedge of cheese
    D = Doc(64, 64, 1.1)
    loaf = smooth([(5, 32), (9, 19), (22, 10), (38, 10), (51, 18), (55, 31), (50, 42), (35, 48), (18, 46), (8, 41)], True)
    g = D.grad([(0, "#e0a358"), (.45, "#b8702f"), (1, "#6d3617")], 24, 18, 0, 0, radial=40)
    cr = ""
    for a, b in (([(15, 20), (20, 28), (22, 38)], 0), ([(26, 14), (32, 23), (34, 35)], 0), ([(38, 12), (44, 21), (46, 32)], 0)):
        cr += line(smooth(a), "#5a2a12", 6.4, .75)+line(smooth([(x+.6, y+.3) for x, y in a]), "#ecc98c", 4, .95)+line(smooth([(x-1.6, y+.6) for x, y in a]), "#fff0c4", 1.2, .7)
    import random; r = random.Random(3)
    cr += "".join(f'<ellipse cx="{r.uniform(9,50):.1f}" cy="{r.uniform(14,42):.1f}" rx="{r.uniform(.5,1.1):.1f}" ry=".5" fill="#fff0d0" opacity=".6"/>' for _ in range(34))
    D.add(D.part(loaf, g, cr, d=8, dark="#2c100c", light="#ffe2a4", hi=.35))
    top, side, fr = "M29,43 L52,33.5 L61,42Z", "M29,43 L61,42 L61,52.5 L30,57Z", None
    D.add(D.part([top, side], "#d8a843", path(top, "#efca6c")+path(side, "#cf9a38")+"".join(f'<ellipse cx="{x}" cy="{y}" rx="{a}" ry="{b}" fill="#7e4f16"/><path d="M{x-a},{y+.4}A{a},{b} 0 0 0 {x+a},{y+.4}" stroke="#ffe9a4" stroke-width=".8" fill="none"/>' for x, y, a, b in ((39, 49.6, 3, 2.3), (49, 46.6, 1.7, 1.4), (54.6, 49.6, 2.5, 2), (46, 53, 1.3, 1)))+line("M29,43L61,42", "#fff2bc", 1.1, .8), d=2.6, dark="#4a2410", light="#fff6cc", hi=.4))
    o["food"] = D.svg()

    # key
    D = Doc(64, 64, 1.1)
    bow = poly(R(ell(0, -19, 11.5, 11.5)))+poly(R(ell(0, -19, 5.6, 5.6)[::-1]))
    IR, ID = "#a07b45", "#2c190f"
    D.add(D.part([poly(R([(2, 14), (12.5, 14), (12.5, 19), (8.6, 19), (8.6, 21.4), (12.5, 21.4), (12.5, 27.5), (2, 27.5)]))], IR, d=3, dark=ID, light=L, hi=.55))
    D.add(D.part(tube([(*p, 3.1) for p in R([(0, -7), (0, 30)])]), IR, line(poly(R([(-1.5, -5), (-1.5, 29)]), False), "#ffe9b4", 1.1, .7), d=3, dark=ID, light=L, hi=.5))
    D.add(D.part(bow, IR, line(poly(R(ell(0, -19, 9.2, 9.2, 120, 250)), False), "#ffe9b4", 1.4, .7), d=3.6, dark=ID, light=L, hi=.6))
    for y in (-6.4, -2.6): D.add(D.part(tube([(*p, 2.1) for p in R([(-3.6, y), (3.6, y)])]), IR, d=2, dark=ID, light=L, hi=.7, ao=.35))
    o["key"] = D.svg()

    # closed book lying down in the scene's own 2:1 projection
    D = Doc(64, 64, 1.1)
    def B(x, y, z): return (30+(x-y)*.95, 29+(x+y)*.475-z)
    A = lambda *p: poly([B(*q) for q in p])
    w, l = 24, 32; w0 = -12; l0 = -16; x1, y1 = w0+w, l0+l
    # spine side faces down-left (y1), pages down-right (x1)
    D.add(D.part([A((w0, l0, -7), (x1, l0, -7), (x1, y1, -7), (w0, y1, -7)), A((w0, y1, -9.5), (x1, y1, -9.5), (x1, y1, -7), (w0, y1, -7)), A((x1, l0, -9.5), (x1, y1, -9.5), (x1, y1, -7), (x1, l0, -7))], "#54201c", d=2, dark="#1c0808", light="#e08a68"))
    pg = "".join(line(A((x1-1.5, l0+1, z), (x1-1.5, y1-1.5, z))[:-1], "#6d5036", .6, .7) for z in (-5.5, -3.6, -1.8, 0, 1.8, 3.4))+"".join(line(A((w0+1, y1-1.5, z), (x1-1.5, y1-1.5, z))[:-1], "#6d5036", .6, .7) for z in (-5.5, -3.6, -1.8, 0, 1.8, 3.4))
    D.add(D.part([A((w0+1, y1-1.5, -7), (x1-1.5, y1-1.5, -7), (x1-1.5, y1-1.5, 5), (w0+1, y1-1.5, 5)), A((x1-1.5, l0+1, -7), (x1-1.5, y1-1.5, -7), (x1-1.5, y1-1.5, 5), (x1-1.5, l0+1, 5))], "#d9c398", path(A((x1-1.5, l0+1, -7), (x1-1.5, y1-1.5, -7), (x1-1.5, y1-1.5, 5), (x1-1.5, l0+1, 5)), "#a88a62")+pg, d=2.4, dark="#4a2c1c", light="#fff6d8", hi=.3, ao=.2))
    sp = [A((w0-1, l0, -9), (w0-1, y1, -9), (w0-1, y1, 7), (w0-1, l0, 7))]
    cov = [A((w0, l0, 7.5), (x1, l0, 7.5), (x1, y1, 7.5), (w0, y1, 7.5)), A((w0, y1, 5), (x1, y1, 5), (x1, y1, 7.5), (w0, y1, 7.5)), A((x1, l0, 5), (x1, y1, 5), (x1, y1, 7.5), (x1, l0, 7.5)), A((w0, y1, -9.5), (w0+2.6, y1, -9.5), (w0+2.6, y1, 7.5), (w0, y1, 7.5))]
    dt = path(A((x1, l0, 5), (x1, y1, 5), (x1, y1, 7.5), (x1, l0, 7.5)), "#4a1716")+path(A((w0, y1, 5), (x1, y1, 5), (x1, y1, 7.5), (w0, y1, 7.5)), "#a3483a")
    dt += line(A((w0+2.6, l0+2.4, 7.5), (x1-2.4, l0+2.4, 7.5), (x1-2.4, y1-2.4, 7.5), (w0+2.6, y1-2.4, 7.5)), "#d2a24c", 1.1, .95)
    dt += path(A((0, -6.5, 7.5), (5.2, 0, 7.5), (0, 6.5, 7.5), (-5.2, 0, 7.5)), "#d2a24c", stroke="#3a0f0e", stroke_width=".7")+path(A((0, -3, 7.5), (2.4, 0, 7.5), (0, 3, 7.5), (-2.4, 0, 7.5)), "#6b1f1c")
    dt += line(A((w0, y1, 7.5), (x1, y1, 7.5))[:-1], "#f0a888", .9, .8)
    for cx, cy, sx, sy in ((w0, l0, 1, 1), (x1, l0, -1, 1), (x1, y1, -1, -1), (w0, y1, 1, -1)):
        dt += path(A((cx, cy, 7.5), (cx+sx*5.5, cy, 7.5), (cx, cy+sy*5.5, 7.5)), "#c69a4c", stroke="#3a0f0e", stroke_width=".7")
    D.add(D.part(cov, "#7d2a24", dt, d=3.4, dark="#260a0c", light="#ffb08c", hi=.35, ao=.4))
    o["book"] = D.svg()
    # armour: a studded leather vest
    D = Doc(64, 64, 1.1)
    D.add(D.part(smooth([(21, 9), (32, 7), (43, 9), (41, 19), (32, 23), (23, 19)], True), "#3a1d14", d=4, dark="#120706", light="#a8683c", hi=.2))
    vest = "M20,6C22,14 26,19.5 32,20C38,19.5 42,14 44,6L52.5,10C52,18 53,24 57,29C54,33 53.4,38 54,43L55.5,57C48,60.5 40,61.6 32,61.6C24,61.6 16,60.5 8.5,57L10,43C10.6,38 10,33 7,29C11,24 12,18 11.5,10Z"
    dt = path("M20,6C22,14 26,19.5 32,20L32,62L8,58L10,43C10.6,38 10,33 7,29C11,24 12,18 11.5,10Z", "#94592f", opacity=".55")
    dt += line("M18.6,7.6C20.6,17 25,22.6 32,23C39,22.6 43.4,17 45.4,7.6", WOOD_D, 1, .75)+line("M14,11.5C14.4,20 14,26 10.4,29.6M50,11.5C49.6,20 50,26 53.6,29.6", WOOD_D, 1, .7)
    dt += line("M32,22V42", WOOD_D, 2.6, .9)
    for y in (25, 29.6, 34.2): dt += line(f"M28.4,{y}L35.6,{y+3.4}M35.6,{y}L28.4,{y+3.4}", "#1f0f0c", 2.2, .8)+line(f"M28.4,{y}L35.6,{y+3.4}M35.6,{y}L28.4,{y+3.4}", "#dcbb82", 1.2)
    dt += line("M23,24C21,30 20.6,36 21,42M41,24C43,30 43.4,36 43,42", WOOD_D, 1.2, .65)+line("M24.2,24.4C22.4,30 22,36 22.4,42", "#d8955a", .8, .6)
    for x in (20.5, 32, 43.5): dt += line(f"M{x},48V62", WOOD_D, 1.5, .8)+line(f"M{x+1.2},49V62", "#d8955a", .8, .5)
    for x, y in ((15.5, 34), (16, 40), (48.5, 34), (48, 40), (14.4, 54.4), (26.2, 56.6), (37.8, 56.6), (49.6, 54.4), (17, 15), (47, 15)):
        dt += f'<circle cx="{x}" cy="{y}" r="1.7" fill="{STEEL}" stroke="{WOOD_D}" stroke-width=".8"/><circle cx="{x-.5}" cy="{y-.5}" r=".6" fill="#fff" opacity=".85"/>'
    D.add(D.part(vest, "#80492a", dt, d=7, dark=WOOD_D, light="#ffc88c", hi=.45))
    D.add(D.part("M9.8,42C17,45.4 24,46.4 32,46.4C40,46.4 47,45.4 54.2,42L54.6,47.4C47,50.8 40,51.8 32,51.8C24,51.8 17,50.8 9.4,47.4Z", "#4c2a1a", d=3, dark="#160a0a", light="#e0a468", hi=.5))
    D.add(D.part(["M27,44.6H37V53.4H27Z"], GOLD, path("M29.6,47H34.4V51H29.6Z", "#2a160e")+line("M31.6,49H36.4", "#ffe7a4", 1.2), d=2.4, dark=GOLD_D, light=L, hi=.75, ao=.35))
    o["armor"] = D.svg()

    # drink: a wooden tankard with iron bands and foam, seen from above like the scene
    D = Doc(64, 64, 1.1)
    D.add(D.part(tube([(41, 25, 3), (52, 23.5, 3.2), (57, 31, 3.3), (54.5, 42, 3.2), (42, 47, 3)]), WOOD, d=3.2, dark=WOOD_D, light="#ffcf90", hi=.55))
    body = poly(ell(26, 19, 17, 7.4, 180, 360)+ell(26, 52, 19, 8.2, 0, 180))
    st = "".join(line(f"M{26+17*c:.1f},{19+7.4*k:.1f}L{26+19*c:.1f},{52+8.2*k:.1f}", WOOD_D, 1.4, .85)+line(f"M{27.2+17*c:.1f},{19+7.4*k:.1f}L{27.2+19*c:.1f},{52+8.2*k:.1f}", "#d8955a", .8, .55)
                 for c, k in ((math.cos(math.radians(a)), math.sin(math.radians(a))) for a in (28, 54, 78, 102, 126, 152)))
    D.add(D.part(body, "#87502a", st, d=8, dark=WOOD_D, light="#ffcf90", hi=.45))
    for y, rx, ry in ((25.5, 17.5, 7.6), (46, 18.7, 8.1)):
        D.add(D.part(poly(ell(26, y, rx, ry, 0, 180)+ell(26, y+4.6, rx+.3, ry, 180, 0)), "#6b717d", d=3, dark=STEEL_D, light="#eef4f6", hi=.6, ao=.35))
    D.add(D.part(poly(ell(26, 19, 17, 7.4)), "#6e3f20", d=3, dark=WOOD_D, light="#ffcf90", hi=.6, ao=0))
    foam = smooth([(11.6, 18), (13, 12.6), (18, 12.4), (21, 8), (27, 9), (31, 7.4), (35.4, 11), (39.6, 12.6), (40.6, 18), (36.6, 22.6), (31.6, 23), (30.6, 30), (27, 30.4), (25.8, 24.2), (18, 23.6), (13.6, 22)], True)
    fd = "".join(line(smooth(p), "#a98a5c", 1, .6) for p in ([(16, 17), (19, 15.4), (22, 17)], [(25, 13.6), (28.4, 12), (31.4, 14)], [(30, 19.4), (33.4, 17.8), (36.4, 19)], [(21, 20.4), (24, 19.4)]))
    D.add(D.part(foam, "#e6d6b0", fd, d=4.5, dark="#7a5230", light="#fffdf0", hi=.65, grain=.15, ao=.45))
    o["drink"] = D.svg()

    # item: a cloth bundle tied with cord, for anything without a picture of its own
    D = Doc(64, 64, 1.1)
    CL, CD, CH = "#a5835a", "#38201a", "#e6c795"
    D.add(D.part(smooth([(27, 22), (20, 17), (13, 8.4), (21, 9.4), (25, 4.4), (31, 9), (37, 3.6), (41, 9.4), (51, 8), (44, 16.4), (37, 22)], True), CL,
                 "".join(line(smooth(p), CD, 1.4, .7) for p in ([(30, 22), (25, 15), (19, 11)], [(31.6, 22), (31, 14), (31, 9)], [(33.6, 22), (38, 14), (43.6, 11)]))
                 + "".join(line(smooth(p), CH, 1, .7) for p in ([(28.6, 20), (24, 12.6), (24.6, 8)], [(33, 19), (35, 11), (36.6, 7)])), d=4.5, dark=CD, light="#fff0cc", hi=.5))
    bag = smooth([(27, 22.5), (18, 27), (9, 36), (6, 47), (10, 56), (20, 60), (32, 61), (45, 60), (54.6, 55.6), (58, 46.4), (54, 35.4), (45, 27), (37, 22.5)], True)
    fo = [[(29, 24), (20, 31), (13, 42), (12, 51)], [(30.6, 24), (26, 34), (24, 45)], [(32.4, 24), (34, 34), (33, 41)], [(34, 24), (41, 32), (45, 44), (44, 54)], [(35.6, 24), (47, 32), (52, 42)]]
    dt = "".join(line(smooth(p), CD, w, .6) for p, w in zip(fo, (1.6, 1.4, 1.2, 1.9, 1.4)))+"".join(line(smooth([(x-1.6, y+.6) for x, y in p]), CH, 1.1, .55) for p in fo)
    dt += line(smooth([(12, 55), (22, 57.4), (31, 55.4)]), CD, 1.2, .45)
    # a patch, sewn on
    pt = "M25.6,42.6L39,40.8L40.8,52.4L27,54.4Z"
    dt += path(pt, "#7e4a34", stroke=CD, stroke_width="1")+line(pt, "#e9cf9c", 1, .9, stroke_dasharray="1.8 2.4", transform="translate(33.2 47.6) scale(.8) translate(-33.2 -47.6)")
    D.add(D.part(bag, CL, dt, d=9, dark=CD, light="#fff0cc", hi=.5))
    D.add(D.part([tube([(37, 24, 1.5), (43, 28, 1.5), (44.4, 34, 1.5)]), tube([(36, 24, 1.5), (38.4, 30, 1.5), (37, 35.6, 1.5)])], "#c9a566", d=1.8, dark=CD, light=L, hi=.5))
    D.add(D.part([tube([(25.6, 20.4, 1.9), (32, 22.4, 1.9), (38.4, 20.4, 1.9)]), tube([(25.4, 23.4, 1.9), (32, 25.4, 1.9), (38.6, 23.4, 1.9)])], "#c9a566", "".join(line(f"M{x},18L{x+2.4},28", CD, .8, .7) for x in (25, 28, 31, 34)), d=2, dark=CD, light=L, hi=.55))
    D.add(D.part(poly(circ((36.6, 23.6), 2.9)), "#c9a566", d=2.2, dark=CD, light=L, hi=.6))
    o["item"] = D.svg()
    # bucket: empty, wider at the top, with a bail handle standing up
    D = Doc(64, 64, 1.1)
    arch = [(9.6, 27), (12, 14.4), (22, 7), (32, 5.8), (42, 7), (52, 14.4), (54.4, 27)]
    D.add(D.part(tube([(x, y, 1.7) for x, y in arch]), "#6b717d", d=2, dark=STEEL_D, light="#eef4f6", hi=.7))
    D.add(D.part(tube([(25, 6.4, 2.9), (32, 6, 3.1), (39, 6.4, 2.9)]), WOOD, d=2.6, dark=WOOD_D, light="#ffcf90", hi=.6, ao=.3))
    body = poly(ell(32, 27, 23, 9, 180, 360)+ell(32, 53, 15.5, 6.6, 0, 180))
    an = [(math.cos(math.radians(a)), math.sin(math.radians(a))) for a in (22, 44, 66, 88, 110, 132, 156)]
    st = "".join(line(f"M{32+23*c:.1f},{27+9*k:.1f}L{32+15.5*c:.1f},{53+6.6*k:.1f}", WOOD_D, 1.4, .85)+line(f"M{33.2+23*c:.1f},{27+9*k:.1f}L{33.2+15.5*c:.1f},{53+6.6*k:.1f}", "#e0a468", .8, .55) for c, k in an)
    D.add(D.part(body, "#94602f", st, d=9, dark=WOOD_D, light="#ffd598", hi=.45))
    for y, h in ((32.5, 4.4), (47.5, 4)):
        r = lambda yy: (23-(yy-27)*7.5/26, 9-(yy-27)*2.4/26)
        D.add(D.part(poly(ell(32, y, r(y)[0]+.5, r(y)[1], 0, 180)+ell(32, y+h, r(y+h)[0]+.5, r(y+h)[1], 180, 0)), "#6b717d", d=3, dark=STEEL_D, light="#eef4f6", hi=.6, ao=.35))
    D.add(D.part(poly(ell(32, 27, 23, 9)), "#b07a42", d=2.6, dark=WOOD_D, light="#ffdca4", hi=.65, ao=0))
    ins = "".join(line(f"M{32+20*math.cos(math.radians(a)):.1f},{27.6+6.8*math.sin(math.radians(a)):.1f}L{32+16*math.cos(math.radians(a)):.1f},{38+5*math.sin(math.radians(a)):.1f}", "#160a08", 1.2, .8) for a in (200, 222, 244, 266, 288, 310, 335))
    ins += path(poly(ell(33, 33, 17, 5.4)), "#1a0d0a", opacity=".75")
    D.add(D.part(poly(ell(32, 27.6, 20, 6.8)), "#5a3520", ins, d=2.4, dark="#120706", light="#7a4a28", hi=.2, ink=.5, ao=0))
    for x in (9.8, 54.2): D.add(D.part(poly(circ((x, 28.4), 3)), STEEL, d=2.4, dark=STEEL_D, light="#fff", hi=.6, ao=.4))
    o["bucket"] = D.svg()
    return o
