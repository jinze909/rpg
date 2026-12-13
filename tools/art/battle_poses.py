"""Generate the S00 bridge spearman's hurt frame.

Run:  python3 tools/art/battle_poses.py
Reads  Assets/Game/Art/Characters/return_characters_sheet.png (bridge_guard_idle).
Writes Assets/Game/Art/Characters/battle_poses.png + battle_poses_atlas.json,
       then the sheet's sprite .meta through unity_sprite_meta.py.

M4: the hero's bridge-fight frames already exist (s00_player_* in
whitewater_bridge_battle_actions.png); the spearmen had idle, advance and
thrust but nothing for taking a blow, so a hit only tinted them.
bridge_guard_hurt reels the spearman back: head and spear tip two pixels,
shoulders one, the legs planted. Colours are the source's; any coloured
pixel left touching transparency gets the source's 1 px dark outline.
Pivot (0.5, 0.125) matches the source.
"""
from __future__ import annotations

import json
import subprocess
import sys
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
GUARD_SOURCE = ROOT / "Assets/Game/Art/Characters/return_characters_sheet.png"
OUT_PNG = ROOT / "Assets/Game/Art/Characters/battle_poses.png"
OUT_JSON = ROOT / "Assets/Game/Art/Characters/battle_poses_atlas.json"
CELL_W, CELL_H = 16, 24
PPU = 16
PIVOT = (0.5, 0.125)
OUTLINE = (0x24, 0x26, 0x30)


def cell(path: Path, unity_x: int, unity_y: int) -> np.ndarray:
    img = np.array(Image.open(path).convert("RGBA"))
    top = img.shape[0] - unity_y - CELL_H
    return img[top:top + CELL_H, unity_x:unity_x + CELL_W].copy()


def shift_rows(frame: np.ndarray, rows: range, dx: int) -> None:
    for y in rows:
        frame[y] = np.roll(frame[y], dx, axis=0)
        if dx > 0:
            frame[y, :dx] = 0
        elif dx < 0:
            frame[y, dx:] = 0


def put(frame: np.ndarray, pixels, colour) -> None:
    for x, y in pixels:
        frame[y, x] = (*colour, 255)


def outline(frame: np.ndarray) -> None:
    alpha = frame[:, :, 3] > 0
    add = []
    for y in range(CELL_H):
        for x in range(CELL_W):
            if alpha[y, x]:
                continue
            for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                ny, nx = y + dy, x + dx
                if 0 <= ny < CELL_H and 0 <= nx < CELL_W and alpha[ny, nx] \
                        and tuple(frame[ny, nx, :3]) != OUTLINE:
                    add.append((x, y))
                    break
    put(frame, add, OUTLINE)


def guard_hurt(src: np.ndarray) -> np.ndarray:
    f = src.copy()
    # The spearman faces right (spear on the right); reeling is to the left
    # and the spear tip is pushed back with the shoulders.
    shift_rows(f, range(0, 8), -2)
    shift_rows(f, range(8, 13), -1)
    outline(f)
    return f


def main() -> None:
    guard = cell(GUARD_SOURCE, 0, 0)
    frames = [("bridge_guard_hurt", guard_hurt(guard))]
    sheet = np.zeros((CELL_H, CELL_W * len(frames), 4), dtype=np.uint8)
    sprites = []
    for i, (name, frame) in enumerate(frames):
        sheet[:, i * CELL_W:(i + 1) * CELL_W] = frame
        sprites.append({"name": name, "group": name, "x": i * CELL_W, "y": 0, "w": CELL_W,
                        "h": CELL_H, "pivotX": PIVOT[0], "pivotY": PIVOT[1]})
    Image.fromarray(sheet, "RGBA").save(OUT_PNG, optimize=True)
    OUT_JSON.write_text(json.dumps({"pixelsPerUnit": PPU, "width": sheet.shape[1], "height": CELL_H,
                                    "sprites": sprites}, indent=1) + "\n")
    meta = Path(str(OUT_PNG) + ".meta")
    if meta.exists():
        subprocess.run([sys.executable, str(Path(__file__).with_name("unity_sprite_meta.py")),
                        str(OUT_PNG), str(OUT_JSON)], check=True)


if __name__ == "__main__":
    main()
