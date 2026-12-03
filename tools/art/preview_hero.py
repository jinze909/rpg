"""Preview the ferry guide's walk sheet (tools/art/hero_walk.py).

Run: python3 tools/art/preview_hero.py OUT.png
Draws, enlarged 8x: the whole sheet as a labelled contact sheet next to the
original side frames, then each walk cycle as a strip on mid grey and on a
light paving background, plus a 1x row so readability at game scale can be
judged. Reads the generated PNG/JSON; writes only OUT.png.
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
SHEET = ROOT / "Assets/Game/Resources/World/Characters/hero_walk.png"
DATA = ROOT / "Assets/Game/Resources/World/Characters/hero_walk_atlas.json"
SOURCE = ROOT / "Assets/Game/Art/Characters/return_characters_sheet.png"
S = 8
GREY = (118, 118, 118, 255)


def paving(w: int, h: int) -> Image.Image:
    """Light cobble-like setts at 1x, 8 px blocks with darker joints."""
    im = Image.new("RGBA", (w, h), (196, 184, 160, 255))
    px = im.load()
    for y in range(h):
        for x in range(w):
            off = 4 if (y // 6) % 2 else 0
            if y % 6 == 5 or (x + off) % 8 == 7:
                px[x, y] = (164, 150, 128, 255)
            elif (x * 7 + y * 13) % 11 == 0:
                px[x, y] = (208, 198, 176, 255)
    return im


def frames() -> dict:
    sheet = Image.open(SHEET).convert("RGBA")
    meta = json.loads(DATA.read_text(encoding="utf-8"))
    out = {}
    for s in meta["sprites"]:
        top = meta["height"] - s["y"] - s["h"]
        out[s["name"]] = sheet.crop((s["x"], top, s["x"] + s["w"], top + s["h"]))
    return out


def main() -> None:
    out_path = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("hero_preview.png")
    f = frames()
    src = Image.open(SOURCE).convert("RGBA").crop((0, 0, 64, 24))
    sheet = Image.open(SHEET).convert("RGBA")
    dirs = ["down", "up", "side"]
    cols = ["idle", "walk_1", "walk_2", "walk_3", "walk_4"]

    pad = 6
    strip_w = len(cols) * 16 + 4 * pad
    small_w = sheet.width + 64 + 8 + 16 * 6
    canvas_w = max((2 * strip_w + 12) * S, small_w * 3) + 40
    canvas_h = 20 + 78 * S + 3 * 28 * S + 10 + 34 + 26 * 3 + 20
    canvas = Image.new("RGBA", (canvas_w, canvas_h), (40, 42, 48, 255))
    draw = ImageDraw.Draw(canvas)

    # 1) Contact sheet + original side frames, 8x.
    def place(img, x, y, bg=GREY, scale=S):
        tile = Image.new("RGBA", img.size, bg)
        tile.alpha_composite(img)
        canvas.alpha_composite(tile.resize((img.width * scale, img.height * scale), Image.NEAREST), (x, y))

    place(sheet, 20, 20)
    for r in range(3):
        for c in range(5):
            draw.rectangle([20 + c * 16 * S, 20 + r * 24 * S, 20 + (c + 1) * 16 * S - 1,
                            20 + (r + 1) * 24 * S - 1], outline=(70, 70, 70, 255))
    place(src, 20 + (sheet.width + 8) * S, 20)
    draw.text((20 + (sheet.width + 8) * S, 20 + 25 * S), "original ferry_guide idle/walk_1/walk_2/brace",
              fill=(230, 230, 230, 255))

    # 2) Strips per direction on grey and paving, 8x.
    y0 = 20 + 78 * S
    pave = paving(strip_w, 28)
    for i, d in enumerate(dirs):
        y = y0 + i * 28 * S
        for j, bg in enumerate((None, pave)):
            strip = Image.new("RGBA", (strip_w, 28), GREY) if bg is None else bg.copy()
            for c, n in enumerate(cols):
                strip.alpha_composite(f[f"hero_{d}_{n}"], (c * (16 + pad), 2))
            canvas.alpha_composite(strip.resize((strip_w * S, 28 * S), Image.NEAREST),
                                   (20 + j * (strip_w + 12) * S, y))
        draw.text((24, y + 4), d, fill=(255, 255, 255, 255))

    # 3) 1x and 2x readability rows (incl. flipped side = left).
    y = y0 + 3 * 28 * S + 10
    small = paving(16 * 22, 26)
    order = [f"hero_{d}_{n}" for d in dirs for n in cols]
    for k, n in enumerate(order):
        small.alpha_composite(f[n], (k * 18, 1))
    for k, n in enumerate([f"hero_side_{c}" for c in cols]):
        small.alpha_composite(f[n].transpose(Image.FLIP_LEFT_RIGHT), ((15 + k) * 18 + 6, 1))
    canvas.alpha_composite(small, (20, y))
    canvas.alpha_composite(small.resize((small.width * 3, small.height * 3), Image.NEAREST), (20, y + 34))
    out_path.parent.mkdir(parents=True, exist_ok=True)
    canvas.convert("RGB").save(out_path)
    print(f"wrote {out_path}")


if __name__ == "__main__":
    main()
