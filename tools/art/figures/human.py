"""The villager: a small 3D skeleton, projected by the game's camera and dressed with 2D shapes."""
import math
from lib import *

W, H, AX, AY = 128, 240, 64, 221      # canvas and the ground point between the feet
SKIN, SKIN_D, SKIN_L = "#c98d63", "#5a2a20", "#ffd9a8"
TUNIC, TUNIC_D = "#6a6a40", "#1f2018"
LINEN, LINEN_D = "#cdbb97", "#4a3a34"
HOOD, HOOD_D = "#8a4128", "#2c0f12"
TROU, TROU_D = "#5b4a3d", "#1c1316"
BOOT, BOOT_D = "#6b4024", "#1f0f0c"
HAIR, HAIR_D = "#5e3820", "#1b0c0a"
STEP = 23                              # how far a planted foot moves back per frame

def foot(h, pitch, lift=0, pivot="heel"):
    """Foot in the (f,u) plane. h: where the heel would be if flat. pitch>0 lifts the heel."""
    a = math.radians(pitch); L = 19
    if pivot == "heel": hf, hu = h, lift
    else: hf, hu = h+L-L*math.cos(a), lift+L*math.sin(a)
    fwd, up = (math.cos(a), -math.sin(a)), (math.sin(a), math.cos(a))
    at = lambda x, y: (hf+fwd[0]*x+up[0]*y, hu+fwd[1]*x+up[1]*y)
    return dict(heel=at(1, 6), ball=at(L-3, 5), toe=at(L+2, 4), ankle=at(3, 15))

def pose(frame):
    if frame is None:
        return dict(feet={1: foot(-5, 0), -1: foot(-9, 0)}, hip=113, arm={1: (4, 14), -1: (-2, 16)}, twist=0, lat=11.5)
    s, k = STEP, frame % 4
    lead = 1 if k < 2 else -1
    if k % 2 == 0:
        return dict(feet={lead: foot(s-7, -16), -lead: foot(-s-7, 34, 0, "ball")}, hip=110,
                    arm={lead: (-26, 10), -lead: (21, 20)}, twist=-3*lead, lat=9.5)
    return dict(feet={lead: foot(-7, 0), -lead: foot(-13, 30, 10)}, hip=113.5, arm={lead: (-3, 14), -lead: (3, 22)}, twist=0, lat=9.5)

def knee(hip, ank, a=51, b=49):
    dx, dy = ank[0]-hip[0], ank[1]-hip[1]; d = min(math.hypot(dx, dy), a+b-.05)
    x = (a*a-b*b+d*d)/(2*d); h = math.sqrt(max(0, a*a-x*x)); ux, uy = dx/math.hypot(dx, dy), dy/math.hypot(dx, dy)
    return hip[0]+ux*x-uy*h, hip[1]+uy*x+ux*h

def human(view, frame):
    D = Doc(W, H); P = Cam(view, AX, AY); ps = pose(frame); front = view == "front"
    hu = ps["hip"]; dz = hu-113
    # --- legs, far one first
    legs = {}
    for s in (1, -1):
        lat = ps["lat"]; ft = ps["feet"][s]; hp = (0, hu); kn = knee(hp, ft["ankle"])
        q = lambda fu, l=lat: P(fu[0], s*l, fu[1])
        hipP, kneeP, ankP = P(0, s*10, hu), q(kn, lat+.5), q(ft["ankle"])
        legs[s] = (hp, kn)
        mid = lerp(kneeP, ankP, .46)
        g = D.part(tube([(*lerp(hipP, kneeP, .16), 11), (*lerp(hipP, kneeP, .55), 11.8), (*kneeP, 10), (*lerp(kneeP, ankP, .6), 9.4)]), TROU,
                   line(smooth([(kneeP[0]-7, kneeP[1]+1), (kneeP[0], kneeP[1]+4), (kneeP[0]+8, kneeP[1]+2)]), TROU_D, 1.3, .6)
                   + line(smooth([(kneeP[0]-6, kneeP[1]-8), (kneeP[0]+2, kneeP[1]-5)]), TROU_D, 1.1, .45), d=8, dark=TROU_D, light="#c9a27c", hi=.35)
        heel, ball, toe = q(ft["heel"]), q(ft["ball"]), q(ft["toe"])
        shoe = poly(hull(circ(heel, 6.6)+circ(ankP, 7.6)+circ(ball, 7)+circ(toe, 5.6)))
        sole = [(heel[0]-5, heel[1]+4.2), (ball[0], ball[1]+5), (toe[0]+(5), toe[1]+2.6)]
        g += D.part([tube([(*mid, 9.8), (*lerp(mid, ankP, .55), 8.6), (*ankP, 7.8)]), shoe], BOOT,
                    line(smooth([lerp(ankP, heel, .3), (lerp(ankP, ball, .55)[0]+2, lerp(ankP, ball, .55)[1]-3)]), BOOT_D, 1.4, .7)
                    + line(smooth(sole), BOOT_D, 3, .75)
                    + line(smooth([(ankP[0]-7, ankP[1]-4), (ankP[0]+1, ankP[1]-1), (ankP[0]+8, ankP[1]-4)]), BOOT_D, 1.6, .6), d=7, dark=BOOT_D, light="#f0b67c", hi=.5)
        a = math.atan2(ankP[1]-mid[1], ankP[0]-mid[0])-math.pi/2
        def loc(x, y): return (mid[0]+x*math.cos(a)-y*math.sin(a), mid[1]+x*math.sin(a)+y*math.cos(a))
        g += D.part(smooth([loc(-11, -6), loc(-6, -9.4), loc(0, -10.4), loc(6, -9.4), loc(11, -6), loc(10.8, -2.4), loc(5.5, .8), loc(0, 1.8), loc(-5.5, .8), loc(-10.8, -2.4)], True), "#83522f", d=4, dark=BOOT_D, light="#f0b67c", ao=.35)
        legs[s] += (g, P.depth((ft["heel"][0]+ft["ball"][0])/2, s*lat))
    for s in sorted((1, -1), key=lambda s: legs[s][3]): D.add(legs[s][2])

    # --- arms
    tw = ps["twist"]
    def band2(e, w):
        a = math.atan2(w[1]-e[1], w[0]-e[0])-math.pi/2; o = lerp(e, w, .36)
        return [(o[0]+x*math.cos(a)-y*math.sin(a), o[1]+x*math.sin(a)+y*math.cos(a)) for x, y in ((-7.8, -2.5), (0, -.6), (7.8, -2.5), (7.6, 3), (0, 5.6), (-7.6, 3))]
    def arm(s):
        a, b = ps["arm"][s]; a1, a2 = math.radians(a), math.radians(a+b); out = 5
        S = (-tw*s*1.0, s*21, 173.5+dz)
        E = (S[0]+34*math.sin(a1), s*(22+out), S[2]-34*math.cos(a1))
        Wr = (E[0]+27*math.sin(a2), s*(22+out+1), E[2]-27*math.cos(a2))
        Hd = (Wr[0]+9*math.sin(a2+.1), s*(22+out-1), Wr[2]-9*math.cos(a2+.1))
        s_, e, w, h = P(*S), P(*E), P(*Wr), P(*Hd); cuff = lerp(e, w, .34)
        g = D.part([tube([(*lerp(e, w, .15), 6.4), (*w, 4.7)]), poly(hull(circ(w, 4.6)+circ(h, 5.6)+circ(lerp(w, h, 1.45), 4.4))),
                    tube([(*lerp(w, h, .5), 3.2), (h[0]+(4.6 if front else 5), h[1]+1.5, 2.5)])], SKIN,
                   line(smooth([(h[0]-1, h[1]+2), (h[0]-.4, h[1]+9)]), SKIN_D, .9, .7)+line(smooth([(h[0]+2, h[1]+2), (h[0]+2.2, h[1]+9)]), SKIN_D, .9, .6),
                   d=5, dark=SKIN_D, light=SKIN_L, grain=.2)
        nx, ny = -(e[1]-s_[1]), e[0]-s_[0]; n = math.hypot(nx, ny); nx, ny = nx/n, ny/n
        fold = lambda t, k, o=1, l=2: line(smooth([(lerp(s_, e, t)[0]+o*nx*9, lerp(s_, e, t)[1]+o*ny*9), (lerp(s_, e, t+k)[0]+o*nx*3, lerp(s_, e, t+k)[1]+o*ny*3), (lerp(s_, e, t+k*.8)[0]-o*nx*l, lerp(s_, e, t+k*.8)[1]-o*ny*l)]), LINEN_D, 1.3, .5)
        g += D.part(tube([(*s_, 9.4), (*lerp(s_, e, .5), 9), (*e, 8.3), (*cuff, 7.2)]), LINEN, fold(.3, .16, -1, 0)+fold(.62, .13, 1, 3)+fold(.82, -.08, -1, 2)+fold(.93, .1, 1, 5), d=6.5, dark=LINEN_D, light="#fff3d2", hi=.6, grain=.28)
        g += D.part(smooth(band2(e, w), True), "#bba783", d=4, dark=LINEN_D, light="#fff3d2", ao=.3)
        return g
    D.add(arm(-1))

    # --- tunic skirt: follows the thighs
    hemu = 74+dz; pts = P.ring(0, 0, 121+dz, 17, 13.5)+P.ring(0, 0, 106+dz, 21.5, 17)
    hem = []
    for s in (1, -1):
        hp, kn = legs[s][0], legs[s][1]; t = (hp[1]-hemu)/(hp[1]-kn[1]); f = hp[0]+(kn[0]-hp[0])*t
        hem += P.ring(f*.72, s*10, hemu, 14.5, 17)
    pts += hem; hl = hull(pts); xs = [x for x, _ in hl]; lo = max(y for _, y in hl)
    top = P(0, 0, 118+dz)
    det = ""
    for i, (u, o, w) in enumerate([(-.62, .5, 1.6), (-.25, .35, 1.3), (.12, .55, 2.2), (.45, .5, 1.6), (.75, .45, 1.5)]):
        cx = (max(xs)+min(xs))/2; x = cx+u*(max(xs)-min(xs))/2
        det += line(smooth([(top[0]+u*13, top[1]+7), (lerp((top[0]+u*13, 0), (x, 0), .5)[0]+1, (top[1]+lo)/2), (x, lo+3)]), TUNIC_D, w, o)
        det += line(smooth([(top[0]+u*13-2.2, top[1]+12), (lerp((top[0]+u*13, 0), (x, 0), .5)[0]-1.6, (top[1]+lo)/2), (x-3, lo+3)]), "#a9ad6c", 1.1, .4)
    hemh = hull(hem); il = min(range(len(hemh)), key=lambda i: hemh[i][0]); ir = max(range(len(hemh)), key=lambda i: hemh[i][0])
    walk = lambda a, b: [hemh[(a+i) % len(hemh)] for i in range((b-a) % len(hemh)+1)]
    low = max(walk(il, ir), walk(ir, il), key=lambda p: sum(y for _, y in p)/len(p))
    det += line(poly([(x, y-4.4) for x, y in low], False), "#a3834a", 2.4, .9)+line(poly([(x, y-6.4) for x, y in low], False), TUNIC_D, .8, .6)
    det = f'<g>{det}</g>'
    # hide the hem band where it would run over the top (only its lower half is visible)
    D.add(D.part(poly(hl), TUNIC, det.replace('<g>', '<g>', 1), d=10, dark=TUNIC_D, light="#d8d38c", hi=.42))

    # --- torso
    tor = hull(P.ring(0, 0, 120+dz, 17, 13.5)+P.ring(1, 0, 160+dz, 21.5, 15)+P.ring(0, 0, 180+dz, 21, 10))
    det = ""
    if front:
        a, b = P(15, -1, 178+dz), P(14, -1, 124+dz)
        det += line(smooth([a, lerp(a, b, .5), b]), TUNIC_D, 1.5, .75)
        for t in (.42, .6, .78):
            m = lerp(a, b, t); det += f'<circle cx="{m[0]+.3}" cy="{m[1]}" r="1.7" fill="#d2ab63" stroke="{TUNIC_D}" stroke-width=".8"/>'
        det += line(smooth([P(8, 16, 132+dz), P(12, 9, 138+dz), P(14, 3, 136+dz)]), TUNIC_D, 1.4, .5)
        det += line(smooth([P(6, 20, 146+dz), P(11, 13, 150+dz)]), TUNIC_D, 1.2, .4)
        det += line(smooth([P(14, -6, 134+dz), P(9, -14, 142+dz)]), TUNIC_D, 1.4, .5)
    else:
        a, b = P(-14, 0, 176+dz), P(-14, 0, 126+dz)
        det += line(smooth([a, lerp(a, b, .5), b]), TUNIC_D, 1.2, .5)
        for r0, u0, r1, u1 in ((3, 130, 13, 138), (-3, 131, -13, 140), (6, 142, 15, 152)):
            det += line(smooth([P(-14, r0, u0+dz), P(-13, (r0+r1)/2, (u0+u1)/2+2+dz), P(-9, r1, u1+dz)]), TUNIC_D, 1.4, .45)
    D.add(D.part(poly(tor), TUNIC, det, d=11, dark=TUNIC_D, light="#d8d38c", hi=.42))

    # --- belt (only the near half of the ring shows)
    near = lambda ring: sorted(ring, key=lambda p: p[0])
    def band(u0, u1, a, b):
        t0, t1 = (-45, 135) if front else (-135, 45)
        return P.ring(0, 0, u0+dz, a, b, t0=t0, t1=t1)+P.ring(0, 0, u1+dz, a, b, t0=t0, t1=t1)[::-1]
    D.add(D.part(poly(band(125, 117, 18.6, 15)), "#573018", line(poly(P.ring(0, 0, 123.6+dz, 18.6, 15), False), "#c08a52", .8, .55), d=4.5, dark="#160a0a", light="#e0a468"))
    if front:
        c = P(15.5, -1, 121+dz)
        D.add(D.part(poly([(c[0]-5, c[1]-4.2), (c[0]+3.6, c[1]-6.2), (c[0]+3.6, c[1]+3.4), (c[0]-5, c[1]+5.2)]), "#b08d4d", path(poly([(c[0]-2.6, c[1]-1.8), (c[0]+1.4, c[1]-2.8), (c[0]+1.4, c[1]+1.4), (c[0]-2.6, c[1]+2.3)]), "#2a160e"), d=3, dark="#3a2412", light="#ffe7a4", hi=.8, ao=.3))
        t = [P(16, -6, 117+dz), P(18, -6.5, 106+dz), P(18, -7, 98+dz)]
        D.add(D.part(tube([(*t[0], 2.6), (*t[1], 2.8), (*t[2], 2.2)]), "#573018", d=3, dark="#160a0a", light="#e0a468", ao=.35))
    c = P(8 if front else -7, 17, 109+dz)          # pouch on the right hip, seen in both views
    D.add(D.part(smooth([(c[0]-7.5, c[1]-7), (c[0]+7, c[1]-7), (c[0]+8.5, c[1]+4), (c[0]+3, c[1]+9), (c[0]-5, c[1]+8.6), (c[0]-9, c[1]+3)], True), "#7a4a28",
                 path(smooth([(c[0]-9, c[1]-8), (c[0]+9, c[1]-8), (c[0]+8, c[1]-1), (c[0], c[1]+3), (c[0]-8.5, c[1]-1)], True), "#8d5932", stroke=BOOT_D, stroke_width="1")
                 + f'<circle cx="{c[0]}" cy="{c[1]+.6}" r="1.6" fill="#d2ab63" stroke="{BOOT_D}" stroke-width=".7"/>', d=5, dark=BOOT_D, light="#f0b67c", hi=.45))

    # --- neck, then the head and the cowl in the right order
    n0, n1 = P(1, 0, 180+dz), P(3, 0, 198+dz)
    D.add(D.part(tube([(*n0, 8), (*n1, 7.5)]), "#a96f4c", d=5, dark=SKIN_D, light=SKIN_L))
    cowl_low = P.ring(.5, 0, 174+dz, 24.5, 17); cowl_top = P.ring(1.5, 0, 189+dz, 13.5, 12)
    cw = hull(cowl_low+cowl_top)
    if front:
        k = P(16, -1, 172+dz)
        cd = line(smooth([P(-3, 20, 180+dz), P(11, 11, 176+dz), P(15, -2, 177+dz), P(10, -15, 181+dz)]), HOOD_D, 1.8, .6)
        cd += line(smooth([P(0, 15, 188+dz), P(11, 8, 183+dz), P(13, -4, 184+dz)]), HOOD_D, 1.4, .5)
        cd += line(smooth([P(-3, 21, 182.5+dz), P(11, 12, 178.5+dz), P(15, 0, 179.5+dz)]), "#d58a5c", 1.2, .5)
        inner = path(poly(cowl_top), "#3a1714")
        cowl = D.part(poly(cw), HOOD, cd+inner, d=7, dark=HOOD_D, light="#f2a878", hi=.45)
        # draw a slit of dark hood lining behind the neck, then the neck again in front of it
        D.add(cowl); D.add(D.part(tube([(*P(2, 0, 188+dz), 7), (*n1, 7.5)]), "#a96f4c", d=5, dark=SKIN_D, light=SKIN_L, ao=0, ink=.4))
        D.add(head(D, P(4, 0, 209+dz), True))
    else:
        D.add(head(D, P(4, 0, 209+dz), False))
        hood = [P(-8, 14, 190+dz), P(-11, 0, 193+dz), P(-7, -14, 191+dz), P(-15, -11, 172+dz), P(-19, -1, 154+dz), P(-16, 10, 168+dz)]
        cd = line(smooth([P(-10, 12, 183+dz), P(-16, 0, 178+dz), P(-10, -13, 184+dz)]), HOOD_D, 2, .6)
        cd += line(smooth([P(-12, 11, 176+dz), P(-17, 0, 169+dz), P(-13, -10, 176+dz)]), HOOD_D, 1.6, .5)
        cd += line(smooth([P(-10, 12, 185.5+dz), P(-16, 1, 180.5+dz)]), "#d58a5c", 1.2, .5)
        up = [p for p in cw]
        D.add(D.part(poly(hull(P.ring(.5, 0, 174+dz, 24.5, 17)+P.ring(0, 0, 187+dz, 15, 12))), HOOD, "", d=7, dark=HOOD_D, light="#f2a878", hi=.45))
        D.add(D.part(smooth(hood, True), HOOD, cd, d=8, dark=HOOD_D, light="#f2a878", hi=.5))
    D.add(arm(1))
    return D.svg()

def head(D, c, front):
    X, Y = c; m = lambda s: "".join(s)
    def T(pts, close=True): return smooth([(X+x, Y+y) for x, y in pts], close)
    g = ""
    if front:
        face = T([(-13, -8), (-13, 3), (-9, 11), (-1, 17), (7, 20), (12, 17), (15.5, 9), (16.5, 0), (15, -10), (4, -17), (-8, -15)])
        d = path(T([(0, 4), (3, 9), (-1, 11), (-5, 8)]), "#b0603f", opacity=".35")
        d += path(T([(-3, -4), (3, -5.5), (5.5, -1), (4, 3), (-2, 2.5)]), "#7a4430", opacity=".45")+path(T([(9, -4.5), (14, -4), (15.5, 0), (13, 3), (9.5, 1)]), "#7a4430", opacity=".45")
        g += D.part(face, SKIN, d, d=8, dark=SKIN_D, light=SKIN_L, hi=.5, grain=.18)
        # beard with moustache
        beard = T([(-12.5, 0), (-9.5, 1), (-7, 7), (-2, 10.5), (3, 8.6), (7.6, 7.6), (11.5, 8), (14.2, 6), (16.2, 3), (16, 10), (13.4, 17.5), (9, 22.5), (4, 21.5), (-4, 17.5), (-10, 11)])
        bd = "".join(line(T(p, False), HAIR_D, 1, .55) for p in ([(-8, 7), (-5, 14)], [(-3, 12), (0, 18)], [(3, 14), (5, 20)], [(12, 12), (10.5, 19)]))
        bd += "".join(line(T(p, False), "#a86f42", .9, .6) for p in ([(-10, 5), (-7, 11)], [(-1, 12), (2.5, 18)], [(8, 15), (8, 20)]))
        g += D.part(beard, HAIR, bd, d=5, dark=HAIR_D, light="#c98a55", ink=.35, hi=.4, ao=.3)
        g += line(T([(4, 12.2), (7.5, 11.6), (11, 12)], False), "#3a120f", 1.7)+line(T([(5.5, 13.8), (9.5, 13.5)], False), "#b8694c", 1.2, .9)
        # eyes, brows, nose
        for x, w in ((1.2, 2.7), (12, 2.2)):
            g += path(T([(x-w, .2), (x, -1.4), (x+w, 0), (x, 1.5)]), "#d3bd9d", stroke="#4a261c", stroke_width=".7")
            g += f'<ellipse cx="{X+x+.6:.2f}" cy="{Y-.1:.2f}" rx="1.5" ry="1.6" fill="#23140f"/><circle cx="{X+x:.2f}" cy="{Y-.8:.2f}" r=".55" fill="#fff4dc"/>'
        g += line(T([(-2.6, -.6), (1, -2.3), (4.4, -.6)], False), "#1e0d0a", 1.3)+line(T([(9.4, -.8), (12, -2.2), (14.6, -.5)], False), "#1e0d0a", 1.2)
        g += line(T([(-3.4, -3.9), (1, -5.4), (4.8, -4.6)], False), "#33190e", 1.8)+line(T([(9.6, -4.6), (12.6, -5.2), (15.2, -3.6)], False), "#33190e", 1.7)
        g += path(T([(7.2, -2), (9.6, 3.6), (10.6, 5.6), (8.4, 7), (5.6, 6), (6.4, 2)]), "#d89a6e")+line(T([(9, 0), (10.9, 5.4), (8.6, 7.2), (5.6, 6.2)], False), "#5a2a20", 1.1, .85)+line(T([(7, .5), (7.4, 4)], False), "#ffdcae", 1.2, .8)
        ear = T([(-13.6, -2), (-10.6, -3), (-9.4, 1), (-10.8, 6), (-13.4, 5)])
        g += D.part(ear, SKIN, line(T([(-12, 0), (-10.8, 2), (-12, 4)], False), SKIN_D, 1, .7), d=2.5, dark=SKIN_D, light=SKIN_L, ink=.5, ao=.3)
        hair = T([(-14, 5), (-18.4, 2), (-17, -3), (-19.6, -8), (-16.4, -13), (-15.8, -19), (-9, -21), (-5, -25.6), (3, -23.6), (10, -24.4), (13, -19), (18, -14.6), (17, -8.6), (18.4, -3), (15.2, -6.5), (12.4, -9.6), (9.5, -7), (6.8, -11), (2, -7.4), (-1, -9.6), (-5, -5.5), (-8.2, -4), (-9.6, .5), (-11.4, -3.2), (-13, 0)])
        lk = [[(-3, -20), (-10, -14), (-14, -4)], [(0, -21), (-5, -14), (-8, -5)], [(3, -21), (1, -14), (2, -8)], [(5, -21), (9, -15), (9.6, -8)], [(8, -20), (14, -14), (16.4, -5)]]
        g += D.part(hair, HAIR, m(line(T(p, False), HAIR_D, 1.4, .6) for p in lk)+m(line(T([(x-2, y+1) for x, y in p], False), "#b87c4a", 1.2, .55) for p in lk[:3]), d=7, dark=HAIR_D, light="#d09a62", hi=.5)
    else:
        jaw = T([(2, -4), (15, -5), (16, 3), (14, 11), (9, 15), (2, 14)])
        g += D.part(jaw, SKIN, d=5, dark=SKIN_D, light=SKIN_L)
        g += D.part(T([(9, 3), (13, 5), (16.4, 3), (16, 9), (12.4, 15.4), (7, 15), (6, 8)]), HAIR, d=4, dark=HAIR_D, light="#c98a55", ink=.3)
        hair = T([(-17.4, 6), (-16, 0), (-19.4, -5), (-16.6, -11), (-15.6, -18), (-8.6, -20.6), (-3, -25.4), (4, -23.2), (11, -23), (13.4, -17.4), (18, -12), (16.8, -5), (15.4, -1), (12.6, -4), (10.6, 1), (8.6, 8), (7.4, 14.5), (4.5, 12.5), (2, 17.5), (-1.6, 14.6), (-5, 18), (-7.6, 13.6), (-11.4, 14.4), (-12.6, 9.6)])
        lk = [[(0, -17), (-8, -17), (-13.6, -10), (-16, -3)], [(1, -15), (-6, -11), (-10, -3), (-15, 3)], [(2, -14), (-2, -6), (-3, 3), (-8.6, 9)], [(4, -14), (4, -4), (2.4, 5), (-1.6, 11)], [(5, -15), (9, -9), (7.6, 1), (4.6, 9)], [(5, -17), (12, -15), (14.6, -8)]]
        g += D.part(hair, HAIR, m(line(T(p, False), HAIR_D, 1.5, .6) for p in lk)+m(line(T([(x-2.4, y+1) for x, y in p], False), "#b87c4a", 1.3, .5) for p in lk[:5]), d=9, dark=HAIR_D, light="#d09a62", hi=.5)
        g += D.part(T([(9.4, -2), (12.6, -3.2), (14, .6), (12.6, 5.4), (10, 5.6), (8.8, 2)]), SKIN, line(T([(11, 0), (12.4, 1), (11.2, 3.8)], False), SKIN_D, 1, .7), d=2.5, dark=SKIN_D, light=SKIN_L, ink=.5, ao=.3)
    return g
