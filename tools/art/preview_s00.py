"""Compose an approximate S00 game frame without Unity.

Places the authored character sprites on the generated Whitewater map using
the same stage-to-world mapping as WhitewaterCrossingMap.StageToWorld, crops
the 320x180 camera view (focus 1.4 cells below the player) and applies the
night grade. Use it to judge composition and scale before a CI screenshot.

Run: python3 tools/art/preview_s00.py out.png [--player x,y] [--scale 3]
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import whitewater_map as wm  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]


def sheet_sprites(png: Path) -> dict:
    meta = png.with_suffix(".png.meta").read_text(encoding="utf-8")
    img = Image.open(png).convert("RGBA")
    out = {}
    for m in re.finditer(r"name: (\w+)\n\s+rect:\n\s+serializedVersion: 2\n\s+x: (\d+)\n\s+y: (\d+)\n"
                         r"\s+width: (\d+)\n\s+height: (\d+)", meta):
        name, x, y, w, h = m.group(1), *map(int, m.groups()[1:])
        top = img.height - y - h
        out[name] = img.crop((x, top, x + w, top + h))
    return out


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("out")
    ap.add_argument("--player", default="150,10", help="stage walker x,y")
    ap.add_argument("--scale", type=int, default=3)
    a = ap.parse_args()
    data = json.loads(wm.OUT_JSON.read_text(encoding="utf-8"))
    st = data["stage"]

    def to_world(sx, sy):
        return st["originX"] + sx / st["pxPerCell"], st["originY"] + (sy - st["laneY"]) / st["pxPerCell"]

    ground, bridge = wm.build_grid()
    frame = wm.render(ground, bridge, wm.shore_overlays(ground), wm.props(ground))
    chars = {}
    chars.update(sheet_sprites(ROOT / "Assets/Game/Art/Characters/return_characters_sheet.png"))
    chars.update(sheet_sprites(ROOT / "Assets/Game/Art/Harbor/whitewater_rescue_cast.png"))
    chars.update(sheet_sprites(ROOT / "Assets/Game/Art/Harbor/whitewater_prelude_rescue_helpers.png"))
    chars.update(sheet_sprites(ROOT / "Assets/Game/Art/Harbor/return_voyage_boats.png"))
    px, py = (float(v) for v in a.player.split(","))
    actors = [  # (sprite, stage x, stage y) — positions authored in WhitewaterPrelude
        ("ferry_guide_idle", px, 12 + py),
        ("shen_li_bridge_idle", 178 + 58, 18),
        ("han_qiao_in_water", -70, 92),
        ("han_qiao_official_deck", 295, 91),
        ("whitewater_retreat_cook", -72, 12),
    ]
    H = data["height"]
    placed = []
    for name, sx, sy in actors:
        if name not in chars:
            continue
        wx, wy = to_world(sx, sy)
        im = chars[name]
        left = int(round(wx * 16 - im.width / 2))
        top = int(round((H - wy) * 16 - im.height))
        placed.append((wy, im, left, top))
    for _, im, left, top in sorted(placed, key=lambda p: -p[0]):
        frame.alpha_composite(im, (left, top))
    fx, fy = to_world(px, 12 + py)
    fy -= 1.4
    vw, vh = 320, 180
    left = int(fx * 16 - vw / 2)
    top = int((H - fy) * 16 - vh / 2)
    box = (left, top, left + vw, top + vh)
    lights = []
    for (lx, ly) in ((29, 25), (66, 27), (66, 37), (82, 33)):
        lights.append((lx * 16 + 8, (H - ly) * 16 - 10, 100, (1.2, 0.62, 0.25), 1.0))
    for (lx, ly) in ((35, 36), (28, 34), (65, 34), (92, 31)):
        lights.append((lx * 16 + 12, (H - ly) * 16 - 22, 60, (1.0, 0.8, 0.45), 0.8))
    lights.append((fx * 16 + 4, (H - fy - 1.4) * 16 - 10, 55, (1.0, 0.84, 0.56), 0.7))
    graded = wm.night_grade(frame, lights, box).crop(box)
    graded.resize((vw * a.scale, vh * a.scale), Image.NEAREST).save(a.out)
    print("preview", a.out)


if __name__ == "__main__":
    main()
