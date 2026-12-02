"""Whitewater crossing map: one source of truth for the layout.

The same grid is exported to JSON for Unity (whitewater_crossing_map.json)
and rendered to a PNG preview here, so the map can be judged without the
editor.

Run:  python3 tools/art/whitewater_map.py [--preview out.png --view x,y]
Grid: (0,0) is the BOTTOM-LEFT cell, like Unity's Tilemap. 1 cell = 16 px.

The S00 prologue logic (WhitewaterPrelude) keeps its own stage coordinates
in canvas pixels. STAGE maps them onto this grid:
    world = (originX + stageX / pxPerCell, originY + (stageY - laneY) / pxPerCell)
so the bridge, the clamp, the boat and every actor land where the scene
logic expects them. Layout, west to east:
  x  0..39  far bank: the retreat road, the rear camp, lanterns
  x 40..63  river, current flowing south; the pontoon bridge at y 29..34
  x 64..103 near bank: the bridgehead line, the 3rd brigade camp, the ridge
"""
from __future__ import annotations

import argparse
import json
import math
import random
import sys
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SHEET = ROOT / "Assets/Game/Resources/World/Whitewater/whitewater_night"
OUT_JSON = ROOT / "Assets/Game/Resources/World/Whitewater/whitewater_crossing_map.json"

W, H = 104, 64
RIVER_X0, RIVER_X1 = 40, 64          # river occupies x in [40, 64)
RAIL_S, RAIL_N = 29, 34              # bridge rails; deck rows 30..33 between
BRIDGE_X0, BRIDGE_X1 = 37, 67        # deck columns [37, 67)
LANDING = (58, 67, 25, 29)           # near-bank landing stage south of the deck x0,x1,y0,y1 (exclusive)
SHALLOW = 2                          # shallow band width at each bank
STAGE = {"originX": 50.0, "originY": 32.0, "pxPerCell": 24.0, "laneY": 12.0,
         "farSpanSplitX": 50}         # far span = bridge columns x < 50

# Points of interest, in cell coordinates (x, y). Unity reads these by name.
MARKERS = {
    "far_camp_fire": (31, 26),
    "near_camp_fire": (82, 33),
    "cable_anchor_far": (38, 36),
    "cable_anchor_near": (65, 36),
    "boat_mooring": (62, 36),       # open water north of the deck
    "enemy_ridge": (100, 50),
}

rng = random.Random(1209)


def value_noise(x: float, y: float, scale: float = 6.0) -> float:
    """Smooth 0..1 noise from a hashed lattice, for large ground patches."""
    def h(i, j):
        n = (i * 374761393 + j * 668265263) & 0xFFFFFFFF
        n = (n ^ (n >> 13)) * 1274126177 & 0xFFFFFFFF
        return (n & 0xFFFF) / 65535.0
    gx, gy = x / scale, y / scale
    i, j = int(math.floor(gx)), int(math.floor(gy))
    fx, fy = gx - i, gy - j
    sx, sy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    a = h(i, j) + (h(i + 1, j) - h(i, j)) * sx
    b = h(i, j + 1) + (h(i + 1, j + 1) - h(i, j + 1)) * sx
    return a + (b - a) * sy


def build_grid():
    """Return ground layer and the bridge tiles."""
    ground = [["" for _ in range(W)] for _ in range(H)]
    for y in range(H):
        # Banks wander, except near the bridge where the landings are built.
        calm = RAIL_S - 4 <= y <= RAIL_N + 5
        wob_w = 0 if calm else int(round(1.4 * math.sin(y / 6.0) + 0.8 * math.sin(y / 2.7 + 1.0)))
        wob_e = 0 if calm else int(round(1.3 * math.sin(y / 5.3 + 2.0) + 0.7 * math.sin(y / 3.1)))
        x0, x1 = RIVER_X0 + wob_w, RIVER_X1 + wob_e
        for x in range(W):
            if x0 <= x < x1:
                shallow = x < x0 + SHALLOW or x >= x1 - SHALLOW
                ground[y][x] = "water_shallow" if shallow else "water_deep"
            else:
                ground[y][x] = "grass_dark" if value_noise(x, y) > 0.62 else "grass"
    # Retreat road west from the far bridgehead; supply road east to the camp.
    for x in range(0, RIVER_X0):
        bend = (RIVER_X0 - x) // 7
        for dy in (-1, 0, 1, 2):
            y = 31 + dy - bend
            if 0 <= y < H and not ground[y][x].startswith("water"):
                ground[y][x] = "path"
    for x in range(RIVER_X1, W):
        wid = 2 + (1 if value_noise(x, 3, 4.0) > 0.55 else 0)
        for dy in range(-1, wid):
            y = 31 + dy + (x - RIVER_X1) // 9
            if 0 <= y < H and not ground[y][x].startswith("water"):
                ground[y][x] = "path"
    # Trampled mud: far bridgehead, near bridgehead, the brigade camp.
    for (cx, cy, r) in ((34, 30, 5), (69, 31, 5), (82, 33, 8), (29, 25, 4)):
        for y in range(cy - r, cy + r + 1):
            for x in range(cx - r - 2, cx + r + 3):
                if 0 <= x < W and 0 <= y < H and not ground[y][x].startswith("water"):
                    d = ((x - cx) / (r + 2)) ** 2 + ((y - cy) / r) ** 2
                    if d + 0.35 * (value_noise(x * 2, y * 2) - 0.5) <= 0.9 and ground[y][x] != "path":
                        ground[y][x] = "mud"
    # The bridge is a structure over the water: rails, a 4-row deck, pontoons.
    bridge = []
    for x in range(BRIDGE_X0, BRIDGE_X1):
        bridge.append((x, RAIL_S, "rail_s"))
        joint = (x - BRIDGE_X0) % 4 == 3
        for y in range(RAIL_S + 1, RAIL_N):
            mid = RAIL_S + 2 <= y <= RAIL_N - 2
            bridge.append((x, y, "deck_joint" if joint else ("deck_mid" if mid else "deck")))
        bridge.append((x, RAIL_N, "rail_n"))
        if RIVER_X0 <= x < RIVER_X1 and x % 4 == 1:
            bridge.append((x, RAIL_S - 1, "pontoon_s"))
            bridge.append((x, RAIL_N + 1, "pontoon_n"))
    # Near-bank landing stage where the clamp, the post and the boat are.
    lx0, lx1, ly0, ly1 = LANDING
    for x in range(lx0, lx1):
        for y in range(ly0, ly1):
            if RAIL_S <= y <= RAIL_N:
                continue
            bridge.append((x, y, "deck"))
    for x in range(lx0, min(lx1, RIVER_X1)):
        bridge.append((x, ly0, "rail_s"))
    return ground, bridge


def is_water(ground, x, y):
    return 0 <= x < W and 0 <= y < H and ground[y][x].startswith("water")


def shore_overlays(ground):
    """Foam on water cells next to land, wet lip on land cells next to water,
    and grass fringes where grass meets mud or path."""
    out = []
    for y in range(H):
        for x in range(W):
            here = ground[y][x]
            if here in ("mud", "path"):
                for side, (dx, dy) in (("n", (0, 1)), ("s", (0, -1)), ("e", (1, 0)), ("w", (-1, 0))):
                    nx, ny = x + dx, y + dy
                    if 0 <= nx < W and 0 <= ny < H and ground[ny][nx].startswith("grass"):
                        out.append((x, y, f"fringe_{side}"))
            water = is_water(ground, x, y)
            for side, (dx, dy) in (("n", (0, 1)), ("s", (0, -1)), ("e", (1, 0)), ("w", (-1, 0))):
                nx, ny = x + dx, y + dy
                if not (0 <= nx < W and 0 <= ny < H):
                    continue
                if water and not is_water(ground, nx, ny):
                    out.append((x, y, f"shore_{side}"))
                elif not water and is_water(ground, nx, ny):
                    out.append((x, y, f"lip_{side}"))
    return out


def props(ground):
    """Static props and decoration (x, y in cells; sprite pivot sits on the cell)."""
    p = []
    # Far bank: the rear camp the column already abandoned, lanterns on the road.
    for (x, y) in ((26, 27), (32, 23), (24, 22)):
        p.append((x, y, "tent"))
    p += [(29, 25, "brazier"), (31, 26, "crate"), (27, 24, "barrel"), (33, 27, "spear_rack"),
          (22, 26, "banner"), (35, 36, "lantern_post"), (28, 34, "lantern_post"),
          (20, 32, "lantern_post"), (12, 29, "lantern_post"), (38, 36, "cable_anchor"),
          (38, 27, "cable_anchor")]
    # Near bank: sandbag line and braziers at the bridgehead, cable anchors.
    for y in (24, 25, 26, 39, 40, 41):
        p.append((67, y, "sandbags_0" if y % 2 else "sandbags_1"))
    for x in (68, 69, 70):
        p.append((x, 23, "sandbags_1"))
        p.append((x, 42, "sandbags_0"))
    p += [(66, 27, "brazier"), (66, 37, "brazier"), (65, 36, "cable_anchor"),
          (60, 26, "cable_anchor"), (65, 34, "lantern_post"), (62, 26, "crate"),
          (63, 26, "barrel"), (59, 26, "sandbags_0")]
    # Near span only (the far span sinks at the third bell): rail lanterns
    # throw warm pools on the deck, and a few supplies wait at the edge.
    p += [(52, 34, "lantern_post"), (59, 34, "lantern_post"), (55, 29, "barrel"),
          (61, 29, "crate")]
    # What the retreat dropped: kept off the far span, which sinks.
    p += [(53, 31, "debris_arrows"), (57, 32, "debris_helmet"), (62, 30, "debris_rope"),
          (51, 33, "debris_plank"), (35, 30, "debris_bundle"), (33, 32, "debris_arrows"),
          (61, 26, "debris_rope"), (30, 29, "debris_helmet")]
    # The 3rd brigade camp behind the line.
    for (x, y) in ((76, 38), (80, 39), (86, 37), (77, 27), (88, 29), (84, 26)):
        p.append((x, y, "tent"))
    p += [(82, 33, "brazier"), (79, 34, "crate"), (80, 35, "barrel"), (85, 34, "crate"),
          (86, 33, "barrel"), (74, 31, "spear_rack"), (90, 34, "banner"), (73, 36, "banner"),
          (92, 31, "lantern_post")]
    # Trees, rocks and reeds: denser away from roads and camps.
    for _ in range(110):
        x, y = rng.randrange(1, W - 1), rng.randrange(1, H - 2)
        g = ground[y][x]
        near_path = any(ground[yy][xx] in ("path", "mud")
                        for yy in range(max(0, y - 2), min(H, y + 3))
                        for xx in range(max(0, x - 2), min(W, x + 3)))
        busy = (20 <= x <= 39 and 20 <= y <= 38) or (64 <= x <= 94 and 21 <= y <= 44)
        if g.startswith("grass") and not near_path and not busy:
            p.append((x, y, rng.choice(["willow_0", "willow_1", "willow_0", "rock_0", "rock_1"])))
    for y in range(H):
        for x in (RIVER_X0 - 1, RIVER_X0 - 2, RIVER_X1, RIVER_X1 + 1):
            if (0 <= x < W and ground[y][x].startswith("grass") and rng.random() < 0.45
                    and not (LANDING[2] - 2 <= y <= LANDING[3] + 1)):
                p.append((x, y, f"reeds_{rng.randrange(3)}"))
    return p


def export(ground, bridge, overlays, prop_list):
    _, groups = load_sheet()

    def resolve(t, x, y):
        # Animated groups keep their group name; Unity cycles their frames.
        if t.startswith(("water", "shore", "pontoon")) or t not in groups:
            return t
        return variant(groups, t, x, y)
    data = {
        "width": W, "height": H, "cell": 16,
        "riverX0": RIVER_X0, "riverX1": RIVER_X1,
        "stage": STAGE,
        # Rows bottom to top; each row one string of single-letter codes:
        # g grass, d grass_dark, m mud, p path, w water_deep, s water_shallow.
        "rows": ["".join({"grass": "g", "grass_dark": "d", "mud": "m", "path": "p", "water_deep": "w",
                          "water_shallow": "s"}[c] for c in row) for row in ground],
        # Static variant digit per ground cell (index into that group's sprites).
        "variants": ["".join(str(variant_index(c, x, y, len(groups.get(c, [c])))
                                 if not c.startswith("water") else 0)
                             for x, c in enumerate(row)) for y, row in enumerate(ground)],
        "bridge_tiles": [{"x": x, "y": y, "t": resolve(t, x, y)} for x, y, t in bridge],
        "overlays": [{"x": x, "y": y, "t": resolve(t, x, y)} for x, y, t in overlays],
        "props": [{"x": x, "y": y, "t": t} for x, y, t in prop_list],
        "markers": [{"name": k, "x": v[0], "y": v[1]} for k, v in MARKERS.items()],
    }
    OUT_JSON.write_text(json.dumps(data, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")


# ---------------------------------------------------------------- preview

def load_sheet():
    meta = json.loads(SHEET.with_name("whitewater_night_atlas.json").read_text(encoding="utf-8"))
    img = Image.open(SHEET.with_suffix(".png")).convert("RGBA")
    sprites, groups = {}, {}
    for s in meta["sprites"]:
        top = meta["height"] - s["y"] - s["h"]
        sprites[s["name"]] = (img.crop((s["x"], top, s["x"] + s["w"], top + s["h"])), s)
        groups.setdefault(s["group"], []).append(s["name"])
    return sprites, groups


def cell_hash(x, y):
    n = (x * 73856093 ^ y * 19349663) & 0xFFFFFFFF
    n = (n ^ (n >> 13)) * 1274126177 & 0xFFFFFFFF
    return n ^ (n >> 16)


def variant_index(group, x, y, count):
    """Static variant per cell. Rare variants (wear, puddles) stay rare."""
    h = cell_hash(x, y)
    if group == "deck" and count == 6:
        r = h % 100
        return 3 + (h >> 8) % 3 if r < 9 else (h >> 8) % 3
    return h % count


def variant(groups, group, x, y, frame=0):
    if group not in groups:          # a single named sprite, e.g. lip_e
        return group
    names = groups[group]
    if group.startswith(("water", "shore", "pontoon")):
        return names[frame % len(names)]
    return names[variant_index(group, x, y, len(names))]


def render(ground, bridge, overlays, prop_list, frame=0):
    sprites, groups = load_sheet()
    canvas = Image.new("RGBA", (W * 16, H * 16), (0, 0, 0, 255))

    def put(name, x, y, pivot=False):
        im, s = sprites[name]
        px = x * 16
        py = (H - 1 - y) * 16
        if pivot:   # props: pivot (fraction of sprite) sits on cell bottom-centre
            px = x * 16 + 8 - int(s["pivotX"] * s["w"])
            py = (H - y) * 16 - s["h"] + int(s["pivotY"] * s["h"])
        canvas.alpha_composite(im, (px, py))

    for y in range(H):
        for x in range(W):
            put(variant(groups, ground[y][x], x, y, frame), x, y)
    for x, y, t in overlays:
        put(variant(groups, t, x, y, frame), x, y)
    for x, y, t in bridge:
        put(variant(groups, t, x, y, frame), x, y)
    # Props draw back to front (higher y first) so nearer ones overlap.
    for x, y, t in sorted(prop_list, key=lambda p: -p[1]):
        if t.startswith("reeds"):
            put(t, x, y)
        else:
            put(t, x, y, pivot=True)
        if t == "brazier":
            im, s = sprites[f"flame_{frame % 4}"]
            canvas.alpha_composite(im, (x * 16, (H - y) * 16 - 26))
    return canvas


def night_grade(img, lights, view_box):
    """Approximate the URP 2D lighting: cool moonlight plus warm point lights."""
    import numpy as np
    a = np.asarray(img).astype(np.float32) / 255.0
    rgb = a[:, :, :3]
    h, w = rgb.shape[:2]
    moon = np.array([0.66, 0.74, 0.92], dtype=np.float32)
    light = np.tile(moon, (h, w, 1))
    yy, xx = np.mgrid[0:h, 0:w]
    for (lx, ly, radius, colour, strength) in lights:
        d = np.sqrt((xx - lx) ** 2 + (yy - ly) ** 2) / radius
        fall = np.clip(1 - d, 0, 1) ** 2 * strength
        light += fall[:, :, None] * np.array(colour, dtype=np.float32)
    out = np.clip(rgb * light, 0, 1)
    # Vignette
    cx, cy = (view_box[0] + view_box[2]) / 2, (view_box[1] + view_box[3]) / 2
    vd = np.sqrt(((xx - cx) / (w * 0.5)) ** 2 + ((yy - cy) / (h * 0.5)) ** 2)
    out *= np.clip(1.15 - 0.35 * vd, 0.55, 1)[:, :, None]
    return Image.fromarray((out * 255).astype("uint8"), "RGB")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--preview", default="")
    ap.add_argument("--view", default="", help="cell x,y of the view centre")
    ap.add_argument("--scale", type=int, default=3)
    a = ap.parse_args()
    ground, bridge = build_grid()
    overlays = shore_overlays(ground)
    prop_list = props(ground)
    export(ground, bridge, overlays, prop_list)
    print("wrote", OUT_JSON, "props", len(prop_list), "overlays", len(overlays))
    if a.preview:
        full = render(ground, bridge, overlays, prop_list)
        if a.view:
            cx, cy = (int(v) for v in a.view.split(","))
            vw, vh = 480, 270                      # 30 x 16.9 cells, the game view
            left = cx * 16 + 8 - vw // 2
            top = (H - cy) * 16 - vh // 2
            box = (left, top, left + vw, top + vh)
            fire = [(29, 25), (66, 27), (66, 37), (82, 33)]
            lights = []
            for fx, fy in fire:
                lights.append((fx * 16 + 8, (H - fy) * 16 - 10, 90, (1.2, 0.62, 0.25), 1.0))
            for lx, ly in ((35, 36), (28, 34), (65, 34), (92, 31)):
                lights.append((lx * 16 + 12, (H - ly) * 16 - 22, 55, (1.0, 0.8, 0.45), 0.8))
            graded = night_grade(full, lights, box).crop(box)
            graded.resize((vw * a.scale, vh * a.scale), Image.NEAREST).save(a.preview)
        else:
            full.save(a.preview)
        print("preview", a.preview)


if __name__ == "__main__":
    main()
