"""Shared drawing helpers: camera, shapes and the 'painted' SVG filters."""
import math, zlib

INK = "#150d0b"
C = math.sqrt(0.5)

class Cam:
    """2:1 isometric camera (30 degrees). f forward, r to the figure's right, u up; result in px."""
    def __init__(self, view, ox, oy):
        self.view, self.ox, self.oy = view, ox, oy
    def __call__(self, f, r, u):
        if self.view == "front": x, y = f*C - r*C, f*C + r*C
        else:                    x, y = f*C + r*C, -f*C + r*C
        return (self.ox + x, self.oy + y*0.5 - u*0.866)
    def depth(self, f, r, u=0):
        y = f*C + r*C if self.view == "front" else -f*C + r*C
        return y*0.866 + u*0.5
    def ring(self, f, r, u, a, b, n=28, t0=0, t1=360):
        """Points on a horizontal ellipse: a sideways, b forward."""
        return [self(f + b*math.sin(math.radians(t0+(t1-t0)*i/n)),
                     r + a*math.cos(math.radians(t0+(t1-t0)*i/n)), u) for i in range(n+1)]

def lerp(a, b, t): return tuple(x+(y-x)*t for x, y in zip(a, b))

def hull(pts):
    pts = sorted(set((round(x, 3), round(y, 3)) for x, y in pts))
    def half(ps):
        o = []
        for p in ps:
            while len(o) > 1 and (o[-1][0]-o[-2][0])*(p[1]-o[-2][1])-(o[-1][1]-o[-2][1])*(p[0]-o[-2][0]) <= 0: o.pop()
            o.append(p)
        return o[:-1]
    return half(pts) + half(pts[::-1])

def circ(p, r, n=24):
    return [(p[0]+r*math.cos(2*math.pi*i/n), p[1]+r*math.sin(2*math.pi*i/n)) for i in range(n)]

def poly(pts, close=True): return "M" + "L".join(f"{x:.2f},{y:.2f}" for x, y in pts) + ("Z" if close else "")

def smooth(pts, close=False):
    """Catmull-Rom through the points, as a bezier path."""
    n = len(pts); g = (lambda i: pts[i % n]) if close else (lambda i: pts[max(0, min(n-1, i))])
    d = f"M{pts[0][0]:.2f},{pts[0][1]:.2f}"
    for i in range(n if close else n-1):
        a, b, c, e = g(i-1), g(i), g(i+1), g(i+2)
        d += "C" + " ".join(f"{x:.2f},{y:.2f}" for x, y in
             [(b[0]+(c[0]-a[0])/6, b[1]+(c[1]-a[1])/6), (c[0]-(e[0]-b[0])/6, c[1]-(e[1]-b[1])/6), c])
    return d + ("Z" if close else "")

def spline(pts, m=10):
    n = len(pts); g = lambda i: pts[max(0, min(n-1, i))]; out = []
    for i in range(n-1):
        a, b, c, d = g(i-1), g(i), g(i+1), g(i+2)
        for k in range(m):
            t = k/m
            out.append(tuple(.5*((2*q)+(r-p)*t+(2*p-5*q+4*r-s)*t*t+(3*q-p-3*r+s)*t**3) for p, q, r, s in zip(a, b, c, d)))
    return out + [pts[-1]]

def tube(prs, m=8):
    """Limb through (x, y, radius): a chain of hulls, so it can never come apart."""
    s = spline(prs, m)
    return "".join(poly(hull(circ(a[:2], a[2]) + circ(b[:2], b[2]))) for a, b in zip(s, s[1:]))

def path(d, fill, **k):
    ex = " ".join(f'{a.replace("_","-")}="{v}"' for a, v in k.items())
    return f'<path d="{d}" fill="{fill}" {ex}/>'
def line(d, col, w, op=1, **k): return path(d, "none", stroke=col, stroke_width=w, stroke_linecap="round", stroke_linejoin="round", opacity=op, **k)

class Doc:
    def __init__(self, w, h, outer=1.25):
        self.w, self.h, self.outer = w, h, outer
        self.defs, self.body, self.n = {}, [], 0
    def grad(self, stops, x1, y1, x2, y2, radial=None):
        self.n += 1; i = f"g{self.n}"
        s = "".join(f'<stop offset="{o}" stop-color="{c}"/>' for o, c in stops)
        if radial: self.defs[i] = f'<radialGradient id="{i}" gradientUnits="userSpaceOnUse" cx="{x1}" cy="{y1}" r="{radial}">{s}</radialGradient>'
        else: self.defs[i] = f'<linearGradient id="{i}" gradientUnits="userSpaceOnUse" x1="{x1}" y1="{y1}" x2="{x2}" y2="{y2}">{s}</linearGradient>'
        return f"url(#{i})"
    def paint(self, d, dark, light, ink, grain, hi, seed, ao):
        """Shade from lower right, light from upper left, with ragged brush edges, grain, a thin line and a soft shadow behind."""
        i = f"p{zlib.crc32(repr((d,dark,light,ink,grain,hi,seed,ao)).encode())}"
        if i in self.defs: return i
        self.defs[i] = f'''<filter id="{i}" filterUnits="userSpaceOnUse" x="-10" y="-10" width="{self.w+20}" height="{self.h+20}" color-interpolation-filters="sRGB">
<feTurbulence type="fractalNoise" baseFrequency=".11 .07" numOctaves="3" seed="{seed}" result="n"/>
<feTurbulence type="fractalNoise" baseFrequency=".24 .13" numOctaves="2" seed="{seed+3}" result="g"/>
<feOffset in="SourceAlpha" dx="{-d*.95}" dy="{-d*.6}"/><feGaussianBlur stdDeviation="{d*.42}"/><feDisplacementMap in2="n" scale="{d*1.3}" xChannelSelector="R" yChannelSelector="G" result="a1"/>
<feFlood flood-color="{dark}" flood-opacity=".62"/><feComposite in2="SourceAlpha" operator="in"/><feComposite in2="a1" operator="out" result="s1"/>
<feOffset in="SourceAlpha" dx="{-d*.42}" dy="{-d*.32}"/><feGaussianBlur stdDeviation="{d*.12}"/><feDisplacementMap in2="n" scale="{d*.8}" xChannelSelector="G" yChannelSelector="R" result="a2"/>
<feFlood flood-color="{dark}" flood-opacity=".6"/><feComposite in2="SourceAlpha" operator="in"/><feComposite in2="a2" operator="out" result="s2"/>
<feOffset in="SourceAlpha" dx="{d*.36}" dy="{d*.4}"/><feGaussianBlur stdDeviation="{d*.16}"/><feDisplacementMap in2="n" scale="{d*.9}" xChannelSelector="R" yChannelSelector="B" result="a3"/>
<feFlood flood-color="{light}" flood-opacity="{hi}"/><feComposite in2="SourceAlpha" operator="in"/><feComposite in2="a3" operator="out" result="h1"/>
<feColorMatrix in="g" values="0 0 0 0 .07  0 0 0 0 .04  0 0 0 0 .04  0 {grain*3} 0 0 {-grain*1.6}"/><feComposite in2="SourceAlpha" operator="in" result="gr"/>
<feColorMatrix in="g" values="0 0 0 0 1  0 0 0 0 .86  0 0 0 0 .66  {grain*2.4} 0 0 0 {-grain*1.4}"/><feComposite in2="SourceAlpha" operator="in" result="gl"/>
<feMorphology in="SourceAlpha" operator="dilate" radius="{ink}" result="di"/><feFlood flood-color="{INK}" flood-opacity=".93"/><feComposite in2="di" operator="in" result="ol"/>
<feOffset in="di" dx="1.6" dy="2.2"/><feGaussianBlur stdDeviation="2"/><feColorMatrix values="0 0 0 0 .05  0 0 0 0 .03  0 0 0 0 .04  0 0 0 {ao} 0" result="ao"/>
<feMerge><feMergeNode in="ao"/><feMergeNode in="ol"/><feMergeNode in="SourceGraphic"/><feMergeNode in="h1"/><feMergeNode in="s1"/><feMergeNode in="s2"/><feMergeNode in="gr"/><feMergeNode in="gl"/></feMerge></filter>'''
        return i
    def part(self, shapes, fill, detail="", d=6, dark="#1a0f18", light="#ffe3b0", ink=.75, grain=.35, hi=.5, seed=4, ao=.5):
        if isinstance(shapes, str): shapes = [shapes]
        self.n += 1; c = f"c{self.n}"
        self.defs[c] = f'<clipPath id="{c}">' + "".join(f'<path d="{s}"/>' for s in shapes) + "</clipPath>"
        f = self.paint(d, dark, light, ink, grain, hi, seed, ao)
        return (f'<g filter="url(#{f})">' + "".join(path(s, fill) for s in shapes) + (f'<g clip-path="url(#{c})">{detail}</g>' if detail else "") + "</g>")
    def add(self, s): self.body.append(s)
    def svg(self):
        o = self.outer
        fig = f'''<filter id="fig" filterUnits="userSpaceOnUse" x="-10" y="-10" width="{self.w+20}" height="{self.h+20}" color-interpolation-filters="sRGB">
<feComponentTransfer in="SourceGraphic" result="cut"><feFuncA type="linear" slope="3.2" intercept="-2.2"/></feComponentTransfer>
<feMorphology in="cut" operator="dilate" radius="{o}"/><feGaussianBlur stdDeviation=".35"/><feColorMatrix values="0 0 0 0 .075  0 0 0 0 .045  0 0 0 0 .04  0 0 0 1.25 0" result="ol"/>
<feMerge><feMergeNode in="ol"/><feMergeNode in="cut"/></feMerge></filter>'''
        return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{self.w}" height="{self.h}" viewBox="0 0 {self.w} {self.h}"><defs>{fig}{"".join(self.defs.values())}</defs>'
                f'<g filter="url(#fig)">{"".join(self.body)}</g></svg>')
