# Brief: tiles and sprites for the JitRealm isometric client

Written 2026-12-23 for another LLM (or tool) that will draw the game's tiles and sprites.
Read `docs/style_guide_graphics_2026-12-23.md` first. It is the rulebook. This brief says what
to deliver, how it is checked, and what we learned.

## 1. The game and the look

JitRealm is a text MUD with an optional isometric view (a village, an inn, shops, fields).
The look is **hand-painted, high-resolution, dark fantasy, muted colours**, lit later by the
client (torches, night). Do not paint lighting, cast shadows or glow into the art. Reference:
soft painterly isometric dungeon tiles; not pixel art.

## 2. Fixed geometry (do not change)

- Isometric 2:1. Floor tile = a diamond, **256 × 128 px** PNG with transparency
  (shown at 128 × 64 in the game).
- Wall piece = a sheared parallelogram, **129 × 320 px** (128 wide plus 1 px overlap). The
  wall on the upper-left edge rises to the right, the one on the upper-right edge falls to the
  right, both with slope 1:2. Height 256 px plus 64 px for the slope.
- Objects stand on the floor: transparent background, bottom-centre of the footprint is the
  anchor. **Changed 2026-12-24:** an object is exactly as wide as its tiles, (b + d) * 128 px
  for its `size` [b, d] in `World/data/tiles.json`; its height is free (guide values: chair and table
  1 cube side = 128 px, wardrobe and wall 2; rugs are flat). A person is about 220 px. See
  `docs/spec_tileset_2026-12-24.md`. The camera is the same for everything.
- Light in the art: even, neutral, from the upper left.

## 3. What to deliver

Into one folder, with a `manifest.json` next to the PNGs. Every file needs an entry with
`source`, `tool`, `licence`, `created` and `seed` or `prompt_file`. The checker refuses files
without it.

The full list of kinds, sizes and names is section 11 of the style guide. Summary:

| Kind | File name | Size (px) | Count |
|---|---|---|---|
| Floor tile | `floor_<material>_<n>.png` | 256 x 128 | 3 variants per material |
| Floor decal (rug) | `decal_<name>_<n>.png` | 256 x 128 | as needed |
| High wall piece | `wall_<material>_left_<n>.png`, `wall_<material>_right_<n>.png` | 129 x 320 | 4 each, one continuous run |
| Wall top | `wallCap_<material>_<n>.png` | 256 x 128 | 1 to 3 |
| Low wall piece (near edges) | `wallLow_<material>_left_<n>.png`, `wallLow_<material>_right_<n>.png` | 129 x 192 | 4 each |
| Door, window (wall pieces) | `door_<material>_left_<n>.png`, `window_<material>_right_<n>.png` ... | 129 x 320 | 1 each side to start |
| Object | `obj_<sprite>_front_right.png`, `obj_<sprite>_back_right.png` (flat: front only) | width (b + d) * 128 | left views are mirrored in code |
| Character | `char_<name>_<view>_idle.png`, `char_<name>_<view>_walk.png` + `.json` | height 220; walk = 4 frames of 128 x 240 | views `front_right`, `back_right` |
| Effect (torch flame) | `fx_<name>.png` + `.json` | 4 frames of 64 x 64 | 1 to start |
| Inventory icon | `icon_<name>.png` | 64 x 64 | per item sort |

Animation strips come with a JSON next to the PNG: `{"frames": 4, "w": 128, "h": 240, "fps": 8, "loop": true}`.
Feet (or the flame base) stay on the same row and column in every frame (within 3 px).

**Camera rule for pairs:** the front-right and back-right view of the same thing must have the
same silhouette width (within 12 %) and height (within 5 %). The checker measures it and
rejects pairs that differ. Do not draw light, glow or smoke into any picture: light is added by
the game from data.

Materials wanted now. Indoor: stone, wooden planks, (later) rug. Outdoor: grass, dirt road,
cobblestone, ploughed field soil. Suggested additions, not yet decided: water, sand, forest floor.

**Transitions between materials (grass to road and so on) are not drawn.** The client blends
them in code from a soft mask. Draw only the pure materials.

## 4. Method that worked, method that failed

Worked (2026-12-23, local FLUX.2-klein-4B, see the guide):

- Draw **flat, top-down seamless textures** and let code form the diamond, or draw a **flat
  front view** and let code shear it into wall pieces. Geometry then comes out exact and
  every wall has the same height.
- Make the texture tile in both directions, flatten uneven lighting, then cut several
  different crops of one large texture as variants (cheap and consistent).
- Objects: one clean view first, then the back view from the first as a reference image.

Failed:

- Asking a model for an isometric floor or wall directly. Floors were fine, walls came out
  with different heights, angles and whole castles.
- The back view of an object looks more from above than the front view and is larger, so
  fix the camera in the prompt and compare the two before accepting.
- A prompt for "tilled farm soil" gave wooden planks. Say "rounded soil ridges, crumbly
  clods, earth, not wood".

## 5. Quality gate (everything is checked, nothing is trusted)

1. Run `python -I tools/art/check_assets.py <folder> --sheet sheet.png` (Pillow and numpy).
   It checks size, shape, seams against neighbours, stray pixels, light edge halos, object
   and character height against the table, animation strips, front/back pairs, brightness and
   saturation band, and the manifest. The checker has its own 35 tests
   (`python -I tools/art/test_check_assets.py`); do not change either to get files through.
2. Look at `sheet.png` (dark and light background) and compare against the approved
   reference images before handing in.
3. Fix and re-run until it prints `all passed`. A file that the checker rejects is never
   reviewed by a person.
4. Passing is necessary, not sufficient. A person still checks the camera angle, the style
   next to approved pieces and oddities (extra legs, doubled objects, text).

## 6. Known state of the checker

It passes the first set (stone floor, brick wall, one chair, grass, dirt road, field soil).
Two cobblestone variants are rejected at the moment because their seams against neighbours
score 1.27 and 1.33 against a limit of 1.25 (crisp mortar lines ghost where the texture
wraps). Either pick a crop that scores lower or improve the wrap. Do not loosen the limit
to get through. Brightness and saturation bands are calibrated on only these few
materials, and the bands for the newer kinds (low wall, door, window, decal, icon, character)
are deliberately wide until there are approved samples; if a new material is rejected for them alone, say so and ask rather than widen.

## 7. Reference files

Approved reference images and the scripts that made them are in
`C:\Users\matsl\sprite-test` (`flux_out\paint_scene.png`, `assets_out\`, `assets_out2\`),
outside the repository. Ask for a copy if you cannot reach them.

## 8. What not to do

- Do not add logos, text or watermarks. Do not copy named artists or games.
- Do not commit files that failed the checker. Do not edit the checker to make files pass.
- Licence: only output you may use commercially, with the source written in the manifest.
