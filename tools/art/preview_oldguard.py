"""Preview the M03 old-guard camp at dusk without Unity.

Renders the generated map with the authored M03 cast standing on their
markers, grades it toward the runtime's dusk global light, adds the warm
pools the braziers' point lights would throw, and writes:
  OUT_DIR/oldguard_full.png   the whole map, 1 px = 1 px
  OUT_DIR/oldguard_view.png   a 320x180 camera crop on the muster ground, 4x

Run: python3 tools/art/preview_oldguard.py OUT_DIR
The grade is an approximation for judging mood, not the URP 2D result.
"""
from __future__ import annotations

import argparse
import sys
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import oldguard_map as om  # noqa: E402
from preview_s00 import sheet_sprites  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "Assets/Game/Art"

# Suggested runtime light for this world (GlobalLightColor / intensity).
DUSK_LIGHT = np.array([1.0, 0.86, 0.80], dtype=np.float32)
DUSK_INTENSITY = 0.9
FIRE = np.array([1.0, 0.6, 0.28], dtype=np.float32)


def load_cast() -> dict:
    out = {}
    for rel in ("Linchao/m03_lu_jun_camp_cast.png", "Linchao/linchao_story_cast.png",
                "Characters/return_characters_sheet.png", "Harbor/outer_harbor_story_cast.png"):
        path = ART / rel
        if path.exists():
            out.update(sheet_sprites(path))
    return out


def tinted(im: Image.Image, rgb, k=0.2) -> Image.Image:
    r, g, b, a = im.split()
    mixed = Image.blend(Image.merge("RGB", (r, g, b)), Image.new("RGB", im.size, rgb), k)
    out = mixed.convert("RGBA")
    out.putalpha(a)
    return out


def actors(cast: dict) -> list:
    m = om.MARKERS
    lst = []

    def add(name, cell, tint=None, flip=False, dx=0.0, dy=0.15):
        if name not in cast:
            return
        im = cast[name]
        if tint:
            im = tinted(im, tint)
        if flip:
            im = im.transpose(Image.FLIP_LEFT_RIGHT)
        lst.append((cell[0] + 0.5 + dx, cell[1] + dy, im))

    add("m03_lu_jun_roll_call", m["lu_jun"])
    add("m03_veteran_net_mender", m["crippled_veteran"], tint=(120, 100, 90))
    add("m03_veteran_tidal_guide", m["carpenter"], tint=(170, 130, 80), flip=True)
    add("m03_veteran_forward_lookout", m["informant"], tint=(90, 90, 120), flip=True)
    add("ferry_guide_idle", m["player_start"])
    rank = ["blue_cuff_veteran", "m03_veteran_net_mender", "m03_veteran_forward_lookout",
            "m03_veteran_tidal_guide", "m03_veteran_standard_bearer", "blue_cuff_veteran"]
    tints = [None, (200, 120, 80), (90, 120, 200), None, (180, 160, 90), (150, 90, 160),
             (90, 160, 120), (210, 170, 120)]
    for i in range(24):
        cell = m[f"veteran_{i + 1}"]
        jitter = ((i * 37) % 5 - 2) * 0.06
        add(rank[(i * 7) % len(rank)], cell, tints[(i * 5) % len(tints)], flip=(i % 3 == 1), dx=jitter)
    return lst


def dusk_grade(img: Image.Image, prop_list) -> Image.Image:
    a = np.asarray(img.convert("RGB")).astype(np.float32) / 255.0
    h, w, _ = a.shape
    lum = a.mean(axis=2, keepdims=True)
    # global light: warm, a little dim; shadows pulled toward blue
    out = a * DUSK_LIGHT * DUSK_INTENSITY
    out += (1 - np.clip(lum * 2.2, 0, 1)) * np.array([0.0, 0.01, 0.045], dtype=np.float32)
    # the sun is low in the west: a faint warm wash on the west of the map
    xs = np.linspace(1.0, 0.0, w, dtype=np.float32)[None, :, None]
    out *= 1.0 + 0.08 * xs * np.array([1.0, 0.5, -0.4], dtype=np.float32)
    # fire light (the runtime's brazier point light: radius 6.5 cells)
    glow = np.zeros((h, w, 1), dtype=np.float32)
    yy, xx = np.mgrid[0:h, 0:w]
    for (x, y, t) in prop_list:
        # (offset x, offset y, radius in cells, strength): the runtime's
        # brazier and lantern_post lights; cookfire is unlit at runtime
        # (baked glow only), shown faint here for reference.
        spec = {"brazier": (0.0, 0.9, 6.5, 0.55), "lantern_post": (0.2, 1.55, 3.6, 0.35),
                "cookfire": (0.0, 0.5, 3.0, 0.2)}.get(t)
        if spec is None:
            continue
        ox, oy, rad, k = spec
        cx = (x + 0.5 + ox) * 16
        cy = (om.H - y - oy) * 16
        d = np.sqrt((xx - cx) ** 2 + ((yy - cy) * 1.15) ** 2) / (rad * 16)
        glow[:, :, 0] += np.clip(1 - d, 0, 1) ** 1.8 * k
    out = out + a * glow * FIRE * 1.1 + glow * FIRE * 0.06
    return Image.fromarray((np.clip(out, 0, 1) * 255).astype("uint8"), "RGB")


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("out_dir")
    ap.add_argument("--scale", type=int, default=4)
    a = ap.parse_args()
    out = Path(a.out_dir)
    out.mkdir(parents=True, exist_ok=True)
    g, prop_list, overlays, _ = om.build_all()
    cast = load_cast()
    frame = om.render(g, overlays, prop_list, frame=1, extra=actors(cast))
    graded = dusk_grade(frame, prop_list)
    graded.save(out / "oldguard_full.png")
    # camera on the muster ground: Lu Jun's table at the top, the ranks below
    fx, fy = om.STAGE["originX"] + 0.5, om.STAGE["originY"] + 2.5
    vw, vh = 320, 180
    left = int(fx * 16 - vw / 2)
    top = int((om.H - fy) * 16 - vh / 2)
    crop = graded.crop((left, top, left + vw, top + vh))
    crop.resize((vw * a.scale, vh * a.scale), Image.NEAREST).save(out / "oldguard_view.png")
    print("previews in", out)


if __name__ == "__main__":
    main()
