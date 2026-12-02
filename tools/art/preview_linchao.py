"""Compose approximate M00 game frames of the Linchao square without Unity.

Places the authored Linchao cast (and a borrowed crowd) on the generated
map using the same stage-to-world mapping as WhitewaterCrossingMap.StageToWorld,
then writes the full map and 320x180 camera crops (scaled 3x).

Run: python3 tools/art/preview_linchao.py OUT_DIR
Writes OUT_DIR/linchao_full.png, linchao_frame_stage.png, linchao_frame_stele.png.
"""
from __future__ import annotations

import argparse
import sys
from pathlib import Path

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import linchao_map as lm  # noqa: E402
from preview_s00 import sheet_sprites  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "Assets/Game/Art"


def load_cast() -> dict:
    out = {}
    for rel in ("Characters/return_characters_sheet.png", "Linchao/linchao_story_cast.png",
                "Linchao/linchao_memorial_structures.png", "Harbor/outer_harbor_story_cast.png",
                "Harbor/whitewater_prelude_rescue_helpers.png", "Linchao/m03_lu_jun_camp_cast.png"):
        out.update(sheet_sprites(ART / rel))
    return out


def tinted(im: Image.Image, rgb) -> Image.Image:
    """Recolour a borrowed crowd sprite a little so repeats read as new people."""
    r, g, b, a = im.split()
    base = Image.merge("RGB", (r, g, b))
    layer = Image.new("RGB", im.size, rgb)
    mixed = Image.blend(base, layer, 0.22)
    out = mixed.convert("RGBA")
    out.putalpha(a)
    return out


def actors(cast: dict, walker_x: float) -> list:
    sw = lm.stage_to_world
    m = lm.MARKERS
    lst = []

    def add(name, wx, wy, tint=None, flip=False, sort_y=None):
        if name not in cast:
            return
        im = cast[name]
        if tint:
            im = tinted(im, tint)
        if flip:
            im = im.transpose(Image.FLIP_LEFT_RIGHT)
        lst.append((wx, wy, im, wy if sort_y is None else sort_y))

    # Memorial pieces from the game manifest, standing on the plinth.
    add("memorial_polished_stele", 50.5, 22.55)
    add("memorial_statue", 51.95, 23.7)
    # Authored M00 cast at the logic's stage coordinates.
    px, py = sw(walker_x, 12)
    add("ferry_guide_idle", px, py)
    xx, xy = sw(-45, 62)
    # On the platform top; sorted in front of the stage like an on-stage actor.
    add("xiaodou_costumed_sugar_figure", xx, xy + 0.45, sort_y=21.9)
    ox, oy = sw(210, 12)
    add("memorial_woman_wiping", ox, oy, flip=True)
    add("blue_cuff_veteran", *sw(-275, 12))
    add("blue_cuff_veteran", *sw(-230, 12), flip=True)
    add("han_qiao_present_day", m["han_qiao_house_door"][0] + 0.5, m["han_qiao_house_door"][1] + 0.2)
    add("mining_family_salt_vendor", m["vendor_1"][0] + 0.5, m["vendor_1"][1] + 0.3)
    add("outer_harbor_fisher", m["vendor_2"][0] + 0.6, m["vendor_2"][1] + 0.1)
    add("ayuan", m["vendor_3"][0] + 0.6, m["vendor_3"][1] + 0.1)
    crowd = ["seran_letter_carrier", "harbor_repairer", "whitewater_retreat_cook", "jiang_aunt",
             "outer_harbor_fisher", "ayuan", "qique", "m03_veteran_net_mender",
             "whitewater_young_shield_bearer", "harbor_repairer", "seran_letter_carrier", "jiang_aunt"]
    tints = [None, (200, 120, 80), (90, 120, 200), None, (180, 160, 90), (150, 90, 160),
             None, (90, 160, 120), (200, 90, 90), None, (120, 140, 200), (210, 170, 120)]
    for i, name in enumerate(crowd):
        cx, cy = m[f"crowd_{i + 1}"]
        add(name, cx + 0.5 + ((i * 37) % 5 - 2) * 0.08, cy + 0.3, tints[i], flip=i % 2 == 1)
    return lst


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("out_dir")
    ap.add_argument("--scale", type=int, default=3)
    a = ap.parse_args()
    out = Path(a.out_dir)
    out.mkdir(parents=True, exist_ok=True)
    cast = load_cast()
    ground, bridge = lm.build_grid()
    prop_list = lm.props(ground)
    overlays = lm.overlays_all(ground, bridge, prop_list)

    lm.day_grade(lm.render(ground, bridge, overlays, prop_list, extra=actors(cast, -360))).save(out / "linchao_full.png")
    for tag, walker_x in (("stage", -70), ("stele", 120)):
        frame = lm.day_grade(lm.render(ground, bridge, overlays, prop_list, frame=1,
                                       extra=actors(cast, walker_x)))
        fx, fy = lm.stage_to_world(walker_x, 12)
        fy += 1.0                                  # camera sits a cell above the walker
        vw, vh = 320, 180
        left = int(fx * 16 - vw / 2)
        top = int((lm.H - fy) * 16 - vh / 2)
        crop = frame.crop((left, top, left + vw, top + vh))
        crop.resize((vw * a.scale, vh * a.scale), Image.NEAREST).save(out / f"linchao_frame_{tag}.png")
    print("previews in", out)


if __name__ == "__main__":
    main()
