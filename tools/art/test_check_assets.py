"""Tests for check_assets.py. Run: python -I tools/art/test_check_assets.py (needs Pillow, numpy).

Every kind has a good file that must pass and a set of deliberately wrong files that must fail
for the right reason. A check that cannot fail is not a check.
"""
import json, os, sys, tempfile, unittest
import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import check_assets as C
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "materials"))
import perspective

MANIFEST = dict(source="test", tool="test", licence="test", created="2026-12-23", seed=1)

def _dump(obj, path):
    with open(path, "w", encoding="utf-8") as fh: json.dump(obj, fh)

def shape_img(size, mask, color):
    a = np.zeros((size[1], size[0], 4), np.uint8); a[mask] = (*color, 255)
    return Image.fromarray(a, "RGBA")

def floor(color=(120, 118, 112)):
    return shape_img((256, 128), C.diamond(256, 128), color)

def wall(left=True, h=320, height=256, color=(60, 62, 70), w=129):
    return shape_img((w, h), C.wall_mask(w, h, left, height), color)

def low(left=True, color=(60, 62, 70)): return wall(left, 192, 128, color)

def icon(size=(64, 64), r=26, color=(150, 100, 50), ring=None):
    im = Image.new("RGBA", size, (0, 0, 0, 0)); d = ImageDraw.Draw(im); c = (size[0] / 2, size[1] / 2)
    if ring: d.ellipse((c[0] - r, c[1] - r, c[0] + r, c[1] + r), fill=(*ring, 255)); r -= 3
    d.ellipse((c[0] - r, c[1] - r, c[0] + r, c[1] + r), fill=(*color, 255)); return im

def figure(height=220, width=90, top_bob=0, foot_shift=0, color=(150, 110, 80), canvas=(128, 240)):
    im = Image.new("RGBA", canvas, (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    bottom = canvas[1] - foot_shift; top = bottom - height + top_bob
    d.rectangle(((canvas[0] - width) // 2, top, (canvas[0] + width) // 2, bottom - 1), fill=(*color, 255)); return im

def strip(frames, w, h):
    s = Image.new("RGBA", (w * len(frames), h), (0, 0, 0, 0))
    for i, f in enumerate(frames): s.paste(f, (i * w, 0))
    return s

def flame(w=64, h=64, dx=0):
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0)); ImageDraw.Draw(im).ellipse((20 + dx, 10, 44 + dx, h - 2), fill=(255, 170, 60, 255)); return im

def chair(width=60, height=140, canvas=256):
    return figure(height, width, color=(110, 96, 82), canvas=(canvas, 200))

def rug(canvas=640):
    return shape_img((canvas, 320), C.diamond(canvas, 320), (120, 70, 65))

WALK = dict(frames=4, w=128, h=240, fps=8, loop=True)
FX = dict(frames=4, w=64, h=64, fps=8, loop=True)

def good_set():
    f = {}  # name -> (image, json or None)
    f["floor_stone_0.png"] = (floor(), None)
    f["wallCap_stone_0.png"] = (floor((90, 90, 96)), None)
    for side, left in (("left", True), ("right", False)):
        for k in (0, 1):
            f[f"wall_stone_{side}_{k}.png"] = (wall(left), None)
            f[f"wallLow_stone_{side}_{k}.png"] = (low(left), None)
            # a second material, unlike the first: its pieces are compared among themselves only
            f[f"wall_brick_{side}_{k}.png"] = (wall(left, color=(84, 70, 66)), None)
    f["door_stone_left_0.png"] = (wall(True, color=(85, 72, 62)), None)
    f["window_stone_right_0.png"] = (wall(False, color=(70, 80, 100)), None)
    f["decal_rug_0.png"] = (shape_img((256, 128), C.diamond(256, 128, -0.1), (120, 70, 65)), None)
    f["icon_sword.png"] = (icon(), None)
    f["char_tom_front_right_idle.png"] = (figure(), None)
    f["char_tom_back_right_idle.png"] = (figure(), None)
    f["char_tom_front_right_walk.png"] = (strip([figure(top_bob=b) for b in (0, 4, 0, 4)], 128, 240), WALK)
    f["fx_torch_flame.png"] = (strip([flame(dx=d) for d in (0, 1, 0, -1)], 64, 64), FX)
    f["obj_chair_front_right.png"] = (chair(), None)
    f["obj_chair_back_right.png"] = (chair(), None)
    f["obj_rug_front_right.png"] = (rug(), None)
    return f

def check(files, manifest=True, drop=()):
    """Write files to a temp folder and run the checker. Returns (number of problems, output lines)."""
    with tempfile.TemporaryDirectory() as d:
        man = {}
        for name, (img, js) in files.items():
            if name in drop: continue
            img.save(os.path.join(d, name))
            if js is not None: _dump(js, os.path.join(d, os.path.splitext(name)[0] + ".json"))
            if manifest: man[name] = dict(MANIFEST)
        _dump(man, os.path.join(d, "manifest.json"))
        lines = []
        return C.run(d, None, lines.append), lines

class CheckerTests(unittest.TestCase):
    def fails_with(self, files, name, needle, **kw):
        bad, lines = check(files, **kw)
        text = "\n".join(l for l in lines if name in l or "<->" in l or "->" in l)
        self.assertGreater(bad, 0, f"{name} should have failed:\n" + "\n".join(lines))
        self.assertIn(needle, text, f"expected the failure to name {needle!r}:\n{text}")

    def with_file(self, name, img, js=None):
        f = good_set(); f[name] = (img, js); return f

    def test_good_set_passes(self):
        bad, lines = check(good_set())
        self.assertEqual(bad, 0, "\n".join(lines))

    # --- floor and decal
    def test_floor_wrong_size(self): self.fails_with(self.with_file("floor_stone_0.png", floor().resize((200, 100))), "floor_stone_0", "size=")
    def test_floor_not_a_diamond(self): self.fails_with(self.with_file("floor_stone_0.png", Image.new("RGBA", (256, 128), (120, 118, 112, 255))), "floor_stone_0", "outside_diamond")
    def test_floor_too_bright(self): self.fails_with(self.with_file("floor_stone_0.png", floor((240, 240, 240))), "floor_stone_0", "brightness")
    def test_decal_square(self): self.fails_with(self.with_file("decal_rug_0.png", Image.new("RGBA", (256, 128), (130, 40, 40, 255))), "decal_rug_0", "outside_diamond")
    def test_decal_wrong_size(self): self.fails_with(self.with_file("decal_rug_0.png", shape_img((200, 100), C.diamond(200, 100), (120, 70, 65))), "decal_rug_0", "size=")

    # --- walls, low walls, doors, windows
    def test_wall_wrong_size(self): self.fails_with(self.with_file("wall_stone_left_0.png", wall(True).resize((128, 320))), "wall_stone_left_0", "size=")
    def test_wall_wrong_slope(self): self.fails_with(self.with_file("wall_stone_left_0.png", wall(False)), "wall_stone_left_0", "outside_shape")  # a right piece named left
    def test_wall_side_missing(self): self.fails_with(self.with_file("wall_stone_front_0.png", wall(True)), "wall_stone_front_0", "side_in_name")
    def test_wall_seam_between_pieces(self): self.fails_with(self.with_file("wall_stone_left_1.png", wall(True, color=(110, 112, 120))), "wall_stone_left_0", "seam=")
    def test_wall_too_short_for_shape(self): self.fails_with(self.with_file("wall_stone_left_0.png", wall(True, height=200)), "wall_stone_left_0", "fills_shape")
    def test_wall_low_wrong_height(self): self.fails_with(self.with_file("wallLow_stone_left_0.png", wall(True, 192, 100)), "wallLow_stone_left_0", "fills_shape")
    def test_wall_low_given_full_size(self): self.fails_with(self.with_file("wallLow_stone_left_0.png", wall(True)), "wallLow_stone_left_0", "size=")
    def test_door_wrong_size(self): self.fails_with(self.with_file("door_stone_left_0.png", low(True)), "door_stone_left_0", "size=")
    def test_window_outside_shape(self): self.fails_with(self.with_file("window_stone_right_0.png", wall(True, color=(70, 80, 100))), "window_stone_right_0", "outside_shape")

    # --- icons
    def test_icon_wrong_size(self): self.fails_with(self.with_file("icon_sword.png", icon((48, 48), 20)), "icon_sword", "size=")
    def test_icon_too_small_in_frame(self): self.fails_with(self.with_file("icon_sword.png", icon(r=12)), "icon_sword", "icon_fills_frame")
    def test_icon_light_halo(self): self.fails_with(self.with_file("icon_sword.png", icon(ring=(250, 250, 250))), "icon_sword", "no_light_halo")
    def test_icon_too_bright(self): self.fails_with(self.with_file("icon_sword.png", icon(color=(190, 170, 150))), "icon_sword", "brightness")
    def test_icon_too_colourful(self): self.fails_with(self.with_file("icon_sword.png", icon(color=(200, 90, 20))), "icon_sword", "saturation")
    def test_icon_empty(self): self.fails_with(self.with_file("icon_sword.png", Image.new("RGBA", (64, 64), (0, 0, 0, 0))), "icon_sword", "not_empty")

    # --- characters
    def test_char_too_short(self): self.fails_with(self.with_file("char_tom_front_right_idle.png", figure(height=180)), "char_tom_front_right_idle", "height_vs_table")
    def test_char_speck(self):
        im = figure(); ImageDraw.Draw(im).rectangle((2, 2, 6, 6), fill=(20, 20, 20, 255))
        self.fails_with(self.with_file("char_tom_front_right_idle.png", im), "char_tom_front_right_idle", "one_piece")
    def test_char_walk_without_json(self): self.fails_with(self.with_file("char_tom_front_right_walk.png", strip([figure()] * 4, 128, 240), None), "char_tom_front_right_walk", "strip=json missing")
    def test_char_walk_feet_jump(self): self.fails_with(self.with_file("char_tom_front_right_walk.png", strip([figure(foot_shift=s) for s in (0, 9, 0, 9)], 128, 240), WALK), "char_tom_front_right_walk", "anchor_y_moves")
    def test_char_walk_grows(self): self.fails_with(self.with_file("char_tom_front_right_walk.png", strip([figure(top_bob=b) for b in (0, 20, 0, 20)], 128, 240), WALK), "char_tom_front_right_walk", "height_varies")
    def test_char_walk_empty_frame(self):
        fr = [figure(), figure(), Image.new("RGBA", (128, 240), (0, 0, 0, 0)), figure()]
        self.fails_with(self.with_file("char_tom_front_right_walk.png", strip(fr, 128, 240), WALK), "char_tom_front_right_walk", "frames_not_empty")
    def test_char_walk_json_does_not_match_image(self): self.fails_with(self.with_file("char_tom_front_right_walk.png", strip([figure()] * 4, 128, 240), dict(WALK, frames=5)), "char_tom_front_right_walk", "strip=")

    # --- effects (strips)
    def test_fx_without_json(self): self.fails_with(self.with_file("fx_torch_flame.png", strip([flame()] * 4, 64, 64), None), "fx_torch_flame", "json missing")
    def test_fx_one_frame(self): self.fails_with(self.with_file("fx_torch_flame.png", strip([flame()], 64, 64), dict(FX, frames=1)), "fx_torch_flame", "strip=")
    def test_fx_fps_zero(self): self.fails_with(self.with_file("fx_torch_flame.png", strip([flame()] * 4, 64, 64), dict(FX, fps=0)), "fx_torch_flame", "strip=")
    def test_fx_missing_field(self):
        js = dict(FX); del js["loop"]
        self.fails_with(self.with_file("fx_torch_flame.png", strip([flame()] * 4, 64, 64), js), "fx_torch_flame", "json fields: loop")
    def test_fx_base_moves(self): self.fails_with(self.with_file("fx_torch_flame.png", strip([flame(dx=d) for d in (0, 10, 0, 10)], 64, 64), FX), "fx_torch_flame", "anchor_x_moves")

    # --- objects, pairs, manifest
    def test_chair_front_and_back_differ(self): self.fails_with(self.with_file("obj_chair_back_right.png", chair(width=44)), "obj_chair_front_right", "width_diff")
    def test_object_height_is_free(self):
        f = good_set()
        for view in ("front_right", "back_right"): f[f"obj_chair_{view}.png"] = (chair(height=90), None)
        bad, lines = check(f)
        self.assertEqual(bad, 0, "\n".join(lines))
    def test_object_wrong_width(self): self.fails_with(self.with_file("obj_chair_front_right.png", chair(canvas=200)), "obj_chair_front_right", "width_vs_size")
    def test_object_width_follows_size(self): self.fails_with(self.with_file("obj_rug_front_right.png", rug(256)), "obj_rug_front_right", "width_vs_size")
    def test_object_too_colourful(self):
        f = good_set()
        for view in ("front_right", "back_right"): f[f"obj_chair_{view}.png"] = (figure(140, 60, color=(150, 60, 25), canvas=(256, 200)), None)
        self.fails_with(f, "obj_chair_front_right", "saturation")
    def test_the_pictures_of_the_game_keep_the_bands(self):
        assets = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "web", "static", "assets")
        def listed(name, key):
            with open(os.path.join(assets, "materials", name), encoding="utf-8") as fh: return json.load(fh)[key]
        def pixels(*path): return np.asarray(Image.open(os.path.join(assets, *path)).convert("RGBA"))
        found = []
        for name, thing in listed("objects.json", "objects").items():
            sheet = pixels("materials", *thing["image"].split("/"))
            for part in ("frame", "back"):
                if part in thing:
                    b = thing[part]
                    found.append((name, {"rug": "decal", "door": "door", "window": "window"}.get(name, "obj"), sheet[b["y"]:b["y"] + b["h"], b["x"]:b["x"] + b["w"]]))
        for name, m in listed("materials.json", "materials").items():
            if m["kind"] in ("floor", "wall"): found.append((name, m["kind"], pixels("materials", m["atlas"] + ".png")))
        for f in sorted(os.listdir(os.path.join(assets, "icons"))): found.append((f, "icon", pixels("icons", f)))
        for f in sorted(os.listdir(os.path.join(assets, "figures"))):
            if f.startswith("char_") and f.endswith(".png"): found.append((f, "char", pixels("figures", f)))
        self.assertGreater(len(found), 60)
        for name, kind, a in found:
            lum, sat = C.lum_sat(a); lo, hi = C.SPEC[kind]["lum"]
            self.assertTrue(lo <= lum <= hi and sat <= C.SPEC[kind]["sat"], f"{name} as {kind}: {lum:.0f} {sat:.2f}")
    def test_the_furniture_has_the_perspective_of_the_rooms(self):
        folder = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "web", "static", "assets", "materials")
        with open(os.path.join(folder, "objects.json"), encoding="utf-8") as fh: things = json.load(fh)["objects"]
        for name in ("table", "chair", "bookshelf", "chest", "fireplace", "wardrobe", "bar", "bed", "bench", "anvil", "signpost", "lantern_post"):
            sheet = Image.open(os.path.join(folder, *things[name]["image"].split("/"))).convert("RGBA")
            for part in ("frame", "back"):
                if part not in things[name] or (name, part) == ("signpost", "back"): continue   # its edges are too faint to measure
                b = things[name][part]
                for slope in perspective.slopes(sheet.crop((b["x"], b["y"], b["x"] + b["w"], b["y"] + b["h"]))):
                    self.assertAlmostEqual(slope, perspective.SLOPE, delta=0.03, msg=f"{name} {part}")
    def test_a_box_in_true_isometric_view_is_found_and_set_right(self):
        im = Image.new("RGBA", (200, 220)); d = ImageDraw.Draw(im); w, s = 90, 0.577 * 90
        d.polygon([(100, 10), (100 + w, 10 + s), (100, 10 + 2 * s), (100 - w, 10 + s)], fill=(150, 110, 70, 255))
        d.polygon([(100 - w, 10 + s), (100, 10 + 2 * s), (100, 80 + 2 * s), (100 - w, 80 + s)], fill=(60, 40, 25, 255))
        d.polygon([(100 + w, 10 + s), (100, 10 + 2 * s), (100, 80 + 2 * s), (100 + w, 80 + s)], fill=(100, 70, 45, 255))
        for slope in perspective.slopes(im): self.assertGreater(slope, perspective.SLOPE + 0.03)
        for slope in perspective.slopes(perspective.level(im)[0]): self.assertAlmostEqual(slope, perspective.SLOPE, delta=0.03)
    def test_object_not_in_tiles(self): self.fails_with(self.with_file("obj_sofa_front_right.png", chair()), "obj_sofa_front_right", "in_tiles_json")
    def test_object_without_view(self): self.fails_with(self.with_file("obj_chair.png", chair()), "obj_chair.png", "view_in_name")
    def test_wall_without_material(self): self.fails_with(self.with_file("wall_left_0.png", wall(True)), "wall_left_0", "material_and_side_in_name")
    def test_cap_not_a_diamond(self): self.fails_with(self.with_file("wallCap_stone_0.png", Image.new("RGBA", (256, 128), (90, 90, 96, 255))), "wallCap_stone_0", "outside_diamond")
    def test_unknown_kind(self): self.fails_with(self.with_file("banana_0.png", floor()), "banana_0", "known_kind")
    def test_no_manifest_entries(self):
        bad, lines = check(good_set(), manifest=False)
        self.assertGreater(bad, 0); self.assertIn("manifest=", "\n".join(lines))

if __name__ == "__main__":
    unittest.main()
