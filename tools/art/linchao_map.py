"""Linchao harbour town, daytime: one source of truth for the M00/M01 layout.

Same pipeline and JSON schema as whitewater_map.py (loadable by the
WhitewaterMapData classes), plus a "blocked" array of row strings
('1' blocked, '0' walkable), bottom row first like "rows".

Run:  python3 tools/art/linchao_map.py [--preview out.png]
Grid: (0,0) is the BOTTOM-LEFT cell, like Unity's Tilemap. 1 cell = 16 px.

Ground codes: g grass, d shaded grass ("grass_dark"), p packed earth (group "path"), w deep sea, s shallow
sea, plus the Linchao codes c cobblestone setts ("cobble"), r promenade /
paved road ("road"), n sand ("sand"), q quay granite ("quay").

The M00 scene logic (M00MemorialSquare) keeps stage coordinates in canvas
pixels. STAGE maps them onto this grid exactly like WhitewaterCrossingMap:
    world = (originX + stageX / pxPerCell, originY + (stageY - laneY) / pxPerCell)
The walker is clamped to stage x -430..430 and y laneY +-42, i.e. world
x 30.08..65.92 and y 18.5..22.0: the promenade through the plaza (rows
18..21). The stage platform and the stele plinth start at row 22, exactly
where the walker's clamp stops.

Layout, south to north:
  rows  0..10  the sea (beach in the south-west, two piers in the east)
  rows 11..13  the quay; rows 11..17 east of x 66 are the working docks
  rows 14..33  the memorial plaza x 30..65 (36 x 20 setts); promenade 18..21
  row  22..24  small stage (x 45..48) and the stele plinth (x 49..52)
  row  29      Han Qiao's small house right behind the stele
  rows 22..42  the west alley (x 11..12) up to Jiang Shen's courtyard
  rows 34..63  townhouses, the back street (38..39), gardens and the hill
"""
from __future__ import annotations

import argparse
import json
import math
import random
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SHEET = ROOT / "Assets/Game/Resources/World/Linchao/linchao_day"
OUT_JSON = ROOT / "Assets/Game/Resources/World/Linchao/linchao_square_map.json"

# The original town is the 96 x 64 south-west quarter; the map grows east
# (the fishing village, the east market and the headland) and north (the
# terraced hill, the upper village and the shrine) without moving anything
# the stories stand on.
OW, OH = 96, 64
W, H = 192, 128
QUAY_Y0, QUAY_Y1 = 11, 13             # quay rows (inclusive)
PLAZA = (30, 65, 14, 33)              # x0, x1, y0, y1 inclusive
LANE = (18, 21)                       # promenade rows
ALLEY_X = (11, 12)
STAGE = {"originX": 48.0, "originY": 20.2, "pxPerCell": 24.0, "laneY": 12.0,
         "farSpanSplitX": 0}
PIERS = ((72, 73, 3), (86, 87, 2),    # x0, x1, southmost row
         (104, 105, 3), (118, 119, 2), (132, 133, 4))   # the fishing village

CODES = {"grass": "g", "grass_dark": "d", "path": "p", "water_deep": "w", "water_shallow": "s",
         "cobble": "c", "road": "r", "sand": "n", "quay": "q"}


def stage_to_world(sx: float, sy: float) -> tuple[float, float]:
    return (STAGE["originX"] + sx / STAGE["pxPerCell"],
            STAGE["originY"] + (sy - STAGE["laneY"]) / STAGE["pxPerCell"])


def stage_cell(sx: float, sy: float) -> tuple[int, int]:
    wx, wy = stage_to_world(sx, sy)
    return int(math.floor(wx)), int(math.floor(wy))


# M00MemorialSquare constants: StageX -45, StatueX 70, OldWomanX 210, LaneY 12.
MARKERS = {
    "player_start": stage_cell(-360, 12),       # walker starts at x -360
    "stage_front": stage_cell(-45, 23),         # where the stage logic draws the stage
    "stage": (46, 22),                          # platform front, = xiaodou's cell
    "xiaodou": stage_cell(-45, 62),
    "stele_front": stage_cell(70, 29),          # where the logic draws the stele
    "stele": (50, 22),                          # plinth front step
    "statue": stage_cell(70, 87),
    "old_woman": stage_cell(210, 12),
    "veteran_a": stage_cell(-275, 12),
    "veteran_b": stage_cell(-230, 12),
    "han_qiao_house_door": (49, 28),
    "jiang_house_door": (5, 42),                # outside the courtyard gate
    "jiang_yard_table": (8, 45),
    "warehouse_door": (79, 13),                 # Qi Que's dock warehouse (M01 by day, M02 at night)
    # M02 on location. The harbour office is the awninged house_c on the
    # plaza's north side; its old archive is the side house behind it,
    # across the back street; the ferry warehouse is the wooden house_d on
    # the west quay, where the old bridge keeper sits on the step.
    "harbor_office_door": (57, 33),
    "harbor_archive_door": (56, 39),
    "archive_clerk": (54, 39),                  # the old clerk dozing by the archive door
    "ferry_warehouse_door": (21, 13),
    "bridge_keeper": (23, 13),                  # on the step, right of the warehouse door
    "vendor_1": (53, 17),                       # sugar-figure seller near the stele
    "vendor_2": (36, 29),
    "vendor_3": (58, 29),
    "crowd_1": (42, 17), "crowd_2": (44, 16), "crowd_3": (47, 17), "crowd_4": (50, 16),
    "crowd_5": (39, 23), "crowd_6": (42, 24), "crowd_7": (54, 24), "crowd_8": (58, 23),
    "crowd_9": (45, 26), "crowd_10": (56, 26), "crowd_11": (34, 23), "crowd_12": (61, 17),
    # M08 night town after the workshop. Shen Li sits on the quay steps in
    # the middle of the quay, clear of the bridge keeper's step (21..23, 13)
    # and the east docks; the player stands at the dock notice board, which
    # is the notice_board prop one cell north, west of Qi Que's warehouse.
    "quay_steps": (42, 12),
    "quay_notice_board": (73, 15),
}

def value_noise(x: float, y: float, scale: float = 6.0) -> float:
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


# ---------------------------------------------------------------- ground

def beach_top(x: int) -> int:
    """Highest water row of the south-west beach (x < 18)."""
    base = 5 + int(round(1.6 * math.sin(x / 2.6) + 0.8 * math.sin(x / 1.3 + 1)))
    if x >= 12:
        base += (x - 11) // 2 + (1 if x >= 16 else 0)   # bends up to the quay corner
    return max(2, min(base, 10))


def build_grid():
    ground = [["grass" for _ in range(W)] for _ in range(H)]

    def fill(x0, x1, y0, y1, g):
        for y in range(max(0, y0), min(H, y1 + 1)):
            for x in range(max(0, x0), min(W, x1 + 1)):
                ground[y][x] = g

    # Sea, beach and quay.
    for x in range(W):
        top = beach_top(x) if x < 18 else QUAY_Y0 - 1
        for y in range(0, top + 1):
            ground[y][x] = "water_deep"
        if x < 18:
            sand_top = 11 + int(round(2.2 * value_noise(x, 1, 2.5)))
            fill(x, x, top + 1, sand_top, "sand")
    fill(18, W - 1, QUAY_Y0, QUAY_Y1, "quay")
    fill(66, W - 1, QUAY_Y1 + 1, 17, "quay")          # working docks apron
    # Promenade through the whole town, west road to the east docks.
    fill(8, W - 1, LANE[0], LANE[1], "road")
    # The memorial plaza (setts) around the promenade.
    x0, x1, y0, y1 = PLAZA
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            if not (LANE[0] <= y <= LANE[1]):
                ground[y][x] = "cobble"
    # West road's south side: a strip of setts in front of the houses.
    fill(16, 29, 14, 17, "cobble")
    fill(8, 15, 14, 17, "path")
    # West alley north to Jiang Shen's courtyard, then a turn west.
    fill(ALLEY_X[0], ALLEY_X[1], LANE[1] + 1, 42, "cobble")
    fill(2, ALLEY_X[1], 41, 42, "cobble")
    fill(2, 9, 44, 48, "path")                        # the courtyard yard
    # Back street and the north street off the plaza.
    fill(13, W - 1, 38, 39, "road")
    fill(46, 47, PLAZA[3] + 1, H - 1, "road")
    # Cobbled frontage strips in front of house rows.
    fill(13, 45, 36, 37, "cobble")
    fill(48, 94, 36, 37, "cobble")
    fill(66, 94, 22, 22, "cobble")
    # Hill paths (earth) in the north.
    prev = None
    for y in range(44, H):
        x = 30 + int(round(4 * math.sin(y / 4.0)))
        lo, hi = (min(x, prev), max(x, prev)) if prev is not None else (x, x)
        fill(lo, hi + 1, y, y, "path")
        prev = x
    prev = None
    for y in range(44, H):
        x2 = 70 + int(round(3 * math.sin(y / 3.3 + 1)))
        lo, hi = (min(x2, prev), max(x2, prev)) if prev is not None else (x2, x2)
        fill(lo, hi, y, y, "path")
        prev = x2
    # --- the expansion east and north ------------------------------------
    # East: the beach comes back past the fishing village, below the headland.
    for x in range(150, W):
        top = 8 + int(round(2.0 * value_noise(x, 3, 3.0)))
        for y in range(0, QUAY_Y1 + 1):
            ground[y][x] = "water_deep" if y <= top else "sand"
    fill(150, W - 1, QUAY_Y1 + 1, 15, "sand")
    fill(96, 149, QUAY_Y1 + 1, 17, "quay")             # the fishing village apron
    fill(96, 149, 22, 22, "cobble")                      # east market frontage
    fill(150, W - 4, LANE[0], LANE[1], "path")           # the promenade becomes a coast path
    # North-south lanes: up from the east market to the upper village.
    fill(146, 147, LANE[1] + 1, 66, "road")
    fill(108, 109, LANE[1] + 1, 37, "cobble")
    # The hill road along the old town's top edge, west to east.
    fill(13, 180, 62, 63, "road")
    # The upper village street and its frontage.
    fill(100, 180, 76, 77, "road")
    fill(100, 180, 78, 78, "cobble")
    fill(124, 125, 63, 76, "path")
    # The shrine road: the north street keeps climbing to the shrine yard.
    prev = None
    for y in range(64, 108):
        x = 47 + int(round(5 * math.sin((y - 64) / 7.0)))
        lo, hi = (min(x, prev), max(x, prev)) if prev is not None else (x, x)
        fill(lo - 1, hi, y, y, "path")
        prev = x
    fill(38, 58, 108, 120, "path")                       # the shrine yard
    fill(44, 52, 112, 118, "cobble")
    # Terraced fields on the west slope: dark crop rows between earth bunds.
    for y in range(70, 104):
        for x in range(6, 36):
            ground[y][x] = "path" if (y - 70) % 5 == 0 else "grass_dark"
    fill(20, 21, 63, 104, "path")
    # Headland path out to the watch house.
    prev = None
    for x in range(150, 186):
        y = 24 + int(round(3 * math.sin((x - 150) / 6.0)))
        lo, hi = (min(y, prev), max(y, prev)) if prev is not None else (y, y)
        fill(x, x, lo, hi + 1, "path")
        prev = y

    # Shaded, lusher grass in patches (and near the hill's tree line).
    for y in range(H):
        for x in range(W):
            if ground[y][x] == "grass" and value_noise(x + 40, y, 5.0) > 0.6:
                ground[y][x] = "grass_dark"
    # Shallow band near land.
    for y in range(H):
        for x in range(W):
            if ground[y][x] == "water_deep":
                # shallows only off the beach; the quay wall drops into deep water
                near = any(0 <= x + dx < W and 0 <= y + dy < H and ground[y + dy][x + dx] == "sand"
                           for dx in (-2, -1, 0, 1, 2) for dy in (-2, -1, 0, 1, 2))
                if near:
                    ground[y][x] = "water_shallow"
    # Piers are structures over the water.
    bridge = []
    for (px0, px1, py0) in PIERS:
        for y in range(py0, QUAY_Y0):
            for x in range(px0, px1 + 1):
                t = "deck_w" if x == px0 else "deck_e" if x == px1 else "deck"
                bridge.append((x, y, t))
    return ground, bridge


def is_water(ground, x, y):
    return 0 <= x < W and 0 <= y < H and ground[y][x].startswith("water")


SIDES = (("n", (0, 1)), ("s", (0, -1)), ("e", (1, 0)), ("w", (-1, 0)))
PRIORITY = ["plinth", "shore_quay", "shore", "wet", "kerb", "fringe", "drift", "shade", "blend", "decal"]


def edge_overlays(ground, bridge_cells):
    out = {}

    def offer(x, y, t, kind):
        cur = out.get((x, y))
        if cur is None or PRIORITY.index(kind) < PRIORITY.index(cur[1]):
            out[(x, y)] = (t, kind)

    for y in range(H):
        for x in range(W):
            here = ground[y][x]
            water = here.startswith("water")
            for side, (dx, dy) in SIDES:
                nx, ny = x + dx, y + dy
                if not (0 <= nx < W and 0 <= ny < H):
                    continue
                there = ground[ny][nx]
                if water:
                    if there == "quay" and side == "n":
                        offer(x, y, "shore_quay", "shore_quay")
                    elif there == "sand":
                        offer(x, y, f"shore_{side}", "shore")
                    continue
                if here == "quay" and side == "s" and there.startswith("water"):
                    offer(x, y, "coping_s", "wet")
                elif here == "sand" and there.startswith("water"):
                    offer(x, y, f"wet_{side}", "wet")
                elif here == "road" and there == "cobble":
                    offer(x, y, f"kerb_{side}", "kerb")
                elif here in ("cobble", "road", "quay", "path", "sand") and there.startswith("grass"):
                    offer(x, y, f"fringe_{side}", "fringe")
                elif here in ("cobble", "road", "quay", "path") and there == "sand":
                    offer(x, y, f"drift_{side}", "drift")
                elif here == "grass_dark" and there == "grass":
                    offer(x, y, f"blend_{side}", "blend")
    return out


# ---------------------------------------------------------------- props

# Footprints in cells relative to the prop's anchor cell: (left, width, depth).
FOOT = {
    "house_a": (1, 3, 3), "house_b": (1, 3, 3), "house_d": (1, 3, 3), "han_house": (1, 3, 2),
    "house_c": (1, 4, 3), "jiang_house": (1, 4, 2), "warehouse": (2, 5, 3),
    "stage": (1, 4, 2), "stall_red": (0, 2, 1), "stall_blue": (0, 2, 1),
    "stall_red_cloth": (0, 2, 1), "stall_blue_snacks": (0, 2, 1),
    "net_rack": (0, 2, 1), "fish_rack": (0, 2, 1), "lantern_string": (1, 3, 0),
    "laundry_line": (1, 3, 0), "flower_bed": (0, 2, 1), "bench": (0, 2, 0),
    "crate_stack": (0, 2, 1), "courtyard_gate": (0, 2, 1), "well": (0, 2, 1),
    "boat": (1, 3, 1),
}
NO_BLOCK = {"offerings", "rope_coil", "net_pile", "shadow_blob"}
BUILDINGS = {"house_a", "house_b", "house_c", "house_d", "han_house", "jiang_house", "warehouse"}
HOUSES = ["house_a", "house_b", "house_c", "house_d"]


def footprint(t, x, y):
    if t in NO_BLOCK:
        return []
    left, w, d = FOOT.get(t, (0, 1, 1))
    if t in ("lantern_string", "laundry_line"):      # only the two poles block
        return [(x - left, y), (x - left + w - 1, y)]
    if t == "bench":
        return []
    return [(x - left + i, y + j) for i in range(w) for j in range(max(1, d))]


def props(ground):
    rng = random.Random(1129)
    p = []
    # --- memorial: stage, plinth furniture, name walls, gong
    p += [(46, 22, "stage"), (51, 22, "incense_burner"), (49, 22, "offerings"),
          (52, 22, "offerings")]
    for x in range(53, 58):
        p.append((x, 22, "name_wall_worn" if x == 56 else "name_wall"))
    p += [(43, 22, "gong"), (42, 22, "lantern_pole"), (59, 22, "lantern_pole"),
          (31, 22, "banner_red"), (64, 22, "banner_red"), (38, 22, "banner_blue"),
          (61, 22, "banner_blue")]
    # Han Qiao's small house right behind the stele, facing the sea.
    p += [(50, 29, "han_house"), (53, 29, "pot_0"), (47, 29, "pot_1"), (54, 28, "bench")]
    # --- plaza north strip: stalls, well, notice board, trees
    p += [(36, 28, "stall_red"), (40, 28, "stall_blue_snacks"), (58, 28, "stall_red_cloth"),
          (62, 28, "stall_blue"), (34, 25, "well"), (62, 25, "notice_board"),
          (31, 31, "tree_big"), (64, 31, "tree_big"), (44, 31, "tree_blossom"),
          (56, 31, "tree_blossom"), (39, 26, "barrel"), (42, 28, "crate"),
          (60, 26, "crate_marked"), (33, 28, "pot_2"), (65, 27, "pot_0"),
          (37, 25, "bench"), (57, 25, "pot_2"), (32, 24, "tree_blossom"), (63, 24, "tree_blossom")]
    # --- plaza south strip toward the quay: sugar figures, stalls, benches
    p += [(54, 17, "sugar_rack"), (33, 15, "stall_blue_snacks"), (37, 15, "stall_red"),
          (60, 15, "stall_red_cloth"), (40, 14, "flower_bed"), (47, 14, "flower_bed"),
          (55, 14, "flower_bed"), (44, 16, "bench"), (50, 15, "bench"),
          (32, 17, "lantern_string"), (64, 17, "lantern_string"), (57, 16, "barrel"),
          (35, 17, "pot_1"), (63, 15, "crate")]
    # --- quay edge: bollards, ropes, moored boats
    for x in range(20, 66, 5):
        p.append((x, 11, "bollard"))
    p += [(24, 12, "rope_coil"), (46, 12, "net_pile"), (58, 12, "rope_coil"),
          (28, 12, "crate_stack"), (63, 12, "barrel"),
          (26, 8, "boat"), (40, 7, "boat"), (55, 9, "boat"), (70, 6, "boat"), (90, 7, "boat")]
    # --- west road and the alley
    for (x, t) in ((14, "house_d"), (17, "house_a"), (21, "house_c"), (26, "house_b")):
        p.append((x, 22, t))
    for (x, t) in ((19, "house_a"), (22, "house_d"), (26, "house_b")):
        p.append((x, 14, t))
    p += [(27, 26, "house_b"), (27, 30, "house_a"), (29, 22, "pot_0"), (16, 17, "barrel"),
          (19, 27, "house_a"), (23, 27, "house_d"), (19, 31, "house_c"), (23, 31, "house_b"),
          (17, 26, "pot_1"), (21, 26, "well"), (25, 30, "tree_blossom"), (25, 26, "barrel"),
          (24, 17, "pot_2"), (29, 15, "tree_blossom")]
    for y in (23, 27, 31, 35):
        p.append((9, y, rng.choice(["house_a", "house_d", "house_b"])))
        p.append((14, y + 2, rng.choice(["house_a", "house_d", "house_b"])))
    p += [(13, 24, "pot_1"), (10, 30, "pot_0"), (13, 33, "barrel"), (10, 37, "crate")]
    # --- Jiang Shen's courtyard
    for x in range(1, 11):
        if x in (5, 6):
            continue
        p.append((x, 43, "courtyard_wall_h_broken" if x in (3, 8) else "courtyard_wall_h"))
    p.append((5, 43, "courtyard_gate"))
    for y in range(44, 52):
        p.append((1, y, "courtyard_wall_v"))
        p.append((10, y, "courtyard_wall_v"))
    p += [(5, 49, "jiang_house"), (3, 46, "laundry_line"), (8, 45, "stone_table"),
          (9, 48, "pot_2"), (2, 48, "tree_blossom")]
    # --- beach (south-west): boats pulled up, nets, fish racks, fishermen's huts
    p += [(5, 9, "boat"), (12, 8, "boat"), (3, 11, "net_rack"), (9, 11, "fish_rack"),
          (14, 12, "net_pile"), (7, 12, "barrel"), (2, 16, "house_d"), (6, 16, "house_d"),
          (12, 15, "tree_big")]
    # --- east docks: warehouse, storehouse, cargo
    p += [(78, 14, "warehouse"), (89, 14, "house_d"), (93, 14, "house_a")]
    p += [(70, 15, "crate_stack"), (72, 16, "sacks"), (74, 14, "barrel"), (74, 15, "barrel"),
          (83, 15, "crate_stack"), (84, 13, "sacks"), (68, 12, "crate"), (81, 12, "net_pile"),
          (91, 12, "rope_coil"), (67, 16, "lantern_pole"), (73, 16, "notice_board")]
    for (px0, px1, py0) in PIERS:
        p += [(px0, py0, "pier_post"), (px1, py0, "pier_post")]
    p += [(71, 11, "bollard"), (75, 11, "bollard"), (85, 11, "bollard"), (89, 11, "bollard"),
          (94, 11, "bollard")]
    # houses facing the promenade on the east side
    for (x, t) in ((67, "house_a"), (71, "house_c"), (75, "house_b"), (79, "house_d"),
                   (83, "house_a"), (87, "house_c"), (92, "house_b")):
        p.append((x, 23, t))
    p += [(66, 26, "house_d"), (66, 30, "house_a")]
    for (x, y, t) in ((70, 27, "house_b"), (74, 27, "house_a"), (82, 27, "house_c"), (87, 27, "house_d"),
                      (92, 27, "house_a"), (70, 31, "house_c"), (77, 31, "house_d"), (81, 31, "house_a"),
                      (89, 31, "house_b"), (93, 31, "house_d")):
        p.append((x, y, t))
    p += [(78, 26, "tree_big"), (85, 31, "tree_blossom"), (73, 31, "laundry_line"),
          (68, 27, "pot_2"), (90, 26, "crate"), (77, 27, "well")]
    p += [(4, 22, "tree_big"), (6, 27, "tree_blossom"), (3, 31, "tree_big"), (5, 36, "tree_big"),
          (2, 40, "tree_blossom")]
    # --- north frame of the plaza, back street, hill
    for (x, t) in ((30, "house_a"), (33, "house_b"), (37, "house_c"), (41, "house_a"),
                   (44, "house_d"), (50, "house_b"), (53, "house_a"), (57, "house_c"),
                   (61, "house_d"), (64, "house_b"), (69, "house_a"), (72, "house_c"),
                   (76, "house_d"), (80, "house_b"), (84, "house_a"), (88, "house_c"), (92, "house_d")):
        p.append((x, 34, t))
    for x in (16, 19, 22, 25):
        p.append((x, 34, rng.choice(HOUSES[:2] + ["house_d"])))
    for (x, t) in ((16, "house_b"), (20, "house_a"), (24, "house_c"), (29, "house_d"),
                   (37, "house_a"), (41, "house_b"), (51, "house_c"), (56, "house_a"),
                   (60, "house_b"), (65, "house_d"), (76, "house_a"), (80, "house_c"),
                   (85, "house_b"), (90, "house_a")):
        p.append((x, 40, t))
    for (x, t) in ((20, "house_d"), (40, "house_a"), (53, "house_d"), (60, "house_a"),
                   (79, "house_b"), (88, "house_d")):
        p.append((x, 47, t))
    p += [(44, 36, "pot_0"), (49, 36, "pot_1"), (48, 41, "well"), (66, 37, "barrel")]
    # Trees on the hill and in gaps; avoid roads, houses and paths.
    taken = set()
    for (x, y, t) in p:
        for c in footprint(t, x, y):
            taken.add(c)
    for _ in range(260):
        x, y = rng.randrange(1, OW - 1), rng.randrange(44, OH - 1)
        if not ground[y][x].startswith("grass") or any((x + dx, y + dy) in taken for dx in (-1, 0, 1) for dy in (-1, 0, 1, 2, 3)):
            continue
        if any(ground[yy][xx] in ("road", "path", "cobble") for yy in range(y - 1, min(H, y + 2))
               for xx in range(max(0, x - 1), min(W, x + 2))):
            continue
        t = rng.choice(["tree_big", "tree_big", "tree_blossom", "tree_big"])
        if y < 50 and rng.random() < 0.4:
            continue
        p.append((x, y, t))
        for dx in (-1, 0, 1):
            for dy in range(0, 3):
                taken.add((x + dx, y + dy))
    p += expansion_props(ground, taken)
    return p


def expansion_props(ground, taken):
    """The new districts east and north of the original town."""
    rng = random.Random(2026)
    p = []

    def put(x, y, t):
        p.append((x, y, t))
        for c in footprint(t, x, y):
            taken.add(c)

    # --- fishing village (x 96..149): piers, boats, racks, huts, warehouses
    for (px0, px1, py0) in PIERS[2:]:
        put(px0, py0, "pier_post"); put(px1, py0, "pier_post")
    for x in range(98, 150, 5):
        put(x, 11, "bollard")
    for (x, y) in ((101, 6), (111, 8), (124, 5), (138, 7), (145, 9)):
        put(x, y, "boat")
    for (x, t) in ((99, "net_rack"), (103, "fish_rack"), (114, "net_rack"), (121, "fish_rack"),
                   (129, "net_rack"), (136, "fish_rack"), (142, "net_rack")):
        put(x, 12, t)
    put(110, 14, "warehouse"); put(126, 14, "warehouse")
    for (x, t) in ((99, "house_d"), (103, "house_d"), (117, "house_d"), (133, "house_d"),
                   (137, "house_a"), (141, "house_d"), (145, "house_d")):
        put(x, 14, t)
    for (x, t) in ((107, "crate_stack"), (115, "sacks"), (122, "barrel"), (131, "net_pile"),
                   (140, "rope_coil"), (148, "crate")):
        put(x, 16 if t in ("crate_stack", "sacks") else 13, t)
    # --- east market street (promenade rows 18..21, x 96..149)
    for x in range(97, 146, 4):
        put(x, 17, rng.choice(["stall_red", "stall_blue", "stall_red_cloth", "stall_blue_snacks"]))
    for x in range(97, 146, 4):
        put(x, 23, rng.choice(HOUSES))
    for (x, y, t) in ((112, 27, "house_c"), (116, 27, "house_a"), (120, 27, "house_b"),
                      (130, 27, "house_d"), (134, 27, "house_a"), (138, 27, "house_c"),
                      (112, 31, "house_b"), (118, 31, "house_d"), (130, 31, "house_a"),
                      (136, 31, "house_b"), (101, 27, "house_a"), (101, 31, "house_d")):
        put(x, y, t)
    put(124, 28, "well"); put(126, 25, "notice_board"); put(105, 25, "tree_blossom")
    for x in range(98, 150, 12):
        put(x, 22, "lantern_pole")
    # --- the headland and its watch house
    put(178, 27, "house_c"); put(182, 25, "bench"); put(175, 25, "lantern_pole")
    for (x, y) in ((160, 12), (170, 11), (184, 12)):
        put(x, y, "boat")
    put(166, 14, "net_rack"); put(174, 14, "fish_rack")
    # --- upper village along the street at rows 76..77
    for x in range(102, 179, 5):
        put(x, 79, rng.choice(HOUSES))
    for x in range(104, 179, 7):
        put(x, 72, rng.choice(HOUSES))
    put(140, 74, "well"); put(158, 74, "laundry_line"); put(118, 74, "stone_table")
    # --- along the hill road (rows 62..63)
    for x in range(56, 176, 9):
        if not any((x + dx, 64) in taken for dx in (-1, 0, 1, 2, 3)):
            put(x, 64, rng.choice(HOUSES))
    # --- the shrine at the top of the hill
    for x in range(38, 59):
        if x in (47, 48):
            continue
        put(x, 108, "courtyard_wall_h_broken" if x in (41, 55) else "courtyard_wall_h")
    put(47, 108, "courtyard_gate")
    for y in range(109, 121):
        put(37, y, "courtyard_wall_v"); put(59, y, "courtyard_wall_v")
    put(48, 117, "house_c"); put(48, 113, "incense_burner"); put(45, 113, "banner_red")
    put(51, 113, "banner_red"); put(42, 111, "tree_big"); put(55, 111, "tree_big")
    put(44, 115, "stone_table"); put(53, 115, "pot_2")
    for (x, y) in ((40, 109), (56, 109)):
        put(x, y, "lantern_pole")
    # --- the terraced fields: a hut and racks at the bund ends
    put(8, 105, "house_d"); put(30, 106, "house_d"); put(14, 104, "fish_rack")
    # --- trees across the new ground (not on roads, paths, setts or houses)
    for _ in range(1400):
        x, y = rng.randrange(1, W - 1), rng.randrange(1, H - 1)
        if x < OW and y < OH:
            continue
        if not ground[y][x].startswith("grass") or any((x + dx, y + dy) in taken
                                                       for dx in (-1, 0, 1) for dy in (-1, 0, 1, 2, 3)):
            continue
        if any(ground[yy][xx] in ("road", "path", "cobble", "quay", "sand")
               for yy in range(y - 1, min(H, y + 3)) for xx in range(max(0, x - 1), min(W, x + 2))):
            continue
        t = rng.choice(["tree_big", "tree_big", "tree_blossom"])
        put(x, y, t)
        for dx in (-1, 0, 1):
            for dy in range(0, 3):
                taken.add((x + dx, y + dy))
    return p


def blocked_grid(ground, bridge, prop_list):
    deck = {(x, y) for x, y, _ in bridge}
    blk = [[0] * W for _ in range(H)]
    for y in range(H):
        for x in range(W):
            if is_water(ground, x, y) and (x, y) not in deck:
                blk[y][x] = 1
    for (x, y, t) in prop_list:
        if t == "boat" and is_water(ground, x, y):
            continue
        for (cx, cy) in footprint(t, x, y):
            if 0 <= cx < W and 0 <= cy < H:
                blk[cy][cx] = 1
    # The memorial plinth.
    for y in range(22, 25):
        for x in range(49, 53):
            blk[y][x] = 1
    return blk


def overlays_all(ground, bridge, prop_list):
    rng = random.Random(77)
    deck = {(x, y) for x, y, _ in bridge}
    out = edge_overlays(ground, deck)

    def offer(x, y, t, kind):
        cur = out.get((x, y))
        if cur is None or PRIORITY.index(kind) < PRIORITY.index(cur[1]):
            out[(x, y)] = (t, kind)

    # Plinth 9-slice, x 49..52, rows 22..24.
    for y in range(22, 25):
        for x in range(49, 53):
            v = "s" if y == 22 else "n" if y == 24 else ""
            h = "w" if x == 49 else "e" if x == 52 else ""
            part = (v + h) or "c"
            offer(x, y, f"plinth_{part}", "plinth")
    # Cast shadows east of buildings (sun in the west) and under trees/props.
    for (x, y, t) in prop_list:
        if t in BUILDINGS or t == "stage":
            left, w, d = FOOT[t]
            sx = x - left + w
            for yy in range(y, y + max(1, d)):
                if 0 <= sx < W and 0 <= yy < H and not is_water(ground, sx, yy):
                    offer(sx, yy, "shade_fade_e", "shade")
        elif t.startswith("tree"):
            for (cx, s) in ((x, "shade_blob_l"), (x + 1, "shade_blob_r")):
                if 0 <= cx < W and not is_water(ground, cx, y):
                    offer(cx, y, s, "shade")
        elif t in ("barrel", "crate", "crate_marked", "pot_0", "pot_1", "pot_2", "well",
                   "sugar_rack", "lantern_pole", "notice_board", "gong", "stone_table", "sacks"):
            if not is_water(ground, x, y):
                offer(x, y, "shade_blob", "shade")
    # Festival scraps and petals on the setts, drains along the promenade.
    for y in range(H):
        for x in range(W):
            g = ground[y][x]
            if g in ("cobble", "road") and (x, y) not in out:
                r = rng.random()
                in_plaza = PLAZA[0] <= x <= PLAZA[1] and PLAZA[2] <= y <= PLAZA[3]
                near_stage = 37 <= x <= 61 and 14 <= y <= 27
                if (near_stage and r < 0.09) or (in_plaza and r < 0.03):
                    offer(x, y, f"confetti_{rng.randrange(3)}", "decal")
                elif r < 0.025:
                    offer(x, y, f"petals_{rng.randrange(2)}", "decal")
    for x in range(10, W, 9):
        if (x, LANE[0]) not in out:
            offer(x, LANE[0], "drain", "decal")
    for (x, y, t) in prop_list:
        if t == "tree_blossom":
            for dx, dy in ((-1, 0), (1, -1), (2, 0), (-1, -1)):
                cx, cy = x + dx, y + dy
                if 0 <= cx < W and 0 <= cy < H and ground[cy][cx] in ("cobble", "road", "path"):
                    offer(cx, cy, f"petals_{(cx + cy) % 2}", "decal")
    return [(x, y, t) for (x, y), (t, _) in sorted(out.items(), key=lambda kv: (kv[0][1], kv[0][0]))]


# ---------------------------------------------------------------- export

def load_sheet():
    meta = json.loads(SHEET.with_name("linchao_day_atlas.json").read_text(encoding="utf-8"))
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
    """Static variant per cell. Rare variants (flagstone, moss, cracks) stay rare."""
    h = cell_hash(x, y)
    if group == "cobble" and count == 7:
        r = h % 100
        worn = 40 <= x <= 58 and 14 <= y <= 28
        if r < 3:
            return 4
        if r < 9 and not worn:
            return 5
        if r < 14:
            return 3
        if worn and r < 60:
            return 6
        return (0, 1, 2)[(h >> 8) % 3]
    if group == "quay" and count == 4:
        r = h % 100
        return 2 if r < 6 else 1 if r < 14 else 3 if r < 22 else 0
    if group == "deck" and count == 4:
        return 3 if h % 100 < 12 else (h >> 8) % 3
    return h % count


ANIMATED = ("water", "shore")


def variant(groups, name, x, y, frame=0):
    if name in groups:
        names = groups[name]
        if name.startswith(ANIMATED):
            return names[frame % len(names)]
        return names[variant_index(name, x, y, len(names))]
    return name


def export(ground, bridge, overlays, prop_list, blk):
    _, groups = load_sheet()

    def resolve(t, x, y):
        if t.startswith(ANIMATED) or t not in groups:
            return t
        return variant(groups, t, x, y)
    data = {
        "width": W, "height": H, "cell": 16,
        "riverX0": 0, "riverX1": 0,
        "stage": STAGE,
        # Rows bottom to top: g grass, d grass_dark, p path, w deep sea, s shallow sea,
        # c cobble setts, r promenade/road, n sand, q quay.
        "rows": ["".join(CODES[c] for c in row) for row in ground],
        "variants": ["".join(str(variant_index(c, x, y, len(groups.get(c, [c]))) if not c.startswith("water") else 0)
                             for x, c in enumerate(row)) for y, row in enumerate(ground)],
        "bridge_tiles": [{"x": x, "y": y, "t": resolve(t, x, y)} for x, y, t in bridge],
        "overlays": [{"x": x, "y": y, "t": resolve(t, x, y)} for x, y, t in overlays],
        "props": [{"x": x, "y": y, "t": t} for x, y, t in prop_list],
        "markers": [{"name": k, "x": v[0], "y": v[1]} for k, v in MARKERS.items()],
        "blocked": ["".join(str(v) for v in row) for row in blk],
    }
    OUT_JSON.write_text(json.dumps(data, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")
    return data


# ---------------------------------------------------------------- preview

def render(ground, bridge, overlays, prop_list, frame=0, extra=None):
    """Full map at 1 px = 1 px. `extra` = list of (world_x, world_y, image)
    actor sprites (feet at world point) sorted in with the props."""
    sprites, groups = load_sheet()
    canvas = Image.new("RGBA", (W * 16, H * 16), (0, 0, 0, 255))

    def put(name, x, y, pivot=False):
        im, s = sprites[name]
        px, py = x * 16, (H - 1 - y) * 16
        if pivot:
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
    items = [(y, 0, ("prop", x, y, t)) for x, y, t in prop_list]
    for e in extra or []:
        wx, wy, im = e[:3]
        items.append((e[3] if len(e) > 3 else wy, 1, ("actor", wx, wy, im)))
    for _, _, it in sorted(items, key=lambda i: (-i[0], i[1])):
        if it[0] == "prop":
            put(it[3], it[1], it[2], pivot=True)
        else:
            _, wx, wy, im = it
            canvas.alpha_composite(im, (int(round(wx * 16 - im.width / 2)), int(round((H - wy) * 16 - im.height + 3))))
    return canvas


def day_grade(img):
    """Late-afternoon grade: warm highlights, slightly cool shadows."""
    import numpy as np
    a = np.asarray(img.convert("RGB")).astype(np.float32) / 255.0
    lum = a.mean(axis=2, keepdims=True)
    warm = np.array([1.06, 1.0, 0.9], dtype=np.float32)
    cool = np.array([0.94, 0.97, 1.05], dtype=np.float32)
    out = a * (cool + (warm - cool) * np.clip(lum * 1.6, 0, 1))
    return Image.fromarray((np.clip(out, 0, 1) * 255).astype("uint8"), "RGB")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--preview", default="")
    a = ap.parse_args()
    ground, bridge = build_grid()
    prop_list = props(ground)
    overlays = overlays_all(ground, bridge, prop_list)
    blk = blocked_grid(ground, bridge, prop_list)
    export(ground, bridge, overlays, prop_list, blk)
    print("wrote", OUT_JSON, "props", len(prop_list), "overlays", len(overlays))
    if a.preview:
        day_grade(render(ground, bridge, overlays, prop_list)).save(a.preview)
        print("preview", a.preview)


if __name__ == "__main__":
    main()
