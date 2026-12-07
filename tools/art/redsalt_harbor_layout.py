"""Red Salt outer harbor (M05), dusk: one source of truth for its dressing.

Run:  python3 tools/art/redsalt_harbor_layout.py [--preview out.png]

Writes Assets/Game/Runtime/World/Locations/RedSaltHarborDressing.cs, which
RedSaltHarborMapLayout.Build() applies on top of its base (sea to the
south, quay above, a cargo wall round the edge). The dressing gives the
140x84 harbor its districts: a plank wharf along the water with two piers,
a dock basin and a repair slip; Linchao-style houses and warehouses along
the promenade; the cobbled Salt Avenue up to a market square of stalls
round a well and a small stage; packed-earth residential quarters west and
east with courtyard walls, trees, wells and laundry; salt mounds flanking
the earth road to the mine gate; a stone mole on the east.

Decor (house_a, warehouse, stall_red, ...) are sprites from the Linchao day
atlas (Resources/World/Linchao), placed by RedSaltHarborDecor. A decor
with a footprint blocks those tiles; the blocked tiles draw exactly like
the ground around them (Footprint / CobbleFootprint / EarthFootprint).

The script checks what the M05 scene and its tests rely on: every trigger
and the arrival tile are reachable, the scripted straight-line walking
routes stay open, no decor footprints overlap, and no walkable pocket is
cut off. Grid: (0,0) is the BOTTOM-LEFT cell, like Unity. 1 cell = 16 px.
"""
from __future__ import annotations

import argparse
import json
from collections import deque
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT_CS = ROOT / "Assets/Game/Runtime/World/Locations/RedSaltHarborDressing.cs"
SKIN = ROOT / "Assets/Game/Resources/World/Skins/harbor_skin"
ATLAS = ROOT / "Assets/Game/Resources/World/Linchao/linchao_day"

KINDS = ["WaterDeep", "WaterCalm", "WaterFoam", "WaterShallow", "BridgePlank", "BridgeCable",
         "BridgeBrokenEnd", "QuayStone", "MooringPost", "Brazier", "RepairStall", "TenderBoat",
         "SaltStall", "SaltSacks", "Crates", "LanternPost", "Footprint", "SaltCobble",
         "PackedEarth", "CobbleFootprint", "EarthFootprint"]
K = {k: i for i, k in enumerate(KINDS)}
WALK = {"QuayStone", "BridgePlank", "BridgeCable", "SaltCobble", "PackedEarth"}
FOOT = {"SaltCobble": "CobbleFootprint", "PackedEarth": "EarthFootprint"}
W, H = 140, 84
SPAWN = (16, 24)
TRIGGERS = [(22, 24), (50, 26), (84, 30), (118, 22), (76, 56), (70, 74)]
# Straight walking routes the harbor tests script (RedSaltHarborExplorationHost*Tests).
ROUTES = [("row", 24, 16, 84), ("row", 26, 50, 84), ("col", 84, 22, 30),
          ("row", 22, 76, 118), ("col", 76, 22, 56), ("col", 50, 24, 26)]

t = [[0] * H for _ in range(W)]
OPS: list[tuple] = []
decor: list[tuple] = []


def S(x, y, k):
    OPS.append(("S", x, y, k))
    t[x][y] = K[k]


def F(x0, y0, x1, y1, k):
    OPS.append(("F", x0, y0, x1, y1, k))
    for x in range(x0, x1 + 1):
        for y in range(y0, y1 + 1):
            t[x][y] = K[k]


ground_before: dict = {}


def D(name, x, y, w=0, h=0):
    OPS.append(("D", name, x, y, w, h))
    decor.append((name, x, y, w, h))
    for xx in range(x, x + w):
        for yy in range(y, y + h):
            ground_before.setdefault((xx, yy), KINDS[t[xx][yy]])
            t[xx][yy] = K[FOOT.get(KINDS[t[xx][yy]], "Footprint")]


def base():
    for x in range(W):
        for y in range(H):
            if y < 10:
                k = "WaterDeep"
            elif y < 16:
                k = "WaterCalm"
            elif y < 19:
                k = "WaterFoam" if x % 3 == 0 else "WaterShallow"
            elif x < 4 or x >= W - 4 or y >= H - 4:
                k = "Crates"
            else:
                k = "QuayStone"
            t[x][y] = K[k]


def design():
    # ---------------- ground districts
    F(4,39,48,79,'PackedEarth'); F(104,39,135,79,'PackedEarth'); F(56,64,86,79,'PackedEarth')
    F(52,42,100,63,'SaltCobble'); F(72,21,80,41,'SaltCobble')
    F(4,19,135,19,'BridgePlank')
    # ---------------- waterfront shaping
    F(10,8,12,18,'BridgePlank'); F(30,10,31,18,'BridgePlank')
    F(36,19,47,20,'WaterCalm'); F(36,21,47,22,'WaterShallow')
    F(94,16,98,29,'WaterShallow'); F(94,21,98,23,'BridgePlank')
    F(122,4,123,18,'WaterFoam'); F(128,4,129,18,'WaterFoam'); F(124,4,127,19,'QuayStone')
    # ---------------- tile props (the original ones keep their tiles)
    S(16,17,'TenderBoat'); S(18,20,'MooringPost'); S(28,20,'MooringPost')
    S(84,33,'RepairStall'); S(76,59,'SaltStall'); S(79,59,'SaltSacks')
    S(50,29,'LanternPost'); S(118,25,'LanternPost')
    S(37,23,'MooringPost'); S(46,23,'MooringPost'); S(125,5,'LanternPost')
    S(124,10,'MooringPost'); S(127,14,'MooringPost'); S(96,26,'TenderBoat'); S(41,21,'TenderBoat')
    for x in (24,56,64,104,112,132): S(x,21,'LanternPost')
    for (x,y) in ((86,34),(80,33)): S(x,y,'Brazier')
    # boats on the water
    for (x,y) in ((7,13),(15,11),(27,14),(34,12),(57,13),(88,11),(108,13),(133,10),(70,6),(100,8)): D('boat',x,y)
    # ---------------- outer berth
    D('house_c',5,29,4,2); D('house_a',11,29,3,2); D('warehouse',22,29,5,3)
    D('net_rack',5,21,2,1); D('fish_rack',14,21,2,1); D('crate_stack',30,21,2,1); D('barrel',33,22,1,1)
    D('rope_coil',20,21,1,1); D('lantern_pole',9,26,1,1); D('crate',29,23,1,1)
    # ---------------- promenade
    D('warehouse',36,30,5,3); D('warehouse',42,30,5,3); D('house_a',54,30,3,2); D('house_b',58,30,3,2)
    D('house_d',62,30,3,2); D('crate_stack',66,30,2,1); D('barrel',48,31,1,1)
    D('bollard',40,23,1,1); D('bollard',44,23,1,1); D('net_pile',60,21,1,1); D('fish_rack',66,21,2,1)
    # promenade life between the wharf and the houses (row 21 and rows 27-28;
    # the walking rows 22-26 stay clear)
    D('crate_stack',52,21,2,1); D('barrel',55,21,1,1); D('sacks',58,21,1,1)
    D('rope_coil',63,21,1,1); D('crate',69,21,1,1)
    D('bench',52,28,2,1); D('barrel',56,28,1,1); D('crate',57,28,1,1)
    D('pot_0',61,28,1,1); D('lantern_pole',65,28,1,1); D('sacks',68,28,1,1)
    D('bench',30,27,2,1); D('barrel',34,27,1,1); D('pot_0',20,27,1,1)
    # ---------------- salt avenue
    for y in (28,34): D('lantern_pole',71,y,1,1); D('lantern_pole',81,y,1,1)
    D('banner_red',71,39,1,1); D('banner_blue',81,39,1,1)
    # ---------------- repair yard
    D('crate_stack',87,31,2,1); D('crate_stack',90,31,2,1); D('barrel',87,33,1,1); D('barrel',92,33,1,1)
    D('warehouse',86,35,5,3); D('rope_coil',92,27,1,1); D('net_pile',90,27,1,1); D('boat',96,18)
    # ---------------- breakwater quarter
    D('house_a',104,30,3,2); D('han_house',109,30,3,2); D('house_d',114,30,3,2); D('jiang_house',121,30,4,2)
    D('house_b',127,30,3,2); D('fish_rack',106,21,2,1); D('fish_rack',109,21,2,1); D('net_rack',130,21,2,1)
    D('laundry_line',101,33,3,1); D('net_pile',120,21,1,1); D('crate_stack',133,24,2,1)
    # ---------------- market: buildings around the square
    for (n,x) in (('house_a',53),('house_c',57),('house_d',62),('house_b',66),('house_d',83),('house_c',87),('house_a',92),('house_b',96)):
        D(n,x,38,4 if n=='house_c' else 3,2)
    for (n,x) in (('warehouse',53),('house_b',59),('house_a',63),('house_d',78),('warehouse',83),('house_c',89),('house_a',94)):
        D(n,x,64,5 if n=='warehouse' else (4 if n=='house_c' else 3),3 if n=='warehouse' else 2)
    for (n,x,y) in (('house_a',47,44),('house_d',47,52),('house_b',47,58),('house_a',101,44),('house_c',101,52),('house_d',101,58)):
        D(n,x,y,4 if n=='house_c' else 3,2)
    # ---------------- market: stall rows (the avenue x 72..80 and the vendor at (76,56) stay open)
    STALLS=['stall_red','stall_blue','stall_red_cloth','stall_blue_snacks']
    i=0
    for (y,xs) in ((45,(55,58,61,64,67,84,87,90,93,96)),(50,(55,58,61,64,87,90,93,96)),
                   (55,(55,58,61,64,86,89,92,95)),(60,(55,58,61,64,67,84,87,90,93,96))):
        for x in xs:
            D(STALLS[i%4],x,y,2,1); i+=1
    for (x,y) in ((57,47),(63,47),(89,47),(95,47),(60,52),(92,52),(57,57),(66,57),(88,57),(94,57)):
        S(x,y,'SaltSacks')
    D('well',69,48,2,1); D('notice_board',82,47,2,1); D('stage',79,50,4,2)
    D('bench',66,50,2,1); D('bench',70,51,2,1); D('flower_bed',66,47,2,1)
    D('lantern_string',70,44); D('lantern_string',82,44); D('pot_0',72,48,1,1); D('pot_0',83,52,1,1)
    for (x,y) in ((53,43),(99,43),(53,62),(99,62)): S(x,y,'Brazier')
    # ---------------- mine approach
    F(56,68,60,72,'SaltSacks'); F(56,75,59,78,'SaltSacks'); F(62,70,64,74,'SaltSacks')
    F(80,69,86,72,'SaltSacks'); F(78,75,82,78,'SaltSacks'); F(84,74,86,78,'Crates')
    D('crate_stack',61,76,2,1); D('sacks',62,68,1,1); D('barrel',83,73,1,1); D('sacks',79,71,1,1)
    D('crate_stack',65,72,2,1); D('crate_stack',75,72,2,1); D('lantern_pole',66,76,1,1); D('lantern_pole',75,76,1,1)
    D('barrel',66,69,1,1); D('barrel',76,69,1,1)
    # ---------------- residential quarters
    def quarter(xs,ys,names):
        i=0
        for y0 in ys:
            for j,x in enumerate(xs):
                y=y0+(j%2)   # stagger the rows so the quarter is not a grid
                n=names[i%len(names)]; i+=1
                w=4 if n in ('house_c','jiang_house') else (5 if n=='warehouse' else 3)
                D(n,x,y,w,3 if n=='warehouse' else 2)
                if i%3==1:
                    # a low courtyard wall in front, the gate in line with the door
                    for xx in range(x-1,x+w+1):
                        if xx!=x+w//2: D('courtyard_wall_h',xx,y-2,1,1)
                    D('courtyard_wall_v',x-1,y-1,1,1); D('courtyard_wall_v',x+w,y-1,1,1)
    quarter((6,13,20,27,34,40),(42,52,62,72),['house_a','house_d','house_b','han_house','house_c','house_a','jiang_house','house_d'])
    quarter((106,113,120,127),(42,52,62,72),['house_b','house_a','house_c','house_d','han_house','house_a','house_b','jiang_house'])
    for (n,x,y) in (('tree_big',10,48),('tree_blossom',24,58),('tree_big',38,68),('tree_blossom',17,68),('tree_big',111,48),('tree_blossom',125,58),('tree_big',130,68),('tree_big',45,48),('tree_blossom',4,57)):
        D(n,x,y,1,1)
    for (x,y) in ((30,48),(117,68)): D('well',x,y,2,1)
    for (x,y) in ((16,57),(31,47+10),(117,58),(124,47)): D('laundry_line',x,y,3,1)
    for (x,y) in ((9,47),(23,47),(37,57),(9,67),(30,67),(110,57),(124,67),(131,47)): D('pot_0',x,y,1,1)
    for (x,y) in ((13,47),(27,57),(41,47),(20,67),(34,57),(106,57),(120,47),(127,67)): D('flower_bed',x,y,2,1)
    for (x,y) in ((17,47),(6,57),(41,67),(113,57),(127,47)): D('bench',x,y,2,1)
    for (x,y) in ((11,55),(25,65),(39,45),(116,55),(130,65),(108,45)): D('lantern_pole',x,y,1,1)
    for (x,y) in ((33,58),(124,54)): D('stone_table',x,y,1,1)


def walk(x, y):
    return KINDS[t[x][y]] in WALK


def validate():
    seen = {SPAWN}
    q = deque([SPAWN])
    while q:
        x, y = q.popleft()
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            n = (x + dx, y + dy)
            if 0 <= n[0] < W and 0 <= n[1] < H and n not in seen and walk(*n):
                seen.add(n)
                q.append(n)
    problems = [("unreachable", tr) for tr in TRIGGERS + [SPAWN, (83, 30)] if tr not in seen]
    for kind, a, b0, b1 in ROUTES:
        for b in range(b0, b1 + 1):
            x, y = (b, a) if kind == "row" else (a, b)
            if not walk(x, y):
                problems.append(("route blocked", kind, a, b))
    walkable = {(x, y) for x in range(W) for y in range(H) if walk(x, y)}
    if walkable - seen:
        problems.append(("isolated", sorted(walkable - seen)[:8]))
    owner = {}
    for i, (n, x, y, w, h) in enumerate(decor):
        for xx in range(x, x + w):
            for yy in range(y, y + h):
                if ground_before[(xx, yy)] not in WALK:
                    problems.append(("decor on a non-ground tile", n, (xx, yy), ground_before[(xx, yy)]))
        for xx in range(x, x + w):
            for yy in range(y, y + h):
                if (xx, yy) in owner:
                    problems.append(("overlap", decor[i][:3], decor[owner[(xx, yy)]][:3]))
                owner[(xx, yy)] = i
    atlas = {s["name"] for s in json.loads((ATLAS.parent / (ATLAS.name + "_atlas.json")).read_text())["sprites"]}
    for n, *_ in decor:
        if n not in atlas:
            problems.append(("unknown sprite", n))
    if problems:
        raise SystemExit("layout problems: %r" % problems[:12])
    return len(walkable)


def emit_csharp():
    lines = []
    for op in OPS:
        if op[0] == "F":
            _, x0, y0, x1, y1, k = op
            lines.append(f"            Fill(t, {x0}, {y0}, {x1}, {y1}, HarborTileKind.{k});")
        elif op[0] == "S":
            _, x, y, k = op
            lines.append(f"            t[{x}, {y}] = HarborTileKind.{k};")
        else:
            _, n, x, y, w, h = op
            lines.append(f"            Decor(t, decor, \"{n}\", {x}, {y}, {w}, {h});")
    body = "\n".join(lines)
    OUT_CS.write_text(f"""// <auto-generated>
// Generated by tools/art/redsalt_harbor_layout.py: edit the script, not this file.
// </auto-generated>
using System.Collections.Generic;

namespace Rpg.Runtime
{{
    /// <summary>
    /// The Red Salt outer harbor's dressing: ground districts, the wharf,
    /// piers, basin and slip, tile props, and the Linchao-style buildings,
    /// stalls and props (decor) with the tiles their footprints block.
    /// Applied by RedSaltHarborMapLayout.Build() over its base.
    /// </summary>
    internal static class RedSaltHarborDressing
    {{
        internal static void Apply(HarborTileKind[,] t, List<RpgMapDecor> decor)
        {{
{body}
        }}

        private static void Fill(HarborTileKind[,] t, int x0, int y0, int x1, int y1, HarborTileKind kind)
        {{
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    t[x, y] = kind;
        }}

        // A decor's footprint blocks its tiles; each keeps the look of the
        // ground it was placed on.
        private static void Decor(HarborTileKind[,] t, List<RpgMapDecor> decor,
            string sprite, int x, int y, int width, int height)
        {{
            decor.Add(new RpgMapDecor(sprite, x, y, width, height));
            for (int fx = x; fx < x + width; fx++)
                for (int fy = y; fy < y + height; fy++)
                    t[fx, fy] = RedSaltHarborMapLayout.FootprintFor(t[fx, fy]);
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
            above = KINDS[t[x][y + 1]] if y < H - 1 else None
            if k == "Crates" and y > 0 and KINDS[t[x][y - 1]] != "Crates":
                g = "CratesFace"
            if k.startswith("Water") and above:
                for ledge in skin["ledges"]:
                    if above in ledge["upper"]:
                        g = ledge["group"]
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
    base()
    design()
    n = validate()
    emit_csharp()
    print(f"wrote {OUT_CS.relative_to(ROOT)}: {len(OPS)} ops, {len(decor)} decor, {n} walkable tiles")
    if args.preview:
        preview(args.preview)
        print("preview", args.preview)


if __name__ == "__main__":
    main()
