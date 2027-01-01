# Floors, walls and furniture

The painted pictures of the game and the room editor, in `web/static/assets/materials/`, are built
from the pictures in `source/`. Needs Python with Pillow and NumPy.

```
python tools/art/materials/cut.py     # cuts the furniture out of its sheets, into work/
python tools/art/materials/pack.py    # writes the sprite maps and their lists
```

There is one sprite map to a material (`<id>.png` and `<id>.json`) and one picture to a piece of
furniture, door or window (`objects/<name>.png`, listed in `objects.json`), so that the game fetches
and keeps in memory only what the rooms on show are made of.

Change `pack.py`, not the files it writes. Then run `npm run build` in `web/` and restart the server.
Surfaces that cover several cells have no painted shading, see
`docs/style_guide_graphics_2026-12-23.md`.

`gen_backs.py [name ...]` has the far side of a piece of furniture painted again. It calls an image
model and costs money. The far side of the wall torch is put together from its
front by `torch_back.py`, which `pack.py` calls.

The furniture is painted in true isometric view, with edges that slope 0.58 to 1. The rooms slope 0.5 to 1,
so `perspective.py` measures each picture in `LEVEL` and sets it right. `long_table.py` makes the table fit its
two cells. Add a new piece with straight edges to `LEVEL`; a test checks the slopes of what is packed.

The door is painted lower than a wall is now. `tall_door.py`, also called by `pack.py`, puts a taller one
together from it without stretching it: more stones, longer planks, a third hinge.

The pictures in `source/` are generated with Google's Gemini image model through OpenRouter
(2026-12-28). The terms were read 2026-12-29, see `web/static/assets/LICENSES.md`.

Materials of the kind `wall` are what a wall is built of; `cover` (wallpapers, panelling) goes on its
faces only. Both are panels of 128x256. The door is 128x384, the full height of a wall. The door and window pictures are see-through around the frame,
so that the face of the wall shows there.
