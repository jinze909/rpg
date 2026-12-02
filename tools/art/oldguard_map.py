"""Lu Jun's old-guard camp on the tidal flats outside Linchao, at dusk (M03).

One source of truth for the M03 camp layout. Same JSON schema as
linchao_map.py (RpgStageMapData): ground code rows, digit variants,
overlays, props, markers, a "blocked" walk mask ('1' blocked) and the
stage block. Rows are listed bottom row first.

Run:  python3 tools/art/oldguard_map.py [--preview out.png]
Grid: (0,0) is the BOTTOM-LEFT cell, like Unity's Tilemap. 1 cell = 16 px.
North (high y) is the dunes, south (low y) is the sea.

Ground codes (drawn by oldguard_dusk.py; the atlas is per world):
  m wet tidal mud ("mud")        n camp sand ("sand")
  g dune grass ("grass")         d dense dune crest ("grass_dark")
  e trampled muster ground ("earth")   p the cart track from Linchao ("path")
  c shingle bank ("cobble")      s shallow water over mud ("water_shallow")
  w the dusk sea ("water_deep")

Layout, south to north:
  rows  0..~9   the sea, pulled back at low tide (deepest in the east)
  rows ~5..~13  shallows, with a tidal creek winding up into the flat (x ~30)
  rows ~10..38  the wide mud flat: pools of standing water mirroring the
                sunset, rows of bamboo net poles (west field x 9..25, east
                field x 64..92), a beached sampan, a plank walkway from the
                muster ground down to the water's edge
  rows 25..37   the muster ground (x ~40..62): three close ranks of
                veterans (rows 34..36, x 48..55) facing Lu Jun's table on its
                north edge; the player joins the west end of the front rank.
                The formation is compact so the whole roll call fits in the
                free band of the on-location dialogue (above the dialogue
                box, left of the choice column) at one camera framing.
  rows ~38..50  the camp on the upper-beach sand: a row of tents (y 46),
                cook fires between them (y 43), drying nets, laundry; the
                informant's ragged tent alone at the east edge (x 88..90)
  rows ~50..63  marram dunes; the track from Linchao comes in from the
                west edge between them at rows 41..42
"""
from __future__ import annotations

import argparse
import json
import math
import random
from collections import deque
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
WORLD = ROOT / "Assets/Game/Resources/World/OldGuardCamp"
SHEET = WORLD / "oldguard_dusk"
OUT_JSON = WORLD / "oldguard_camp_map.json"

W, H = 96, 64
# Stage canvas pixels map onto this grid exactly like Linchao's:
#   world = (originX + stageX / pxPerCell, originY + (stageY - laneY) / pxPerCell)
# Stage (0, laneY) is the centre of the muster ground.
STAGE = {"originX": 51.0, "originY": 31.0, "pxPerCell": 24.0, "laneY": 12.0,
         "farSpanSplitX": 0}
MUSTER = (51.0, 31.6, 9.6, 5.4)       # centre x, y, radius x, y
TABLE = (51, 37)                       # roll table anchor (spans x 50..52)
TRACK_ROWS = (41, 42)
TENT_ROW = 46
FIRE_ROW = 43
CREEK_X = 30
WALKWAY_X = 51

CODES = {"grass": "g", "grass_dark": "d", "path": "p", "water_deep": "w", "water_shallow": "s",
         "cobble": "c", "sand": "n", "mud": "m", "earth": "e"}

VETERAN_ROWS = (36, 35, 34)           # front rank right against the table
VETERAN_XS = tuple(range(48, 56))      # 8 per rank, shoulder to shoulder
ROLL_CALL_PLACE = (47, 36)             # the player's place: west end of the front rank


def build_markers() -> dict:
    m = {
        "camp_road": (0, 41),          # west exit back to Linchao
        "player_start": (3, 41),       # arriving from the Linchao road
        "roll_table": TABLE,           # the table itself (blocked); stand on any side
        "roll_call_place": ROLL_CALL_PLACE,  # where the player stands for the roll call
        "lu_jun": (51, 38),            # behind the table, facing the ranks
        "crippled_veteran": (49, 37),  # at the west end of the table, being paid
        "carpenter": (54, 37),         # east of the table, by the crate he leaves his purse on
        "informant_tent": (89, 41),    # door cell in front of the ragged tent
        "informant": (90, 41),         # sitting at the tent mouth by his chart
        "muster_ground": (51, 31),
        "walkway_end": (WALKWAY_X, 13),
    }
    k = 1
    for y in VETERAN_ROWS:
        for x in VETERAN_XS:
            m[f"veteran_{k}"] = (x, y)
            k += 1
    return m


MARKERS = build_markers()
# Markers that name a solid object: only a neighbour must be reachable.
OBJECT_MARKERS = {"roll_table"}
# People stand on their cells: the walk mask blocks them so the player
# cannot walk through the cast. A ranked veteran inside the formation is
# approached through the formation (see check_walkable).
ACTOR_MARKERS = {"lu_jun", "crippled_veteran", "carpenter", "informant"} | {
    k for k in MARKERS if k.startswith("veteran_")}


def stage_to_world(sx: float, sy: float) -> tuple[float, float]:
    return (STAGE["originX"] + sx / STAGE["pxPerCell"],
            STAGE["originY"] + (sy - STAGE["laneY"]) / STAGE["pxPerCell"])


def value_noise(x: float, y: float, scale: float = 6.0, salt: int = 0) -> float:
    def h(i, j):
        n = (i * 374761393 + j * 668265263 + salt * 2246822519) & 0xFFFFFFFF
        n = (n ^ (n >> 13)) * 1274126177 & 0xFFFFFFFF
        return (n & 0xFFFF) / 65535.0
    gx, gy = x / scale, y / scale
    i, j = int(math.floor(gx)), int(math.floor(gy))
    fx, fy = gx - i, gy - j
    sx, sy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    a = h(i, j) + (h(i + 1, j) - h(i, j)) * sx
    b = h(i, j + 1) + (h(i + 1, j + 1) - h(i, j + 1)) * sx
    return a + (b - a) * sy


def cell_hash(x, y, salt=0):
    n = (x * 73856093 ^ y * 19349663 ^ salt * 83492791) & 0xFFFFFFFF
    n = (n ^ (n >> 13)) * 1274126177 & 0xFFFFFFFF
    return n ^ (n >> 16)


# ---------------------------------------------------------------- ground

def deep_top(x: int) -> int:
    """Highest deep-water row; the sea lies further in toward the east."""
    v = 3 + 1.4 * math.sin(x / 7.0) + 0.9 * math.sin(x / 3.1 + 2) + max(0, x - 66) / 6.0
    return max(1, min(int(round(v)), 10))


def shallow_top(x: int) -> int:
    return deep_top(x) + 2 + int(round(2.4 * value_noise(x, 3, 4.0, 1)))


def sand_bottom(x: int) -> int:
    """Lowest sand row (the top of the mud) at column x."""
    return 38 + int(round(1.2 * math.sin(x / 5.0) + 1.4 * value_noise(x, 9, 5.0, 2)))


def dune_bottom(x: int) -> int:
    v = 50 + 1.8 * math.sin(x / 6.0 + 1) + 1.5 * value_noise(x, 5, 4.0, 3)
    if x < 18:                     # dunes crowd in on both sides of the track
        v = min(v, 44 + abs(x - 9) * 0.25)
    return int(round(v))


def creek_x(y: int) -> float:
    return CREEK_X + 2.6 * math.sin(y / 3.7) + 0.08 * (y - 10)


def in_muster(x: int, y: int) -> bool:
    cx, cy, rx, ry = MUSTER
    wob = 0.9 * (value_noise(x, y, 2.5, 4) - 0.5) + 0.3 * (value_noise(x, y, 1.3, 14) - 0.5)
    if ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2 <= 1.0 + wob:
        return True
    # the ground is open to the camp in the north, around the table
    return 47 + (y % 2) <= x <= 55 - (y % 3 == 0) and cy <= y <= sand_bottom(x)


def build_grid():
    g = [["mud" for _ in range(W)] for _ in range(H)]
    for x in range(W):
        dt, st, sb, db = deep_top(x), shallow_top(x), sand_bottom(x), dune_bottom(x)
        for y in range(H):
            if y <= dt:
                g[y][x] = "water_deep"
            elif y <= st:
                g[y][x] = "water_shallow"
            elif y < sb:
                g[y][x] = "mud"
            elif y < db:
                g[y][x] = "sand"
            else:
                n = value_noise(x, y, 5.0, 5)
                g[y][x] = "grass_dark" if n > 0.68 else "sand" if n < 0.2 else "grass"
    # the tidal creek, two cells wide, from the shallows up into the flat
    for y in range(4, 25):
        cx = creek_x(y)
        wid = 2 if y < 21 else 1
        for x in range(int(round(cx)) - 1, int(round(cx)) - 1 + wid):
            if g[y][x] in ("mud", "water_deep"):
                g[y][x] = "water_shallow"
    # a second, shorter runnel in the east field
    for y in range(6, 17):
        x = int(round(79 + 1.8 * math.sin(y / 2.9)))
        if g[y][x] == "mud":
            g[y][x] = "water_shallow"
    # the muster ground
    for y in range(20, 42):
        for x in range(36, 66):
            if in_muster(x, y) and g[y][x] in ("mud", "sand"):
                g[y][x] = "earth"
    # the shingle bank where the upper beach meets the mud
    for x in list(range(3, 36)) + list(range(64, 86)):
        sb = sand_bottom(x)
        for y in (sb - 1, sb - 2):
            if g[y][x] == "mud" and (y == sb - 1 or value_noise(x, y, 3.0, 6) > 0.55):
                g[y][x] = "cobble"
    # the track from Linchao: in from the west edge between the dunes,
    # fading into the camp sand
    for x in range(0, 19):
        r0 = TRACK_ROWS[0] - (1 if x >= 12 else 0)
        for y in (r0, r0 + 1):
            if x < 16 or cell_hash(x, y, 7) % 3:
                g[y][x] = "path"
        for y in range(TRACK_ROWS[0] - 2, TRACK_ROWS[1] + 2):
            if g[y][x] in ("grass", "grass_dark") and y in (TRACK_ROWS[0] - 1, TRACK_ROWS[1] + 1):
                g[y][x] = "sand"
    return g


def is_water(g, x, y):
    return 0 <= x < W and 0 <= y < H and g[y][x].startswith("water")


# ---------------------------------------------------------------- props

# Footprints in cells relative to the prop's anchor cell: (left, width, depth).
FOOT = {
    "tent_a": (1, 3, 2), "tent_c": (1, 3, 2), "tent_ragged": (1, 3, 2), "tent_bell": (1, 4, 2),
    "lean_to": (1, 3, 1), "roll_table": (1, 3, 1), "net_rack": (0, 2, 1), "net_line": (1, 3, 1),
    "boat_beached": (1, 3, 1), "laundry_line": (1, 3, 1), "crate_stack": (0, 2, 1),
    "driftwood_0": (0, 2, 1),
}
NO_BLOCK = {"rope_coil", "net_pile", "marram_0", "marram_1", "marram_2", "shadow_blob", "stool",
            "basket", "driftwood_1"}
TENTS = {"tent_a", "tent_c", "tent_ragged", "tent_bell", "lean_to"}
POLES = ("net_poles_0", "net_poles_1", "net_poles_2", "net_poles_3")


def footprint(t, x, y):
    if t in NO_BLOCK:
        return []
    left, w, d = FOOT.get(t, (0, 1, 1))
    if t in ("laundry_line", "net_line", "net_rack"):   # only the poles block
        return [(x - left, y), (x - left + w - 1, y)] + ([(x, y)] if t == "net_line" else [])
    return [(x - left + i, y + j) for i in range(w) for j in range(max(1, d))]


def props(g):
    rng = random.Random(303)
    p = []
    # --- the muster ground: Lu Jun's table, the purse crate, the old flag
    p += [(TABLE[0], TABLE[1], "roll_table"), (55, 37, "crate_purse"), (47, 37, "banner_pole"),
          (49, 38, "lantern_post"), (46, 38, "water_jar"), (50, 39, "stool"), (56, 38, "crate"), (57, 38, "basket")]
    # --- the tent row
    tents = ((20, "tent_a"), (26, "tent_c"), (32, "lean_to"), (38, "tent_a"), (44, "tent_c"),
             (51, "tent_bell"), (59, "tent_a"), (65, "lean_to"), (71, "tent_c"), (77, "tent_a"),
             (83, "tent_c"))
    for x, t in tents:
        p.append((x, TENT_ROW, t))
    # cook fires between the tents: braziers the runtime lights, two low
    # stone-ring fires with pots, stools and kit around them
    for x in (23, 41, 62, 74):
        p += [(x, FIRE_ROW, "brazier"), (x + 1, FIRE_ROW, "cook_pot"), (x - 1, FIRE_ROW - 1, "stool")]
    for x in (35, 80):
        p += [(x, FIRE_ROW, "cookfire"), (x + 1, FIRE_ROW - 1, "stool"), (x - 1, FIRE_ROW, "water_jar")]
    p += [(18, 44, "crate_stack"), (24, 45, "barrel"), (29, 44, "sacks"), (30, 45, "water_jar"),
          (36, 45, "basket"), (42, 45, "net_pile"), (47, 44, "barrel"), (48, 45, "crate_marked"),
          (55, 45, "crate"), (56, 44, "rope_coil"), (61, 45, "sacks"), (68, 44, "crate_stack"),
          (69, 45, "barrel"), (75, 45, "net_pile"), (81, 45, "water_jar"), (86, 45, "crate"),
          (86, 44, "barrel")]
    # laundry and drying nets along the front of the camp
    p += [(28, 40, "laundry_line"), (68, 40, "laundry_line"), (60, 48, "laundry_line")]
    p += [(12, 39, "net_rack"), (37, 40, "net_line"), (63, 41, "net_rack"), (80, 40, "net_line"),
          (16, 39, "net_pile"), (17, 43, "lantern_post"), (34, 39, "rope_coil"), (75, 39, "rope_coil"), (84, 39, "basket")]
    # --- the informant's ragged tent, alone at the east edge
    p += [(89, 42, "tent_ragged"), (91, 41, "chart_crate"), (92, 42, "lantern_post"), (93, 41, "driftwood_1"),
          (87, 41, "net_pile")]
    # --- driftwood and boats on the upper beach and flat
    p += [(6, 38, "driftwood_0"), (43, 41, "driftwood_1"), (92, 37, "driftwood_0"),
          (39, 16, "boat_beached"), (40, 15, "basket"), (61, 21, "boat_beached"),
          (86, 30, "driftwood_1"), (21, 33, "basket")]
    # --- rows of bamboo net poles running out toward the sea
    taken = set()
    for (x, y, t) in p:
        taken.update(footprint(t, x, y))
    taken.update((WALKWAY_X, y) for y in range(10, 26))

    def pole_line(x0, y_top, slope, salt):
        y = y_top
        while y > deep_top(int(round(x0))) + 1:
            x = int(round(x0 + slope * (y_top - y)))
            h = cell_hash(x, y, salt)
            if h % 11 and (x, y) not in taken and not in_muster(x, y) and 0 <= x < W:
                p.append((x, y, POLES[(h >> 4) % 4]))
                taken.add((x, y))
            y -= 3 if h % 4 else 4
    for i, x0 in enumerate((9, 14, 19, 24)):
        pole_line(x0, 30 - (i % 2) * 2, 0.0, 10 + i)
    for i, x0 in enumerate((65, 70, 75, 80, 85, 90)):
        pole_line(x0, 30 - (i % 3), 0.18, 20 + i)
    # a few lone poles nearer the camp, where nets are mended at low tide
    for (x, y) in ((33, 30), (36, 27), (66, 33), (70, 35), (3, 26), (4, 20)):
        if (x, y) not in taken and g[y][x] == "mud":
            p.append((x, y, POLES[cell_hash(x, y) % 4]))
    # --- marram tufts along the dune foot and on the dunes (non-blocking)
    for _ in range(170):
        x, y = rng.randrange(0, W), rng.randrange(44, H)
        if g[y][x] in ("grass", "grass_dark") and (x, y) not in taken:
            if any(g[yy][x] == "path" for yy in range(max(0, y - 1), min(H, y + 2))):
                continue
            p.append((x, y, f"marram_{rng.randrange(3)}"))
            taken.add((x, y))
    for (x, y) in ((26, 54), (44, 56), (71, 53), (88, 57), (12, 50)):
        p.append((x, y, "driftwood_0" if x % 2 == 0 else "driftwood_1"))
    return p


def blocked_grid(g, prop_list):
    blk = [[0] * W for _ in range(H)]
    for y in range(H):
        for x in range(W):
            if g[y][x] == "water_deep":
                blk[y][x] = 1
            elif g[y][x] == "water_shallow":
                # wading is fine in the creek and the near shallows; not out
                # toward the deep water
                if any(is_water(g, x + dx, y + dy) and g[y + dy][x + dx] == "water_deep"
                       for dx in (-2, -1, 0, 1, 2) for dy in (-2, -1, 0, 1, 2)):
                    blk[y][x] = 1
    for (x, y, t) in prop_list:
        for (cx, cy) in footprint(t, x, y):
            if 0 <= cx < W and 0 <= cy < H:
                blk[cy][cx] = 1
    for name in ACTOR_MARKERS:
        x, y = MARKERS[name]
        blk[y][x] = 1
    # keep the camera off the far dune crest: the top rows are scenery
    for y in range(H - 3, H):
        for x in range(W):
            blk[y][x] = 1
    return blk


def reachable(blk, start):
    seen = {start}
    q = deque([start])
    while q:
        x, y = q.popleft()
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            nx, ny = x + dx, y + dy
            if 0 <= nx < W and 0 <= ny < H and not blk[ny][nx] and (nx, ny) not in seen:
                seen.add((nx, ny))
                q.append((nx, ny))
    return seen


def check_walkable(blk):
    """Every place marker stands on a reachable cell with room around it;
    every object and person (blocked) has a reachable neighbour, a ranked
    veteran through its formation. Raises with the offending markers."""
    start = MARKERS["player_start"]
    assert not blk[start[1]][start[0]], "player_start is blocked"
    seen = reachable(blk, start)
    sides = ((1, 0), (-1, 0), (0, 1), (0, -1))
    ranks = {MARKERS[k] for k in MARKERS if k.startswith("veteran_")}

    def formation(cell):
        # the ranked veterans connected to this one, shoulder to shoulder
        group, todo = {cell}, [cell]
        while todo:
            cx, cy = todo.pop()
            for dx, dy in sides:
                n = (cx + dx, cy + dy)
                if n in ranks and n not in group:
                    group.add(n)
                    todo.append(n)
        return group

    bad = []
    for name, (x, y) in MARKERS.items():
        if name in OBJECT_MARKERS or name in ACTOR_MARKERS:
            if (x, y) in ranks:
                cells = formation((x, y))
            elif name in OBJECT_MARKERS:
                cells = set(footprint(name, x, y)) | {(x, y)}
            else:
                cells = {(x, y)}
            if not blk[y][x]:
                bad.append(name + " (actor not blocked)" if name in ACTOR_MARKERS else name)
            elif not any((cx + dx, cy + dy) in seen for cx, cy in cells for dx, dy in sides):
                bad.append(name)
        elif (x, y) not in seen:
            bad.append(name)
        # and the cells around an actor are reachable too (room to talk)
        elif not any((x + dx, y + dy) in seen for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
            bad.append(name + " (boxed in)")
    if bad:
        raise AssertionError("unreachable markers: " + ", ".join(bad))
    return seen


# ---------------------------------------------------------------- overlays

SIDES = (("n", (0, 1)), ("s", (0, -1)), ("e", (1, 0)), ("w", (-1, 0)))
PRIORITY = ["planks", "shore", "lip", "fringe", "scorch", "pool", "decal", "shade"]


def overlays_all(g, prop_list):
    out = {}

    def offer(x, y, t, kind):
        if not (0 <= x < W and 0 <= y < H):
            return
        cur = out.get((x, y))
        if cur is None or PRIORITY.index(kind) < PRIORITY.index(cur[1]):
            out[(x, y)] = (t, kind)

    def var(group, x, y, n):
        return f"{group}_{cell_hash(x, y, 9) % n}"

    for y in range(H):
        for x in range(W):
            here = g[y][x]
            for side, (dx, dy) in SIDES:
                nx, ny = x + dx, y + dy
                if not (0 <= nx < W and 0 <= ny < H):
                    continue
                there = g[ny][nx]
                if here.startswith("water"):
                    if not there.startswith("water"):
                        offer(x, y, f"shore_{side}", "shore")
                    continue
                if here in ("mud", "earth", "cobble") and there == "sand":
                    offer(x, y, var(f"sandlip_{side}", x, y, 2), "lip")
                elif here == "earth" and there == "mud":
                    offer(x, y, f"mudlip_{side}", "lip")
                elif here in ("sand", "path") and there in ("grass", "grass_dark"):
                    offer(x, y, var(f"fringe_{side}", x, y, 2), "fringe")
                elif here == "grass_dark" and there == "grass":
                    offer(x, y, f"blend_{side}", "fringe")
    # pools of standing water in the flat, 4-bit autotiled
    pool = set()
    for y in range(H):
        for x in range(W):
            if g[y][x] != "mud" or y > 32:
                continue
            n = value_noise(x, y, 4.5, 11) + 0.25 * value_noise(x, y, 1.7, 12)
            near_sea = max(0.0, (22 - y) / 22.0) * 0.12
            if n + near_sea > 0.86 and not (WALKWAY_X - 1 <= x <= WALKWAY_X + 1):
                pool.add((x, y))
    # smooth the shapes: drop spurs, fill notches
    for _ in range(2):
        nb = lambda x, y: sum((x + dx, y + dy) in pool for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))  # noqa: E731
        drop = {c for c in pool if nb(*c) <= 1}
        add = {(x + dx, y + dy) for (x, y) in pool for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))
               if (x + dx, y + dy) not in pool and nb(x + dx, y + dy) >= 3
               and 0 <= y + dy < H and 0 <= x + dx < W and g[y + dy][x + dx] == "mud"}
        pool = (pool - drop) | add
    for (x, y) in pool:
        mask = sum(bit for bit, (dx, dy) in ((1, (0, 1)), (2, (1, 0)), (4, (0, -1)), (8, (-1, 0)))
                   if (x + dx, y + dy) in pool)
        offer(x, y, f"pool_{mask}", "pool")
    # the plank walkway from the muster ground down to the water's edge,
    # and a plank ford across the creek on the way to the west field
    y = 26
    while y >= 11:
        if g[y][WALKWAY_X] in ("mud", "earth"):
            offer(WALKWAY_X, y, f"planks_v_{y % 2}", "planks")
        y -= 1
    for x in range(int(round(creek_x(17))) - 2, int(round(creek_x(17))) + 2):
        offer(x, 17, f"planks_h_{x % 2}", "planks")
    # scorched sand under every fire
    for (x, y, t) in prop_list:
        if t in ("brazier", "cookfire"):
            offer(x, y, "scorch", "scorch")
    # tide-line wrack, footprints, shells
    rng = random.Random(55)
    for y in range(H):
        for x in range(W):
            here = g[y][x]
            r = rng.random()
            if here == "mud" and any(is_water(g, x + dx, y + dy) for dx, dy in ((0, -1), (1, 0), (-1, 0))):
                if r < 0.35:
                    offer(x, y, f"wrack_{rng.randrange(2)}", "decal")
            elif here == "mud" and value_noise(x, y, 3.5, 31) > 0.6 and r < 0.75:
                offer(x, y, f"sheen_{cell_hash(x, y, 4) % 3}", "decal")
            elif here == "sand" and r < 0.04:
                offer(x, y, f"shells_{rng.randrange(2)}", "decal")
    # footprint trails: road -> camp, camp -> muster, muster -> both pole fields
    def trail(points, kind):
        for (ax, ay), (bx, by) in zip(points, points[1:]):
            n = max(abs(bx - ax), abs(by - ay))
            for k in range(0, n + 1, 2):
                x = int(round(ax + (bx - ax) * k / n))
                y = int(round(ay + (by - ay) * k / n))
                if 0 <= x < W and 0 <= y < H:
                    surf = "prints_mud" if g[y][x] in ("mud", "earth") else "prints_sand"
                    if g[y][x] in ("mud", "earth", "sand"):
                        offer(x, y, f"{surf}_{(x + y) % 2}", "decal")
    trail([(16, 41), (30, 41), (44, 39), (49, 36)], "camp")
    trail([(44, 30), (36, 27), (27, 25), (20, 22)], "west")
    trail([(58, 30), (66, 27), (73, 24), (80, 20)], "east")
    trail([(87, 39), (80, 36), (62, 34)], "informant")
    # long dusk shadows fall east of the tents; contact shadows under kit
    for (x, y, t) in prop_list:
        if t in TENTS:
            left, w, d = FOOT[t]
            sx = x - left + w
            for yy in range(y, y + d):
                offer(sx, yy, "shade_long_e", "shade")
                offer(sx + 1, yy, "shade_long_e2", "shade")
        elif t in ("barrel", "crate", "crate_marked", "crate_purse", "water_jar", "sacks", "cook_pot",
                   "chart_crate", "roll_table", "basket", "banner_pole") or t in POLES:
            offer(x, y, "shade_blob", "shade")
    return [(x, y, t) for (x, y), (t, _) in sorted(out.items(), key=lambda kv: (kv[0][1], kv[0][0]))]


# ---------------------------------------------------------------- variants

def variant_index(group, x, y, count):
    """Static variant per cell, clustered by noise so the flat reads as
    wetter toward the sea and drier toward the camp, never as a stamp."""
    h = cell_hash(x, y)
    if group == "mud" and count == 8:
        wet = value_noise(x, y, 5.0, 21) + max(0.0, (24 - y) / 40.0)
        rip = value_noise(x, y, 7.0, 22)
        r = h % 100
        if y >= 31 and value_noise(x, y, 4.0, 23) + (y - 31) * 0.06 > 0.62:
            return 6                                   # drying crust under the camp
        if r < 4:
            return 7                                   # wrack
        if r < 10:
            return 5                                   # crab holes
        if rip > 0.68 and r < 75:
            return 4                                   # ripple bands
        if wet > 0.72:
            return 2 + (h >> 8) % 2
        if wet > 0.58 and r < 40:
            return 2 + (h >> 8) % 2
        return (h >> 8) % 2
    return h % count


def load_sheet():
    meta = json.loads(SHEET.with_name("oldguard_dusk_atlas.json").read_text(encoding="utf-8"))
    img = Image.open(SHEET.with_suffix(".png")).convert("RGBA")
    sprites, groups = {}, {}
    for s in meta["sprites"]:
        top = meta["height"] - s["y"] - s["h"]
        sprites[s["name"]] = (img.crop((s["x"], top, s["x"] + s["w"], top + s["h"])), s)
        groups.setdefault(s["group"], []).append(s["name"])
    return sprites, groups


ANIMATED = ("water", "shore")


def ground_sprite(groups, code, x, y, frame=0):
    names = groups[code]
    if code.startswith("water"):
        return names[frame % len(names)]
    return names[variant_index(code, x, y, len(names))]


def overlay_sprite(groups, t, frame=0):
    if t.startswith(ANIMATED) and t in groups:
        names = groups[t]
        return names[frame % len(names)]
    return t


def export(g, overlays, prop_list, blk):
    sprites, groups = load_sheet()
    for (_, _, t) in overlays:
        assert overlay_sprite(groups, t) in sprites, "missing overlay sprite " + t
    for (_, _, t) in prop_list:
        assert t in sprites, "missing prop sprite " + t
    data = {
        "width": W, "height": H, "cell": 16,
        "riverX0": 0, "riverX1": 0,
        "stage": STAGE,
        "rows": ["".join(CODES[c] for c in row) for row in g],
        "variants": ["".join(str(variant_index(c, x, y, len(groups[c])) if not c.startswith("water") else 0)
                             for x, c in enumerate(row)) for y, row in enumerate(g)],
        "bridge_tiles": [],
        "overlays": [{"x": x, "y": y, "t": t} for x, y, t in overlays],
        "props": [{"x": x, "y": y, "t": t} for x, y, t in prop_list],
        "markers": [{"name": k, "x": v[0], "y": v[1]} for k, v in MARKERS.items()],
        "blocked": ["".join(str(v) for v in row) for row in blk],
    }
    for row in data["variants"]:
        assert all(ch.isdigit() for ch in row)
    OUT_JSON.write_text(json.dumps(data, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")
    return data


# ---------------------------------------------------------------- preview

def render(g, overlays, prop_list, frame=0, extra=None):
    """Full map at 1 px = 1 px. `extra` = list of (world_x, world_y, image[, sort_y])
    actor sprites (feet at world point) sorted in with the props. Braziers
    get the runtime's flame 0.72 cells above their feet."""
    sprites, groups = load_sheet()
    canvas = Image.new("RGBA", (W * 16, H * 16), (0, 0, 0, 255))

    def put_cell(name, x, y):
        canvas.alpha_composite(sprites[name][0], (x * 16, (H - 1 - y) * 16))

    def put_prop(name, wx, wy):
        im, s = sprites[name]
        px = int(round(wx * 16 - s["pivotX"] * s["w"]))
        py = int(round((H - wy) * 16 - s["h"] + s["pivotY"] * s["h"]))
        canvas.alpha_composite(im, (px, py))

    for y in range(H):
        for x in range(W):
            put_cell(ground_sprite(groups, g[y][x], x, y, frame), x, y)
    for x, y, t in overlays:
        put_cell(overlay_sprite(groups, t, frame), x, y)
    items = [(y, 0, ("prop", x, y, t)) for x, y, t in prop_list]
    for e in extra or []:
        wx, wy, im = e[:3]
        items.append((e[3] if len(e) > 3 else wy, 1, ("actor", wx, wy, im)))
    flames = groups.get("flame", [])
    for _, _, it in sorted(items, key=lambda i: (-i[0], i[1])):
        if it[0] == "prop":
            _, x, y, t = it
            put_prop(t, x + 0.5, y)
            if t == "brazier" and flames:
                put_prop(flames[(frame + x) % len(flames)], x + 0.5, y + 0.72)
        else:
            _, wx, wy, im = it
            canvas.alpha_composite(im, (int(round(wx * 16 - im.width / 2)), int(round((H - wy) * 16 - im.height))))
    return canvas


def build_all():
    g = build_grid()
    prop_list = props(g)
    overlays = overlays_all(g, prop_list)
    blk = blocked_grid(g, prop_list)
    return g, prop_list, overlays, blk


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--preview", default="")
    a = ap.parse_args()
    g, prop_list, overlays, blk = build_all()
    seen = check_walkable(blk)
    export(g, overlays, prop_list, blk)
    walk = sum(1 for row in blk for v in row if not v)
    print("wrote", OUT_JSON, "props", len(prop_list), "overlays", len(overlays),
          "walkable", walk, "reachable", len(seen))
    if a.preview:
        render(g, overlays, prop_list).save(a.preview)
        print("preview", a.preview)


if __name__ == "__main__":
    main()
