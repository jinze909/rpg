"""Generate the ferry guide's four-direction walk sheet.

Run:  python3 tools/art/hero_walk.py
Reads  Assets/Game/Art/Characters/return_characters_sheet.png (palette and
       the authored side-facing body of ferry_guide_idle).
Writes Assets/Game/Resources/World/Characters/hero_walk.png + hero_walk_atlas.json.

Layout: an 80x72 sheet of 16x24 cells. Rows (top to bottom) face down
(toward the camera), up (away) and side (right; the runtime mirrors it with
flipX for left). Columns are idle, then a four-frame walk: contact, passing,
contact, passing. Passing frames lift the body 1 px; the legs, the cloak
hem and the lantern alternate between the two contacts.

Every frame is assembled from layers drawn in the ferry guide's own palette
(far leg, body, near leg, lantern; seen from behind only the lamp's outer
edge shows past the cloak), then given the original's 1 px dark outline wherever a
coloured pixel meets transparency. The JSON uses the world-atlas format read
by RpgStageAtlas: Unity bottom-up rects, 16 PPU, and the original
character's pivot (0.5, 0.125), the line under the boots.
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "Assets/Game/Art/Characters/return_characters_sheet.png"
OUT = ROOT / "Assets/Game/Resources/World/Characters"
CELL_W, CELL_H = 16, 24
PPU = 16
PIVOT = (0.5, 0.125)  # same as ferry_guide_* in return_characters_sheet.png.meta

# The ferry guide's palette, keyed as single letters for the templates below.
# Every colour is checked against the source sheet so the two cannot drift.
PALETTE_HEX = {
    "A": "242630",  # outline
    "B": "45576b",  # cloak
    "C": "71848b",  # cloak highlight
    "D": "303747",  # hood shadow / far boot
    "E": "816458",  # skin shade
    "F": "a17d65",  # skin
    "G": "bf9b7d",  # skin light
    "H": "586d7c",  # cloak light
    "I": "58433b",  # strap / lantern base
    "J": "898777",  # buckle
    "K": "343e50",  # cloak shade
    "L": "aa8156",  # lantern frame / strap light
    "M": "ce9a61",  # lantern glow
    "N": "ead8aa",  # lantern flame
    "O": "7b6653",  # boot
    "P": "576573",  # near leg
    "Q": "404a57",  # far leg
    "R": "788690",  # cloak sheen
}
OUTLINE = "A"


def rgb(hex6: str) -> tuple:
    return tuple(int(hex6[i:i + 2], 16) for i in (0, 2, 4))


PALETTE = {k: rgb(v) for k, v in PALETTE_HEX.items()}
LETTER = {v: k for k, v in PALETTE.items()}

# ---------------------------------------------------------------- templates
# Rows are 16 characters; '.' is transparent. Body templates span rows 0-18
# (the cloak hem ends on row 18); legs are drawn behind them on rows 17-21.

FRONT_BODY = """
................
................
......AAAA......
....AACCCBAA....
...ACCCBBBBBA...
...ACBDDDDBKA...
..ACBDEEEEDBKA..
..ACBDAFFADBKA..
..ABBDEGGEDKKA..
...ABBDEEDKKA...
..AHBBAAAABBKA..
..AHIBBBBBBBKA..
..AHBIBBBBBBKA..
..AHBBJBBBBKKA..
..AHBBBILBBKKA..
..ARHBBBBIOOKA..
..AHBBBBBIIIKA..
..AHBHBBBBBKKA..
..AHBHBBKBBKKA..
"""

BACK_BODY = """
................
................
......AAAA......
....AACCCBAA....
...ACCCHKBBBA...
...ACCBHKBBKA...
..ACCBBHKBBBKA..
..ACBBBHKBBKKA..
..ACBBBBKBBKKA..
...ABBBBKBKKA...
..AHBKKKKKKBKA..
..AHBBBBBBBIKA..
..AHBBBBBBIBKA..
..AHBBBBKIBBKA..
..AHBBBBIBBKKA..
..AHIOOIKBBKKA..
..AHIIIBKBBKKA..
..AHBHBBKBBKKA..
..AHBHBBKBBKKA..
"""

# Hem variants (rows 17-18) that swing the cloak with the stride.
FRONT_HEM = {
    "still": ["..AHBHBBBBBKKA..", "..AHBHBBKBBKKA.."],
    "left": ["..AHBHBBBBBKKA..", ".AHBHBBKBBKKA..."],
    "right": ["..AHBHBBBBBKKA..", "...AHBHBBKBBKKA."],
}
BACK_HEM = {
    "still": ["..AHBHBBKBBKKA..", "..AHBHBBKBBKKA.."],
    "left": ["..AHBHBBKBBKKA..", ".AHBHBBKBBKKA..."],
    "right": ["..AHBHBBKBBKKA..", "...AHBHBBKBBKKA."],
}

LANTERN = [  # handle wire, then the lit lamp; outlined like the original's
    ".A.",
    ".A.",
    "LLL",
    "MNL",
    "MML",
    "III",
]


# Seen from behind only the lamp's outer two columns show past the cloak.
LANTERN_BACK = ["..", "..", "LL", "NL", "ML", "II"]


def parse(block: str) -> list:
    rows = [r for r in block.strip("\n").split("\n")]
    for r in rows:
        assert len(r) == CELL_W, (len(r), r)
    return rows


def blank() -> np.ndarray:
    return np.full((CELL_H, CELL_W), ".", dtype="<U1")


def paste(dst: np.ndarray, rows, ox: int = 0, oy: int = 0, under: bool = False) -> None:
    """Copy coloured template pixels. `under` only fills empty or outline
    pixels, so a part tucked behind the body still shows past its edge."""
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            if ch == ".":
                continue
            X, Y = x + ox, y + oy
            if 0 <= X < CELL_W and 0 <= Y < CELL_H:
                if under and dst[Y, X] not in (".", OUTLINE):
                    continue
                dst[Y, X] = ch


def outline(grid: np.ndarray) -> None:
    """1 px outline (4-neighbour, like the original) around coloured pixels."""
    add = []
    for y in range(CELL_H):
        for x in range(CELL_W):
            if grid[y, x] != ".":
                continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if 0 <= nx < CELL_W and 0 <= ny < CELL_H and grid[ny, nx] not in (".", OUTLINE):
                    add.append((x, y))
                    break
    for x, y in add:
        grid[y, x] = OUTLINE


def prune(grid: np.ndarray) -> None:
    """Drop outline pixels that no longer touch anything coloured (strays)."""
    drop = []
    for y in range(CELL_H):
        for x in range(CELL_W):
            if grid[y, x] != OUTLINE:
                continue
            touch = False
            for dx in (-1, 0, 1):
                for dy in (-1, 0, 1):
                    nx, ny = x + dx, y + dy
                    if (dx or dy) and 0 <= nx < CELL_W and 0 <= ny < CELL_H and \
                            grid[ny, nx] not in (".", OUTLINE):
                        touch = True
            if not touch:
                drop.append((x, y))
    for x, y in drop:
        grid[y, x] = "."


def legs(spec) -> list:
    """Leg strokes: (x0, x1, top, shoe_row, trouser, boot) -> paste rows."""
    g = blank()
    for x0, x1, top, shoe, trouser, boot in spec:
        for y in range(top, shoe):
            for x in range(x0, x1 + 1):
                g[y, x] = trouser
        for x in range(x0, x1 + 1):
            g[shoe, x] = boot
    return ["".join(r) for r in g]


# ---------------------------------------------------------------- source art

def load_source() -> np.ndarray:
    img = np.array(Image.open(SOURCE).convert("RGBA"))
    # ferry_guide_idle: Unity rect x0 y72 16x24 on a 96 px tall sheet -> top rows 0-23.
    cell = img[0:CELL_H, 0:CELL_W]
    seen = {tuple(p[:3]) for row in img[0:CELL_H, 0:64] for p in row if p[3] > 0}
    missing = [k for k, v in PALETTE.items() if v not in seen]
    if missing:
        sys.exit(f"palette colours {missing} not found in ferry_guide frames of {SOURCE}")
    grid = blank()
    for y in range(CELL_H):
        for x in range(CELL_W):
            p = cell[y, x]
            if p[3] > 0:
                grid[y, x] = LETTER[tuple(p[:3])]
    return grid


def side_body(src: np.ndarray) -> list:
    """The authored side body without lantern and boots (cols 0-10, rows 0-18)."""
    g = blank()
    g[0:19, 0:11] = src[0:19, 0:11]
    # The lantern used to sit against the cloak edge; close it with cloak.
    for y in range(14, 19):
        if g[y, 10] == OUTLINE:
            g[y, 10] = "K"
    return ["".join(r) for r in g]


SIDE_HEM = {
    # rows 17-18, cols 0-11 only; the rest of the row is left as the body.
    "still": None,
    "back": [".AKBHBKKKKK", ".ABHKAAKKKK"],
    "fwd": ["..AKBHBKKKKK", "...ABHKAKKKK"],
}


# ---------------------------------------------------------------- frames

def compose(layers) -> np.ndarray:
    g = blank()
    for layer in layers:
        paste(g, *layer)
    outline(g)
    prune(g)
    return g


def front_frames():
    body = parse(FRONT_BODY)
    lamp = LANTERN
    # Legs at cols 5-6 (screen left, the guide's right) and 9-10.
    # Contacts put the leading boot a row lower (nearer the camera) and tuck
    # the trailing boot under the hem; passing frames stand on one leg.
    R, L = (5, 6), (9, 10)
    poses = [
        # name, bob, hem, lantern dx/dy, legs
        ("idle", 0, "still", (0, 0), [(*R, 19, 20, "Q", "O"), (*L, 19, 20, "Q", "O")]),
        ("walk_1", 0, "right", (0, 1), [(*R, 19, 21, "P", "O"), (*L, 19, 19, "Q", "D")]),
        ("walk_2", -1, "still", (0, 0), [(*R, 18, 20, "Q", "O"), (*L, 18, 18, "Q", "D")]),
        ("walk_3", 0, "left", (0, -1), [(*R, 19, 19, "Q", "D"), (*L, 19, 21, "P", "O")]),
        ("walk_4", -1, "still", (0, 0), [(*R, 18, 18, "Q", "D"), (*L, 18, 20, "Q", "O")]),
    ]
    out = []
    for name, bob, hem, (ldx, ldy), spec in poses:
        b = list(body)
        b[17:19] = FRONT_HEM[hem]
        hand = [".." + "F" + "." * 13]  # the lantern hand at the cloak edge
        layers = [(legs(spec), 0, 0), (b, 0, bob), (hand, 0, 13 + bob),
                  (lamp, 1 + ldx, 13 + bob + ldy)]
        out.append((f"hero_down_{name}", compose(layers)))
    return out


def back_frames():
    body = parse(BACK_BODY)
    R, L = (9, 10), (5, 6)  # seen from behind the guide's right is screen right
    poses = [
        ("idle", 0, "still", (0, 0), [(*R, 19, 20, "Q", "O"), (*L, 19, 20, "Q", "O")]),
        ("walk_1", 0, "left", (0, -1), [(*R, 19, 20, "P", "O"), (*L, 19, 19, "Q", "D")]),
        ("walk_2", -1, "still", (0, 0), [(*R, 18, 20, "Q", "O"), (*L, 18, 18, "Q", "D")]),
        ("walk_3", 0, "right", (0, 1), [(*R, 19, 19, "Q", "D"), (*L, 19, 20, "P", "O")]),
        ("walk_4", -1, "still", (0, 0), [(*R, 18, 18, "Q", "D"), (*L, 18, 20, "Q", "O")]),
    ]
    out = []
    for name, bob, hem, (ldx, ldy), spec in poses:
        b = list(body)
        b[17:19] = BACK_HEM[hem]
        # The lamp hangs in the right hand, mostly hidden behind the cloak;
        # its visible edge sits over the cloak outline so the hem cannot hide it.
        layers = [(legs(spec), 0, 0), (b, 0, bob), (LANTERN_BACK, 13 + ldx, 13 + bob + ldy)]
        out.append((f"hero_up_{name}", compose(layers)))
    return out


def side_frames(src):
    body = side_body(src)
    # Facing right. Near leg (the guide's right) P/O, far leg Q/D.
    poses = [
        # name, bob, hem, lantern dx, far leg strokes, near leg strokes
        ("idle", 0, "still", 0, [(5, 6, 19, 20, "Q", "D")], [(8, 10, 19, 20, "P", "O")]),
        ("walk_1", 0, "back", 1, [(3, 4, 19, 20, "Q", "D")], [(9, 11, 20, 20, "P", "O"), (8, 9, 19, 19, "P", "P")]),
        ("walk_2", -1, "still", 0, [(4, 5, 18, 19, "Q", "D")], [(7, 9, 18, 20, "P", "O")]),
        ("walk_3", 0, "back", -1, [(9, 11, 20, 20, "Q", "D"), (8, 9, 19, 19, "Q", "Q")], [(3, 5, 19, 20, "P", "O")]),
        ("walk_4", -1, "still", 0, [(6, 8, 18, 20, "Q", "D")], [(4, 6, 18, 19, "P", "O")]),
    ]
    out = []
    for name, bob, hem, ldx, far, near in poses:
        b = [list(r) for r in body]
        if SIDE_HEM[hem]:
            for i, row in enumerate(SIDE_HEM[hem]):
                b[17 + i][0:12] = list(row.ljust(12, "."))[0:12]
        b = ["".join(r) for r in b]
        # Original lantern: lamp cols 11-13, rows 15-18, wire from row 13.
        layers = [(legs(far), 0, 0), (b, 0, bob), (legs(near), 0, 0),
                  (LANTERN, 11 + ldx, 13 + bob)]
        out.append((f"hero_side_{name}", compose(layers)))
    return out


# ---------------------------------------------------------------- output

def render(rows_of_frames) -> tuple:
    cols = max(len(r) for r in rows_of_frames)
    w, h = cols * CELL_W, len(rows_of_frames) * CELL_H
    img = np.zeros((h, w, 4), dtype=np.uint8)
    meta = {"pixelsPerUnit": PPU, "width": w, "height": h, "sprites": []}
    for r, frames in enumerate(rows_of_frames):
        for c, (name, grid) in enumerate(frames):
            ox, oy = c * CELL_W, r * CELL_H
            for y in range(CELL_H):
                for x in range(CELL_W):
                    ch = grid[y, x]
                    if ch != ".":
                        img[oy + y, ox + x] = (*PALETTE[ch], 255)
            group = name if name.endswith("_idle") else name.rsplit("_", 1)[0]
            meta["sprites"].append({
                "name": name, "group": group,
                "x": ox, "y": h - (oy + CELL_H), "w": CELL_W, "h": CELL_H,
                "pivotX": PIVOT[0], "pivotY": PIVOT[1],
            })
    return Image.fromarray(img, "RGBA"), meta


def build():
    src = load_source()
    return [front_frames(), back_frames(), side_frames(src)]


def main() -> None:
    img, meta = render(build())
    OUT.mkdir(parents=True, exist_ok=True)
    img.save(OUT / "hero_walk.png", optimize=True)
    (OUT / "hero_walk_atlas.json").write_text(json.dumps(meta, ensure_ascii=False, indent=1) + "\n",
                                        encoding="utf-8")
    print(f"wrote {OUT / 'hero_walk.png'} ({img.width}x{img.height}, {len(meta['sprites'])} sprites)")


if __name__ == "__main__":
    main()
