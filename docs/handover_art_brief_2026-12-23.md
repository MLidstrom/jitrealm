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
  anchor. Heights come from the size table in the guide (a chair is 140 px, a person about
  220 px at double size). The camera is the same for everything.
- Light in the art: even, neutral, from the upper left.

## 3. What to deliver

Into one folder, with a `manifest.json` next to the PNGs. Every file needs an entry with
`source`, `tool`, `licence`, `created` and `seed` or `prompt_file`. The checker refuses files
without it.

| Kind | File name | Count |
|---|---|---|
| Floor tile | `floor_<material>_<n>.png` | 3 variants per material |
| Wall piece | `wall_left_<n>.png`, `wall_right_<n>.png` | 4 each, one continuous run |
| Object | `obj_<name>_<view>.png` | front-right and back-right; the left views are mirrored in code |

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
   height against the table, brightness and saturation band, and the manifest.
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
materials; if a new material is rejected for them alone, say so and ask rather than widen.

## 7. Reference files

Approved reference images and the scripts that made them are in
`C:\Users\matsl\sprite-test` (`flux_out\paint_scene.png`, `assets_out\`, `assets_out2\`),
outside the repository. Ask for a copy if you cannot reach them.

## 8. What not to do

- Do not add logos, text or watermarks. Do not copy named artists or games.
- Do not commit files that failed the checker. Do not edit the checker to make files pass.
- Licence: only output you may use commercially, with the source written in the manifest.
