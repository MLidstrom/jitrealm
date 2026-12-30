"""People in parts: bodies, faces, hair and clothes, each drawn by itself on one shared skeleton.

A part is a function that gives its pieces: {slot: svg}. The slots are laid over each other in the order of ORDER.
What can be dyed is drawn in grey; the game turns grey into a ramp of dark, middle and light.
Lengths are those of the skeleton: f forward, r to the figure's right, u up (lib.Cam)."""
import math
from lib import *

W, H, AX, AY = 128, 240, 64, 221        # canvas of a body frame, and the ground point between the feet
HW, HH, HX, HY = 128, 160, 64, 60       # canvas of a head frame, and the middle of the head in it
FRAMES = [("front", None)] + [("front", k) for k in range(4)] + [("back", None)] + [("back", k) for k in range(4)] + [("front", "sit"), ("back", "sit")] \
    + [(v, k) for v in ("front", "back") for k in ("bend", "crouch")]          # on the way down to the seat, and up from it
STEP = 31                               # how far a planted foot moves back per frame

G, G_D, G_L, G_H = "#8c8c8c", "#262626", "#e8e8e8", "#bdbdbd"     # grey: middle, dark, light, light lines
LEATHER, LEATHER_D = "#573018", "#160a0a"

# From the back to the front, as each view is laid
ORDER = {
    "front": ["cape", "hair_behind", "leg_far", "leg_near", "arm_far", "hips", "torso", "belt", "neck", "collar", "throat",
              "head", "beard", "features", "ear", "braid", "hair", "hat", "arm_near"],
    "back": ["leg_far", "leg_near", "arm_far", "hips", "torso", "belt", "neck", "head", "beard", "collar", "hair", "ear",
             "cape", "hair_behind", "hat", "arm_near"],
}
# In one slot, what is worn over what
KINDS = ["body", "face", "beard", "bottom", "feet", "top", "belt", "scarf", "hair", "hat"]

# up: height; sh: shoulders to the side; each ring (sideways, forward); arm and leg: thickness; hl: hips to the side
BODIES = {
    "man_normal": dict(sex="man", up=1, sh=21, top=(21, 10), chest=(21.5, 15), waist=(17, 13.5), hip=(21.5, 17), hl=10, arm=1, leg=1, neck=1, bust=0),
    "woman_normal": dict(sex="woman", up=.955, sh=17.2, top=(17, 9), chest=(17.6, 13), waist=(13.6, 11.2), hip=(19.6, 16), hl=9.4, arm=.84, leg=.92, neck=.82, bust=4.6),
}

class Tall(Cam):
    def __init__(self, view, up): super().__init__(view, AX, AY); self.up = up
    def __call__(self, f, r, u): return super().__call__(f, r, u*self.up)

def foot(h, pitch, lift=0, pivot="heel"):
    """Foot in the (f,u) plane. h: where the heel would be if flat. pitch>0 lifts the heel."""
    a = math.radians(pitch); L = 19
    if pivot == "heel": hf, hu = h, lift
    else: hf, hu = h+L-L*math.cos(a), lift+L*math.sin(a)
    fwd, up = (math.cos(a), -math.sin(a)), (math.sin(a), math.cos(a))
    at = lambda x, y: (hf+fwd[0]*x+up[0]*y, hu+fwd[1]*x+up[1]*y)
    return dict(heel=at(1, 6), ball=at(L-3, 5), toe=at(L+2, 4), ankle=at(3, 15))

SEAT = 63                               # how high the seat of a chair is
# On the way down to it the feet stay where they are. ahead: how far before the middle of the seat the hips are; lean: of the back;
# back, up: how far back and up (from the front, from behind) on the canvas one is drawn, to leave room for hat, knees and feet
DOWN = {"bend": dict(ahead=31, hip=101, lean=.3, back=5, up=(6, -9), arm=(4, 26)), "crouch": dict(ahead=13, hip=86, lean=.34, back=9, up=(12, 3), arm=(12, 36)),
        "sit": dict(ahead=0, hip=SEAT+11, lean=0, back=12, up=(14, 14), arm=(20, 42))}

def pose(frame):
    if frame in DOWN:
        d = DOWN[frame]; a, c = d["arm"]; h = -d["ahead"]
        return dict(feet={1: foot(43+h, 4, 8), -1: foot(40+h, 4, 9)}, hip=d["hip"], arm={1: (a, c), -1: (a+4, c-2)}, twist=0, lat=10.5)
    if frame is None:
        return dict(feet={1: foot(-5, 0), -1: foot(-9, 0)}, hip=113, arm={1: (4, 14), -1: (-2, 16)}, twist=0, lat=11.5)
    s, k = STEP, frame % 4
    lead = 1 if k < 2 else -1
    if k % 2 == 0:
        return dict(feet={lead: foot(s-7, -16), -lead: foot(-s-7, 34, 0, "ball")}, hip=110-(s-23)*.3,
                    arm={lead: (-26, 10), -lead: (21, 20)}, twist=-3*lead, lat=9.5)
    return dict(feet={lead: foot(-7, 0), -lead: foot(-13, 30, 10)}, hip=113.5, arm={lead: (-3, 14), -lead: (3, 22)}, twist=0, lat=9.5)

def knee(hip, ank, a=51, b=49):
    dx, dy = ank[0]-hip[0], ank[1]-hip[1]; n = math.hypot(dx, dy); d = min(n, a+b-.05)
    x = (a*a-b*b+d*d)/(2*d); h = math.sqrt(max(0, a*a-x*x)); ux, uy = dx/n, dy/n
    return hip[0]+ux*x-uy*h, hip[1]+uy*x+ux*h

class Fig:
    """One body in one frame: where everything is, for the parts to draw on."""
    def __init__(self, D, b, view, frame):
        self.D, self.b, self.P, self.ps, self.front = D, b, Tall(view, b["up"]), pose(frame), view == "front"
        self.hu = self.ps["hip"]; self.dz = self.hu-113; self.sits = frame in ("sit", "crouch"); down = DOWN.get(frame); self.lean = down["lean"] if down else 0
        # The seat is at the same point of the canvas whoever sits, tall or short
        if down: self.P.ox -= down["back"]; self.P.oy -= down["up"][view == "back"]-SEAT*.866*(b["up"]-1)
        self.legs = {}
        for s in (1, -1):
            lat = self.ps["lat"]*b["hl"]/10; ft = self.ps["feet"][s]; hp = (0, self.hu); kn = knee(hp, ft["ankle"])
            q = lambda fu, l=lat, s=s: self.P(fu[0], s*l, fu[1])
            self.legs[s] = dict(hp=hp, kn=kn, ft=ft, lat=lat, hipP=self.P(0, s*b["hl"], self.hu), kneeP=q(kn, lat+.5), ankP=q(ft["ankle"]),
                                heel=q(ft["heel"]), ball=q(ft["ball"]), toe=q(ft["toe"]), depth=self.P.depth((ft["heel"][0]+ft["ball"][0])/2, s*lat))
        self.far, self.near = sorted((1, -1), key=lambda s: self.legs[s]["depth"])
        self.arms = {}
        for s in (1, -1):
            a, c = self.ps["arm"][s]; a1, a2 = math.radians(a), math.radians(a+c); sh = b["sh"]; out = 5
            S = (-self.ps["twist"]*s+self.bent(173.5), s*sh, 173.5+self.dz)
            E = (S[0]+34*math.sin(a1), s*(sh+1+out), S[2]-34*math.cos(a1))
            Wr = (E[0]+27*math.sin(a2), s*(sh+2+out), E[2]-27*math.cos(a2))
            Hd = (Wr[0]+9*math.sin(a2+.1), s*(sh+out), Wr[2]-9*math.cos(a2+.1))
            self.arms[s] = tuple(self.P(*p) for p in (S, E, Wr, Hd))
    def bent(self, u): return self.lean*max(0, u-113)
    def u(self, f, r, u): return self.P(f+self.bent(u), r, u+self.dz)
    def ring(self, u, ab, f=0, r=0, grow=0, **k): return self.P.ring(f+self.bent(u), r, u+self.dz, ab[0]+grow, ab[1]+grow, **k)
    def head(self): return self.u(4, 0, 209)
    def leg_at(self, s, u):
        """How far forward the leg is at a height."""
        l = self.legs[s]; hp, kn, an = l["hp"], l["kn"], l["ft"]["ankle"]
        if u >= kn[1]: t = (hp[1]-u)/(hp[1]-kn[1]); return hp[0]+(kn[0]-hp[0])*t
        t = min(1, (kn[1]-u)/max(1, kn[1]-an[1])); return kn[0]+(an[0]-kn[0])*t
    def thigh(self, s, t, r): l = self.legs[s]; return circ(lerp(l["hipP"], l["kneeP"], t), r*self.b["leg"])
    def shin(self, s, t, r): l = self.legs[s]; return circ(lerp(l["kneeP"], l["ankP"], t), r*self.b["leg"])
    def lap(self, t, r):
        """How far cloth reaches over the thighs of one who sits."""
        return [p for s in (1, -1) for p in self.thigh(s, t, r)]
    def torso(self, grow=0):
        b = self.b; p = self.ring(120, b["waist"], grow=grow)+self.ring(160, b["chest"], f=1, grow=grow)+self.ring(180, b["top"], grow=grow*.6)
        if b["bust"]: p += self.ring(158, (b["chest"][0]*.8, b["chest"][1]*.62), f=1+b["bust"], grow=grow)
        return hull(p)

def grey(D, shapes, det="", d=6, fill=G, **k):
    return D.part(shapes, fill, det, d=d, dark=k.pop("dark", G_D), light=k.pop("light", G_L), **k)

def seat_at(view, frame):
    """The point of the canvas that is over the middle of the seat."""
    d = DOWN[frame]; x, y = Cam(view, AX-d["back"], AY-d["up"][view == "back"])(-d["ahead"], 0, SEAT)
    return round(x), round(y)

# ---------------------------------------------------------------- the body, and the linen under the clothes

def body(F):
    D, P, b = F.D, F.P, F.b; o = {}
    for slot, s in (("leg_far", F.far), ("leg_near", F.near)):
        l = F.legs[s]; g = b["leg"]
        o[slot] = grey(D, [tube([(*lerp(l["hipP"], l["kneeP"], .16), 9.4*g), (*lerp(l["hipP"], l["kneeP"], .55), 9.6*g), (*l["kneeP"], 7.6*g), (*lerp(l["kneeP"], l["ankP"], .4), 7.4*g), (*l["ankP"], 5*g)]),
                           poly(hull(circ(l["heel"], 5*g)+circ(l["ankP"], 5*g)+circ(l["ball"], 5.4*g)+circ(l["toe"], 4*g)))], d=6, grain=.2)
    for slot, s in (("arm_far", -1), ("arm_near", 1)):
        s_, e, w, h = F.arms[s]; g = b["arm"]
        o[slot] = grey(D, [tube([(*s_, 7*g), (*lerp(s_, e, .5), 7*g), (*e, 6.2*g), (*lerp(e, w, .15), 6.4*g), (*w, 4.7*g)]),
                           poly(hull(circ(w, 4.6*g)+circ(h, 5.6*g)+circ(lerp(w, h, 1.45), 4.4*g))),
                           tube([(*lerp(w, h, .5), 3.2*g), (h[0]+(4.6 if F.front else 5)*g, h[1]+1.5, 2.5*g)])],
                       line(smooth([(h[0]-1, h[1]+2), (h[0]-.4, h[1]+9)]), G_D, .9, .7)+line(smooth([(h[0]+2, h[1]+2), (h[0]+2.2, h[1]+9)]), G_D, .9, .6), d=5, grain=.2)
    n0, n1 = F.u(1, 0, 180), F.u(3, 0, 198); g = b["neck"]
    o["neck"] = grey(D, [tube([(*n0, 8*g), (*n1, 7.5*g)]), poly(hull(F.ring(178, (b["top"][0]*.5, b["top"][1]*.8), f=2)+F.ring(184, (7*g, 7*g), f=1)))], d=5, fill="#747474")
    if F.front: o["throat"] = grey(D, tube([(*F.u(2, 0, 188), 7*g), (*n1, 7.5*g)]), d=5, fill="#747474", ao=0, ink=.4)
    return o

def linen(F):
    """What nobody is ever seen without."""
    D, b = F.D, F.b; c = dict(fill="#c4b594", dark="#4a3a34", light="#fff3d2")
    hem = []
    for s in (() if F.sits else (1, -1)): hem += F.ring(92, (11.5*b["leg"], 13*b["leg"]), f=F.leg_at(s, 92+F.dz)*.8, r=s*b["hl"])
    if F.sits: hem = F.lap(.4, 11)
    return {"hips": D.part(poly(hull(F.ring(121, b["waist"], grow=-1.5)+F.ring(106, b["hip"], grow=-2)+hem)), c["fill"], d=8, dark=c["dark"], light=c["light"]),
            "torso": D.part(poly(F.torso(-1.5)), c["fill"], d=9, dark=c["dark"], light=c["light"])}

# ---------------------------------------------------------------- clothes

def sleeve(F, s, g=1, to=.34, puff=0, band=True):
    """A sleeve to the given part of the forearm."""
    D = F.D; s_, e, w, h = F.arms[s]; g *= F.b["arm"]; cuff = lerp(e, w, to)
    nx, ny = -(e[1]-s_[1]), e[0]-s_[0]; n = math.hypot(nx, ny); nx, ny = nx/n, ny/n
    fold = lambda t, k, o=1, l=2: line(smooth([(lerp(s_, e, t)[0]+o*nx*9*g, lerp(s_, e, t)[1]+o*ny*9*g), (lerp(s_, e, t+k)[0]+o*nx*3, lerp(s_, e, t+k)[1]+o*ny*3), (lerp(s_, e, t+k*.8)[0]-o*nx*l, lerp(s_, e, t+k*.8)[1]-o*ny*l)]), G_D, 1.3, .5)
    o = grey(D, tube([(*s_, 9.4*g), (*lerp(s_, e, .5), 9*g+puff*.6), (*e, 8.3*g+puff), (*lerp(e, cuff, .7), 7.8*g+puff), (*cuff, 7.2*g)]),
             fold(.3, .16, -1, 0)+fold(.62, .13, 1, 3)+fold(.82, -.08, -1, 2)+fold(.93, .1, 1, 5), d=6.5, hi=.6, grain=.28)
    if band:
        a = math.atan2(w[1]-e[1], w[0]-e[0])-math.pi/2; c = lerp(e, w, to+.02)
        o += grey(D, smooth([(c[0]+g*x*math.cos(a)-y*math.sin(a), c[1]+g*x*math.sin(a)+y*math.cos(a)) for x, y in ((-7.8, -2.5), (0, -.6), (7.8, -2.5), (7.6, 3), (0, 5.6), (-7.6, 3))], True), d=4, fill="#777777", ao=.3)
    return o

def folds(hl, top, spread, marks):
    xs = [x for x, _ in hl]; lo = max(y for _, y in hl); cx = (max(xs)+min(xs))/2; det = ""
    for u, o, w in marks:
        x = cx+u*(max(xs)-min(xs))/2; a = top[0]+u*spread
        det += line(smooth([(a, top[1]+7), ((a+x)/2+1, (top[1]+lo)/2), (x, lo+3)]), G_D, w, o)
        det += line(smooth([(a-2.2, top[1]+12), ((a+x)/2-1.6, (top[1]+lo)/2), (x-3, lo+3)]), G_H, 1.1, .4)
    return det

def hem_line(hem, up, w=2.4, col=G_L, op=.75):
    """A band along the lower edge."""
    h = hull(hem); il = min(range(len(h)), key=lambda i: h[i][0]); ir = max(range(len(h)), key=lambda i: h[i][0])
    walk = lambda a, b: [h[(a+i) % len(h)] for i in range((b-a) % len(h)+1)]
    low = max(walk(il, ir), walk(ir, il), key=lambda p: sum(y for _, y in p)/len(p))
    return line(poly([(x, y-up) for x, y in low], False), col, w, op)+line(poly([(x, y-up-2) for x, y in low], False), G_D, .8, .6)

def torso_marks(F):
    b = F.b; k = b["chest"][0]/21.5; det = ""
    if F.front:
        for a in ([(8, 16, 132), (12, 9, 138), (14, 3, 136)], [(6, 20, 146), (11, 13, 150)], [(14, -6, 134), (9, -14, 142)]):
            det += line(smooth([F.u(f, r*k, u) for f, r, u in a]), G_D, 1.4, .45)
        if b["bust"]: det += line(smooth([F.u(12, 13*k, 153), F.u(17, 7*k, 149.5), F.u(16.5, 0, 152), F.u(16, -7*k, 149.5), F.u(9, -14*k, 153)]), G_D, 1.6, .42)
    else:
        a, c = F.u(-14, 0, 176), F.u(-14, 0, 126); det += line(smooth([a, lerp(a, c, .5), c]), G_D, 1.2, .5)
        for r0, u0, r1, u1 in ((3, 130, 13, 138), (-3, 131, -13, 140), (6, 142, 15, 152)):
            det += line(smooth([F.u(-14, r0*k, u0), F.u(-13, (r0+r1)/2*k, (u0+u1)/2+2), F.u(-9, r1*k, u1)]), G_D, 1.4, .45)
    return det

def tunic(F):
    D, b = F.D, F.b; hem = []
    for s in (() if F.sits else (1, -1)): hem += F.ring(74, (14.5*b["leg"], 17*b["leg"]), f=F.leg_at(s, 74+F.dz)*.72, r=s*b["hl"])
    if F.sits: hem = F.lap(.72, 13)
    hl = hull(F.ring(121, b["waist"])+F.ring(106, b["hip"])+hem)
    det = folds(hl, F.u(0, 0, 118), 13, [(-.62, .5, 1.6), (-.25, .35, 1.3), (.12, .55, 2.2), (.45, .5, 1.6), (.75, .45, 1.5)])
    skirt = grey(D, poly(hl), det+hem_line(hem, 4.4), d=10, hi=.42)
    det = torso_marks(F)
    if F.front:
        a, c = F.u(15+b["bust"]*.5, -1, 178), F.u(14, -1, 124); det += line(smooth([a, lerp(a, c, .5), c]), G_D, 1.5, .75)
        for t in (.42, .6, .78):
            m = lerp(a, c, t); det += f'<circle cx="{m[0]+.3}" cy="{m[1]}" r="1.7" fill="{G_L}" stroke="{G_D}" stroke-width=".8"/>'
    return {"hips": skirt, "torso": grey(D, poly(F.torso()), det, d=11, hi=.42)}

def tunic_sleeves(F): return {"arm_far": sleeve(F, -1), "arm_near": sleeve(F, 1)}

def shirt(F):
    D, b = F.D, F.b; det = torso_marks(F); o = {}
    if F.front:
        a, c = F.u(14+b["bust"]*.4, -1, 181), F.u(16+b["bust"], -1, 158); det += line(smooth([a, lerp(a, c, .5), c]), G_D, 1.8, .8)
        for t in (.3, .62): m = lerp(a, c, t); det += line(smooth([(m[0]-3, m[1]-1.6), (m[0]+3, m[1]+1.6)]), G_L, 1.2, .9)+line(smooth([(m[0]-3, m[1]+1.8), (m[0]+3, m[1]-1.4)]), G_L, 1.2, .9)
    o["torso"] = grey(D, poly(F.torso(.4)), det, d=11, hi=.5, grain=.28)
    ring = F.ring(179, (b["top"][0]*.62, 10.5), f=1)+F.ring(186, (9.6*b["neck"], 9.4*b["neck"]), f=1.5)
    inner = path(poly(F.ring(186, (8.6*b["neck"], 8.2*b["neck"]), f=1.5)), "#303030") if F.front else ""
    o["collar"] = grey(D, poly(hull(ring)), inner, d=4, hi=.5, ao=.35)
    for slot, s in (("arm_far", -1), ("arm_near", 1)): o[slot] = sleeve(F, s, to=.78, puff=1.4)
    return o

def trousers(F):
    D, b = F.D, F.b; o = {}; seat = []
    for slot, s in (("leg_far", F.far), ("leg_near", F.near)):
        l = F.legs[s]; h, k, a = l["hipP"], l["kneeP"], l["ankP"]; g = b["leg"]
        o[slot] = grey(D, tube([(*lerp(h, k, .16), 11*g), (*lerp(h, k, .55), 11.8*g), (*k, 10*g), (*lerp(k, a, .6), 9.4*g), (*lerp(k, a, .8), 7.4*g)]),
                       line(smooth([(k[0]-7, k[1]+1), (k[0], k[1]+4), (k[0]+8, k[1]+2)]), G_D, 1.3, .6)+line(smooth([(k[0]-6, k[1]-8), (k[0]+2, k[1]-5)]), G_D, 1.1, .45), d=8, hi=.35)
        seat += F.thigh(s, .3, 12) if F.sits else F.ring(93, (12.2*g, 14*g), f=F.leg_at(s, 93+F.dz)*.85, r=s*b["hl"])
    hl = hull(F.ring(122, b["waist"], grow=.6)+F.ring(106, b["hip"], grow=-.4)+seat)
    fly = line(smooth([F.u(15, 0, 119), F.u(17, 0, 108), F.u(13, 0, 95)]), G_D, 1.3, .6) if F.front else line(smooth([F.u(-14, 0, 118), F.u(-17, 0, 106), F.u(-12, 0, 93)]), G_D, 1.4, .6)
    o["hips"] = grey(D, poly(hl), fly, d=9, hi=.35)
    return o

def skirt(F):
    D, b = F.D, F.b; hem, mid = [], []
    for s in (() if F.sits else (1, -1)):
        hem += F.ring(25, (17, 18.5), f=F.leg_at(s, 25+F.dz)*.62, r=s*b["hl"])
        mid += F.ring(66, (15.5, 17), f=F.leg_at(s, 66+F.dz)*.7, r=s*b["hl"])
    if F.lean and not F.sits: mid += F.lap(1, 12.5)
    if F.sits: mid = F.lap(1, 13.5); hem = [p for s in (1, -1) for p in F.shin(s, .72, 14.5)]
    hl = hull(F.ring(123, b["waist"], grow=.8)+F.ring(106, b["hip"], grow=.6)+mid+([] if F.sits else hem))
    det = folds(hl, F.u(0, 0, 119), 11, [(-.72, .5, 1.6), (-.42, .4, 1.4), (-.14, .55, 2.2), (.16, .4, 1.5), (.42, .55, 2.1), (.74, .45, 1.5)])+hem_line(hem, 5)
    band = F.ring(124.5, b["waist"], grow=1)+F.ring(118, b["waist"], grow=1.6)
    if F.sits:
        # Over the lap, and down from the knees
        drape = hull(mid+hem); k = [F.legs[s]["kneeP"] for s in (1, -1)]; top = lerp(*k, .5)
        fall = grey(D, poly(drape), folds(drape, (top[0], top[1]-6), 13, [(-.6, .5, 1.6), (-.2, .5, 2), (.25, .45, 1.6), (.62, .5, 1.8)])+hem_line(hem, 5), d=9, hi=.42)
        lap = grey(D, poly(hl), "".join(line(smooth([F.u(6, r, 112), lerp(F.legs[s]["hipP"], F.legs[s]["kneeP"], .5), lerp(F.legs[s]["hipP"], F.legs[s]["kneeP"], .9)]), G_D, 1.5, .45) for s, r in ((1, 9), (-1, -6))), d=10, hi=.42)
        return {"hips": fall+lap+grey(D, poly(hull(band)), d=4, fill="#777777", ao=.3)}
    return {"hips": grey(D, poly(hl), det, d=11, hi=.42)+grey(D, poly(hull(band)), d=4, fill="#777777", ao=.3)}

def boots(F):
    D = F.D; o = {}; g = .5+.5*F.b["leg"]
    for slot, s in (("leg_far", F.far), ("leg_near", F.near)):
        l = F.legs[s]; ank, heel, ball, toe = l["ankP"], l["heel"], l["ball"], l["toe"]; mid = lerp(l["kneeP"], ank, .46)
        shoe = poly(hull(circ(heel, 6.6*g)+circ(ank, 7.6*g)+circ(ball, 7*g)+circ(toe, 5.6*g)))
        sole = [(heel[0]-5, heel[1]+4.2), (ball[0], ball[1]+5), (toe[0]+5, toe[1]+2.6)]
        x = grey(D, [tube([(*mid, 9.8*g), (*lerp(mid, ank, .55), 8.6*g), (*ank, 7.8*g)]), shoe],
                 line(smooth([lerp(ank, heel, .3), (lerp(ank, ball, .55)[0]+2, lerp(ank, ball, .55)[1]-3)]), G_D, 1.4, .7)+line(smooth(sole), G_D, 3, .75)
                 + line(smooth([(ank[0]-7, ank[1]-4), (ank[0]+1, ank[1]-1), (ank[0]+8, ank[1]-4)]), G_D, 1.6, .6), d=7)
        a = math.atan2(ank[1]-mid[1], ank[0]-mid[0])-math.pi/2
        loc = lambda x, y: (mid[0]+g*x*math.cos(a)-y*math.sin(a), mid[1]+g*x*math.sin(a)+y*math.cos(a))
        o[slot] = x+grey(D, smooth([loc(*p) for p in ((-11, -6), (-6, -9.4), (0, -10.4), (6, -9.4), (11, -6), (10.8, -2.4), (5.5, .8), (0, 1.8), (-5.5, .8), (-10.8, -2.4))], True), d=4, fill="#a8a8a8", ao=.35)
    return o

def belt(F):
    D, b = F.D, F.b; t0, t1 = (-45, 135) if F.front else (-135, 45); k = dict(grow=1.6, t0=t0, t1=t1)
    o = D.part(poly(F.ring(125, b["waist"], **k)+F.ring(117, b["waist"], **k)[::-1]), LEATHER, line(poly(F.ring(123.6, b["waist"], grow=1.6), False), "#c08a52", .8, .55), d=4.5, dark=LEATHER_D, light="#e0a468")
    if F.front:
        x = b["waist"][1]+2; c = F.u(x, -1, 121)
        o += D.part(poly([(c[0]-5, c[1]-4.2), (c[0]+3.6, c[1]-6.2), (c[0]+3.6, c[1]+3.4), (c[0]-5, c[1]+5.2)]), "#b08d4d", path(poly([(c[0]-2.6, c[1]-1.8), (c[0]+1.4, c[1]-2.8), (c[0]+1.4, c[1]+1.4), (c[0]-2.6, c[1]+2.3)]), "#2a160e"), d=3, dark="#3a2412", light="#ffe7a4", hi=.8, ao=.3)
        t = [F.u(x+.5, -6, 117), F.u(x+2.5, -6.5, 106), F.u(x+2.5, -7, 98)]
        o += D.part(tube([(*t[0], 2.6), (*t[1], 2.8), (*t[2], 2.2)]), LEATHER, d=3, dark=LEATHER_D, light="#e0a468", ao=.35)
    c = F.u(8 if F.front else -7, b["waist"][0], 109)          # pouch on the right hip, seen in both views
    o += D.part(smooth([(c[0]-7.5, c[1]-7), (c[0]+7, c[1]-7), (c[0]+8.5, c[1]+4), (c[0]+3, c[1]+9), (c[0]-5, c[1]+8.6), (c[0]-9, c[1]+3)], True), "#7a4a28",
                path(smooth([(c[0]-9, c[1]-8), (c[0]+9, c[1]-8), (c[0]+8, c[1]-1), (c[0], c[1]+3), (c[0]-8.5, c[1]-1)], True), "#8d5932", stroke="#1f0f0c", stroke_width="1")
                + f'<circle cx="{c[0]}" cy="{c[1]+.6}" r="1.6" fill="#d2ab63" stroke="#1f0f0c" stroke-width=".7"/>', d=5, dark="#1f0f0c", light="#f0b67c", hi=.45)
    return {"belt": o}

def scarf(F):
    D, u, k = F.D, F.u, F.b["top"][0]/21
    low, top = F.ring(174, (24.5*k, 17*k), f=.5), F.ring(189, (13.5*k, 12*k), f=1.5)
    L = lambda pts, w, o, c=G_D: line(smooth([u(f*k, r*k, h) for f, r, h in pts]), c, w, o)
    if F.front:
        d = L([(-3, 20, 180), (11, 11, 176), (15, -2, 177), (10, -15, 181)], 1.8, .6)+L([(0, 15, 188), (11, 8, 183), (13, -4, 184)], 1.4, .5)+L([(-3, 21, 182.5), (11, 12, 178.5), (15, 0, 179.5)], 1.2, .5, G_H)
        return {"collar": grey(D, poly(hull(low+top)), d+path(poly(top), "#303030"), d=7, hi=.45)}
    hood = [u(f*k, r*k, h) for f, r, h in ((-8, 14, 190), (-11, 0, 193), (-7, -14, 191), (-15, -11, 172), (-19, -1, 154), (-16, 10, 168))]
    d = L([(-10, 12, 183), (-16, 0, 178), (-10, -13, 184)], 2, .6)+L([(-12, 11, 176), (-17, 0, 169), (-13, -10, 176)], 1.6, .5)+L([(-10, 12, 185.5), (-16, 1, 180.5)], 1.2, .5, G_H)
    return {"collar": grey(D, poly(hull(low+F.ring(187, (15*k, 12*k)))), d=7, hi=.45)+grey(D, smooth(hood, True), d, d=8, hi=.5)}

# ---------------------------------------------------------------- the head, drawn once and put where each body has it

def T(pts, close=True): return smooth([(HX+x, HY+y) for x, y in pts], close)
def strands(ps, col, w, o, dx=0, dy=0): return "".join(line(T([(x+dx, y+dy) for x, y in p], False), col, w, o) for p in ps)

def face(D, front, woman, old):
    o = {}
    ear = [(-13.6, -2), (-10.6, -3), (-9.4, 1), (-10.8, 6), (-13.4, 5)] if front else [(9.4, -2), (12.6, -3.2), (14, .6), (12.6, 5.4), (10, 5.6), (8.8, 2)]
    o["ear"] = grey(D, T(ear), line(T([(-12, 0), (-10.8, 2), (-12, 4)] if front else [(11, 0), (12.4, 1), (11.2, 3.8)], False), G_D, 1, .7), d=2.5, ink=.5, ao=.3)
    if not front:
        # The whole of the skull: hair hides most of it, but not everyone has hair
        skull = [(-12.4, -8), (-12.8, 1), (-9.6, 8.4), (-4, 12.6), (2, 14), (8, 14), (12.4, 10), (14.6, 3), (14, -6), (10.6, -13.4), (3, -17), (-7, -15)] if woman \
            else [(-13, -8), (-13.4, 1), (-10.4, 9), (-4.4, 13.4), (2, 15), (9, 15), (14, 11), (16, 3), (15, -6), (11.4, -13.4), (3, -17), (-7.6, -15)]
        o["head"] = grey(D, T(skull), strands([[(-8, 6.4), (-3, 9), (2.4, 9.4)]], "#3c3c3c", 1, .4), d=8, hi=.5, grain=.18)
        return o
    shape = [(-12.4, -8), (-12.6, 2), (-9.4, 9.6), (-2, 15.6), (6, 18.6), (10.4, 16.4), (13.9, 9), (15.3, 0), (14, -10), (4, -17), (-8, -15)] if woman \
        else [(-13, -8), (-13, 3), (-9, 11), (-1, 17), (7, 20), (12, 17), (15.5, 9), (16.5, 0), (15, -10), (4, -17), (-8, -15)]
    k = .32 if woman else .45
    d = path(T([(-3, -4), (3, -5.5), (5.5, -1), (4, 3), (-2, 2.5)]), "#484848", opacity=k)+path(T([(9, -4.5), (14, -4), (15.5, 0), (13, 3), (9.5, 1)]), "#484848", opacity=k)
    if woman: d += path(T([(7.4, -1), (9.2, 3.4), (10, 5), (8.2, 6), (6.2, 5.2), (6.8, 2)]), "#a0a0a0")+line(T([(9.9, 4.2), (8.4, 6.2), (6.4, 5.4)], False), "#3a3a3a", 1, .75)
    else: d += path(T([(7.2, -2), (9.6, 3.6), (10.6, 5.6), (8.4, 7), (5.6, 6), (6.4, 2)]), "#9c9c9c")+line(T([(9, 0), (10.9, 5.4), (8.6, 7.2), (5.6, 6.2)], False), "#303030", 1.1, .85)+line(T([(7, .5), (7.4, 4)], False), "#e0e0e0", 1.2, .8)
    if old: d += strands([[(-4.6, 4), (-1, 5.2), (3, 4.4)], [(4.6, 7), (2.4, 10.4), (2.6, 13)], [(12, 6.6), (13.2, 9.6)], [(-3, -9.4), (4, -11), (12, -9.8)], [(-1, -12.4), (5, -13.8), (11, -12.6)], [(-8, 2), (-5.6, 1.2)]], "#3c3c3c", .9, .6)
    o["head"] = grey(D, T(shape), d, d=8, hi=.5, grain=.18)
    m = line(T([(3.6, 11.4), (7.3, 12.7), (11.3, 11.1)], False), "#3a120f", 1.5 if woman else 1.7)
    m += path(T([(4.2, 11.4), (7.4, 11), (10.8, 11), (9, 14), (6, 14.2)]), "#a8433a", opacity=".75")+line(T([(3.9, 11.4), (7.4, 12.6), (11, 11)], False), "#4a1613", .9) if woman else line(T([(5.8, 14.5), (9.4, 14.1)], False), "#9c4a38", 1.2, .55)
    for x, w in ((1.2, 2.9 if woman else 2.7), (12, 2.4 if woman else 2.2)):
        m += path(T([(x-w, .2), (x, -1.9 if woman else -1.4), (x+w, 0), (x, 1.6)]), "#dccbb0", stroke="#4a261c", stroke_width=".7")
        m += f'<ellipse cx="{HX+x+.6:.2f}" cy="{HY-.1:.2f}" rx="1.5" ry="{1.8 if woman else 1.6}" fill="#23140f"/><circle cx="{HX+x:.2f}" cy="{HY-.8:.2f}" r=".55" fill="#fff4dc"/>'
    if woman: m += line(T([(-3, .2), (-.6, -1.9), (1.4, -2.5), (4.6, -.5)], False), "#1a0b08", 1.5)+line(T([(9.3, -.8), (12, -2.4), (14.9, -.4)], False), "#1a0b08", 1.4)
    else: m += line(T([(-2.6, -.6), (1, -2.3), (4.4, -.6)], False), "#1e0d0a", 1.3)+line(T([(9.4, -.8), (12, -2.2), (14.6, -.5)], False), "#1e0d0a", 1.2)
    o["features"] = m
    return o

def brows(D, front, woman, old):
    if not front: return {}
    w = 1.2 if woman else 1.8; y = -.8 if woman else 0
    return {"features": line(T([(-3.4, -3.9+y), (1, -5.4+y), (4.8, -4.6+y)], False), "#3c3c3c", w)+line(T([(9.6, -4.6+y), (12.6, -5.2+y), (15.2, -3.6+y)], False), "#3c3c3c", w)}

def beard_full(D, front):
    if not front: return {"beard": grey(D, T([(9, 3), (13, 5), (16.4, 3), (16, 9), (12.4, 15.4), (7, 15), (6, 8)]), d=4, ink=.3)}
    d = strands(([(-8, 7), (-5, 14)], [(-3, 12), (0, 18)], [(3, 14), (5, 20)], [(12, 12), (10.5, 19)]), G_D, 1, .55)+strands(([(-10, 5), (-7, 11)], [(-1, 12), (2.5, 18)], [(8, 15), (8, 20)]), G_H, .9, .6)
    return {"beard": grey(D, T([(-12.5, 0), (-9.5, 1), (-7, 7), (-2, 10.5), (3, 8.6), (7.6, 7.6), (11.5, 8), (14.2, 6), (16.2, 3), (16, 10), (13.4, 17.5), (9, 22.5), (4, 21.5), (-4, 17.5), (-10, 11)]), d, d=5, ink=.35, hi=.4, ao=.3)}

def locks(D, shape, ps, d, dx=-2, n=9): return grey(D, T(shape), strands(ps, G_D, 1.4, .6)+strands(ps[:n], G_H, 1.2, .55, dx, 1), d=d, hi=.5)

def hair_short(D, front):
    if front:
        return {"hair": locks(D, [(-14, 5), (-18.4, 2), (-17, -3), (-19.6, -8), (-16.4, -13), (-15.8, -19), (-9, -21), (-5, -25.6), (3, -23.6), (10, -24.4), (13, -19), (18, -14.6), (17, -8.6), (18.4, -3), (15.2, -6.5), (12.4, -9.6), (9.5, -7), (6.8, -11), (2, -7.4), (-1, -9.6), (-5, -5.5), (-8.2, -4), (-9.6, .5), (-11.4, -3.2), (-13, 0)],
                      [[(-3, -20), (-10, -14), (-14, -4)], [(0, -21), (-5, -14), (-8, -5)], [(3, -21), (1, -14), (2, -8)], [(5, -21), (9, -15), (9.6, -8)], [(8, -20), (14, -14), (16.4, -5)]], 7, n=3)}
    return {"hair": locks(D, [(-17.4, 6), (-16, 0), (-19.4, -5), (-16.6, -11), (-15.6, -18), (-8.6, -20.6), (-3, -25.4), (4, -23.2), (11, -23), (13.4, -17.4), (18, -12), (16.8, -5), (15.4, -1), (12.6, -4), (10.6, 1), (8.6, 8), (7.4, 14.5), (4.5, 12.5), (2, 17.5), (-1.6, 14.6), (-5, 18), (-7.6, 13.6), (-11.4, 14.4), (-12.6, 9.6)],
                  [[(0, -17), (-8, -17), (-13.6, -10), (-16, -3)], [(1, -15), (-6, -11), (-10, -3), (-15, 3)], [(2, -14), (-2, -6), (-3, 3), (-8.6, 9)], [(4, -14), (4, -4), (2.4, 5), (-1.6, 11)], [(5, -15), (9, -9), (7.6, 1), (4.6, 9)], [(5, -17), (12, -15), (14.6, -8)]], 9, -2.4, 5)}

def hair_loose(D, front):
    """Past the shoulders, parted at the side."""
    if front:
        behind = locks(D, [(-10, -18), (-18, -10), (-20, 4), (-22, 18), (-23, 32), (-19, 43), (-11, 45), (-2, 41), (10, 41), (17, 38), (20.5, 28), (19, 12), (18, -4), (12, -18)],
                       [[(-17, 0), (-19, 18), (-17, 38)], [(17, 6), (18, 22), (15, 36)]], 7)
        over = locks(D, [(-9.6, 14), (-10.6, 24), (-13, 35), (-18, 42), (-22.6, 36), (-22.6, 22), (-20.4, 8), (-19.6, -4), (-18.6, -14), (-13, -21.6), (-4, -25), (5, -24.6), (13, -20.6), (17.8, -12), (18.8, 0), (19.6, 12), (18.4, 22), (15.8, 14), (15.6, 4), (14.6, -5), (10.4, -12.4), (5, -15.4), (0, -11.4), (-6, -7), (-9.8, 0), (-10.4, 7)],
                     [[(4, -21), (-6, -17), (-13, -8), (-15.4, 6), (-16, 22), (-18, 36)], [(4, -19), (-4, -14), (-10, -6), (-12.8, 6), (-13.4, 20)], [(3, -23), (-10, -19), (-17, -8), (-19, 8), (-20, 26)], [(6, -21), (12, -15), (16, -5), (17.2, 8)]], 7)
        return {"hair_behind": behind, "hair": over}
    return {"hair_behind": locks(D, [(-14, -17), (-6, -23.6), (3, -25), (11, -22), (16.6, -14), (17.4, -4), (15, 6), (14, 18), (13, 30), (9, 40), (3, 45), (-4, 43.4), (-10, 47), (-17, 42), (-21.6, 33), (-20.6, 20), (-19, 8), (-18.8, -6)],
                  [[(2, -20), (-8, -14), (-13, 0), (-15, 18), (-16.4, 36)], [(3, -20), (-3, -8), (-6, 10), (-8, 28), (-9, 42)], [(4, -20), (4, -4), (2, 14), (1, 30), (2, 41)], [(5, -20), (11, -10), (10, 8), (8.6, 24), (7, 37)], [(1, -22), (-12, -16), (-17, -2), (-18.4, 16)]], 9, -2.4)}

def plait(D, pts, r0, r1):
    """A braid through the points: knots that take turns."""
    s = spline([(HX+x, HY+y) for x, y in pts], 6); o = ""; n = 0; at = 0; last = s[0]
    knots = []
    for p, q in zip(s, s[1:]):
        at += math.hypot(q[0]-p[0], q[1]-p[1]); r = r0+(r1-r0)*s.index(p)/len(s)
        if at >= r*1.05: knots.append((p, r, math.atan2(q[1]-p[1], q[0]-p[0]))); at = 0
    for i, (p, r, a) in enumerate(knots):
        sd = 1 if i % 2 else -1; c = (p[0]-math.sin(a)*sd*r*.36, p[1]+math.cos(a)*sd*r*.36); t = a+sd*.7
        e = [(c[0]+r*1.05*math.cos(v)*math.cos(t)-r*.72*math.sin(v)*math.sin(t), c[1]+r*1.05*math.cos(v)*math.sin(t)+r*.72*math.sin(v)*math.cos(t)) for v in [2*math.pi*j/14 for j in range(14)]]
        o += grey(D, smooth(e, True), line(smooth([lerp(e[7], e[0], .15), lerp(e[7], e[0], .85)]), G_D, .8, .5), d=3.2, ink=.6, ao=.35)
    p, r, a = knots[-1]; b = [(p[0]-r*.8, p[1]+r*.6), (p[0]+r*.8, p[1]+r*.6), (p[0]+r*.9, p[1]+r*2.2), (p[0]+.5, p[1]+r*3), (p[0]-r*.9, p[1]+r*2.2)]
    return o+grey(D, smooth(b, True), d=3, ink=.6)

def hair_braid(D, front):
    if front:
        over = locks(D, [(-11.4, 4), (-16.6, 7), (-18.6, 0), (-18.8, -9), (-15.4, -17.6), (-8, -23), (1, -24.6), (9.6, -22.6), (15.6, -16.6), (17.4, -8), (16.6, -1), (14.8, -5.4), (11, -11.4), (5, -14.4), (-1, -11.8), (-6.4, -7), (-9.6, -1.6)],
                     [[(5, -21), (-5, -18), (-12, -10), (-15.4, 2)], [(5, -18.6), (-3, -14.8), (-9, -8), (-12, 1)], [(2, -23), (-9, -19.6), (-16, -10)], [(6, -21), (12.4, -15), (15.8, -6)]], 7)
        return {"hair": over, "braid": plait(D, [(-12, 10), (-12.6, 20), (-9, 31), (-4.6, 43), (-3, 55)], 6, 4.4)}
    top = locks(D, [(-14.6, -16), (-7, -22.4), (2, -24.4), (10.4, -21.6), (15.8, -14), (16.8, -5), (13.4, -2.4), (11.6, 3), (7.4, 9.4), (1.6, 14), (-5, 15.4), (-11.4, 12), (-16, 5), (-17.8, -5)],
                [[(4, -20), (-8, -14), (-12.6, -2), (-8, 9)], [(5, -20), (-1, -10), (-4, 0), (-4, 11)], [(6, -20), (7, -9), (4, 2), (-1, 11)], [(8, -19), (13, -11), (9.6, 0), (3, 10)], [(1, -22), (-12, -16), (-16, -4)]], 9)
    return {"hair": top, "hair_behind": plait(D, [(-4, 11), (-7, 24), (-9.6, 40), (-10.6, 56), (-9.6, 70)], 6.8, 4.4)}

def hat_straw(D, front):
    c = (HX+(1 if front else 0), HY-19); e = lambda rx, ry, y=0: [(c[0]+rx*math.cos(2*math.pi*i/40), c[1]+y+ry*math.sin(2*math.pi*i/40)) for i in range(40)]
    weave = "".join(line(poly(e(r, r*.46), True), G_D, .8, .45) for r in (20, 23.5, 27, 30.5))+"".join(line(smooth([(c[0]+18*math.cos(a), c[1]+8*math.sin(a)), (c[0]+33*math.cos(a+.05), c[1]+15*math.sin(a+.05))]), G_H, .7, .45) for a in [i*math.pi/14 for i in range(28)])
    brim = grey(D, poly(e(33, 14.6)), weave, d=6, hi=.55, ao=.6)
    crown = [(c[0]-17, c[1]+1), (c[0]-15.6, c[1]-9), (c[0]-11, c[1]-16.6), (c[0]-3, c[1]-18.4), (c[0]+5, c[1]-18.2), (c[0]+12, c[1]-15.6), (c[0]+15.8, c[1]-8.6), (c[0]+17, c[1]+1), (c[0]+10, c[1]+6.4), (c[0], c[1]+8), (c[0]-10, c[1]+6.4)]
    rows = "".join(line(smooth([(c[0]-17, c[1]-y), (c[0], c[1]+6.6-y), (c[0]+17, c[1]-y)]), G_D, .8, .4) for y in (6, 9.5, 13, 16.5))
    return {"hat": brim+grey(D, smooth(crown, True), rows, d=7, hi=.55)}

def hat_band(D, front):
    c = (HX+(1 if front else 0), HY-19)
    lo, hi = [(-17, 1), (-10, 6.4), (0, 8), (10, 6.4), (17, 1)], [(16.6, -3.6), (10, 1.8), (0, 3.4), (-10, 1.8), (-16.6, -3.6)]
    at = lambda ps: smooth([(c[0]+x, c[1]+y) for x, y in ps])
    return {"hat": grey(D, at(lo)+at(hi).replace("M", "L", 1)+"Z", d=3, ao=.2)}

# ---------------------------------------------------------------- the list
# name: kind, how it is drawn, and its layers as (function, dye). Dyes: skin, hair, main and trim colour, and linen, which is always that; None keeps its colours
ON_BODY = {
    "body": ("body", [(body, "skin"), (linen, "linen")]),
    "tunic": ("top", [(tunic, "main"), (tunic_sleeves, "trim")]),
    "shirt": ("top", [(shirt, "main")]),
    "trousers": ("bottom", [(trousers, "main")]),
    "skirt": ("bottom", [(skirt, "main")]),
    "boots": ("feet", [(boots, "main")]),
    "belt": ("belt", [(belt, None)]),
    "scarf": ("scarf", [(scarf, "main")]),
}
def _face(woman, old): return ("face", [(lambda D, f: {k: v for k, v in face(D, f, woman, old).items() if k != "features"}, "skin"),
                                        (lambda D, f: {k: v for k, v in face(D, f, woman, old).items() if k == "features"}, None),
                                        (lambda D, f: brows(D, f, woman, old), "hair")])
ON_HEAD = {
    "face_man_1": _face(False, False), "face_man_2": _face(False, True), "face_woman_1": _face(True, False), "face_woman_2": _face(True, True),
    "full_beard": ("beard", [(beard_full, "hair")]),
    "short": ("hair", [(hair_short, "hair")]), "loose": ("hair", [(hair_loose, "hair")]), "braid": ("hair", [(hair_braid, "hair")]),
    "straw_hat": ("hat", [(hat_straw, "main"), (hat_band, "trim")]),
}
