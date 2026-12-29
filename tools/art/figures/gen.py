import os, re, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from human import human
from cat import cat
from icons import icons
here = os.path.dirname(os.path.abspath(__file__)); out = os.path.join(here, "svg"); os.makedirs(out, exist_ok=True)
# The player: the villager's body with other cloth and hair, so the two can never drift apart in shape.
PLAYER = {
    "#6a6a40": "#32507f", "#1f2018": "#0d1430", "#d8d38c": "#a6bfe2", "#a9ad6c": "#7493c2", "#a3834a": "#d3ab4e",   # tunic and hem
    "#8a4128": "#c8962f", "#2c0f12": "#47220c", "#f2a878": "#ffe6a0", "#d58a5c": "#f0cc74", "#3a1714": "#4a2c10",   # scarf
    "#5e3820": "#352a2c", "#1b0c0a": "#0d090c", "#d09a62": "#9a8b8c", "#b87c4a": "#6d5d5f", "#a86f42": "#665759", "#c98a55": "#8a7a7a", "#33190e": "#1a1214",  # hair
    "#5b4a3d": "#4a4a54", "#1c1316": "#15141c", "#c9a27c": "#a9adbd",                                               # trousers
}
def player(view, frame):
    return re.sub("|".join(PLAYER), lambda m: PLAYER[m.group()], human(view, frame))
def put(n, s): open(os.path.join(out, n+".svg"), "w", encoding="utf-8", newline="\n").write(s)
for name, fn in (("villager", human), ("player", player), ("cat", cat)):
    for v in ("front", "back"):
        put(f"char_{name}_{v}_right_idle", fn(v, None))
        for k in range(4): put(f"char_{name}_{v}_right_walk_{k}", fn(v, k))
for n, s in icons().items(): put(f"icon_{n}", s)
