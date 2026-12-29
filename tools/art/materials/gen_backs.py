"""Has the far side of the furniture painted, from the pieces cut.py made. Costs money per picture."""
import os, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
from PIL import Image
here = os.path.dirname(os.path.abspath(__file__))
work = os.path.join(here, "work")
# The image script of the gemini-imagegen skill, or another with the same arguments
script = os.environ.get("IMAGE_SCRIPT", os.path.expanduser("~/.claude/skills/gemini-imagegen/scripts/generate_image.py"))
BACKS = {
    "chair": "It is one single ordinary chair standing upright on its four legs. The backrest is nearest to the viewer, on the lower-left side of the seat, and the seat extends away behind it towards the upper right, partly hidden by the backrest.",
    "bookshelf": "We see the plain wooden back panel on the long face towards the lower left. No books or shelves are visible at all.",
    "chest": "We see the back of the chest with two iron hinges under the lid and no lock on the long face towards the lower left.",
    "fireplace": "We see the back of the stone fireplace and chimney: solid masonry blocks on every visible face, no opening and no fire.",
    "wardrobe": "We see the plain wooden back panels on the face towards the lower left. No doors and no handles.",
    "bed": "The tall headboard is now at the near end (lower left) and we see the back of it; the pillow lies just behind it and the low footboard is at the far end (upper right).",
    "armor": "We see the suit of armor from behind: back plate, back of the helmet without the face slit, backs of the legs. It faces away towards the upper right.",
    "table": "The same table turned half a turn: the candles, books and mug have moved to the opposite places on the table top.",
    "anvil": "The pointed horn now points towards the opposite side (upper right) and the flat square end is near the viewer.",
    "signpost": "We see the backs of the sign boards, and they point the opposite ways.",
}
def make(item):
    name, detail = item
    p = Image.open(os.path.join(work, name + ".png")).convert("RGBA")
    p.thumbnail((820, 820), Image.LANCZOS)
    sheet = Image.new("RGBA", (1024, 1024), (255, 0, 255, 255))
    sheet.alpha_composite(p, ((1024 - p.width) // 2, (1024 - p.height) // 2))
    front = os.path.join(work, name + "_front.png")
    sheet.convert("RGB").save(front)
    prompt = ("This is one isometric game sprite. Draw exactly the same object rotated 180 degrees around its vertical axis, "
              "seen from the same isometric camera: its footprint on the floor has the same shape and runs in the same direction. "
              + detail + " Keep the same painted style, dark outline, colours, size and lighting. "
              "One object only, centred, on a flat pure magenta #FF00FF background, no floor, no shadow, no text.")
    r = subprocess.run([sys.executable, script, "--model", "google/gemini-3-pro-image", "-i", front, "-p", prompt, "-o", os.path.join(here, "source", name + "_back.png")],
                       capture_output=True, text=True)
    print(name, r.returncode, "" if r.returncode == 0 else (r.stdout + r.stderr)[-300:], flush=True)
names = sys.argv[1:] or list(BACKS)
with ThreadPoolExecutor(5) as pool:
    list(pool.map(make, [(n, BACKS[n]) for n in names]))
