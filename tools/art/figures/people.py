"""People in parts: bodies, faces, hair and clothes, each drawn by itself on one shared skeleton.

A part is a function that gives its pieces: {slot: svg}. The slots are laid over each other in the order of ORDER.
What can be dyed is drawn in grey; the game turns grey into a ramp of dark, middle and light.
Lengths are those of the skeleton: f forward, r to the figure's right, u up (lib.Cam).
Each part is drawn once, on the feet; the client bends it (web/src/lib/scene/skeleton.ts). Only what lies in other folds
when one sits is drawn for that too (KEYED)."""
import math
from lib import *

W, H, AX, AY = 128, 240, 64, 221        # canvas of a body frame, and the ground point between the feet
HW, HH, HX, HY = 128, 160, 64, 60       # canvas of a head frame, and the middle of the head in it
KEYS = [None, "sit", "squat", "ground"]  # the poses that something is drawn in: standing, on a seat, on the way to the ground and on it
FRAMES = [(v, k) for k in KEYS for v in ("front", "back")]
# What is drawn in more poses than standing, and in which. For the rest the client takes the nearest
KEYED = {"hips": (0, 1, 2, 3), "apron": (0, 1, 2, 3), "cape": (0, 2, 3), "belt": (0, 3)}

G, G_D, G_L, G_H = "#8c8c8c", "#262626", "#e8e8e8", "#bdbdbd"     # grey: middle, dark, light, light lines
LEATHER, LEATHER_D = "#573018", "#160a0a"

# From the back to the front, as each view is laid
ORDER = {
    "front": ["cape", "hair_behind", "foot_far", "leg_far", "foot_near", "leg_near", "arm_far", "hips", "torso", "apron", "bib", "belt", "neck", "collar", "throat",
              "head", "beard", "features", "ear", "braid", "hair", "hat", "arm_near"],
    "back": ["foot_far", "leg_far", "foot_near", "leg_near", "arm_far", "hips", "torso", "apron", "bib", "belt", "neck", "head", "beard", "collar", "hair", "ear",
             "cape", "hair_behind", "hat", "arm_near"],
}
# In one slot, what is worn over what
KINDS = ["body", "face", "beard", "glasses", "bottom", "feet", "top", "apron", "belt", "scarf", "cloak", "hair", "visor", "hat"]

# up: height; sh: shoulders to the side; each ring (sideways, forward); arm and leg: thickness; hl: hips to the side; belly: how far it stands out
BODIES = {
    "man_normal": dict(sex="man", up=1, sh=21, top=(21, 10), chest=(21.5, 15), waist=(17, 13.5), hip=(21.5, 17), hl=10, arm=1, leg=1, neck=1, bust=0),
    "woman_normal": dict(sex="woman", up=.955, sh=17.2, top=(17, 9), chest=(17.6, 13), waist=(13.6, 11.2), hip=(19.6, 16), hl=9.4, arm=.84, leg=.92, neck=.82, bust=4.6),
    "man_slim": dict(sex="man", up=1.005, sh=17.6, top=(17.4, 8.6), chest=(17.4, 11.8), waist=(13.6, 10.6), hip=(17.4, 14), hl=8.8, arm=.8, leg=.84, neck=.84, bust=0),
    "man_stout": dict(sex="man", up=.985, sh=26, top=(26, 13), chest=(28.6, 21.5), waist=(30, 24.5), hip=(29.4, 23), hl=13.4, arm=1.36, leg=1.26, neck=1.32, bust=0, belly=5),
    "woman_slim": dict(sex="woman", up=.965, sh=15, top=(14.8, 7.8), chest=(15, 11), waist=(11.4, 9.4), hip=(16.4, 13.6), hl=8.2, arm=.7, leg=.8, neck=.74, bust=3.4),
    "woman_stout": dict(sex="woman", up=.955, sh=23.6, top=(23.4, 12), chest=(25, 18.4), waist=(24.6, 19.6), hip=(28.6, 22.4), hl=13, arm=1.28, leg=1.2, neck=1.1, bust=6, belly=2.5),
}

def cloth(b):
    """What the loose cloth goes round, by its name. rings: (height, sideways, forward, how far forward the middle is) round the
    trunk; hang: what hangs round each leg at a height, how much of the leg's way it follows, and where on the leg it lies when
    one sits; trail: the hem of a cloak, standing and sitting; points: what else is to be inside it.
    The drawings below use it, and the client bends them by it."""
    g = b["leg"]; w = lambda u, grow, **k: dict(at=[u, b["waist"][0]+grow, b["waist"][1]+grow, 0], **k); h = lambda grow, **k: dict(at=[106, b["hip"][0]+grow, b["hip"][1]+grow, 0], **k)
    leg = lambda u, a, d, follow, bone, at, r, **k: dict(at=[u, a, d], follow=follow, bone=bone, to=at, r=r*g, **k); sh = b["sh"]; k = sh/21; half = lambda t: {"arc": [t, 180-t]}
    return {"linen": dict(rings=[w(121, -1.5), h(-2)], hang=[leg(92, 11.5*g, 13*g, .8, "thigh", .4, 11)]),
            "trousers": dict(rings=[w(122, .6), h(-.4)], hang=[leg(93, 12.2*g, 14*g, .85, "thigh", .3, 12)]),
            "tunic": dict(rings=[w(121, 0), h(0)], hang=[leg(74, 14.5*g, 17*g, .72, "thigh", .72, 13)]),
            "skirt": dict(rings=[w(123, .8), h(.6)], hang=[leg(66, 15.5, 17, .7, "thigh", 1, 13.5), leg(25, 17, 18.5, .62, "shin", .72, 14.5)]),
            "apron": dict(rings=[w(122, 1.4, **half(8)), h(1.8, **half(6))], hang=[leg(56, 13.4*g, 16.6*g, .8, "thigh", .84, 12.6, **half(8))]),
            "cloak": dict(rings=[dict(at=[172, sh+4.5, b["top"][1]+5, 0]), dict(at=[150, sh+5, b["chest"][1]+2, -2]), dict(at=[110, max(sh+5, b["hip"][0]+4), b["hip"][1], -4]), dict(at=[187, 10.4*b["neck"], 9.6*b["neck"], 1])], hang=[],
                          trail=dict(size=[sh+7, 15], low=[27, 66], f=[-5, -7], follow=.42, ground=115),
                          points=[[f*k, r*k, u] for f, r, u in ((-7, 14, 191), (-10, 0, 195), (-6, -14, 192), (-15, -13, 174), (-21, -1, 160), (-16, 12, 171))])}
CLOTH_OF = {"body": "linen"}             # the cloth of a part has the name of the part, but for this

class Tall(Cam):
    def __init__(self, view, up): super().__init__(view, AX, AY); self.up = up
    def __call__(self, f, r, u): return super().__call__(f, r, u*self.up)

def foot(h, pitch, lift=0):
    """Foot in the (f,u) plane. h: where the heel would be if flat. pitch>0 lifts the heel."""
    a = math.radians(pitch); L = 19; hf, hu = h, lift
    fwd, up = (math.cos(a), -math.sin(a)), (math.sin(a), math.cos(a))
    at = lambda x, y: (hf+fwd[0]*x+up[0]*y, hu+fwd[1]*x+up[1]*y)
    return dict(heel=at(1, 6), ball=at(L-3, 5), toe=at(L+2, 4), ankle=at(3, 15), put=[h, lift, pitch])

SEAT = 63                               # how high the seat of a chair is
# On the way down to it the feet stay where they are. ahead: how far before the middle of the seat the hips are; lean: of the back;
# back, up: how far back and up (from the front, from behind) on the canvas one is drawn, to leave room for hat, knees and feet
DOWN = {"bend": dict(ahead=31, hip=101, lean=.3, back=5, up=(6, -9), arm=(4, 26)), "crouch": dict(ahead=13, hip=86, lean=.34, back=9, up=(12, 3), arm=(12, 36)),
        "sit": dict(ahead=0, hip=SEAT+11, lean=0, back=12, up=(14, 14), arm=(20, 42)),
        # On the ground, with the knees drawn up and the hands on them, and on the way there, the last bit with the hands
        # behind. heel: how far before the hips the feet are; mid: the same for the middle of the cell
        "squat": dict(ahead=0, hip=68, lean=.34, back=10, up=(12, 3), arm=(24, 34), heel=22, mid=17),
        "drop": dict(ahead=0, hip=33, lean=.1, back=18, up=(20, 3), arm=(-24, 8), heel=42, mid=26),
        "ground": dict(ahead=0, hip=11, lean=.06, back=22, up=(24, 3), arm=(42, 34), heel=56, mid=30)}
GROUND = ("squat", "drop", "ground")

def pose(frame):
    if frame in GROUND:
        d = DOWN[frame]; a, c = d["arm"]
        return dict(feet={1: foot(d["heel"], 0), -1: foot(d["heel"]-5, 0)}, hip=d["hip"], arm={1: (a, c), -1: (a+3, c-3)}, twist=0, lat=10.5)
    if frame in DOWN:
        d = DOWN[frame]; a, c = d["arm"]; h = -d["ahead"]
        return dict(feet={1: foot(43+h, 4, 8), -1: foot(40+h, 4, 9)}, hip=d["hip"], arm={1: (a, c), -1: (a+4, c-2)}, twist=0, lat=10.5)
    return dict(feet={1: foot(-5, 0), -1: foot(-9, 0)}, hip=113, arm={1: (4, 14), -1: (-2, 16)}, twist=0, lat=11.5)

def poses():
    """The poses for the client: the foot as where its heel is and how far it is tipped, right and left; how far the middle of
    the cell or the seat is before the hips."""
    o = {}
    for name in (None, *DOWN):
        q = pose(name); d = DOWN.get(name, dict(lean=0, mid=0))
        o[name or "stand"] = dict(foot=[q["feet"][s]["put"] for s in (1, -1)], arm=[list(q["arm"][s]) for s in (1, -1)], hip=q["hip"], lat=q["lat"], lean=d["lean"], mid=d.get("mid", -d.get("ahead", 0)))
    return o

def knee(hip, ank, a=51, b=49):
    dx, dy = ank[0]-hip[0], ank[1]-hip[1]; n = math.hypot(dx, dy); d = min(n, a+b-.05)
    x = (a*a-b*b+d*d)/(2*d); h = math.sqrt(max(0, a*a-x*x)); ux, uy = dx/n, dy/n
    return hip[0]+ux*x-uy*h, hip[1]+uy*x+ux*h

class Fig:
    """One body in one frame: where everything is, for the parts to draw on."""
    def __init__(self, D, b, view, frame):
        self.cloth = cloth(b); self.D, self.b, self.P, self.ps, self.front = D, b, Tall(view, b["up"]), pose(frame), view == "front"
        self.hu = self.ps["hip"]; self.dz = self.hu-113; self.sits = frame in ("sit", "crouch", *GROUND); down = DOWN.get(frame); self.lean = down["lean"] if down else 0
        # The seat is at the same point of the canvas whoever sits, tall or short
        if down: self.P.ox -= down["back"]; self.P.oy -= down["up"][view == "back"]-(0 if frame in GROUND else SEAT)*.866*(b["up"]-1)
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
        # How much further out the front of the waist is than that of the normal man
        self.belly = max(0, b["waist"][1]-13.5)+b.get("belly", 0)
    def bent(self, u): return self.lean*max(0, u-113)
    def u(self, f, r, u): return self.P(f+self.bent(u), r, u+self.dz)
    def ring(self, u, ab, f=0, r=0, grow=0, **k): return self.P.ring(f+self.bent(u), r, u+self.dz, ab[0]+grow, ab[1]+grow, **k)
    def head(self): return self.u(4, 0, 209)
    def leg_at(self, s, u):
        """How far forward the leg is at a height."""
        l = self.legs[s]; hp, kn, an = l["hp"], l["kn"], l["ft"]["ankle"]
        if u >= kn[1]: t = (hp[1]-u)/(hp[1]-kn[1]); return hp[0]+(kn[0]-hp[0])*t
        t = min(1, (kn[1]-u)/max(1, kn[1]-an[1])); return kn[0]+(an[0]-kn[0])*t
    def round(self, name):
        """The points that a cloth goes round at the waist and the hips."""
        return [p for r in self.cloth[name]["rings"] for p in self.loop(r["at"], *r.get("arc", (0, 360)))]
    def loop(self, at, t0=0, t1=360, r=0): return self.P.ring(at[3]+self.bent(at[0]), r, at[0]+self.dz, at[1], at[2], t0=t0, t1=t1)
    def hem(self, name, n=0):
        """And round the legs: hanging, or lying on them when one sits."""
        c = self.cloth[name]["hang"][n]; o = []; u, a, d = c["at"]
        for s in (1, -1):
            l = self.legs[s]; bone = (l["hipP"], l["kneeP"]) if c["bone"] == "thigh" else (l["kneeP"], l["ankP"])
            o += circ(lerp(*bone, c["to"]), c["r"]) if self.sits else self.loop((u, a, d, self.leg_at(s, u+self.dz)*c["follow"]), *c.get("arc", (0, 360)), r=s*self.b["hl"])
        return o
    def trail(self, name):
        """The hem of a cloak: behind the legs, and never below the ground."""
        c = self.cloth[name]["trail"]; k = int(self.sits); far = min(self.leg_at(s, 30+self.dz) for s in (1, -1)); u = max(c["low"][k], c["ground"]-self.hu)
        return self.loop((u, *c["size"], c["f"][k]+(0 if self.sits else far*c["follow"])))
    def around(self, name):
        """All that a cloth goes round."""
        c = self.cloth[name]
        return self.round(name)+[p for n in range(len(c["hang"])) for p in self.hem(name, n)]+(self.trail(name) if "trail" in c else [])+[self.u(*p) for p in c.get("points", [])]
    def torso(self, grow=0):
        b = self.b; p = self.ring(120, b["waist"], grow=grow)+self.ring(160, b["chest"], f=1, grow=grow)+self.ring(180, b["top"], grow=grow*.6)
        if b.get("belly"): p += self.ring(134, b["waist"], f=b["belly"], grow=grow)
        if b["bust"]: p += self.ring(158, (b["chest"][0]*.8, b["chest"][1]*.62), f=1+b["bust"], grow=grow)
        return hull(p)

def grey(D, shapes, det="", d=6, fill=G, **k):
    return D.part(shapes, fill, det, d=d, dark=k.pop("dark", G_D), light=k.pop("light", G_L), **k)

# ---------------------------------------------------------------- the body, and the linen under the clothes

def body(F):
    D, P, b = F.D, F.P, F.b; o = {}
    for slot, s in (("leg_far", F.far), ("leg_near", F.near)):
        l = F.legs[s]; g = b["leg"]
        o[slot.replace("leg", "foot")] = grey(D, poly(hull(circ(l["heel"], 5*g)+circ(l["ankP"], 5*g)+circ(l["ball"], 5.4*g)+circ(l["toe"], 4*g))), d=6, grain=.2)
        o[slot] = grey(D, tube([(*lerp(l["hipP"], l["kneeP"], .16), 9.4*g), (*lerp(l["hipP"], l["kneeP"], .55), 9.6*g), (*l["kneeP"], 7.6*g), (*lerp(l["kneeP"], l["ankP"], .4), 7.4*g), (*l["ankP"], 5*g)]), d=6, grain=.2)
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
    return {"hips": D.part(poly(hull(F.around("linen"))), c["fill"], d=8, dark=c["dark"], light=c["light"]),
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
            det += line(smooth([F.u(f+F.belly, r*k, u) for f, r, u in a]), G_D, 1.4, .45)
        if b["bust"]: det += line(smooth([F.u(12, 13*k, 153), F.u(17, 7*k, 149.5), F.u(16.5, 0, 152), F.u(16, -7*k, 149.5), F.u(9, -14*k, 153)]), G_D, 1.6, .42)
    else:
        a, c = F.u(-14, 0, 176), F.u(-14, 0, 126); det += line(smooth([a, lerp(a, c, .5), c]), G_D, 1.2, .5)
        for r0, u0, r1, u1 in ((3, 130, 13, 138), (-3, 131, -13, 140), (6, 142, 15, 152)):
            det += line(smooth([F.u(-14, r0*k, u0), F.u(-13, (r0+r1)/2*k, (u0+u1)/2+2), F.u(-9, r1*k, u1)]), G_D, 1.4, .45)
    return det

def tunic(F):
    D, b = F.D, F.b; hem = F.hem("tunic"); hl = hull(F.round("tunic")+hem)
    det = folds(hl, F.u(0, 0, 118), 13, [(-.62, .5, 1.6), (-.25, .35, 1.3), (.12, .55, 2.2), (.45, .5, 1.6), (.75, .45, 1.5)])
    skirt = grey(D, poly(hl), det+hem_line(hem, 4.4), d=10, hi=.42)
    det = torso_marks(F)
    if F.front:
        a, c = F.u(15+b["bust"]*.5, -1, 178), F.u(14+F.belly, -1, 124); det += line(smooth([a, lerp(a, c, .5), c]), G_D, 1.5, .75)
        for t in (.42, .6, .78):
            m = lerp(a, c, t); det += f'<circle cx="{m[0]+.3}" cy="{m[1]}" r="1.7" fill="{G_L}" stroke="{G_D}" stroke-width=".8"/>'
    return {"hips": skirt, "torso": grey(D, poly(F.torso()), det, d=11, hi=.42)}

def tunic_sleeves(F): return {"arm_far": sleeve(F, -1), "arm_near": sleeve(F, 1)}

def shirt(F, to=.78, puff=1.4):
    D, b = F.D, F.b; det = torso_marks(F); o = {}
    if F.front:
        a, c = F.u(14+b["bust"]*.4, -1, 181), F.u(16+b["bust"], -1, 158); det += line(smooth([a, lerp(a, c, .5), c]), G_D, 1.8, .8)
        for t in (.3, .62): m = lerp(a, c, t); det += line(smooth([(m[0]-3, m[1]-1.6), (m[0]+3, m[1]+1.6)]), G_L, 1.2, .9)+line(smooth([(m[0]-3, m[1]+1.8), (m[0]+3, m[1]-1.4)]), G_L, 1.2, .9)
    o["torso"] = grey(D, poly(F.torso(.4)), det, d=11, hi=.5, grain=.28)
    ring = F.ring(179, (b["top"][0]*.62, 10.5), f=1)+F.ring(186, (9.6*b["neck"], 9.4*b["neck"]), f=1.5)
    inner = path(poly(F.ring(186, (8.6*b["neck"], 8.2*b["neck"]), f=1.5)), "#303030") if F.front else ""
    o["collar"] = grey(D, poly(hull(ring)), inner, d=4, hi=.5, ao=.35)
    for slot, s in (("arm_far", -1), ("arm_near", 1)): o[slot] = sleeve(F, s, to=to, puff=puff)
    return o

def rolled_shirt(F):
    """The sleeves are rolled up over the elbows."""
    o = shirt(F, .06, .8)
    for slot, s in (("arm_far", -1), ("arm_near", 1)):
        s_, e, w, h = F.arms[s]; g = F.b["arm"]; a, c = lerp(s_, e, .86), lerp(e, w, .1)
        o[slot] += grey(F.D, tube([(*a, 9.4*g), (*c, 9.2*g)]), line(smooth([(a[0]-9*g, a[1]+3), (a[0], a[1]+6), (a[0]+9*g, a[1]+3)]), G_D, 1.4, .6), d=4, hi=.55, ao=.35)
    return o

def trousers(F):
    D, b = F.D, F.b; o = {}
    for slot, s in (("leg_far", F.far), ("leg_near", F.near)):
        l = F.legs[s]; h, k, a = l["hipP"], l["kneeP"], l["ankP"]; g = b["leg"]
        o[slot] = grey(D, tube([(*lerp(h, k, .16), 11*g), (*lerp(h, k, .55), 11.8*g), (*k, 10*g), (*lerp(k, a, .6), 9.4*g), (*lerp(k, a, .8), 7.4*g)]),
                       line(smooth([(k[0]-7, k[1]+1), (k[0], k[1]+4), (k[0]+8, k[1]+2)]), G_D, 1.3, .6)+line(smooth([(k[0]-6, k[1]-8), (k[0]+2, k[1]-5)]), G_D, 1.1, .45), d=8, hi=.35)
    hl = hull(F.around("trousers"))
    fly = line(smooth([F.u(15+F.belly, 0, 119), F.u(17+F.belly, 0, 108), F.u(13+F.belly*.6, 0, 95)]), G_D, 1.3, .6) if F.front else line(smooth([F.u(-14, 0, 118), F.u(-17, 0, 106), F.u(-12, 0, 93)]), G_D, 1.4, .6)
    o["hips"] = grey(D, poly(hl), fly, d=9, hi=.35)
    return o

def skirt(F):
    D, b = F.D, F.b; mid, hem = F.hem("skirt", 0), F.hem("skirt", 1)
    hl = hull(F.round("skirt")+mid+([] if F.sits else hem))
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
        o[slot.replace("leg", "foot")] = grey(D, shoe, line(smooth([lerp(ank, heel, .3), (lerp(ank, ball, .55)[0]+2, lerp(ank, ball, .55)[1]-3)]), G_D, 1.4, .7)+line(smooth(sole), G_D, 3, .75), d=7)
        x = grey(D, tube([(*mid, 9.8*g), (*lerp(mid, ank, .55), 8.6*g), (*ank, 7.8*g)]), line(smooth([(ank[0]-7, ank[1]-4), (ank[0]+1, ank[1]-1), (ank[0]+8, ank[1]-4)]), G_D, 1.6, .6), d=7)
        a = math.atan2(ank[1]-mid[1], ank[0]-mid[0])-math.pi/2
        loc = lambda x, y: (mid[0]+g*x*math.cos(a)-y*math.sin(a), mid[1]+g*x*math.sin(a)+y*math.cos(a))
        o[slot] = x+grey(D, smooth([loc(*p) for p in ((-11, -6), (-6, -9.4), (0, -10.4), (6, -9.4), (11, -6), (10.8, -2.4), (5.5, .8), (0, 1.8), (-5.5, .8), (-10.8, -2.4))], True), d=4, fill="#a8a8a8", ao=.35)
    return o

def belt(F, keys=False):
    D, b = F.D, F.b; t0, t1 = (-45, 135) if F.front else (-135, 45); k = dict(grow=1.6, t0=t0, t1=t1)
    o = D.part(poly(F.ring(125, b["waist"], **k)+F.ring(117, b["waist"], **k)[::-1]), LEATHER, line(poly(F.ring(123.6, b["waist"], grow=1.6), False), "#c08a52", .8, .55), d=4.5, dark=LEATHER_D, light="#e0a468")
    if F.front:
        x = b["waist"][1]+2; c = F.u(x, -1, 121)
        o += D.part(poly([(c[0]-5, c[1]-4.2), (c[0]+3.6, c[1]-6.2), (c[0]+3.6, c[1]+3.4), (c[0]-5, c[1]+5.2)]), "#b08d4d", path(poly([(c[0]-2.6, c[1]-1.8), (c[0]+1.4, c[1]-2.8), (c[0]+1.4, c[1]+1.4), (c[0]-2.6, c[1]+2.3)]), "#2a160e"), d=3, dark="#3a2412", light="#ffe7a4", hi=.8, ao=.3)
        t = [F.u(x+.5, -6, 117), F.u(x+2.5, -6.5, 106), F.u(x+2.5, -7, 98)]
        o += D.part(tube([(*t[0], 2.6), (*t[1], 2.8), (*t[2], 2.2)]), LEATHER, d=3, dark=LEATHER_D, light="#e0a468", ao=.35)
    if keys:
        c = F.u(9 if F.front else -7, b["waist"][0]+1, 107 if F.hu > 40 else 124); iron = "#8d8a88"
        ring = f'<circle cx="{c[0]:.2f}" cy="{c[1]:.2f}" r="5.4" fill="none" stroke="#1a1310" stroke-width="3.4"/><circle cx="{c[0]:.2f}" cy="{c[1]:.2f}" r="5.4" fill="none" stroke="{iron}" stroke-width="1.7"/>'
        for x, n in ((-4, 13), (0, 16), (4.2, 12)):
            k = [(c[0]+x*.8, c[1]+4.4), (c[0]+x*1.3, c[1]+4+n)]; bit = [(k[1][0], k[1][1]-1.4), (k[1][0]+3.2, k[1][1]-1.4)]
            ring += line(poly(k, False), "#1a1310", 3.6)+line(poly(bit, False), "#1a1310", 4)+line(poly(k, False), "#a29d98", 1.7)+line(poly(bit, False), "#a29d98", 2)
        return {"belt": o+ring}
    c = F.u(8 if F.front else -7, b["waist"][0], 109)          # pouch on the right hip, seen in both views
    o += D.part(smooth([(c[0]-7.5, c[1]-7), (c[0]+7, c[1]-7), (c[0]+8.5, c[1]+4), (c[0]+3, c[1]+9), (c[0]-5, c[1]+8.6), (c[0]-9, c[1]+3)], True), "#7a4a28",
                path(smooth([(c[0]-9, c[1]-8), (c[0]+9, c[1]-8), (c[0]+8, c[1]-1), (c[0], c[1]+3), (c[0]-8.5, c[1]-1)], True), "#8d5932", stroke="#1f0f0c", stroke_width="1")
                + f'<circle cx="{c[0]}" cy="{c[1]+.6}" r="1.6" fill="#d2ab63" stroke="#1f0f0c" stroke-width=".7"/>', d=5, dark="#1f0f0c", light="#f0b67c", hi=.45)
    return {"belt": o}

def key_belt(F): return belt(F, True)

def satchel(F):
    """A bag on the right hip, with its strap over the left shoulder."""
    D, b = F.D, F.b; w = b["waist"]; k = dict(dark=LEATHER_D, light="#e0a468")
    on = lambda u, ab, t, f=0: F.ring(u, ab, f=f, grow=1.2, n=1, t0=t, t1=t)[0]
    d = b["bust"]*.6; mid = b.get("belly", 0)*.8
    strap = [on(182, (b["top"][0]*.7, 7), 165), on(172, b["top"], 128), on(152, b["chest"], 96, 1+d), on(134, w, 66, mid), on(116, w, 28)] if F.front \
        else [on(182, (b["top"][0]*.7, 7), 195), on(172, b["top"], 232), on(152, b["chest"], 264), on(134, w, 296), on(116, w, 330)]
    o = D.part(tube([(*p, 2.3) for p in strap]), LEATHER, line(smooth([(x-.6, y-.8) for x, y in strap]), "#c08a52", .8, .6), d=3, ao=.4, **k)
    c = F.u(6 if F.front else -5, w[0]+2, 100)
    bag = [(-11, -10), (0, -11), (11, -10), (12.6, 4), (10.4, 11), (0, 12.6), (-10.6, 11), (-12.6, 3)]; flap = [(-11.8, -11), (0, -12.4), (11.8, -11), (12, -1), (7, 4), (0, 5.4), (-7, 4), (-12, -1)]
    at = lambda ps: smooth([(c[0]+x, c[1]+y) for x, y in ps], True)
    o += D.part(at(bag), "#6a3f22", d=5, hi=.4, **k)+D.part(at(flap), "#8a5832", line(at([(x*.86, y*.84) for x, y in flap]), "#d9a566", .7, .5, stroke_dasharray="1.6 1.6"), d=4.5, hi=.5, ao=.4, **k)
    return {"belt": o+D.part(poly([(c[0]-2, c[1]+1), (c[0]+2, c[1]+1), (c[0]+2, c[1]+8), (c[0]-2, c[1]+8)]), "#b08d4d", d=2, dark="#3a2412", light="#ffe7a4", ao=.2)}

def apron(F):
    """With a bib: over the front, and tied behind."""
    D, b = F.D, F.b; w = b["waist"]; belly = b.get("belly", 0)
    arc = lambda u, ab, t, f=0, grow=1.4: F.ring(u, ab, f=f, grow=grow, t0=t, t1=180-t)
    if not F.front:
        o = "".join(grey(D, tube([(*F.ring(179, b["top"], grow=.6, n=1, t0=a, t1=a)[0], 2.4), (*F.ring(150, b["chest"], grow=.8, n=1, t0=m, t1=m)[0], 2.4), (*F.ring(123, w, grow=1, n=1, t0=z, t1=z)[0], 2.4)]), d=3, ao=.35) for a, m, z in ((228, 262, 292), (312, 278, 248)))
        o += grey(D, poly(F.ring(124.5, w, grow=1.4, t0=180, t1=360)+F.ring(119, w, grow=1.8, t0=180, t1=360)[::-1]), d=3.4, ao=.3)
        c = F.ring(121, w, grow=1.6, n=1, t0=270, t1=270)[0]; at = lambda ps: smooth([(c[0]+x, c[1]+y) for x, y in ps], True)
        for ps in ([(-1, 0), (-5, 10), (-7, 19), (-3, 20), (-.4, 10)], [(1, 0), (3, 9), (3, 21), (7, 20), (6, 9)], [(0, 0), (-6, -5), (-11, -3), (-10, 3), (-5, 3)], [(0, 0), (6, -4), (11, -1), (10, 5), (5, 4)]): o += grey(D, at(ps), d=2.6, ao=.3)
        return {"bib": o+grey(D, poly(circ(c, 2.6)), d=2, ao=.2)}
    bib = arc(169, b["chest"], 60, 1)+arc(150, b["chest"], 42, 1+b["bust"]*.7, 1.6)[::-1]+arc(134, w, 34, belly)[::-1]+arc(121, w, 20)[::-1]
    straps = "".join(grey(D, tube([(*F.ring(168, b["chest"], f=1, grow=1.2, n=1, t0=t, t1=t)[0], 2.3), (*F.ring(178, b["top"], grow=1, n=1, t0=a, t1=a)[0], 2.3), (*F.ring(186, (8.6*b["neck"], 8*b["neck"]), f=1, n=1, t0=z, t1=z)[0], 2.2)]), d=3, ao=.3) for t, a, z in ((66, 52, 20), (114, 128, 160)))
    marks = "".join(line(smooth([F.u(f+F.belly, r, u) for f, r, u in q]), G_D, 1.3, .4) for q in ([(12, 9, 150), (15, 3, 144)], [(14, -8, 138), (15, -2, 133)]))
    low = F.hem("apron"); hl = hull(F.round("apron")+low)
    o = grey(D, poly(hl), folds(hl, F.u(8, 0, 118), 9, [(-.5, .4, 1.5), (0, .45, 1.8), (.5, .4, 1.5)])+hem_line(low, 3.4, 1.4, op=.5), d=9, hi=.4)
    p = F.u(b["hip"][1]+3, b["hip"][0]*.42, 97)
    if not F.sits: o += line(smooth([(p[0]-7, p[1]-3), (p[0]-6, p[1]+8), (p[0]+5, p[1]+11), (p[0]+6, p[1]+1)]), G_D, 1.3, .65)+line(smooth([(p[0]-7, p[1]-3), (p[0]+6, p[1]+1)]), G_L, 1.3, .5)
    top = straps+grey(D, poly(hull(bib)), marks+line(poly(arc(166.6, b["chest"], 62, 1), False), G_L, 1.2, .55), d=7, hi=.4)
    return {"apron": o, "bib": top+grey(D, poly(arc(124.6, w, 4, grow=2)+arc(119, w, 4, grow=2.4)[::-1]), d=3.4, ao=.3)}

def cloak(F):
    """Over the shoulders and down to the calves, with the hood down."""
    D, b = F.D, F.b; sh = b["sh"]; k = sh/21; o = {}
    hem = F.trail("cloak"); over, *side, neck = (F.loop(r["at"]) for r in F.cloth["cloak"]["rings"]); side = side[0]+side[1]
    hl = hull(over+side+hem)
    if F.front:
        o["cape"] = grey(D, poly(hl), folds(hl, F.u(-8, 0, 168), 16, [(-.86, .6, 2), (-.6, .4, 1.5), (.62, .45, 1.6), (.88, .6, 2)]), d=9, fill="#6c6c6c", hi=.3)
        L = lambda q, w, op: line(smooth([F.u(f*k, r*k, u) for f, r, u in q]), G_D, w, op)
        c = F.u(b["top"][1]+3+b["bust"]*.3, -1, 177)
        o["collar"] = grey(D, poly(hull(neck+over)), L([(6, 7, 186), (13, 10, 172)], 1.5, .5)+L([(2, 10, 186), (6, 19, 172)], 1.4, .45)+L([(9, -7, 186), (13, -12, 172)], 1.5, .5)+L([(11, 0, 186), (17, -1, 170)], 2, .7)+path(poly(F.ring(187, (8.6*b["neck"], 8*b["neck"]), f=1)), "#303030"), d=6, hi=.45) \
            + f'<circle cx="{c[0]:.2f}" cy="{c[1]:.2f}" r="3" fill="{G_L}" stroke="{G_D}" stroke-width="1.1"/>'
    else:
        hood = [F.u(*q) for q in F.cloth["cloak"]["points"]]
        o["cape"] = grey(D, poly(hull(neck+over+side+hem)), folds(hl, F.u(-12, 0, 166), 15, [(-.78, .5, 1.8), (-.45, .45, 1.6), (-.1, .6, 2.3), (.24, .45, 1.6), (.52, .55, 2), (.8, .45, 1.6)])+hem_line(hem, 4), d=11, hi=.42) \
            + grey(D, smooth(hood, True), line(smooth([F.u(-12*k, 11*k, 184), F.u(-18*k, 0, 177), F.u(-12*k, -12*k, 185)]), G_D, 2, .6)+line(smooth([F.u(-15*k, 9*k, 175), F.u(-19*k, 0, 168), F.u(-14*k, -10*k, 176)]), G_D, 1.4, .5), d=7, hi=.5)
    for slot, s in (("arm_far", -1), ("arm_near", 1)):
        s_, e, w, h = F.arms[s]; g = b["arm"]; c = lerp(e, w, .12)
        o[slot] = grey(D, tube([(*s_, 11*g), (*lerp(s_, e, .5), 12*g), (*c, 12.6*g)]), line(smooth([(s_[0]-2, s_[1]+4), (lerp(s_, c, .6)[0]-3, lerp(s_, c, .6)[1]), (c[0]-4, c[1]+8)]), G_D, 1.6, .5)+line(smooth([(s_[0]+4, s_[1]+6), (c[0]+4, c[1]+9)]), G_D, 1.4, .45), d=7, hi=.42)
    return o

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

def face(D, front, woman, kind):
    """1 smooth, 2 lined, 3 broad with a round nose and red cheeks, 4 narrow with a sharp nose."""
    o = {}; old = kind == 2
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
    if kind == 3: shape = [(x*1.04+(.5 if y > 4 else 0), y*(1.03 if y > 0 else 1)) if y > 12 or y < 0 else (x*1.11, y+1.4) for x, y in shape]
    if kind == 4: shape = [(x*.9+.8, y*1.05) if y > 4 else (x*.96, y) for x, y in shape]
    k = .32 if woman else .45
    d = path(T([(-3, -4), (3, -5.5), (5.5, -1), (4, 3), (-2, 2.5)]), "#484848", opacity=k)+path(T([(9, -4.5), (14, -4), (15.5, 0), (13, 3), (9.5, 1)]), "#484848", opacity=k)
    if kind == 3: d += path(T([(7, -.6), (10, 2.4), (11.4, 5), (9.4, 7.6), (6, 7.2), (4.8, 4.4)]), "#a8a8a8")+line(T([(11, 3.6), (11.2, 6), (8.8, 7.8), (5.6, 7)], False), "#303030", 1.1, .8)+f'<ellipse cx="{HX+8.6}" cy="{HY+4.2}" rx="1.5" ry="1.1" fill="#e4e4e4" opacity=".7"/>'
    elif kind == 4: d += path(T([(7.4, -3), (10.4, .6), (13.4, 6.6), (10, 7.4), (7, 6.2)]), "#a2a2a2")+line(T([(8.8, -2.4), (11.4, 1.2), (13.6, 6.6), (10.4, 7.6), (7.4, 6.6)], False), "#2c2c2c", 1.2, .9)+line(T([(7.6, -1), (8.8, 4)], False), "#e4e4e4", 1.1, .7)+strands([[(4, 8), (2.6, 12)], [(-4, 3.6), (-1, 4.6), (2, 4)]], "#3c3c3c", .9, .45)
    elif woman: d += path(T([(7.4, -1), (9.2, 3.4), (10, 5), (8.2, 6), (6.2, 5.2), (6.8, 2)]), "#a0a0a0")+line(T([(9.9, 4.2), (8.4, 6.2), (6.4, 5.4)], False), "#3a3a3a", 1, .75)
    else: d += path(T([(7.2, -2), (9.6, 3.6), (10.6, 5.6), (8.4, 7), (5.6, 6), (6.4, 2)]), "#9c9c9c")+line(T([(9, 0), (10.9, 5.4), (8.6, 7.2), (5.6, 6.2)], False), "#303030", 1.1, .85)+line(T([(7, .5), (7.4, 4)], False), "#e0e0e0", 1.2, .8)
    if old: d += strands([[(-4.6, 4), (-1, 5.2), (3, 4.4)], [(4.6, 7), (2.4, 10.4), (2.6, 13)], [(12, 6.6), (13.2, 9.6)], [(-3, -9.4), (4, -11), (12, -9.8)], [(-1, -12.4), (5, -13.8), (11, -12.6)], [(-8, 2), (-5.6, 1.2)]], "#3c3c3c", .9, .6)
    o["head"] = grey(D, T(shape), d, d=8, hi=.5, grain=.18)
    m = line(T([(3.6, 11.4), (7.3, 12.7), (11.3, 11.1)], False), "#3a120f", 1.5 if woman else 1.7)
    m += path(T([(4.2, 11.4), (7.4, 11), (10.8, 11), (9, 14), (6, 14.2)]), "#a8433a", opacity=".75")+line(T([(3.9, 11.4), (7.4, 12.6), (11, 11)], False), "#4a1613", .9) if woman else line(T([(5.8, 14.5), (9.4, 14.1)], False), "#9c4a38", 1.2, .55)
    if kind == 3: m = "".join(f'<ellipse cx="{HX+x}" cy="{HY+6}" rx="{rx}" ry="3" fill="#c8402c" opacity=".3"/>' for x, rx in ((-3.4, 4.2), (14, 2)))+m
    for x, w in ((1.2, 2.9 if woman else 2.7), (12, 2.4 if woman else 2.2)):
        m += path(T([(x-w, .2), (x, -1.9 if woman else -1.4), (x+w, 0), (x, 1.6)]), "#dccbb0", stroke="#4a261c", stroke_width=".7")
        m += f'<ellipse cx="{HX+x+.6:.2f}" cy="{HY-.1:.2f}" rx="1.5" ry="{1.8 if woman else 1.6}" fill="#23140f"/><circle cx="{HX+x:.2f}" cy="{HY-.8:.2f}" r=".55" fill="#fff4dc"/>'
    if woman: m += line(T([(-3, .2), (-.6, -1.9), (1.4, -2.5), (4.6, -.5)], False), "#1a0b08", 1.5)+line(T([(9.3, -.8), (12, -2.4), (14.9, -.4)], False), "#1a0b08", 1.4)
    else: m += line(T([(-2.6, -.6), (1, -2.3), (4.4, -.6)], False), "#1e0d0a", 1.3)+line(T([(9.4, -.8), (12, -2.2), (14.6, -.5)], False), "#1e0d0a", 1.2)
    o["features"] = m
    return o

def brows(D, front, woman, kind):
    if not front: return {}
    w = 1.2 if woman else 1.8; y = -.8 if woman else 0
    return {"features": line(T([(-3.4, -3.9+y), (1, -5.4+y), (4.8, -4.6+y)], False), "#3c3c3c", w)+line(T([(9.6, -4.6+y), (12.6, -5.2+y), (15.2, -3.6+y)], False), "#3c3c3c", w)}

def beard_full(D, front):
    if not front: return {"beard": grey(D, T([(9, 3), (13, 5), (16.4, 3), (16, 9), (12.4, 15.4), (7, 15), (6, 8)]), d=4, ink=.3)}
    d = strands(([(-8, 7), (-5, 14)], [(-3, 12), (0, 18)], [(3, 14), (5, 20)], [(12, 12), (10.5, 19)]), G_D, 1, .55)+strands(([(-10, 5), (-7, 11)], [(-1, 12), (2.5, 18)], [(8, 15), (8, 20)]), G_H, .9, .6)
    return {"beard": grey(D, T([(-12.5, 0), (-9.5, 1), (-7, 7), (-2, 10.5), (3, 8.6), (7.6, 7.6), (11.5, 8), (14.2, 6), (16.2, 3), (16, 10), (13.4, 17.5), (9, 22.5), (4, 21.5), (-4, 17.5), (-10, 11)]), d, d=5, ink=.35, hi=.4, ao=.3)}

def mustache(D, front):
    """Waxed to curls at the tips."""
    if not front: return {}
    o = "".join(grey(D, T(ps), strands(st, G_H, .8, .6), d=2.6, ink=.5, hi=.55, ao=.3) for ps, st in (
        ([(8, 7.4), (3.6, 7.6), (-1, 9.8), (-5, 9.6), (-7.4, 6.6), (-6, 5), (-5, 7), (-2.6, 7.2), (1, 5.8), (5, 5.6)], [[(6, 7), (1, 7.8), (-3, 8.8)]]),
        ([(8, 7.4), (11, 7.6), (14, 9.4), (17, 8.6), (18.4, 5.6), (17, 4.4), (16.2, 6.4), (14, 6.6), (11, 5.6), (9, 5.8)], [[(9.6, 7), (13, 8), (16, 7.8)]])))
    return {"beard": o}

def stubble(D, front):
    shape = T([(-11.6, 3), (-8.6, 9.6), (-1, 16), (7, 18.8), (11.6, 16), (15, 9), (15.4, 5.4), (11.4, 7.6), (7.6, 7), (3, 8), (-3, 9), (-7.4, 5)] if front else [(10, 6), (14.6, 5), (13.4, 10.4), (9, 14.2), (5, 14)])
    return {"beard": path(shape, "#5a5a5a", opacity=".42")}

def beard_braided(D, front):
    o = beard_full(D, front)
    if front: o["beard"] = plait(D, [(1, 18), (-.6, 26), (-1.4, 36), (-1, 45)], 4.6, 3.2)+plait(D, [(10, 18), (11, 26), (11.6, 36), (10.6, 44)], 4.4, 3.1)+o["beard"]
    return o

def glasses(D, front):
    if not front: return {}
    o = line(T([(-3.4, -.6), (-8, -1.6), (-12, -2)], False), "#1c1210", 2.2)+line(T([(-3.4, -.6), (-8, -1.6), (-12, -2)], False), "#d8b062", 1.1)
    for x, rx in ((1.2, 4.7), (12, 3.8)):
        e = f'<ellipse cx="{HX+x}" cy="{HY}" rx="{rx}" ry="4.5"'
        o += f'{e} fill="#dff0f4" fill-opacity=".2" stroke="#1c1210" stroke-width="2.3"/>{e} fill="none" stroke="#d8b062" stroke-width="1.15"/>'+line(T([(x-2, -2.4), (x+.4, -3)], False), "#ffffff", .8, .8)
    return {"features": o+line(T([(5.8, -.6), (7, -1.6), (8.3, -.6)], False), "#1c1210", 2.2)+line(T([(5.8, -.6), (7, -1.6), (8.3, -.6)], False), "#d8b062", 1.1)}

def locks(D, shape, ps, d, dx=-2, n=9): return grey(D, T(shape), strands(ps, G_D, 1.4, .6)+strands(ps[:n], G_H, 1.2, .55, dx, 1), d=d, hi=.5)

def hair_short(D, front):
    if front:
        return {"hair": locks(D, [(-14, 5), (-18.4, 2), (-17, -3), (-19.6, -8), (-16.4, -13), (-15.8, -19), (-9, -21), (-5, -25.6), (3, -23.6), (10, -24.4), (13, -19), (18, -14.6), (17, -8.6), (18.4, -3), (15.2, -6.5), (12.4, -9.6), (9.5, -7), (6.8, -11), (2, -7.4), (-1, -9.6), (-5, -5.5), (-8.2, -4), (-9.6, .5), (-11.4, -3.2), (-13, 0)],
                      [[(-3, -20), (-10, -14), (-14, -4)], [(0, -21), (-5, -14), (-8, -5)], [(3, -21), (1, -14), (2, -8)], [(5, -21), (9, -15), (9.6, -8)], [(8, -20), (14, -14), (16.4, -5)]], 7, n=3)}
    return {"hair": locks(D, [(-17.4, 6), (-16, 0), (-19.4, -5), (-16.6, -11), (-15.6, -18), (-8.6, -20.6), (-3, -25.4), (4, -23.2), (11, -23), (13.4, -17.4), (18, -12), (16.8, -5), (15.4, -1), (12.6, -4), (10.6, 1), (8.6, 8), (7.4, 14.5), (4.5, 12.5), (2, 17.5), (-1.6, 14.6), (-5, 18), (-7.6, 13.6), (-11.4, 14.4), (-12.6, 9.6)],
                  [[(0, -17), (-8, -17), (-13.6, -10), (-16, -3)], [(1, -15), (-6, -11), (-10, -3), (-15, 3)], [(2, -14), (-2, -6), (-3, 3), (-8.6, 9)], [(4, -14), (4, -4), (2.4, 5), (-1.6, 11)], [(5, -15), (9, -9), (7.6, 1), (4.6, 9)], [(5, -17), (12, -15), (14.6, -8)]], 9, -2.4, 5)}

def hair_cropped(D, front):
    """Cut close to the skull, and uneven at the edge."""
    if front:
        return {"hair": locks(D, [(-13.4, 3), (-14.2, 0), (-15, -6), (-14, -12), (-11, -16.4), (-6, -19), (0, -20), (7, -19.4), (12, -16.8), (15.2, -12), (16, -7), (14.8, -8.4), (14, -11), (12, -10.4), (10.4, -13), (8, -11.8), (6, -14), (3, -12), (.6, -13.6), (-2, -10.8), (-4.6, -11.6), (-6.4, -8), (-8.6, -7.6), (-9, -3.6), (-10.8, -3), (-11.2, .6)],
                      [[(-12.6, -1), (-13, -4)], [(-11, -7), (-11.6, -10)], [(-7.6, -11), (-7.4, -14)], [(-3.4, -14), (-2.4, -17)], [(1.6, -15), (2.4, -17.6)], [(6.6, -15.4), (7, -17.6)], [(11, -13.6), (11, -15.6)]], 3.4, -1, 7)}
    return {"hair": locks(D, [(-13.4, 4), (-14.8, 0), (-15, -7), (-12.6, -14), (-7, -18.4), (1, -19.6), (9, -17.4), (14.4, -11.6), (16, -6), (14, -6.4), (13.4, -3), (11.6, -2.6), (11, 2), (9.4, 4), (9, 8), (6.4, 8.4), (4, 11), (1, 9.8), (-2, 11.6), (-5, 9.8), (-8, 10), (-10, 7), (-12, 7)],
                  [[(-11, 2), (-11.6, -2)], [(-6.6, 6), (-7, 2)], [(-2, 7), (-2, 3)], [(3, 6), (3.4, 2)], [(7, 2), (7.6, -2)], [(-10, -7), (-9, -11)], [(-4, -4), (-3.6, -8)], [(1.6, -4), (2.2, -8)], [(7, -7), (7.6, -11)], [(-4, -13), (-2.6, -16)], [(4, -13), (5, -16)], [(11.4, -8), (11.6, -11)]], 4, -1, 12)}

def hair_curly(D, front):
    curls = [(-15, 5, 5), (-18, -2, 5.6), (-18, -10, 5.8), (-13.6, -17.4, 6), (-6, -21.6, 6.2), (2.6, -22.6, 6.2), (10.8, -19.6, 6), (16.4, -13, 5.6), (18, -5.6, 4.6), (-10.6, -9, 5.4), (-4, -14, 6), (4.6, -15.4, 6), (11.6, -12.6, 5)] if front \
        else [(-15, 7, 5.4), (-18, -1, 5.8), (-18, -9.6, 5.8), (-13, -17.4, 6), (-5, -21.6, 6.2), (3.6, -21.8, 6.2), (11.6, -18, 6), (16.8, -10.6, 5.6), (15.6, -4, 4.4), (-9, 12, 5.6), (-1.6, 14, 5.6), (5, 11, 5), (-10, 3, 7), (-1, 5, 7.4), (6.4, 1, 6), (-10, -8, 7), (0, -6, 8), (9, -8, 6.4), (-3, -14, 7), (6, -14, 6.4)]
    det = "".join(line(T([(x-r*.6, y+r*.1), (x-r*.2, y-r*.55), (x+r*.5, y-r*.3), (x+r*.45, y+r*.4), (x-.4, y+r*.45)], False), G_D, 1.3, .6)+line(T([(x-r*.7, y-r*.3), (x-r*.1, y-r*.85), (x+r*.5, y-r*.7)], False), G_H, 1.1, .55) for x, y, r in curls)
    return {"hair": grey(D, [poly(circ((HX+x, HY+y), r)) for x, y, r in curls], det, d=7, hi=.5)}

def hair_balding(D, front):
    """Only round the back and the sides."""
    if front:
        return {"hair": locks(D, [(-9.2, -4), (-8.4, -7.6), (-10.6, -11), (-14.6, -10), (-17.4, -4), (-17, 4), (-14.6, 8), (-13.4, 2), (-12.6, -3)], [[(-11, -8), (-14.6, -3), (-15, 4)]], 3.6, -1.4, 1)
                        + grey(D, T([(14.4, -8.6), (16.8, -7), (17, -2.6), (15.4, -2)]), d=2, ink=.5)}
    return {"hair": locks(D, [(-13.4, -7), (-17, -3), (-16.6, 5), (-12, 11.4), (-5, 15), (3, 15.4), (8, 11), (10.4, 3), (13, -3), (16.6, -5), (14.6, -9), (9, -5.4), (2, -3), (-5, -3), (-10, -4.4)],
                  [[(-13, -3), (-13, 4), (-9, 10)], [(-7, -1), (-7, 6), (-4, 12)], [(-1, 0), (-1, 7), (1, 13)], [(5, -1), (5, 6), (5, 11)]], 5, -2, 4)}

def hair_bun(D, front):
    knot = lambda x, y, r: grey(D, poly(circ((HX+x, HY+y), r)), strands([[(x-r*.7, y+r*.3), (x-r*.2, y-r*.6), (x+r*.7, y-r*.4)], [(x-r*.4, y+r*.7), (x+r*.3, y+r*.1), (x+r*.8, y+r*.3)], [(x-r*.2, y+r*.2), (x+r*.2, y-r*.2)]], G_D, 1.3, .6)+strands([[(x-r*.8, y-r*.1), (x-r*.2, y-r*.85), (x+r*.5, y-r*.75)]], G_H, 1.2, .6), d=5, hi=.5)
    if front:
        return {"hair_behind": knot(-11, -19, 7.8),
                "hair": locks(D, [(-11.4, 3), (-15.6, 4), (-17, -3), (-16.4, -11), (-12.4, -17.6), (-5, -21.6), (3, -22.4), (10.4, -20), (15.6, -14.4), (17, -7), (16, -2), (14.4, -7), (10, -12.8), (4, -14.8), (-2, -12.4), (-7, -7.6), (-9.6, -2)],
                              [[(6, -19), (-4, -18), (-12, -12), (-14, -2)], [(6, -17), (-2, -15), (-8, -9), (-11.4, -1)], [(7, -20), (12.6, -14), (15.4, -7)]], 7)}
    top = locks(D, [(-14.4, -14), (-7, -20.4), (2, -22), (10.4, -19.6), (15.6, -12.6), (16.6, -4.6), (13, -2.4), (11, 4), (7, 10.6), (1, 13.4), (-5, 13.4), (-11, 10), (-15.6, 3), (-17, -6)],
                [[(8, 7), (2, 0), (-1, -6)], [(0, 11), (-2, 3), (-3, -4)], [(-9, 8), (-7, 0), (-5, -5)], [(-14, 0), (-10, -5), (-6, -8)], [(13, -5), (6, -7), (0, -9)], [(9, -16), (4, -14), (0, -11)]], 8)
    return {"hair": top+knot(-3, -11, 9)}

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

def eyeshade(D, front):
    """A band round the head and a peak over the eyes; the hair stands up over it."""
    if not front: return {"hat": grey(D, T([(-17.4, -5), (-9, -2.6), (2, -3.4), (10, -6), (16.6, -9.4), (16.4, -13), (9, -9.8), (1, -7.4), (-9, -6.6), (-17.4, -9)]), d=3, ao=.35)}
    band = grey(D, T([(-17, -4), (-10, -6), (-2, -8.6), (7, -10), (16.6, -8.4), (16.8, -12), (7, -14), (-3, -12.8), (-11, -10), (-17.4, -8)]), d=3, ao=.3)
    peak = grey(D, T([(-5, -8), (4, -10), (13, -10.4), (18, -8.6), (23.6, -2.6), (20.4, -1.4), (12, -4), (3, -3.6), (-2.4, -2.6), (-5.6, -4.4)]), line(T([(-3, -5.4), (5, -7), (14, -7), (21, -3)], False), G_L, 1.2, .5), d=4, hi=.6, ao=.5)
    return {"hat": band+peak}

# ---------------------------------------------------------------- the list
# name: kind, how it is drawn, and its layers as (function, dye). Dyes: skin, hair, main and trim colour, and linen, which is always that; None keeps its colours
ON_BODY = {
    "body": ("body", [(body, "skin"), (linen, "linen")]),
    "tunic": ("top", [(tunic, "main"), (tunic_sleeves, "trim")]),
    "shirt": ("top", [(shirt, "main")]),
    "rolled_shirt": ("top", [(rolled_shirt, "main")]),
    "trousers": ("bottom", [(trousers, "main")]),
    "skirt": ("bottom", [(skirt, "main")]),
    "boots": ("feet", [(boots, "main")]),
    "belt": ("belt", [(belt, None)]),
    "key_belt": ("belt", [(key_belt, None)]),
    "satchel": ("belt", [(satchel, None)]),
    "apron": ("apron", [(apron, "main")]),
    "cloak": ("cloak", [(cloak, "main")]),
    "scarf": ("scarf", [(scarf, "main")]),
}
def _face(woman, kind): return ("face", [(lambda D, f: {k: v for k, v in face(D, f, woman, kind).items() if k != "features"}, "skin"),
                                        (lambda D, f: {k: v for k, v in face(D, f, woman, kind).items() if k == "features"}, None),
                                        (lambda D, f: brows(D, f, woman, kind), "hair")])
ON_HEAD = {
    **{f"face_{sex}_{n}": _face(sex == "woman", n) for sex in ("man", "woman") for n in (1, 2, 3, 4)},
    "full_beard": ("beard", [(beard_full, "hair")]), "mustache": ("beard", [(mustache, "hair")]), "stubble": ("beard", [(stubble, "hair")]), "braided_beard": ("beard", [(beard_braided, "hair")]),
    "round_glasses": ("glasses", [(glasses, None)]),
    "cropped": ("hair", [(hair_cropped, "hair")]), "curly": ("hair", [(hair_curly, "hair")]), "balding": ("hair", [(hair_balding, "hair")]), "bun": ("hair", [(hair_bun, "hair")]),
    "short": ("hair", [(hair_short, "hair")]), "loose": ("hair", [(hair_loose, "hair")]), "braid": ("hair", [(hair_braid, "hair")]),
    "eyeshade": ("visor", [(eyeshade, "main")]),
    "straw_hat": ("hat", [(hat_straw, "main"), (hat_band, "trim")]),
}
