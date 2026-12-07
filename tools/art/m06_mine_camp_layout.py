"""Red Salt mine camp (M06): one source of truth for its dressing.

Run:  python3 tools/art/m06_mine_camp_layout.py [--preview out.png]

Writes Assets/Game/Runtime/Story/Main/M06/M06MineCampDressing.cs, which
M06MineCampMapLayout.Build() applies after carving its rooms, corridors,
pillars, drains and torches. The dressing furnishes the camp with the
Old Guard dusk atlas (Resources/World/OldGuardCamp): lean-to shelters for
the shift bunks, crate stacks and chart crates for the supply stacks, the
escort schedule table and a guard tent at the checkpost, cookfires,
braziers, lantern posts, banner poles, laundry lines, sacks and barrels,
and evacuation tents in the upper gallery. A decor footprint blocks its
tiles (RpgTileKind.Footprint, drawn like plain floor).

This script ports M06MineCampMapLayout.Build() (keep the two in step) and
checks what the M06 scene and its tests rely on: every trigger, light,
district centre and the spawn reachable from the spawn by a 2x2 party, the
seven connector corridors fully open, the scripted walk (east along row
12 to x 50, north up column 50 to row 36, east to x 54) and the placement
tiles the tests use, decor only on open floor, no overlapping footprints.
Grid: (0,0) is the BOTTOM-LEFT cell, like Unity. 1 cell = 16 px.
"""
from __future__ import annotations

import argparse
import json
from collections import deque
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT_CS = ROOT / "Assets/Game/Runtime/Story/Main/M06/M06MineCampDressing.cs"
SKIN = ROOT / "Assets/Game/Resources/World/Skins/underground_skin"
ATLAS = ROOT / "Assets/Game/Resources/World/OldGuardCamp/oldguard_dusk"

KINDS = ["FloorPlain", "FloorCracked", "FloorPuddle", "FloorMoss", "WallTop", "WallGrating",
         "WallCorner", "WallMoss", "GateClosed", "GateOpen", "BellPedestal", "WetClothSpot",
         "WallTorch", "ExtractionHatch", "Rubble", "FloorDrain", "Footprint"]
K = {k: i for i, k in enumerate(KINDS)}
WALK = {"FloorPlain", "FloorCracked", "FloorPuddle", "FloorMoss", "GateOpen", "BellPedestal",
        "WetClothSpot", "ExtractionHatch", "FloorDrain", "GateClosed"}  # gate open in M06
W, H = 96, 64
SPAWN = (14, 12)

t = [[K["WallTop"]] * H for _ in range(W)]
OPS: list[tuple] = []
decor: list[tuple] = []
ground_before: dict = {}


def u32(v):
    return v & 0xFFFFFFFF


def floor_hash(x, y, salt):
    n = u32(x * 374761393 + y * 668265263 + salt * 1442695041)
    n = u32((n ^ (n >> 13)) * 1274126177)
    n ^= n >> 16
    return n % 100


def walk(x, y):
    return KINDS[t[x][y]] in WALK


PROFILES = {"Dry": (3, 0, 0, 1), "Entry": (7, 1, 0, 2), "Checkpost": (5, 0, 0, 3),
            "Wet": (2, 9, 7, 4), "Gallery": (6, 0, 4, 5)}


def carve(x0, y0, w, h, profile):
    cracked, puddle, moss, salt = PROFILES[profile]
    for x in range(x0, x0 + w):
        for y in range(y0, y0 + h):
            roll = floor_hash(x, y, salt)
            t[x][y] = K["FloorCracked" if roll < cracked else "FloorPuddle" if roll < cracked + puddle
                        else "FloorMoss" if roll < cracked + puddle + moss else "FloorPlain"]


def patch(cx, cy, r, kind, percent, salt):
    for x in range(int(cx - r), int(cx + r) + 1):
        for y in range(int(cy - r), int(cy + r) + 1):
            if 0 <= x < W and 0 <= y < H and (x - cx) ** 2 + (y - cy) ** 2 <= r * r and walk(x, y) \
                    and floor_hash(x, y, salt) < percent:
                t[x][y] = K[kind]


def rect(x0, y0, w, h, kind):
    for x in range(x0, x0 + w):
        for y in range(y0, y0 + h):
            t[x][y] = K[kind]


PILLARS = [(41, 30), (46, 30), (61, 30), (66, 30), (41, 40), (46, 40), (61, 40), (66, 40)]
CHECKPOST_POSTS = [(37, 7), (45, 7), (53, 7), (59, 7), (37, 15), (45, 15), (53, 15), (59, 15)]
GALLERY_POSTS = [(41, 54), (47, 54), (65, 54), (71, 54)]
GATE_POSTS = [(10, 8), (19, 8)]
RUBBLE = [(7, 7), (8, 7), (7, 8), (6, 16), (6, 15), (7, 16), (25, 16), (26, 16), (26, 15),
          (6, 26), (7, 26), (6, 27), (30, 26), (31, 26), (31, 27), (6, 41), (7, 41),
          (38, 26), (39, 26), (38, 27), (69, 45), (68, 45), (69, 44), (38, 45), (39, 45),
          (69, 38), (69, 39), (69, 8), (70, 8), (88, 25), (89, 25), (89, 24), (89, 8), (89, 9),
          (36, 50), (37, 50), (36, 51), (79, 59), (78, 59), (79, 58), (79, 50), (78, 50)]
SUMP = [(55, 37), (56, 37), (53, 38), (55, 38)]
TORCHES = [(13, 18), (18, 18), (47, 18), (52, 18), (78, 26), (51, 46), (56, 46), (57, 60),
           (59, 60), (36, 36), (33, 36), (67, 14), (31, 14)]
HATCHES = [(86, 23), (87, 23), (40, 57), (76, 57)]
WET_CLOTH = [(12, 29), (27, 36), (9, 36)]
BELL = (18, 39)
TRIGGERS = [(54, 36), (42, 12), (56, 12), (78, 16), (62, 34), (18, 34)]
LIGHTS = [(14, 17), (48, 17), (78, 24), (54, 44), (58, 58)]
DISTRICTS = [(6, 6, 22, 12), (34, 6, 28, 12), (68, 8, 22, 18), (6, 26, 26, 16), (38, 26, 32, 20),
             (36, 50, 44, 10)]
CORRIDORS = [(27, 10, 8, 4), (61, 10, 8, 4), (14, 17, 4, 10), (31, 32, 8, 4), (48, 17, 4, 10),
             (68, 25, 4, 4), (52, 45, 4, 6)]
# Tiles the M06 tests place the player on, and the scripted live walk.
PLACED = [(26, 8), (26, 12), (30, 12), (42, 12), (54, 36)]
ROUTE = [("row", 12, 14, 50), ("col", 50, 12, 36), ("row", 36, 50, 54)]


def build_base():
    """Port of M06MineCampMapLayout.Build() up to its dressing call."""
    carve(6, 6, 22, 12, "Entry"); carve(34, 6, 28, 12, "Checkpost"); carve(68, 8, 22, 18, "Dry")
    carve(6, 26, 26, 16, "Dry"); carve(38, 26, 32, 20, "Wet"); carve(36, 50, 44, 10, "Gallery")
    for c in CORRIDORS:
        carve(*c, "Entry")
    for p in [(54, 37, 6.5, "FloorPuddle", 30, 11), (41, 43, 4.5, "FloorMoss", 55, 12),
              (66, 28, 4.0, "FloorMoss", 50, 13), (66, 43, 4.0, "FloorPuddle", 40, 14),
              (41, 28, 3.5, "FloorPuddle", 35, 15), (9, 10, 3.5, "FloorCracked", 45, 16),
              (24, 15, 3.0, "FloorCracked", 40, 17), (86, 12, 3.0, "FloorCracked", 40, 18),
              (44, 58, 4.0, "FloorMoss", 45, 19), (74, 52, 3.5, "FloorMoss", 40, 20)]:
        patch(*p)
    for x in range(1, W - 1):
        for y in range(1, H - 1):
            if KINDS[t[x][y]] == "WallTop" and walk(x, y - 1):
                t[x][y] = K["WallMoss" if (x + y) % 5 == 0 else "WallGrating"]
    for (x, y) in PILLARS + CHECKPOST_POSTS + GALLERY_POSTS + GATE_POSTS:
        rect(x, y, 2, 2, "WallCorner")
    rect(52, 39, 5, 3, "WallGrating")  # pump housing
    for (x, y) in RUBBLE:
        t[x][y] = K["Rubble"]
    for (x, y) in SUMP:
        t[x][y] = K["FloorPuddle"]
    for x in range(40, 55):
        t[x][37] = K["FloorDrain"]
    for x in range(62, 70):
        t[x][36] = K["FloorDrain"]
    t[54][38] = K["FloorDrain"]
    for (x, y) in TORCHES:
        t[x][y] = K["WallTorch"]
    for y in range(10, 14):
        t[30][y] = K["GateOpen"]
        t[64][y] = K["GateOpen"]
    for (x, y) in HATCHES:
        t[x][y] = K["ExtractionHatch"]
    for (x, y) in WET_CLOTH:
        t[x][y] = K["WetClothSpot"]
    t[BELL[0]][BELL[1]] = K["BellPedestal"]


def D(name, x, y, w=0, h=0):
    OPS.append((name, x, y, w, h))
    decor.append((name, x, y, w, h))
    for xx in range(x, x + w):
        for yy in range(y, y + h):
            ground_before.setdefault((xx, yy), KINDS[t[xx][yy]])
            t[xx][yy] = K["Footprint"]


def design():
    # ---- south gate: a guard lean-to and stores along the walls, the
    # banner by the barracks passage, a cookfire for the night watch
    D("lean_to", 6, 14, 3, 1); D("crate_stack", 9, 15, 2, 1); D("banner_pole", 12, 16, 1, 1)
    D("lantern_post", 19, 16, 1, 1); D("crate_stack", 21, 15, 2, 1); D("sacks", 23, 15, 1, 1)
    D("barrel", 24, 14, 1, 1); D("cookfire", 23, 6, 2, 1); D("crate", 26, 6, 1, 1)
    D("sacks", 7, 10, 1, 1); D("barrel", 6, 12, 1, 1)
    # ---- escort checkpost: the schedule table, a guard tent, braziers
    D("roll_table", 40, 8, 3, 1); D("chart_crate", 43, 8, 1, 1); D("brazier", 39, 15, 1, 1)
    D("tent_a", 55, 15, 3, 1); D("brazier", 51, 7, 1, 1); D("crate_stack", 56, 7, 2, 1)
    D("banner_pole", 35, 16, 1, 1); D("lantern_post", 47, 15, 1, 1); D("sacks", 34, 6, 1, 1)
    # ---- supply ledger & salt yard: the four supply stacks, ledger crates
    for (x, y) in ((73, 19), (83, 19), (83, 11), (73, 14)):
        D("crate_stack", x, y, 2, 2); D("chart_crate", x + 2, y, 1, 1); D("sacks", x + 2, y + 1, 1, 1)
    D("lean_to", 69, 22, 3, 1); D("barrel", 87, 9, 1, 1); D("barrel", 88, 13, 1, 1)
    D("crate_purse", 79, 9, 1, 1); D("lantern_post", 76, 22, 1, 1); D("net_rack", 86, 16, 2, 1)
    # ---- shift barracks: lean-to shelters on the six bunks, a cookfire,
    # laundry for the wet shift
    for (x, y), name in zip(((8, 37), (21, 37), (26, 37), (8, 30), (21, 30), (26, 30)),
                            ("lean_to", "tent_ragged", "lean_to", "tent_c", "lean_to", "tent_ragged")):
        D(name, x, y, 3, 1); D("sacks" if x != 21 else "barrel", x + 3, y, 1, 1)
    D("laundry_line", 10, 33, 3, 1); D("cookfire", 23, 34, 2, 1); D("crate", 29, 40, 1, 1)
    D("lantern_post", 13, 40, 1, 1)
    # ---- main pump hall: tool racks and stores in the corners, lanterns
    D("crate_stack", 39, 28, 2, 1); D("barrel", 39, 32, 1, 1); D("net_rack", 39, 43, 2, 1)
    D("lantern_post", 44, 44, 1, 1); D("lantern_post", 64, 44, 1, 1); D("sacks", 67, 27, 1, 1)
    D("crate", 68, 32, 1, 1); D("crate_stack", 66, 43, 2, 1); D("barrel", 58, 43, 1, 1)
    # ---- upper gallery: evacuation tents, braziers and banners
    D("tent_bell", 51, 56, 4, 1); D("tent_a", 60, 56, 3, 1); D("tent_c", 44, 57, 3, 1)
    D("tent_ragged", 68, 57, 3, 1); D("brazier", 49, 52, 1, 1); D("brazier", 63, 52, 1, 1)
    D("banner_pole", 38, 58, 1, 1); D("banner_pole", 77, 54, 1, 1); D("crate_stack", 73, 51, 2, 1)
    D("sacks", 39, 51, 1, 1); D("barrel", 75, 58, 1, 1)


def validate():
    problems = []
    for (n, x, y, w, h) in decor:
        for xx in range(x, x + w):
            for yy in range(y, y + h):
                if ground_before[(xx, yy)] not in WALK:
                    problems.append(("decor off the floor", n, (xx, yy), ground_before[(xx, yy)]))
    owner = {}
    for i, (n, x, y, w, h) in enumerate(decor):
        for xx in range(x, x + w):
            for yy in range(y, y + h):
                if (xx, yy) in owner and owner[(xx, yy)] != i:
                    problems.append(("overlap", decor[i][:3], decor[owner[(xx, yy)]][:3]))
                owner[(xx, yy)] = i
    seen = {SPAWN}
    q = deque([SPAWN])
    while q:
        x, y = q.popleft()
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            n = (x + dx, y + dy)
            if 0 <= n[0] < W and 0 <= n[1] < H and n not in seen and walk(*n):
                seen.add(n)
                q.append(n)

    def fits(x, y):
        return all(0 <= x + dx < W and 0 <= y + dy < H and walk(x + dx, y + dy)
                   for dx in (0, 1) for dy in (0, 1))
    party = set()
    q = deque()
    for dx in (0, 1):
        for dy in (0, 1):
            s = (SPAWN[0] - dx, SPAWN[1] - dy)
            if fits(*s) and s not in party:
                party.add(s)
                q.append(s)
    while q:
        x, y = q.popleft()
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            n = (x + dx, y + dy)
            if n not in party and fits(*n):
                party.add(n)
                q.append(n)
    anchors = [SPAWN] + TRIGGERS + LIGHTS + [(x + w // 2, y + h // 2) for (x, y, w, h) in DISTRICTS]
    for a in anchors:
        if a not in seen:
            problems.append(("unreachable", a))
        if not any((a[0] - dx, a[1] - dy) in party for dx in (0, 1) for dy in (0, 1)):
            problems.append(("party cannot stand", a))
    for (x0, y0, w, h) in CORRIDORS:
        for x in range(x0, x0 + w):
            for y in range(y0, y0 + h):
                if (x, y) not in seen:
                    problems.append(("corridor blocked", (x, y)))
    for p in PLACED:
        if not walk(*p):
            problems.append(("placement tile blocked", p))
    for kind, a, b0, b1 in ROUTE:
        for b in range(b0, b1 + 1):
            x, y = (b, a) if kind == "row" else (a, b)
            if not walk(x, y):
                problems.append(("route blocked", kind, a, b))
    walkable = {(x, y) for x in range(W) for y in range(H) if walk(x, y)}
    if walkable - seen:
        problems.append(("isolated", sorted(walkable - seen)[:8]))
    atlas = {s["name"] for s in json.loads((ATLAS.parent / (ATLAS.name + "_atlas.json")).read_text())["sprites"]}
    for n, *_ in decor:
        if n not in atlas:
            problems.append(("unknown sprite", n))
    if problems:
        raise SystemExit("layout problems: %r" % problems[:12])


def emit_csharp():
    lines = [f'            Decor(t, decor, "{n}", {x}, {y}, {w}, {h});' for (n, x, y, w, h) in OPS]
    body = "\n".join(lines)
    OUT_CS.write_text(f"""// <auto-generated>
// Generated by tools/art/m06_mine_camp_layout.py: edit the script, not this file.
// </auto-generated>
using System.Collections.Generic;

namespace Rpg.Runtime
{{
    /// <summary>
    /// The M06 mine camp's furnishings (Old Guard dusk atlas): shelters on
    /// the shift bunks, the supply stacks, the escort table and guard tent,
    /// cookfires, braziers, lanterns and the gallery's evacuation tents, with
    /// the floor tiles their footprints block. Applied by
    /// M06MineCampMapLayout.Build() after its rooms are carved.
    /// </summary>
    internal static class M06MineCampDressing
    {{
        internal static void Apply(RpgTileKind[,] t, List<RpgMapDecor> decor)
        {{
{body}
        }}

        private static void Decor(RpgTileKind[,] t, List<RpgMapDecor> decor,
            string sprite, int x, int y, int width, int height)
        {{
            decor.Add(new RpgMapDecor(sprite, x, y, width, height));
            for (int fx = x; fx < x + width; fx++)
                for (int fy = y; fy < y + height; fy++)
                    t[fx, fy] = RpgTileKind.Footprint;
        }}
    }}
}}
""", encoding="utf-8")


def preview(path):
    from PIL import Image
    skin = json.loads((SKIN.parent / (SKIN.name + ".json")).read_text())
    sheet = Image.open(str(SKIN) + ".png").convert("RGBA")
    groups = {}
    for s in skin["sprites"]:
        groups.setdefault(s["group"], []).append(
            sheet.crop((s["x"], sheet.height - s["y"] - 16, s["x"] + 16, sheet.height - s["y"])))
    rare = {r["group"]: r["from"] for r in skin["rare"]}
    walls = set(skin["walls"])
    faces = {f["wall"]: f["face"] for f in skin["faces"]}

    def pick(g, x, y):
        v = groups[g]
        n = rare.get(g, len(v))
        h = ((x * 73856093) & 0xFFFFFFFF) ^ ((y * 19349663) & 0xFFFFFFFF)
        h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
        h ^= h >> 16
        if n < len(v) and h % 100 < 8:
            return v[n + ((h >> 8) % (len(v) - n))]
        return v[(h >> 8) % max(1, n)]

    img = Image.new("RGBA", (W * 16, H * 16))
    for x in range(W):
        for y in range(H):
            k = KINDS[t[x][y]]
            g = k
            if k in walls and y > 0 and KINDS[t[x][y - 1]] not in walls and k in faces:
                g = faces[k]
            img.paste(pick(g, x, y), (x * 16, (H - 1 - y) * 16))
    atlas = json.loads((ATLAS.parent / (ATLAS.name + "_atlas.json")).read_text())
    sheet = Image.open(str(ATLAS) + ".png").convert("RGBA")
    sp = {s["name"]: s for s in atlas["sprites"]}
    for n, x, y, w, h in sorted(decor, key=lambda d: -d[2]):
        s = sp[n]
        im = sheet.crop((s["x"], sheet.height - s["y"] - s["h"], s["x"] + s["w"], sheet.height - s["y"]))
        cx = (x + w * 0.5) * 16 if w else x * 16 + 8
        img.alpha_composite(im, (int(round(cx - s["w"] / 2)), (H - y) * 16 - s["h"]))
    img.save(path)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--preview", default="")
    args = ap.parse_args()
    build_base()
    design()
    validate()
    emit_csharp()
    print(f"wrote {OUT_CS.relative_to(ROOT)}: {len(decor)} decor")
    if args.preview:
        preview(args.preview)
        print("preview", args.preview)


if __name__ == "__main__":
    main()
