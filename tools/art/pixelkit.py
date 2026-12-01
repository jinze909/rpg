"""Small helpers for drawing pixel art in code.

Everything works on RGBA numpy arrays indexed [y, x] with y = 0 at the TOP,
like an image. Colours are hex strings from a fixed palette so every sheet
generated from it shares one look.
"""
from __future__ import annotations

import json
import random
from dataclasses import dataclass, field
from pathlib import Path

import numpy as np
from PIL import Image

TRANSPARENT = (0, 0, 0, 0)


def rgba(hex_colour: str, alpha: int = 255) -> tuple[int, int, int, int]:
    h = hex_colour.lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), alpha)


class Canvas:
    """A sprite being drawn. Origin top-left, pixel units."""

    def __init__(self, w: int, h: int, fill=TRANSPARENT):
        self.w, self.h = w, h
        self.px = np.zeros((h, w, 4), dtype=np.uint8)
        self.px[:, :] = fill

    def inside(self, x: int, y: int) -> bool:
        return 0 <= x < self.w and 0 <= y < self.h

    def set(self, x: int, y: int, c) -> None:
        if self.inside(x, y):
            self.px[y, x] = c if len(c) == 4 else (*c, 255)

    def get(self, x: int, y: int):
        return tuple(self.px[y, x])

    def opaque(self, x: int, y: int) -> bool:
        return self.inside(x, y) and self.px[y, x, 3] > 0

    def rect(self, x0, y0, x1, y1, c) -> None:
        """Filled rectangle, inclusive corners."""
        for y in range(max(0, y0), min(self.h, y1 + 1)):
            for x in range(max(0, x0), min(self.w, x1 + 1)):
                self.set(x, y, c)

    def hline(self, x0, x1, y, c) -> None:
        self.rect(x0, y, x1, y, c)

    def vline(self, x, y0, y1, c) -> None:
        self.rect(x, y0, x, y1, c)

    def ellipse(self, cx, cy, rx, ry, c) -> None:
        for y in range(int(cy - ry) - 1, int(cy + ry) + 2):
            for x in range(int(cx - rx) - 1, int(cx + rx) + 2):
                if ((x - cx) / max(rx, 0.5)) ** 2 + ((y - cy) / max(ry, 0.5)) ** 2 <= 1.0:
                    self.set(x, y, c)

    def outline(self, c, diagonal: bool = False) -> None:
        """1px outline around opaque pixels, drawn into transparent neighbours."""
        src = self.px[:, :, 3] > 0
        steps = [(1, 0), (-1, 0), (0, 1), (0, -1)]
        if diagonal:
            steps += [(1, 1), (-1, 1), (1, -1), (-1, -1)]
        add = []
        for y in range(self.h):
            for x in range(self.w):
                if src[y, x]:
                    continue
                for dx, dy in steps:
                    nx, ny = x + dx, y + dy
                    if 0 <= nx < self.w and 0 <= ny < self.h and src[ny, nx]:
                        add.append((x, y))
                        break
        for x, y in add:
            self.set(x, y, c)

    def blit(self, other: "Canvas", ox: int, oy: int) -> None:
        for y in range(other.h):
            for x in range(other.w):
                if other.px[y, x, 3] > 0:
                    self.set(ox + x, oy + y, tuple(other.px[y, x]))

    def image(self) -> Image.Image:
        return Image.fromarray(self.px, "RGBA")


@dataclass
class Sheet:
    """Packs named sprites onto one texture and records their rects.

    Rects are stored in Unity's convention: x from the left, y from the
    BOTTOM of the texture, so the C# side can pass them to Sprite.Create.
    """

    cell: int = 16
    columns: int = 16
    entries: list = field(default_factory=list)

    def add(self, name: str, canvas: Canvas, pivot=(0.5, 0.5), group: str = "") -> None:
        self.entries.append((name, canvas, pivot, group))

    def build(self, png_path: Path, json_path: Path, ppu: int = 16) -> None:
        # Shelf packing in whole cells keeps every sprite on the pixel grid.
        placed = []
        cx = cy = 0
        shelf_h = 0
        cols = self.columns
        for name, cv, pivot, group in self.entries:
            cw = -(-cv.w // self.cell)
            ch = -(-cv.h // self.cell)
            if cx + cw > cols:
                cx, cy, shelf_h = 0, cy + shelf_h, 0
            placed.append((name, cv, pivot, group, cx, cy))
            cx += cw
            shelf_h = max(shelf_h, ch)
        rows = cy + shelf_h
        tw, th = cols * self.cell, rows * self.cell
        size = 1
        while size < max(tw, th):
            size *= 2
        sheet = Canvas(size, size)
        meta = {"pixelsPerUnit": ppu, "width": size, "height": size, "sprites": []}
        for name, cv, pivot, group, gx, gy in placed:
            ox, oy = gx * self.cell, gy * self.cell
            sheet.blit(cv, ox, oy)
            meta["sprites"].append({
                "name": name, "group": group,
                "x": ox, "y": size - (oy + cv.h), "w": cv.w, "h": cv.h,
                "pivotX": pivot[0], "pivotY": pivot[1],
            })
        png_path.parent.mkdir(parents=True, exist_ok=True)
        sheet.image().save(png_path, optimize=True)
        json_path.write_text(json.dumps(meta, ensure_ascii=False, indent=1), encoding="utf-8")


def noise_rng(seed: int) -> random.Random:
    return random.Random(seed)
