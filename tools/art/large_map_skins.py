"""Generate the large-map tile skins for RpgLargeMapChunkRenderer.

Run:  python3 tools/art/large_map_skins.py [--preview DIR]
Writes Assets/Game/Resources/World/Skins/underground_skin.png + .json and
harbor_skin.png + .json.

A skin gives every tile kind of SoundwellTileKind / HarborTileKind several
16x16 variants (group = enum name). The renderer picks a variant per cell by
hash; variants at index >= "rare[].from" are picked about 8% of the time.
Walls whose tile BELOW (y - 1) is not a wall draw their "<Wall>Face" group
instead, so walls show their height; floors directly under a wall get a soft
code-drawn shadow. "ledges" is an optional extra: a lower tile (water) whose
tile ABOVE is one of the upper kinds draws the ledge group (quay wall face,
bridge side) instead of its own group.

Same pipeline as whitewater_night.py / linchao_day.py: one fixed palette per
skin, 1px ink outline and a cool top-left rim on objects, ordered dithering,
every sprite exactly 16x16. Floors avoid low-frequency detail near the tile
edges, so any two variants sit side by side without a seam.
"""
from __future__ import annotations

import argparse
import json
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from pixelkit import Canvas, Sheet, noise_rng, rgba  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/Game/Resources/World/Skins"
T = 16
CLEAR = (0, 0, 0, 0)

SOUNDWELL_KINDS = [
    "FloorPlain", "FloorCracked", "FloorPuddle", "FloorMoss", "WallTop", "WallGrating",
    "WallCorner", "WallMoss", "GateClosed", "GateOpen", "BellPedestal", "WetClothSpot",
    "WallTorch", "ExtractionHatch", "Rubble", "FloorDrain",
    # Floor under the M06 camp's furnishings (blocked, drawn as plain floor).
    "Footprint",
]
HARBOR_KINDS = [
    "WaterDeep", "WaterCalm", "WaterFoam", "WaterShallow", "BridgePlank", "BridgeCable",
    "BridgeBrokenEnd", "QuayStone", "MooringPost", "Brazier", "RepairStall", "TenderBoat",
    "SaltStall", "SaltSacks", "Crates", "LanternPost",
    # Red Salt dressing: the market's salt-dusted cobbles and packed-earth
    # lanes, and ground under buildings and props (blocked, drawn exactly
    # like the quay, cobbles or earth around it).
    "Footprint", "SaltCobble", "PackedEarth", "CobbleFootprint", "EarthFootprint",
]

# ------------------------------------------------------------------ palettes

U = {k: rgba(v) for k, v in {
    # floor: packed salt-mine stone, cool grey-blue
    "f0": "14181f", "f1": "1c2028", "f2": "262b34", "f3": "30363f", "f4": "3b424c",
    "f5": "48505a", "f6": "5c656f", "f7": "737d87",
    # rock mass seen from above (wall tops)
    "r0": "07090d", "r1": "0d1016", "r2": "13171e", "r3": "1a1f27", "r4": "232933", "r5": "2f3641",
    # dressed masonry / rock faces
    "m0": "0e1218", "m1": "171c24", "m2": "212833", "m3": "2c3441", "m4": "38424f",
    "m5": "4a5664", "m6": "62707e",
    # salt: white crust and the red salt the mine is named for
    "sa0": "6d7a84", "sa1": "97a3aa", "sa2": "c2ccce", "sa3": "e4eae8",
    "rs0": "47302f", "rs1": "6a4441", "rs2": "8e5f57", "rs3": "b4857a", "rs4": "d8b3a3",
    # standing water and wet sheen
    "wa0": "0b121a", "wa1": "121c27", "wa2": "1a2836", "wa3": "253a4c",
    "sh0": "45677e", "sh1": "7598ac", "sh2": "b3d0da",
    # moss
    "mo0": "16211b", "mo1": "1f3024", "mo2": "2b432f", "mo3": "3d5a3a", "mo4": "5a7a4b",
    "mu0": "8c8a74", "mu1": "c9c4a2",
    # iron and rust
    "i0": "0c0e12", "i1": "1b1f25", "i2": "2c323a", "i3": "444c56", "i4": "68717b", "i5": "939ca4",
    "ru0": "35201a", "ru1": "573322", "ru2": "7a482a", "ru3": "9c6138",
    # wood, rope
    "w0": "1a110b", "w1": "362417", "w2": "503522", "w3": "6c472d", "w4": "8a613e", "w5": "a87d52",
    "rp0": "564631", "rp1": "7c6a48", "rp2": "a28f63",
    # bronze bell
    "b0": "3a2713", "b1": "64451f", "b2": "8f6a2d", "b3": "bb9449", "b4": "e6cb82",
    # wet indigo cloth
    "c0": "1b2d3a", "c1": "2b475a", "c2": "41667b", "c3": "648ca0",
    # fire
    "fi0": "b8402a", "fi1": "ea8434", "fi2": "ffc35a", "fi3": "fff0b2", "glow": "c98a4a",
    # outline and cool rim light
    "ink": "06080c", "rim": "8ea6bb",
}.items()}

# Harbor at dusk/night: the whitewater_night.py palette plus quay and market extras.
H = {k: rgba(v) for k, v in {
    "deep0": "0a1828", "deep1": "0f2236", "deep2": "15304a", "deep3": "1d4260",
    "glint": "3f7896", "glint2": "7fb2c6", "foam": "a9cfdc", "foam2": "6f9fb4",
    "shal0": "12304a", "shal1": "183c56", "shal2": "1f4a64", "shal3": "285670",
    "g0": "141f19", "g1": "1b2a21", "g2": "24372a", "g3": "324a35",
    "pud": "1a2735",
    "w0": "1c120c", "w1": "3a2618", "w2": "553823", "w3": "724b2f", "w4": "8f6440", "w5": "a97d52",
    "nail": "a7865c", "r0": "5e4c32", "r1": "85704a", "r2": "a8925f",
    "c0": "3a3428", "c1": "534a38", "c2": "6d634b", "c3": "8a7e60",
    "ban0": "4e1a18", "ban1": "7a2a24", "ban2": "a33b2c",
    "i0": "1c1e24", "i1": "30333b", "i2": "4b4f59", "i3": "6c717c", "i4": "8f959e",
    "s0": "23262d", "s1": "343943", "s2": "4b525d", "s3": "5d6570", "s4": "747c87", "s5": "8d95a0",
    "sand0": "4d4332", "sand1": "6b5e45", "sand2": "8a7b5a", "sand3": "a6976f",
    "rs1": "6e4846", "rs2": "93635b", "rs3": "b98a7c", "rs4": "dbb7a6",
    "salt0": "8e989c", "salt1": "c3ccce", "salt2": "e6ecea",
    "f0": "c2452a", "f1": "f08a34", "f2": "ffc55a", "f3": "fff0b0", "lamp": "ffd77a",
    "warm": "b0794a",
    "ink": "080b10", "rim": "8ea6bb",
}.items()}


# ------------------------------------------------------------------ helpers

def tile(fill=CLEAR) -> Canvas:
    return Canvas(T, T, fill=fill)


def checker(x: int, y: int) -> bool:
    return (x + y) % 2 == 0


def mix(a, b, k: float):
    return (int(a[0] * (1 - k) + b[0] * k), int(a[1] * (1 - k) + b[1] * k),
            int(a[2] * (1 - k) + b[2] * k), 255)


def tint(cv: Canvas, x: int, y: int, c, k: float) -> None:
    if cv.opaque(x, y):
        cv.set(x, y, mix(cv.get(x, y), c, k))


def smooth_noise(rng, passes: int = 1) -> list[list[float]]:
    """Clumpy per-pixel noise. Smoothing wraps around the tile (torus), so it has
    no low-frequency structure that could show a seam against another variant."""
    n = [[rng.uniform(-1, 1) for _ in range(T)] for _ in range(T)]
    for _ in range(passes):
        n = [[(n[y][x] * 2 + n[y][(x + 1) % T] + n[y][(x - 1) % T]
               + n[(y + 1) % T][x] + n[(y - 1) % T][x]) / 6 for x in range(T)] for y in range(T)]
    return n


def window(x: float, y: float) -> float:
    """1 in the middle of the tile, 0 on its edges: keeps blotches off the seams."""
    return math.sin(math.pi * (x + 0.5) / T) * math.sin(math.pi * (y + 0.5) / T)


def finish(cv: Canvas, pal, rim_top: bool = True, rim_left: bool = True, outline: bool = True) -> Canvas:
    """Cool rim on the top and west edges of an object, then a 1px ink outline."""
    rim = pal["rim"]
    if rim_top:
        for x in range(cv.w):
            for y in range(cv.h):
                if cv.opaque(x, y):
                    if not cv.opaque(x, y - 1):
                        tint(cv, x, y, rim, 0.38)
                    break
    if rim_left:
        for y in range(cv.h):
            for x in range(cv.w):
                if cv.opaque(x, y):
                    if not cv.opaque(x - 1, y):
                        tint(cv, x, y, rim, 0.18)
                    break
    if outline:
        cv.outline(pal["ink"])
    return cv


def place(bg: Canvas, fg: Canvas, shadow: float = 0.45, dx: int = 1, dy: int = 1) -> Canvas:
    """Put a finished object on a ground tile with a soft drop shadow down-right."""
    for y in range(T):
        for x in range(T):
            if fg.opaque(x, y) and not fg.opaque(x + dx, y + dy):
                tint(bg, x + dx, y + dy, (4, 6, 10, 255), shadow)
                if not fg.opaque(x + dx + 1, y + dy) and checker(x, y):
                    tint(bg, x + dx + 1, y + dy, (4, 6, 10, 255), shadow * 0.5)
    bg.blit(fg, 0, 0)
    return bg


def glow(cv: Canvas, cx: float, cy: float, radius: float, colour, strength: float) -> None:
    """Warm light pooled on surrounding pixels, stepped for a pixel look."""
    for y in range(T):
        for x in range(T):
            d = math.hypot(x - cx, (y - cy) * 1.15) / radius
            if d < 1:
                k = math.floor((1 - d) * 4) / 4 * strength
                if k > 0 and (k > strength * 0.3 or checker(x, y)):
                    tint(cv, x, y, colour, k)


# ================================================================== UNDERGROUND

FLOOR = ["f0", "f1", "f2", "f3", "f4", "f5", "f6"]

# Joint "ports": every floor variant's joint network crosses the tile edges at
# exactly these columns / rows, so the irregular slab pattern runs on from any
# variant into any other with no seam. Inside the tile the network is routed
# differently per variant, which hides the 16 px period.
FLOOR_PORTS_X = (2, 7, 12)
FLOOR_PORTS_Y = (4, 9, 14)
ROCK_PORTS_X = (7,)
ROCK_PORTS_Y = (10,)


def _sign(v: int) -> int:
    return (v > 0) - (v < 0)


def joint_network(rng, ports_x, ports_y, junctions: int, use: float = 1.0,
                  wander: float = 0.22) -> list[list[bool]]:
    """Joints between slabs. Each edge port is used with probability `use`; a
    joint that meets a neighbour's unused port simply ends there, like a crack."""
    mask = [[False] * T for _ in range(T)]

    def mark(x, y):
        mask[y][x] = True

    def walk(a, b):
        x, y = a
        mark(x, y)
        guard = 0
        while (x, y) != b and guard < 80:
            guard += 1
            dx, dy = b[0] - x, b[1] - y
            if rng.random() < wander:        # wander sideways, never onto the edge rows
                if abs(dx) >= abs(dy):
                    ny = y + rng.choice([-1, 1])
                    if 2 <= ny <= 13:
                        y = ny
                        mark(x, y)
                        continue
                else:
                    nx = x + rng.choice([-1, 1])
                    if 2 <= nx <= 13:
                        x = nx
                        mark(x, y)
                        continue
            if dx and (not dy or rng.random() < abs(dx) / (abs(dx) + abs(dy))):
                x += _sign(dx)
            else:
                y += _sign(dy)
            mark(x, y)

    js = []
    for _ in range(junctions):
        js.append((rng.randrange(3, 13), rng.randrange(3, 13)))
    ends = []
    cand = [((p, 0), (p, 1)) for p in ports_x] + [((p, 15), (p, 14)) for p in ports_x] + \
           [((0, q), (1, q)) for q in ports_y] + [((15, q), (14, q)) for q in ports_y]
    chosen = [c for c in cand if rng.random() < use]
    while len(chosen) < 2:
        c = rng.choice(cand)
        if c not in chosen:
            chosen.append(c)
    for edge, inner in chosen:
        mark(*edge)
        mark(*inner)
        ends.append(inner)
    for e in ends:
        j = min(js, key=lambda jj: (jj[0] - e[0]) ** 2 + (jj[1] - e[1]) ** 2 + rng.random() * 20)
        walk(e, j)
    for a, b in zip(js, js[1:]):
        walk(a, b)
    return mask


def regions(mask) -> list[list[int]]:
    lab = [[-1] * T for _ in range(T)]
    n = 0
    for sy in range(T):
        for sx in range(T):
            if mask[sy][sx] or lab[sy][sx] >= 0:
                continue
            stack = [(sx, sy)]
            lab[sy][sx] = n
            while stack:
                x, y = stack.pop()
                for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                    if 0 <= nx < T and 0 <= ny < T and not mask[ny][nx] and lab[ny][nx] < 0:
                        lab[ny][nx] = n
                        stack.append((nx, ny))
            n += 1
    return lab


def edge_fade(x: int, y: int, d: float = 3.5) -> float:
    return min(1.0, min(x, T - 1 - x, y, T - 1 - y) / d)


def slabs(seed: int, pal, ladder, base: float, ports_x, ports_y, junctions: int,
          spread: float = 0.9, grit: float = 0.9, joint=("f0", "f1"), use: float = 1.0,
          bevel: float = 0.7, wander: float = 0.22) -> Canvas:
    """Irregular slabs/plates with dark joints, top-left bevel light and grit.
    Slab tone differences fade out toward the tile edges (seam-free)."""
    rng = noise_rng(seed)
    mask = joint_network(rng, ports_x, ports_y, junctions, use, wander)
    lab = regions(mask)
    deltas = [rng.choice([-1.0, -0.5, 0.0, 0.0, 0.5, 1.0]) * spread for _ in range(64)]
    s = smooth_noise(rng)
    cv = tile()
    top = len(ladder) - 1
    for y in range(T):
        for x in range(T):
            if mask[y][x]:
                c = joint[0] if rng.random() < 0.2 else joint[1]
                cv.set(x, y, pal[c])
                continue
            v = base + deltas[lab[y][x] % 64] * edge_fade(x, y) + grit * s[y][x]
            v += 0.12 if checker(x, y) else -0.12
            if y > 0 and mask[y - 1][x]:
                v += bevel          # lit top edge of the slab
            elif x > 0 and mask[y][x - 1]:
                v += bevel * 0.7    # lit west edge
            elif y < T - 1 and mask[y + 1][x]:
                v -= bevel * 0.8    # shadowed south edge
            elif x < T - 1 and mask[y][x + 1]:
                v -= bevel * 0.4
            cv.set(x, y, pal[ladder[max(0, min(top, int(round(v))))]])
    cv.joints = mask
    cv.labels = lab
    return cv


BAYER4 = ((0, 8, 2, 10), (12, 4, 14, 6), (3, 11, 1, 9), (15, 7, 13, 5))


def hairline(rng, mask, x: int, y: int, steps: int) -> None:
    """A short, thin fissure kept off the tile edges (marks `mask` only)."""
    dx = rng.choice([-1, 1])
    for _ in range(steps):
        mask[y][x] = True
        if rng.random() < 0.6:
            x += dx
        else:
            y += rng.choice([-1, 1, 1])
        if rng.random() < 0.15:
            dx = -dx
        x = max(2, min(13, x))
        y = max(2, min(13, y))


def calm_stone(seed: int, hair: int = 0) -> Canvas:
    """Packed salt-mine stone that recedes: one mid tone with soft, low-contrast
    mottling (two smoothed noise octaves, ordered-dithered over three
    neighbouring tones) and, only when asked, a couple of faint hairline
    fissures. Noise is smoothed on a torus and its amplitude stays within one
    ladder step, so any two variants meet without a visible seam."""
    rng = noise_rng(seed)
    broad = smooth_noise(rng, passes=5)
    fine = smooth_noise(rng, passes=1)
    nb = max(1e-6, max(abs(v) for row in broad for v in row))
    nf = max(1e-6, max(abs(v) for row in fine for v in row))
    base = 3.0 + rng.uniform(-0.08, 0.08)
    mask = [[False] * T for _ in range(T)]
    for _ in range(hair):
        hairline(rng, mask, rng.randrange(3, 13), rng.randrange(3, 13), rng.randrange(3, 6))
    cv = tile()
    for y in range(T):
        for x in range(T):
            v = base + 0.55 * broad[y][x] / nb + 0.3 * fine[y][x] / nf
            v += (BAYER4[y % 4][x % 4] + 0.5) / 16 - 0.5
            k = max(2, min(4, int(math.floor(v + 0.5))))
            cv.set(x, y, U[FLOOR[k]])
    for y in range(T):
        for x in range(T):
            if mask[y][x]:
                cv.set(x, y, U["f2"])
                if y + 1 < T and not mask[y + 1][x]:
                    tint(cv, x, y + 1, U["f4"], 0.25)   # faint lit lower lip
    cv.joints = mask
    return cv


def ground(seed: int, damp: float = 0.0, stones: int = 2, grains: int = 2, hair: int = 0) -> Canvas:
    """Salt-mine floor: calm packed stone (see calm_stone), cool grey-blue,
    with a soft interior damp/dusty blotch and the odd red-salt grain. `stones`
    only varies the seed now (the old slab joints made every plain tile look
    crazed); `hair` adds faint fissures that joint_fill can grow things in."""
    rng = noise_rng(seed * 7 + 3)
    cv = calm_stone(seed * 13 + stones, hair)
    bx, by = rng.uniform(4, 12), rng.uniform(4, 12)
    br = rng.uniform(3.5, 6.0)
    # Default blotches stay faint: a strong one in most tiles reads as a dot
    # grid at map scale. Damp/dusty kinds pass `damp` explicitly.
    bs = damp if damp else rng.choice([-0.22, 0.0, 0.0, 0.0, 0.18])
    for y in range(T):
        for x in range(T):
            d = ((x - bx) ** 2 + (y - by) ** 2) / br ** 2
            k = max(0.0, 1 - d) * window(x, y)
            if k <= 0.05 or (k < 0.35 and checker(x, y)):
                continue
            if bs < 0:
                tint(cv, x, y, U["wa2"], -bs * k * 0.8)
            elif bs > 0:
                tint(cv, x, y, U["rs1"], bs * k * 0.5)        # red salt dust
    for _ in range(grains):
        x, y = rng.randrange(1, 15), rng.randrange(1, 15)
        if not cv.joints[y][x]:
            tint(cv, x, y, U[rng.choice(["rs2", "sa1", "f5"])], 0.4)
    if bs < -0.55:  # really wet ground catches a glint of light
        x = int(bx + rng.uniform(-2, 2))
        y = int(by + rng.uniform(-1.5, 1.5))
        if 1 <= x < 15 and 1 <= y < 15 and not cv.joints[y][x]:
            cv.set(x, y, U["sh0"])
    return cv


def joint_fill(cv: Canvas, rng, colours, chance: float, near=None) -> None:
    """Something growing or crusted along the joints (moss, salt, seepage)."""
    for y in range(T):
        for x in range(T):
            if cv.joints[y][x] and rng.random() < chance * (window(x, y) * 1.4 if near is None else near(x, y)):
                cv.set(x, y, U[rng.choice(colours)])


def stone(cv: Canvas, x: int, y: int, w: int, h: int, tones=("f2", "f4", "f5", "f6")) -> None:
    """A small set stone / pebble with top-left light."""
    dark, body, lit, hi = (U[t] for t in tones)
    cv.rect(x, y, x + w - 1, y + h - 1, body)
    cv.hline(x, x + w - 2, y, lit)
    cv.set(x, y, hi)
    cv.hline(x + 1, x + w - 1, y + h - 1, dark)
    cv.vline(x + w - 1, y + 1, y + h - 1, dark)
    cv.set(x + w - 1, y, body)


def crack(cv: Canvas, rng, x: int, y: int, steps: int, branch: bool = True) -> None:
    dx = rng.choice([-1, 1])
    for k in range(steps):
        cv.set(x, y, U["f0"])
        tint(cv, x, y + 1, U["f6"], 0.35)   # lit lower lip of the crack
        if branch and k == steps // 2:
            crack(cv, rng, x, y, steps // 2, branch=False)
        if rng.random() < 0.55:
            x += dx
        else:
            y += 1
        if rng.random() < 0.2:
            dx = -dx
        x = max(1, min(14, x))
        y = max(1, min(14, y))


def puddle(cv: Canvas, rng, cx: float, cy: float, rx: float, ry: float) -> None:
    # depression: wet dark rim, darker shadowed far edge, sky-less sheen streak
    cv.ellipse(cx, cy, rx + 0.8, ry + 0.6, U["f2"])
    cv.ellipse(cx, cy, rx, ry, U["wa2"])
    cv.ellipse(cx, cy + 0.4, rx - 0.6, max(0.5, ry - 0.5), U["wa1"])
    for x in range(int(cx - rx), int(cx + rx) + 1):
        top = int(round(cy - ry))
        if cv.get(x, top)[:3] == U["wa2"][:3]:
            cv.set(x, top, U["wa0"])
    sx = int(cx - rx * 0.3)
    sy = int(round(cy + ry * 0.3))
    ln = max(1, int(rx * 0.8))
    cv.hline(sx, sx + ln, sy, U["sh0"])
    cv.set(sx + ln // 2, sy, U["sh1"])
    # wet ring catches light on the near (south) lip
    for x in range(int(cx - rx + 1), int(cx + rx)):
        if rng.random() < 0.5:
            tint(cv, x, int(round(cy + ry + 1)), U["sh0"], 0.35)


def moss_tuft(cv: Canvas, rng, cx: int, cy: int, size: int) -> None:
    for _ in range(size * 3):
        x = cx + int(round(rng.gauss(0, size * 0.55)))
        y = cy + int(round(rng.gauss(0, size * 0.4)))
        if 0 <= x < T and 0 <= y < T:
            cv.set(x, y, U[rng.choice(["mo1", "mo2", "mo2", "mo3"])])
    for _ in range(max(1, size // 2)):
        x = cx + rng.randrange(-size // 2, size // 2 + 1)
        y = cy - rng.randrange(0, 2)
        if 0 <= x < T and 0 <= y < T:
            cv.set(x, y, U["mo4"])
            cv.set(x, y + 1, U["mo3"])


# ---- floor kinds

def floor_plain(i: int) -> Canvas:
    """0-4 common and quiet; 5-8 rare ground features (never loose items: at
    ~8% of all plain floor they recur too often to read as one-off props)."""
    cv = ground(101 + i, stones=[1, 2, 1, 2, 2, 1, 2, 1, 2][i], damp=0.3 if i == 4 else 0.0,
                hair=[0, 0, 0, 1, 0, 3, 0, 0, 1][i])
    rng = noise_rng(500 + i)
    if i == 2:              # faint boot-worn track
        for k in range(4):
            tint(cv, 3 + k * 3, 11 - k * 2, U["f6"], 0.3)
            tint(cv, 4 + k * 3, 11 - k * 2, U["f6"], 0.2)
    elif i == 3:            # a little salt in the joints
        joint_fill(cv, rng, ["f3", "sa0"], 0.25)
    elif i == 5:            # RARE: joints thick with white salt crust
        joint_fill(cv, rng, ["f4", "sa0", "f5"], 0.5)
    elif i == 6:            # RARE: red salt crystals pushing through
        for (x, y, h) in ((7, 10, 2), (9, 10, 3)):
            for k in range(h):
                cv.set(x, y - k, U["rs1"] if k < h - 1 else U["rs3"])
                cv.set(x + 1, y - k, U["rs0"])
            cv.set(x + 1, y + 1, U["f1"])
        cv.set(5, 11, U["rs1"]); cv.set(12, 12, U["rs0"])
    elif i == 7:            # RARE: old drill hole with an ore stain
        cv.ellipse(8, 8, 3.0, 1.8, U["rs0"])
        cv.ellipse(8, 8, 1.8, 1.0, U["f1"])
        cv.set(8, 8, U["r0"]); cv.set(9, 8, U["r1"]); cv.set(8, 9, U["f3"])
        cv.set(6, 7, U["rs2"])
    elif i == 8:            # RARE: iron survey spike driven into a joint
        cv.rect(7, 6, 8, 9, U["i2"]); cv.set(7, 6, U["i4"]); cv.vline(8, 7, 9, U["i1"])
        cv.set(9, 9, U["ru1"]); cv.set(9, 10, U["ru0"]); cv.set(6, 10, U["f1"])
    return cv


def floor_cracked(i: int) -> Canvas:
    cv = ground(201 + i, stones=[1, 2, 1, 2, 1, 2][i])
    rng = noise_rng(600 + i)
    if i < 4:
        crack(cv, rng, rng.randrange(4, 11), rng.randrange(3, 7), rng.randrange(6, 10), branch=i % 2 == 0)
        if i == 2:
            crack(cv, rng, rng.randrange(4, 11), rng.randrange(8, 11), 4, branch=False)
    elif i == 4:        # RARE: broken slab, one shard tilted up
        for k in range(9):
            cv.set(4 + k, 4 + (k * 7) // 9, U["f0"])
        cv.rect(8, 8, 12, 11, U["f5"]); cv.hline(8, 12, 8, U["f6"]); cv.set(8, 8, U["f7"])
        cv.hline(8, 13, 12, U["f0"]); cv.vline(13, 8, 12, U["f1"])
    elif i == 5:        # RARE: collapsed patch, a dark hole and loose grit
        cv.ellipse(8, 8, 3.6, 2.4, U["f1"])
        cv.ellipse(8, 8.4, 2.6, 1.6, U["r0"])
        cv.hline(6, 10, 6, U["f0"])
        for x, y in ((4, 11), (11, 10), (12, 6), (5, 5)):
            stone(cv, x, y, 2, 2)
    return cv


def floor_puddle(i: int) -> Canvas:
    cv = ground(301 + i, damp=-0.6, stones=[1, 2, 1, 2, 1, 1, 1][i])
    rng = noise_rng(700 + i)
    # Common pools are big enough that a cluster of them reads as wet ground
    # from a screen away, but stay inside the tile so neighbours never seam.
    spots = [(7, 8, 4.2, 2.4), (8.5, 7, 3.6, 2.0), (7.5, 7.5, 4.6, 2.6), (8, 9, 3.4, 1.9), (7, 7, 3.9, 2.2)]
    if i < 5:
        cx, cy, rx, ry = spots[i]
        puddle(cv, rng, cx, cy, rx, ry)
        if i in (1, 3):      # a second splash
            puddle(cv, rng, cx - 4 if cx > 8 else cx + 4.5, cy + 4.5 if cy < 8 else cy - 4.5, 1.4, 0.7)
    elif i == 5:        # RARE: wide pool with drip rings from the ceiling
        puddle(cv, rng, 8, 8, 5.2, 2.8)
        cv.ellipse(9, 8, 2.2, 1.0, U["wa2"]); cv.ellipse(9, 8, 1.2, 0.4, U["wa1"])
        cv.set(9, 8, U["sh2"]); cv.set(5, 9, U["sh1"])
    elif i == 6:        # RARE: pool skinned with red salt scum
        puddle(cv, rng, 8, 8, 4.4, 2.4)
        for _ in range(10):
            x, y = 8 + int(rng.gauss(0, 2)), 8 + int(rng.gauss(0, 1))
            if cv.get(x, y)[:3] in (U["wa1"][:3], U["wa2"][:3]):
                cv.set(x, y, U[rng.choice(["rs1", "rs2", "rs3"])])
    return cv


def floor_moss(i: int) -> Canvas:
    cv = ground(401 + i, damp=-0.35, stones=[2, 3, 2, 3, 2, 3, 2][i], hair=3)
    rng = noise_rng(800 + i)
    cx, cy = rng.uniform(5, 11), rng.uniform(5, 11)

    def near(x, y, r=5.5):
        return max(0.0, 1 - ((x - cx) ** 2 + (y - cy) ** 2) / r ** 2) * 1.6

    if i < 5:
        joint_fill(cv, rng, ["mo1", "mo2", "mo2", "mo3"], 0.9, near)
        moss_tuft(cv, rng, int(cx), int(cy), 2 + i % 2)
    elif i == 5:        # RARE: thick moss carpet with pale cave mushrooms
        joint_fill(cv, rng, ["mo2", "mo3"], 1.0, lambda x, y: near(x, y, 8))
        moss_tuft(cv, rng, 7, 8, 5)
        moss_tuft(cv, rng, 10, 9, 3)
        for x, y in ((6, 7), (9, 9), (11, 6)):
            cv.set(x, y, U["mu1"]); cv.set(x, y + 1, U["mu0"])
    elif i == 6:        # RARE: seep line, water trickling between moss
        for k in range(12):
            x = 2 + k
            y = 6 + int(round(1.5 * math.sin(k * 0.7)))
            cv.set(x, y, U["wa2"]); cv.set(x, y + 1, U["sh0"] if k % 3 == 0 else U["wa1"])
            if k % 2 == 0:
                cv.set(x, y - 1, U["mo3"]); cv.set(x, y + 2, U["mo2"])
        moss_tuft(cv, rng, 4, 9, 2)
        moss_tuft(cv, rng, 11, 5, 2)
    return cv


def floor_drain(i: int) -> Canvas:
    cv = ground(950 + i, damp=-0.7, stones=1)
    if i == 0:          # square cast grate
        cv.rect(3, 4, 12, 12, U["wa1"])
        cv.rect(4, 5, 11, 11, U["i2"])
        for x in range(5, 11, 2):
            cv.vline(x, 6, 10, U["i0"])
        cv.hline(4, 11, 5, U["i4"]); cv.vline(4, 5, 11, U["i3"])
        cv.hline(4, 11, 11, U["i1"]); cv.vline(11, 5, 11, U["i1"])
        cv.set(4, 5, U["i5"])
        cv.vline(12, 6, 12, U["ru1"]); cv.set(12, 13, U["ru0"])
    else:               # round grate with a rust bloom
        cv.ellipse(8, 8, 5, 3.6, U["wa1"])
        cv.ellipse(8, 8, 4, 2.8, U["i2"])
        cv.ellipse(8, 8, 3, 2.0, U["i0"])
        for x in range(6, 11, 2):
            cv.vline(x, 6, 10, U["i3"])
        cv.hline(5, 11, 8, U["i3"])
        cv.hline(6, 10, 5, U["i4"])
        cv.set(12, 10, U["ru2"]); cv.set(11, 11, U["ru1"]); cv.set(4, 10, U["ru1"])
    return cv


# ---- walls seen from above

ROCK = ["r0", "r1", "r2", "r3", "r4", "r5"]


def rock_top(seed: int, boulders: int = 2) -> Canvas:
    """Solid rock beyond the walls, seen from above: big dark fractured blocks
    with a few rounded lumps. Darker and coarser than any floor."""
    rng = noise_rng(seed + 77)
    cv = slabs(seed, U, ROCK, 2.0, ROCK_PORTS_X, ROCK_PORTS_Y, 1 + seed % 2,
               spread=0.8, grit=1.3, joint=("r0", "r0"))
    for _ in range(boulders):
        r = rng.uniform(1.4, 2.2)
        cx = rng.uniform(r + 1.5, 14.5 - r)
        cy = rng.uniform(r + 1.5, 14.5 - r)
        for y in range(T):
            for x in range(T):
                dx, dy = (x - cx) / r, (y - cy) / (r * 0.8)
                d = dx * dx + dy * dy
                if d <= 1.0:
                    c = "r3"
                    if dx + dy < -0.5:
                        c = "r4"
                    elif dx + dy > 0.6:
                        c = "r1"
                    cv.set(x, y, U[c])
        cv.set(int(cx - r * 0.5), int(cy - r * 0.5), U["r5"])
        cv.hline(int(cx - r * 0.6), int(cx + r * 0.6), int(cy + r * 0.8) + 1, U["r0"])
    return cv


def wall_top(i: int) -> Canvas:
    """0-3 common rock; 4-5 rare: a red salt vein, a white salt crust."""
    cv = rock_top(1001 + i, boulders=[2, 1, 3, 2, 1, 1][i])
    rng = noise_rng(1100 + i)
    if i == 4:
        x, y = 2, rng.randrange(5, 11)
        while x < 14:
            cv.set(x, y, U["rs1"])
            if rng.random() < 0.5:
                cv.set(x, y + 1, U["rs0"])
            if rng.random() < 0.25:
                cv.set(x, y - 1, U["rs2"])
            x += 1
            if rng.random() < 0.35:
                y += rng.choice([-1, 1])
    elif i == 5:
        for _ in range(10):
            x, y = 8 + int(rng.gauss(0, 2.5)), 8 + int(rng.gauss(0, 2))
            if 1 <= x < 15 and 1 <= y < 15:
                cv.set(x, y, U[rng.choice(["sa0", "sa0", "sa1"])])
    return cv


def wall_grating(i: int) -> Canvas:
    """Rock with an iron-grated air shaft, seen from above."""
    cv = rock_top(1201 + i, boulders=3)
    x0, y0, w, h = [(4, 4, 8, 7), (3, 5, 9, 6), (5, 3, 6, 9)][i]
    cv.rect(x0 - 1, y0 - 1, x0 + w, y0 + h, U["r0"])
    cv.rect(x0, y0, x0 + w - 1, y0 + h - 1, U["i0"])
    for x in range(x0 + 1, x0 + w - 1, 2):
        cv.vline(x, y0, y0 + h - 1, U["i3"])
    cv.hline(x0, x0 + w - 1, y0, U["i4"])
    cv.hline(x0, x0 + w - 1, y0 + h - 1, U["i2"])
    cv.set(x0 + w - 1, y0 + h, U["ru1"])
    return cv


def wall_corner(i: int) -> Canvas:
    """Rock with the cut top of a stone pillar / the end of a mine beam."""
    cv = rock_top(1301 + i, boulders=3)
    if i == 0:
        stone(cv, 4, 4, 8, 7, ("m1", "m3", "m4", "m5"))
    elif i == 1:
        cv.rect(2, 6, 13, 9, U["w2"]); cv.hline(2, 13, 6, U["w4"]); cv.hline(2, 13, 9, U["w1"])
        cv.set(4, 7, U["w0"]); cv.set(11, 8, U["w0"])
    else:
        stone(cv, 5, 3, 6, 10, ("m1", "m3", "m4", "m5"))
        cv.hline(5, 10, 8, U["m1"])
    return cv


def wall_moss(i: int) -> Canvas:
    cv = rock_top(1401 + i, boulders=4)
    rng = noise_rng(1450 + i)
    for _ in range(2 + i):
        moss_tuft(cv, rng, rng.randrange(3, 13), rng.randrange(3, 13), 2)
    return cv


def wall_torch(i: int) -> Canvas:
    """Rock with a burning brazier bowl set into it, seen from above."""
    cv = rock_top(1501 + i, boulders=3)
    glow(cv, 8, 8, 7, U["glow"], 0.45)
    cv.ellipse(8, 8, 3.4, 2.6, U["i2"])
    cv.ellipse(8, 8, 2.4, 1.7, U["fi0"])
    cv.ellipse(8, 7.6, 1.5, 1.0, U["fi1"])
    cv.set(8, 7, U["fi3"]); cv.set(7 + i, 8, U["fi2"])
    return cv


# ---- wall faces (a wall tile whose tile below is not a wall)

def face_lip(cv: Canvas, rng) -> None:
    """Rows 0-2: the lit edge where the rock top turns down into the face."""
    for x in range(T):
        cv.set(x, 0, U["m5"] if rng.random() < 0.8 else U["m6"])
        cv.set(x, 1, U["m4"] if rng.random() < 0.75 else U["m3"])
        cv.set(x, 2, U["m1"])
    for _ in range(3):
        cv.set(rng.randrange(T), 0, U["m4"])


def face_base(cv: Canvas, rng, y0: int = 13) -> None:
    """Darker, wet lower edge where the wall meets the floor."""
    for x in range(T):
        cv.set(x, y0, U["m2"] if rng.random() < 0.8 else U["m1"])
        cv.set(x, y0 + 1, U["wa1"] if rng.random() < 0.6 else U["m1"])
        cv.set(x, y0 + 2, U["m0"])
    for _ in range(3):
        cv.set(rng.randrange(T), y0 + 1, U["sh0"])
    for _ in range(2):
        cv.set(rng.randrange(T), y0, U["sa0"])


def masonry(seed: int) -> Canvas:
    """Dressed stone courses: lit lip, two courses of blocks, wet base."""
    rng = noise_rng(seed)
    cv = tile(U["m1"])
    face_lip(cv, rng)
    for ci, (y0, h) in enumerate(((3, 5), (8, 5))):
        x = rng.randrange(0, 5) - 9
        starts = []
        while x < T + 9:
            starts.append(x)
            x += rng.choice([5, 6, 7, 7, 8, 9])
        for a, b in zip(starts, starts[1:]):
            tone = rng.choice(["m2", "m3", "m3", "m3", "m4"])
            lit = {"m2": "m3", "m3": "m4", "m4": "m5"}[tone]
            for yy in range(y0, y0 + h - 1):
                for xx in range(max(0, a), min(T, b - 1)):
                    c = U[tone]
                    if yy == y0:
                        c = U[lit]
                    elif xx == a:
                        c = U[lit] if yy < y0 + 2 else U[tone]
                    elif yy == y0 + h - 2:
                        c = U["m2"] if tone != "m2" else U["m1"]
                    elif rng.random() < 0.06:
                        c = U["m2"] if tone != "m2" else U["m1"]
                    cv.set(xx, yy, c)
            if 0 <= b - 1 < T:
                cv.vline(b - 1, y0, y0 + h - 2, U["m0"])
            if 0 <= a < T and tone != "m2":
                cv.set(a, y0, U["m6"] if rng.random() < 0.3 else U[lit])
        for xx in range(T):
            cv.set(xx, y0 + h - 1, U["m0"] if rng.random() < 0.6 else U["m1"])
    face_base(cv, rng)
    return cv


def salt_streaks(cv: Canvas, rng, n: int) -> None:
    for _ in range(n):
        x = rng.randrange(1, 15)
        y = rng.randrange(3, 7)
        for k in range(rng.randrange(3, 8)):
            if y + k < 14:
                cv.set(x, y + k, U["sa1"] if k == 0 else U["sa0"] if k < 3 else mix(U["sa0"], U["m3"], 0.5))


def grating_face(i: int) -> Canvas:
    """WallGratingFace: the default face of the M06 camp. Mostly plain dressed
    stone; vents, pipes and big gratings are kept to a few variants."""
    cv = masonry(2001 + i)
    rng = noise_rng(2050 + i)
    if i == 1:
        salt_streaks(cv, rng, 2)
    elif i == 3:        # a chipped block, the rock showing through
        cv.rect(9, 9, 11, 11, U["m1"]); cv.set(9, 9, U["m0"]); cv.set(11, 11, U["m4"])
    elif i == 6:        # RARE: small iron vent in a block
        cv.rect(5, 4, 10, 9, U["i1"])
        cv.rect(6, 5, 9, 8, U["i0"])
        for x in (6, 8):
            cv.vline(x, 5, 8, U["i3"])
        cv.hline(5, 10, 4, U["i4"])
        cv.vline(10, 10, 12, U["ru1"]); cv.set(10, 13, U["ru2"])
    elif i == 4:        # RARE: big drainage grating, water seeping out
        cv.rect(3, 3, 12, 12, U["i1"])
        cv.rect(4, 4, 11, 11, U["i0"])
        for x in range(4, 12, 2):
            cv.vline(x, 4, 11, U["i3"])
        cv.hline(4, 11, 7, U["i2"])
        cv.hline(3, 12, 3, U["i4"]); cv.set(3, 3, U["i5"])
        for x in (5, 9):
            cv.vline(x, 12, 15, U["sh0"]); cv.set(x, 13, U["sh1"])
        cv.set(12, 12, U["ru2"]); cv.set(12, 13, U["ru1"])
    elif i == 5:        # RARE: iron pump pipe coming out of the wall
        cv.ellipse(8, 8, 3.5, 3.5, U["i1"])
        cv.ellipse(8, 8, 2.6, 2.6, U["i3"])
        cv.ellipse(8, 8, 1.6, 1.6, U["i0"])
        cv.set(6, 6, U["i5"]); cv.set(7, 5, U["i4"])
        for x in (4, 12):
            cv.set(x, 8, U["i4"])
        cv.vline(8, 10, 15, U["sh0"]); cv.set(8, 12, U["sh2"]); cv.set(9, 14, U["sh0"])
        cv.vline(11, 10, 12, U["ru1"])
    return cv


def moss_face(i: int) -> Canvas:
    cv = masonry(2101 + i)
    rng = noise_rng(2150 + i)
    # moss hangs from the lip in short curtains
    for _ in range(2 + i % 2):
        x0 = rng.randrange(0, 13)
        for x in range(x0, min(T, x0 + rng.randrange(3, 6))):
            ln = rng.randrange(2, 6 + i)
            for k in range(ln):
                if 1 + k < 13:
                    cv.set(x, 1 + k, U["mo3"] if k < 2 else U["mo2"] if k < ln - 1 else U["mo1"])
            cv.set(x, 1, U["mo4"])
    # and creeps up from the wet base
    for _ in range(3):
        x = rng.randrange(T)
        for k in range(rng.randrange(1, 4)):
            cv.set(x, 13 - k, U["mo2"])
        cv.set(x, 13 - rng.randrange(0, 2), U["mo3"])
    # water stain under the moss
    x = rng.randrange(2, 14)
    for y in range(7, 13):
        tint(cv, x, y, U["wa1"], 0.45)
    if i == 3:          # RARE-ish: pale mushrooms in the moss
        for x, y in ((4, 5), (10, 6)):
            cv.set(x, y, U["mu1"]); cv.set(x, y + 1, U["mu0"])
    return cv


def rock_face(i: int) -> Canvas:
    """WallTopFace: raw hewn rock with a pink red-salt stratum."""
    rng = noise_rng(2201 + i)
    cv = tile(U["m2"])
    face_lip(cv, rng)
    ph = rng.uniform(0, 2 * math.pi)
    s = smooth_noise(rng)
    for x in range(T):
        # the seam wanders a little but returns to the same row at the tile edges
        wav = int(round(1.4 * math.sin(2 * math.pi * x / T + ph) * math.sin(math.pi * (x + 0.5) / T)))
        for y in range(3, 13):
            band_y = y - wav
            if 7 <= band_y <= 9:                    # red salt seam
                v = 1.6 + 1.6 * s[y][x] + (0.15 if checker(x, y) else -0.15)
                c = ["rs0", "rs0", "rs1", "rs2"][max(0, min(3, int(round(v))))]
            else:
                v = 1.7 + 1.6 * s[y][x] + (0.15 if checker(x, y) else -0.15)
                c = ["m1", "m2", "m3", "m4"][max(0, min(3, int(round(v))))]
                if band_y in (3, 4):
                    c = {"m1": "m2", "m2": "m3", "m3": "m4", "m4": "m5"}[c]
            cv.set(x, y, U[c])
        cv.set(x, 6 + wav, U["m1"])
        cv.set(x, 10 + wav, U["m0"] if checker(x, 0) else U["m1"])
    # pick marks: short diagonal gouges
    for _ in range(3 + i % 2):
        x, y = rng.randrange(1, 13), rng.choice([3, 4, 11])
        cv.set(x, y, U["m1"]); cv.set(x + 1, y + 1, U["m1"]); cv.set(x, y + 1, U["m4"])
    if i == 2:
        salt_streaks(cv, rng, 2)
    if i == 3:          # salt crystals glinting in the seam
        for x in (3, 9, 12):
            cv.set(x, 8, U["rs4"])
    face_base(cv, rng)
    return cv


def corner_face(i: int) -> Canvas:
    """WallCornerFace: a timber mine prop and lintel against the rock."""
    cv = masonry(2301 + i)
    for x in range(T):            # lintel beam, continuous between tiles
        cv.set(x, 1, U["w3"]); cv.set(x, 2, U["w2"]); cv.set(x, 3, U["w2"]); cv.set(x, 4, U["w0"])
        if x % 5 == 2:
            cv.set(x, 2, U["w1"])
    cv.hline(0, 15, 0, U["w4"])
    px = 6
    cv.rect(px, 4, px + 3, 14, U["w2"])
    cv.vline(px, 4, 14, U["w4"]); cv.vline(px + 1, 5, 14, U["w3"])
    cv.vline(px + 3, 4, 14, U["w1"]); cv.vline(px + 4, 5, 14, U["m0"])
    cv.set(px + 2, 8, U["w1"]); cv.set(px + 2, 11, U["w1"])
    cv.hline(px, px + 3, 15, U["w1"])
    if i == 1:      # iron clamp
        cv.hline(px - 1, px + 4, 6, U["i3"]); cv.hline(px - 1, px + 4, 7, U["i1"])
        cv.set(px - 1, 6, U["i4"])
    elif i == 2:    # a coil of rope hung on a peg
        cv.set(px + 4, 6, U["w4"])
        cv.ellipse(px + 6, 9, 1.8, 2.4, U["rp1"]); cv.ellipse(px + 6, 9, 0.8, 1.2, U["m1"])
        cv.set(px + 5, 7, U["rp2"])
    return cv


def torch_face(i: int) -> Canvas:
    """WallTorchFace: dressed stone with a lit iron sconce."""
    cv = masonry(2401 + i)
    glow(cv, 8, 5, 8, U["glow"], 0.5)
    cv.hline(6, 10, 10, U["i3"]); cv.hline(6, 10, 11, U["i1"])
    cv.vline(8, 10, 12, U["i2"]); cv.set(8, 12, U["i1"])
    cv.rect(7, 6, 8, 9, U["w2"]); cv.vline(7, 6, 9, U["w4"])
    flame = [(7, 5, "fi0"), (8, 5, "fi0"), (7, 4, "fi1"), (8, 4, "fi1"), (6, 5, "fi0"), (9, 5, "fi0"),
             (7, 3, "fi2"), (8, 3, "fi1"), (7, 2, "fi2"), (8, 4, "fi2"), (7, 4, "fi3")]
    if i == 1:
        flame += [(8, 2, "fi1"), (8, 1, "fi0"), (6, 4, "fi1")]
    else:
        flame += [(6, 3, "fi0"), (7, 1, "fi1")]
    for x, y, c in flame:
        cv.set(x, y, U[c])
    return cv


# ---- special kinds

def gate_closed(i: int) -> Canvas:
    """Iron gate across a corridor (gates run in vertical lines of tiles)."""
    cv = ground(3001 + i, stones=1)
    for y in range(T):          # shadow cast east of the gate
        tint(cv, 11, y, (4, 6, 10, 255), 0.5)
        if checker(12, y):
            tint(cv, 12, y, (4, 6, 10, 255), 0.3)
    cv.rect(4, 0, 10, 15, U["i1"])
    for x in (5, 7, 9):
        cv.vline(x, 0, 15, U["i3"])
        cv.set(x, 0, U["i4"])
    cv.vline(4, 0, 15, U["i4"])
    cv.vline(10, 0, 15, U["i0"])
    for y in (3, 11):
        cv.hline(4, 10, y, U["i2"]); cv.hline(4, 10, y + 1, U["i0"])
        cv.set(5, y, U["i5"]); cv.set(9, y, U["i5"])
    cv.vline(10, 5, 8, U["ru1"])
    if i == 1:      # chained and padlocked
        for y in range(5, 10):
            cv.set(3 + (y % 2), y, U["i4"])
        cv.rect(2, 8, 4, 10, U["b2"]); cv.set(2, 8, U["b3"])
    return cv


def gate_open(i: int) -> Canvas:
    """Gate wound up into the roof: only the iron floor channel remains."""
    cv = ground(3101 + i, stones=1)
    cv.rect(6, 0, 9, 15, U["i1"])
    cv.vline(7, 0, 15, U["i0"]); cv.vline(8, 0, 15, U["i0"])
    cv.vline(6, 0, 15, U["i3"])
    for y in (2, 7, 12):
        cv.set(6, y, U["i5"]); cv.set(9, y, U["i4"])
    if i == 1:
        cv.set(8, 5, U["wa2"]); cv.set(7, 10, U["sh0"])
    return cv


def bell_pedestal(i: int) -> Canvas:
    cv = ground(3201, stones=1)
    obj = tile()
    obj.rect(3, 11, 12, 14, U["m3"])          # octagonal plinth front
    obj.hline(3, 12, 14, U["m1"])
    obj.ellipse(7.5, 11, 5, 1.6, U["m4"])      # plinth top
    obj.hline(4, 11, 10, U["m5"])
    # bronze bell
    for y in range(3, 11):
        half = 1.5 + (y - 3) * 0.42 + (0.8 if y >= 9 else 0)
        for x in range(16):
            if abs(x - 7.5) <= half:
                t = (x - (7.5 - half)) / (2 * half)
                c = "b3" if t < 0.25 else "b2" if t < 0.7 else "b1"
                obj.set(x, y, U[c])
    obj.hline(3, 12, 10, U["b1"]); obj.hline(4, 11, 9, U["b3"])
    obj.set(5, 5, U["b4"]); obj.set(5, 6, U["b4"])
    obj.rect(7, 1, 8, 2, U["b1"]); obj.set(7, 1, U["b3"])   # crown loop
    obj.set(7, 7, U["b0"]); obj.set(8, 7, U["b0"])          # cast mark
    return place(cv, finish(obj, U), 0.5)


def wet_cloth(i: int) -> Canvas:
    cv = ground(3301 + i, damp=-0.7, stones=1)
    cv.ellipse(8, 9, 6, 3.4, U["wa1"])
    cv.ellipse(8, 9, 5, 2.6, U["wa2"])
    obj = tile()
    pts = [(4, 8, 4.0, 2.2), (9, 9, 3.6, 2.4), (7, 6.5, 3, 1.6)] if i == 0 else \
          [(5, 9, 3.6, 2.0), (10, 8, 3.0, 2.2), (8, 10.5, 3.4, 1.4)]
    for cx, cy, rx, ry in pts:
        obj.ellipse(cx, cy, rx, ry, U["c1"])
        obj.ellipse(cx - 0.6, cy - 0.5, rx * 0.6, ry * 0.5, U["c2"])
    for k in range(6):          # folds
        obj.set(4 + k * 1, 9 - (k % 2), U["c0"])
    obj.set(6, 6, U["c3"]); obj.set(9, 7, U["c3"])
    place(cv, finish(obj, U), 0.3)
    cv.set(12, 12, U["sh1"]); cv.set(3, 11, U["sh0"])
    return cv


def extraction_hatch(i: int) -> Canvas:
    """The way out: an iron-framed shaft mouth, ladder, lamplight from below."""
    cv = ground(3401 + i, stones=1)
    cv.rect(2, 3, 13, 14, U["w1"])
    cv.rect(3, 4, 12, 13, U["w3"])
    cv.hline(3, 12, 4, U["w4"]); cv.vline(3, 4, 13, U["w4"])
    for (x, y) in ((2, 3), (13, 3), (2, 14), (13, 14)):
        cv.set(x, y, U["i3"])
    cv.rect(5, 6, 10, 12, U["i0"])
    for y in range(6, 13):              # warm light coming up the shaft
        k = (y - 5) / 8
        for x in range(5, 11):
            cv.set(x, y, mix(U["i0"], U["glow"], 0.15 + 0.5 * k if checker(x, y) or k > 0.6 else 0.1 + 0.4 * k))
    cv.vline(6, 6, 12, U["w4"]); cv.vline(9, 6, 12, U["w4"])
    for y in (7, 9, 11):
        cv.hline(6, 9, y, U["w5"])
    cv.hline(5, 10, 6, U["w0"])
    if i == 1:      # rope tied off at the frame
        cv.vline(11, 2, 8, U["rp1"]); cv.set(11, 1, U["rp2"]); cv.set(12, 2, U["rp1"])
    return cv


def rubble(i: int) -> Canvas:
    cv = ground(3501 + i, stones=2)
    rng = noise_rng(3550 + i)
    obj = tile()
    rocks = [(5, 10, 3.2, 2.4), (10, 10, 3.4, 2.6), (7.5, 6.5, 3.0, 2.4), (12, 6, 1.8, 1.4), (3, 6, 1.6, 1.2)]
    if i == 1:
        rocks = [(6, 9, 3.6, 2.8), (11, 11, 2.6, 2.0), (10, 6, 2.6, 2.2), (4, 12, 1.8, 1.4)]
    for cx, cy, rx, ry in rocks:
        obj.ellipse(cx, cy, rx, ry, U["f3"])
        for y in range(T):
            for x in range(T):
                dx, dy = (x - cx) / rx, (y - cy) / ry
                d = dx * dx + dy * dy
                if d <= 1.0:
                    if dx + dy < -0.6:
                        obj.set(x, y, U["f5"])
                    elif dx + dy > 0.7:
                        obj.set(x, y, U["f2"])
        obj.set(int(cx - rx * 0.4), int(cy - ry * 0.5), U["f6"])
    if i == 0:      # a broken prop beam in the pile
        for k in range(9):
            obj.set(3 + k, 12 - k // 2, U["w3"]); obj.set(3 + k, 13 - k // 2, U["w1"])
    else:
        obj.set(8, 8, U["rs3"]); obj.set(9, 8, U["rs2"])
    place(cv, finish(obj, U), 0.5)
    for _ in range(4):
        x, y = rng.randrange(1, 15), rng.randrange(12, 15)
        if not obj.opaque(x, y):
            cv.set(x, y, U["f5"])
    return cv


def build_underground():
    """(group, [canvases], rare_from or None) in sheet order."""
    groups = [
        ("FloorPlain", [floor_plain(i) for i in range(9)], 5),
        ("FloorCracked", [floor_cracked(i) for i in range(6)], 4),
        ("FloorPuddle", [floor_puddle(i) for i in range(7)], 5),
        ("FloorMoss", [floor_moss(i) for i in range(7)], 5),
        ("WallTop", [wall_top(i) for i in range(6)], 4),
        ("WallGrating", [wall_grating(i) for i in range(3)], None),
        ("WallCorner", [wall_corner(i) for i in range(3)], None),
        ("WallMoss", [wall_moss(i) for i in range(3)], None),
        ("GateClosed", [gate_closed(i) for i in range(2)], None),
        ("GateOpen", [gate_open(i) for i in range(2)], None),
        ("BellPedestal", [bell_pedestal(0)], None),
        ("WetClothSpot", [wet_cloth(i) for i in range(2)], None),
        ("WallTorch", [wall_torch(i) for i in range(2)], None),
        ("ExtractionHatch", [extraction_hatch(i) for i in range(2)], None),
        ("Rubble", [rubble(i) for i in range(2)], None),
        ("FloorDrain", [floor_drain(i) for i in range(2)], None),
        ("Footprint", [floor_plain(i) for i in range(5)], None),
        ("WallTopFace", [rock_face(i) for i in range(4)], None),
        ("WallGratingFace", [grating_face(i) for i in range(7)], 4),
        ("WallCornerFace", [corner_face(i) for i in range(3)], None),
        ("WallMossFace", [moss_face(i) for i in range(4)], 3),
        ("WallTorchFace", [torch_face(i) for i in range(2)], None),
    ]
    extra = {
        "kinds": SOUNDWELL_KINDS,
        "walls": ["WallTop", "WallGrating", "WallCorner", "WallMoss", "WallTorch"],
        "faces": [{"wall": w, "face": w + "Face"}
                  for w in ("WallTop", "WallGrating", "WallCorner", "WallMoss", "WallTorch")],
        "ledges": [],
    }
    return groups, extra


# ================================================================== HARBOR

WATER = {
    # base tones (dark -> light), ripple crest, ripple trough, glint
    "WaterDeep": (["deep0", "deep1", "deep1", "deep1"], "deep2", "deep0", "deep3"),
    "WaterCalm": (["deep1", "deep2", "deep2", "deep2"], "deep3", "deep1", "glint"),
    "WaterShallow": (["shal0", "shal1", "shal1", "shal2"], "shal2", "shal0", "glint"),
    "WaterFoam": (["shal0", "shal1", "shal1", "shal2"], "shal3", "shal0", "foam2"),
}


def water(kind: str, seed: int, glints: int = 0) -> Canvas:
    """Night water: clumped two-tone base and short horizontal ripple dashes.
    No feature is tied to the tile edges, so variants tile seamlessly."""
    tones, crest, trough, gl = WATER[kind]
    rng = noise_rng(seed)
    cv = tile()
    s = smooth_noise(rng)
    for y in range(T):
        for x in range(T):
            v = 1.6 + 1.6 * s[y][x] + (0.2 if checker(x, y) else -0.2)
            cv.set(x, y, H[tones[max(0, min(3, int(round(v))))]])
    for _ in range(rng.randrange(4, 7)):
        x, y = rng.randrange(T), rng.randrange(T - 1)
        ln = rng.randrange(2, 6)
        for k in range(ln):
            cv.set((x + k) % T, y, H[crest])
            cv.set((x + k + 1) % T, y + 1, H[trough])
    for _ in range(glints):
        x, y = rng.randrange(1, 14), rng.randrange(1, 15)
        cv.set(x, y, H[gl]); cv.set(x + 1, y, H[crest])
    return cv


def foam(i: int) -> Canvas:
    cv = water("WaterFoam", 4301 + i)
    rng = noise_rng(4350 + i)
    for _ in range(1 + i % 2):
        x, y = rng.randrange(0, 12), rng.randrange(1, 14)
        ln = rng.randrange(3, 6)
        for k in range(ln):
            xx = (x + k) % T
            yy = y + (1 if k in (ln // 2, ln // 2 + 1) and rng.random() < 0.5 else 0)
            cv.set(xx, yy, H["foam"] if 0 < k < ln - 1 else H["foam2"])
            if rng.random() < 0.5 and yy + 1 < T:
                cv.set(xx, yy + 1, H["foam2"])
        if rng.random() < 0.6:
            cv.set((x + ln) % T, y - 1, H["foam2"])
    for _ in range(2):
        cv.set(rng.randrange(T), rng.randrange(T), H["foam2"])
    return cv


PLANK_X = [(0, 3), (4, 7), (8, 11), (12, 15)]


def deck(seed: int, worn: bool = False) -> Canvas:
    """Bridge / jetty planks laid top-bottom on fixed 4 px boards so they
    continue across tiles in both bridge directions."""
    rng = noise_rng(seed)
    cv = tile()
    for a, b in PLANK_X:
        tone = rng.choice(["w2", "w2", "w3", "w1"] if not worn else ["w2", "w3", "w3"])
        lit = {"w1": "w2", "w2": "w3", "w3": "w4"}[tone]
        for y in range(T):
            for x in range(a, b + 1):
                c = H[tone]
                if x == b:
                    c = H["w0"]
                elif x == a:
                    c = H[lit]
                cv.set(x, y, c)
        for _ in range(rng.randrange(1, 3)):        # grain streaks
            gx, gy = rng.randrange(a + 1, b), rng.randrange(T - 3)
            for k in range(rng.randrange(2, 5)):
                cv.set(gx, min(T - 1, gy + k), H["w1"] if tone != "w1" else H["w0"])
        if rng.random() < 0.35:                       # butt joint
            jy = rng.randrange(2, 14)
            cv.hline(a, b - 1, jy, H["w0"])
            cv.set(a + 1, jy + 1, H["nail"]); cv.set(a + 1, jy - 1, H["nail"])
        else:
            cv.set(a + 1, rng.randrange(2, 14), H["nail"])
    if rng.random() < 0.3:          # wet spray darkening
        for _ in range(6):
            tint(cv, rng.randrange(T), rng.randrange(T), H["deep1"], 0.4)
    return cv


def bridge_plank(i: int) -> Canvas:
    cv = deck(5001 + i, worn=i in (2, 3))
    if i == 4:      # RARE: a fresh replacement board, pale against the old ones
        a, b = PLANK_X[1 + (i % 2)]
        for y in range(T):
            for x in range(a, b):
                cv.set(x, y, H["w4"] if x > a else H["w5"])
        cv.set(a + 1, 2, H["i3"]); cv.set(a + 1, 13, H["i3"])
    elif i == 5:    # RARE: one board sprung, a dark gap to the water below
        a, b = PLANK_X[2]
        for y in range(6, 10):
            for x in range(a + 1, b):
                cv.set(x, y, H["deep0"] if (x + y) % 3 else H["deep1"])
        cv.hline(a + 1, b - 1, 5, H["w4"]); cv.hline(a + 1, b - 1, 10, H["w1"])
    return cv


def bridge_cable(i: int) -> Canvas:
    """Bridge edge row: planks plus the stout guide cable along the side."""
    cv = deck(5101 + i)
    rng = noise_rng(5150 + i)
    for x in range(T):
        tint(cv, x, 5, (4, 6, 10, 255), 0.25)
        cv.set(x, 6, H["r2"] if (x + i) % 4 == 0 else H["r1"])
        cv.set(x, 7, H["r1"] if (x + i) % 4 != 2 else H["r0"])
        cv.set(x, 8, H["r0"])
        tint(cv, x, 9, (4, 6, 10, 255), 0.45)
    if i < 2:       # a rope stanchion with an iron cap
        px = 4 + i * 6
        cv.rect(px, 3, px + 2, 11, H["w3"]); cv.vline(px, 3, 11, H["w4"]); cv.vline(px + 2, 4, 11, H["w1"])
        cv.hline(px, px + 2, 3, H["i3"]); cv.hline(px, px + 2, 4, H["i1"])
        cv.hline(px - 1, px + 3, 12, H["w0"])
        tint(cv, px + 3, 7, H["ink"], 0.3)
    if rng.random() < 0.5:
        cv.set(rng.randrange(T), 7, H["i3"])
    return cv


def bridge_broken(i: int) -> Canvas:
    cv = water("WaterDeep", 5201 + i)
    dk = deck(5250 + i)
    ends = [7, 5, 9, 6] if i == 0 else [9, 6, 5, 8]
    for (a, b), e in zip(PLANK_X, ends):
        for y in range(e, T):
            for x in range(a, b + 1):
                cv.set(x, y, dk.get(x, y))
        cv.set(a + 1, e, H["w5"]); cv.set(a, e, H["w4"])
        if (a // 4) % 2 == 0:
            cv.set(a + 2, e - 1, H["w4"])             # splinter
        for x in range(a, b + 1):                     # foam where water meets the stubs
            if e - 1 >= 0 and not checker(x, e):
                cv.set(x, e - 1, H["foam2"])
    return cv


QUAY = ["s0", "s1", "s2", "s3", "s4", "s5"]
QUAY_PORTS_X = (3, 8, 13)
QUAY_PORTS_Y = (2, 7, 12)


def ashlar_joints(rng) -> list[list[bool]]:
    """Random-ashlar paving joints. Straight joints enter at fixed edge ports
    (identical in every variant, so slabs run on across tiles) and stop where they
    meet another joint; lengths differ per variant, so the courses never line up
    into a brick bond or a 16 px grid."""
    m = [[False] * T for _ in range(T)]
    for q in QUAY_PORTS_Y:
        if rng.random() < 0.35:
            for x in range(T):
                m[q][x] = True
        else:
            a = rng.randrange(3, 9)
            b = rng.randrange(a + 2, 13)
            for x in range(0, a + 1):
                m[q][x] = True
            for x in range(b, T):
                m[q][x] = True
    for p in QUAY_PORTS_X:
        for y0, step in ((0, 1), (15, -1)):
            y = y0
            m[y][p] = True
            y += step
            while 0 <= y < T and not m[y][p]:
                m[y][p] = True
                if (p > 0 and m[y][p - 1]) or (p < T - 1 and m[y][p + 1]):
                    break
                y += step
    # close dead-ended horizontal joints by running them on to the next joint
    for q in QUAY_PORTS_Y:
        for x in range(1, T - 1):
            if m[q][x] and not m[q][x + 1] and not (m[q - 1][x] or m[q + 1][x]):
                xx = x + 1
                while xx < T and not m[q][xx]:
                    m[q][xx] = True
                    if m[q - 1][xx] or m[q + 1][xx]:
                        break
                    xx += 1
    return m


QUAY_LAYOUTS = [
    # which joints a variant keeps: (vertical top half, vertical bottom half,
    # horizontal left half, horizontal right half) inside the tile; the tile
    # edges are always joints, so every slab lies wholly inside its tile.
    (1, 1, 1, 1), (0, 1, 1, 1), (1, 1, 0, 1), (1, 0, 1, 1), (1, 1, 1, 0),
    (0, 0, 1, 1), (1, 1, 0, 0),
]


def quay(seed: int, wet: float = 0.0, layout: int | None = None) -> Canvas:
    """Quay paving at night: square granite flags on an 8 px grid, some merged
    into long or big slabs, each slab with its own tone, a top-left bevel,
    rounded worn corners, grit and the odd chip. Squares in a stack bond read as
    pavement (a running bond would read as a brick wall)."""
    rng = noise_rng(seed)
    vt, vb, hl, hr = QUAY_LAYOUTS[layout if layout is not None else rng.randrange(len(QUAY_LAYOUTS))]
    joint = [[False] * T for _ in range(T)]
    for k in range(T):
        joint[15][k] = joint[k][15] = True
    for y in range(T):
        if (y < 8 and vt) or (y >= 8 and vb):
            joint[y][7] = True
    for x in range(T):
        if (x < 8 and hl) or (x >= 8 and hr):
            joint[7][x] = True
    lab = regions(joint)
    deltas = [rng.choice([-0.4, -0.2, 0.0, 0.0, 0.2, 0.4]) for _ in range(8)]
    s = smooth_noise(rng, passes=2)
    cv = tile()
    for y in range(T):
        for x in range(T):
            if joint[y][x]:
                cv.set(x, y, H["s0"] if rng.random() < 0.5 else H["s1"])
                continue
            v = 1.95 + deltas[lab[y][x] % 8] + 0.9 * s[y][x]
            v += 0.1 if checker(x, y) else -0.1
            up, left = joint[(y - 1) % T][x], joint[y][(x - 1) % T]
            down, right = joint[y + 1][x], joint[y][x + 1]
            if (up or down) and (left or right):
                v = 0.6                      # worn round corner
            elif up:
                v += 0.6
            elif left:
                v += 0.35
            elif down:
                v -= 0.5
            elif right:
                v -= 0.2
            cv.set(x, y, H[QUAY[max(0, min(5, int(round(v))))]])
    for _ in range(rng.randrange(0, 3)):            # small chips and pits
        x, y = rng.randrange(1, 14), rng.randrange(1, 14)
        if not joint[y][x]:
            cv.set(x, y, H["s1"])
            if not joint[y + 1][x]:
                cv.set(x, y + 1, H["s3"])
    if wet:
        bx, by = rng.uniform(5, 11), rng.uniform(4, 11)
        for y in range(T):
            for x in range(T):
                k = max(0.0, 1 - ((x - bx) ** 2 / 16 + (y - by) ** 2 / 6)) * window(x, y)
                if k > 0.1 and (k > 0.4 or checker(x, y)) and not joint[y][x]:
                    tint(cv, x, y, H["deep1"], wet * k)
    cv.joints = joint
    return cv


def quay_stone(i: int) -> Canvas:
    """0-4 common, 5-8 rare. Rare ones are stains and fittings, not loose items."""
    cv = quay(6001 + i, wet=0.55 if i == 3 else 0.0)
    rng = noise_rng(6050 + i)
    if i == 1:          # hairline crack across a slab
        x, y = rng.randrange(5, 9), 5
        while y < 9:
            cv.set(x, y, H["s1"]); tint(cv, x + 1, y, H["s4"], 0.3)
            x += rng.choice([0, 1, 1])
            y += 1
    elif i == 2:        # moss in the joints
        joints = [(x, y) for y in range(T) for x in range(T) if cv.joints[y][x]]
        for _ in range(6):
            x, y = rng.choice(joints)
            cv.set(x, y, H[rng.choice(["g2", "g3"])])
    elif i == 4:        # worn hollow where carts turn
        for x in range(4, 12):
            tint(cv, x, 3, H["s4"], 0.3)
            if checker(x, 4):
                tint(cv, x, 4, H["s4"], 0.25)
    elif i == 5:        # RARE: rain puddle catching lantern light
        cv.ellipse(8, 3.5, 4, 1.5, H["pud"])
        cv.hline(7, 10, 4, H["deep3"]); cv.set(8, 4, H["glint"])
    elif i == 6:        # RARE: iron mooring ring set in the stone
        cv.ellipse(8, 3.5, 2.6, 1.8, H["i1"])
        cv.ellipse(8, 3.5, 1.4, 0.9, H["s2"])
        cv.set(6, 3, H["i3"]); cv.set(7, 2, H["i4"])
    elif i == 7:        # RARE: spilt red salt
        for _ in range(12):
            x, y = 8 + int(rng.gauss(0, 2.2)), 11 + int(rng.gauss(0, 1.1))
            if 0 <= x < T and 9 <= y < 15:
                cv.set(x, y, H[rng.choice(["rs1", "rs2", "rs2", "rs3"])])
    elif i == 8:        # RARE: tar stain and fish scales
        cv.ellipse(5, 11, 2.6, 1.3, H["s0"]); cv.set(5, 11, H["ink"])
        cv.set(11, 4, H["salt1"]); cv.set(12, 5, H["salt0"])
    return cv


def quay_ledge(i: int) -> Canvas:
    """Water tile under the quay: dressed granite wall face and slapping foam."""
    cv = water("WaterShallow", 6101 + i)
    rng = noise_rng(6150 + i)
    off = 3 + i * 5
    for y in range(0, 8):
        for x in range(T):
            joint = (x + (off if y < 4 else off + 7)) % 9 == 0
            if y == 0:
                c = "s4" if not joint else "s3"
            elif y == 3 or y == 7:
                c = "s0"
            elif joint:
                c = "s0"
            elif y in (1, 4):
                c = "s3"
            else:
                c = "s2" if y < 6 else "s1"
            cv.set(x, y, H[c])
    for x in range(T):
        if rng.random() < 0.6:
            cv.set(x, 6, H["g2"] if rng.random() < 0.6 else H["g1"])
        up = 1 if (x * 3 + i) % 5 < 2 else 0
        cv.set(x, 8 - up, H["foam"])
        cv.set(x, 9 - up, H["foam2"])
        if (x + i) % 3 == 0:
            cv.set(x, 10, H["foam2"])
    for x in range(T):          # quay shadow on the water
        tint(cv, x, 10 + (x % 2), H["deep0"], 0.3)
    if i == 2:      # iron ring in the wall
        cv.ellipse(8, 3, 1.6, 1.6, H["i1"]); cv.set(8, 3, H["s1"]); cv.set(7, 2, H["i3"])
    return cv


def bridge_underside(i: int) -> Canvas:
    """Water tile under a bridge edge: side beam, pontoon float, shadow."""
    cv = water("WaterDeep", 6201 + i)
    for x in range(T):
        cv.set(x, 0, H["w2"]); cv.set(x, 1, H["w1"]); cv.set(x, 2, H["w0"])
    cv.ellipse(7.5, 4, 6.2, 2.6, H["w1"])
    cv.ellipse(7.5, 3.6, 5.2, 1.8, H["w2"])
    cv.hline(3, 12, 3, H["w3"])
    for x in (4, 11):
        cv.vline(x, 2, 6, H["i1"])
    for x in range(T):
        for y in range(7, 11):
            if y < 9 or checker(x, y):
                tint(cv, x, y, H["deep0"], 0.5)
        if (x + i) % 3:
            cv.set(x, 7 if 2 < x < 13 else 4, H["foam2"])
    return cv


def mooring_post(i: int) -> Canvas:
    cv = quay(6301 + i)
    obj = tile()
    obj.rect(5, 6, 10, 12, H["i1"])
    obj.vline(5, 6, 12, H["i2"]); obj.vline(6, 7, 12, H["i2"])
    obj.ellipse(7.5, 5.5, 3.6, 1.8, H["i2"])
    obj.ellipse(7.5, 5.2, 2.4, 1.0, H["i3"])
    obj.set(6, 4, H["i4"])
    obj.hline(4, 11, 8, H["r1"]); obj.hline(4, 11, 9, H["r0"])
    obj.hline(5, 10, 10, H["r1"])
    for k in range(5):          # rope trailing off to the water
        obj.set(3 - k // 2, 10 + k, H["r1"])
    obj.hline(5, 10, 13, H["i0"])
    return place(cv, finish(obj, H), 0.5)


def brazier(i: int) -> Canvas:
    cv = quay(6401 + i)
    glow(cv, 8, 6, 10, H["warm"], 0.5)
    obj = tile()
    for x, lean in ((5, -1), (10, 1), (8, 0)):
        for k in range(6):
            obj.set(x + (lean * k) // 3, 9 + k, H["i1"] if k < 5 else H["i2"])
    obj.ellipse(7.5, 8, 5, 2.0, H["i2"])
    obj.hline(3, 12, 9, H["i1"])
    obj.ellipse(7.5, 7.6, 4, 1.2, H["f0"])
    flame = [(5, 6, "f0"), (6, 5, "f1"), (7, 4, "f1"), (8, 3, "f2"), (8, 5, "f2"), (7, 6, "f2"),
             (9, 5, "f1"), (10, 6, "f0"), (7, 5, "f3"), (8, 4, "f3"), (6, 6, "f1"), (9, 6, "f1"),
             (7, 2, "f1") if i == 0 else (9, 2, "f1"), (8, 1, "f0") if i == 0 else (6, 3, "f0")]
    for x, y, c in flame:
        obj.set(x, y, H[c])
    finish(obj, H, rim_top=False, rim_left=False)
    return place(cv, obj, 0.35)


def repair_stall(i: int) -> Canvas:
    """Boat-repair bench: trestle, a hull plank under repair, mallet, tar pot."""
    cv = quay(6501 + i)
    obj = tile()
    for x in (3, 12):
        obj.vline(x, 9, 13, H["w1"])
    obj.rect(1, 6, 14, 9, H["w3"]); obj.hline(1, 14, 6, H["w4"]); obj.hline(1, 14, 9, H["w1"])
    obj.rect(2, 4, 10, 5, H["w4"]); obj.hline(2, 10, 4, H["w5"])        # plank on the bench
    obj.set(5, 5, H["nail"]); obj.set(8, 5, H["nail"])
    obj.rect(11, 2, 13, 5, H["i0"]); obj.hline(11, 13, 2, H["i2"])      # tar pot
    obj.set(12, 3, H["ink"])
    obj.hline(4, 9, 7, H["w2"]); obj.rect(9, 7, 10, 8, H["i3"])          # mallet
    obj.set(2, 10, H["c2"]); obj.set(2, 11, H["c1"]); obj.set(1, 11, H["c2"])   # rag
    return place(cv, finish(obj, H), 0.5)


def tender_boat(i: int) -> Canvas:
    """Shallow-draught tender moored in the shallows (it sits on water)."""
    cv = water("WaterShallow", 6601 + i)
    obj = tile()
    for y in range(4, 12):
        inset = abs(y - 7.5) // 1.5 + (2 if y in (4, 11) else 0)
        obj.hline(int(1 + inset), int(14 - inset), y, H["w2"])
    obj.hline(3, 12, 4, H["w4"]); obj.hline(2, 13, 5, H["w3"])
    obj.rect(3, 6, 12, 9, H["w1"])
    for x in (6, 10):
        obj.vline(x, 5, 10, H["w3"])
    obj.hline(3, 12, 10, H["w1"])
    obj.hline(0, 4, 8, H["w5"])         # oar shipped over the side
    obj.set(1, 9, H["w4"])
    finish(obj, H)
    for x in range(1, 15):              # wake/foam around the hull
        if (x + i) % 3:
            cv.set(x, 13, H["foam2"])
    cv.set(14, 12, H["foam"]); cv.set(0, 11, H["foam2"])
    return place(cv, obj, 0.5)


def salt_stall(i: int) -> Canvas:
    cv = quay(6701 + i)
    obj = tile()
    obj.rect(1, 8, 14, 13, H["ban1"]); obj.hline(1, 14, 8, H["ban2"])   # cloth-skirted table
    for x in range(2, 14, 3):
        obj.vline(x, 9, 13, H["ban0"])
    obj.hline(1, 14, 7, H["w3"])
    for cx, heap in ((4.5, ("rs1", "rs2", "rs3", "rs4")), (11, ("salt0", "salt1", "salt1", "salt2"))):
        obj.ellipse(cx, 6.5, 3.2, 1.6, H["w2"])          # basket
        obj.hline(int(cx - 3), int(cx + 3), 7, H["w4"])
        for y in range(2, 7):
            half = (y - 1) * 0.6
            for x in range(16):
                if abs(x - cx) <= half:
                    obj.set(x, y, H[heap[1] if x > cx else heap[2]])
        obj.set(int(cx), 2, H[heap[3]]); obj.set(int(cx - 1), 4, H[heap[3]])
    return place(cv, finish(obj, H), 0.5)


def salt_sacks(i: int) -> Canvas:
    cv = quay(6801 + i)
    obj = tile()
    for (x, y) in ((4.5, 10), (11, 10), (7.5, 5.5)):
        obj.ellipse(x, y, 3.6, 3.0, H["sand1"])
        obj.ellipse(x - 1, y - 1, 2.0, 1.6, H["sand2"])
        obj.set(int(x), int(y - 3), H["c1"])
        obj.set(int(x), int(y - 3) - 1, H["sand3"])
        obj.hline(int(x) - 2, int(x) + 2, int(y + 2), H["sand0"])
    obj.rect(10, 9, 12, 10, H["ban1"])                     # red salt stamp
    finish(obj, H)
    place(cv, obj, 0.5)
    for x, y in ((2, 14), (3, 14), (4, 15), (13, 14)):     # spilt red salt
        cv.set(x, y, H["rs2"] if x % 2 else H["rs3"])
    return cv


def crates_top(i: int) -> Canvas:
    """Stacked cargo seen from above: the bulk of a crate wall. 0-2 common lids,
    3-4 rare (stencilled lid, tarp)."""
    rng = noise_rng(6901 + i)
    cv = tile(H["ink"])
    if i in (0, 1, 3):
        horiz = i != 1
        cv.rect(1, 1, 14, 14, H["w1"])
        for k in range(1, 15):
            if k % 4 == 0:
                if horiz:
                    cv.hline(1, 14, k, H["w0"])
                else:
                    cv.vline(k, 1, 14, H["w0"])
            elif k % 4 == 1:
                if horiz:
                    cv.hline(2, 13, k, H["w2"])
                else:
                    cv.vline(k, 2, 13, H["w2"])
        cv.hline(1, 14, 1, H["w3"]); cv.vline(1, 1, 14, H["w2"])
        cv.hline(1, 14, 14, H["w0"]); cv.vline(14, 1, 14, H["w0"])
        for (x, y) in ((1, 1), (14, 1), (1, 14), (14, 14)):
            cv.set(x, y, H["i2"])
        if i == 3:
            cv.rect(5, 6, 10, 9, H["ban0"]); cv.hline(5, 10, 6, H["ban1"])   # stencilled mark
        cv.set(rng.randrange(3, 12), rng.randrange(3, 12), H["w3"])
    elif i == 2:        # two barrels
        cv.rect(0, 0, 15, 15, H["w0"])
        for cx, cy in ((4.5, 5), (11, 10.5)):
            cv.ellipse(cx, cy, 3.6, 3.6, H["i1"])
            cv.ellipse(cx, cy, 2.8, 2.8, H["w2"])
            cv.ellipse(cx, cy, 1.4, 1.4, H["w1"])
            cv.set(int(cx - 2), int(cy - 2), H["w3"])
    else:               # tarp lashed over cargo
        cv.rect(1, 1, 14, 14, H["c0"])
        for y in range(1, 15):
            for x in range(1, 15):
                if (x + y * 2) % 7 == 0:
                    cv.set(x, y, H["s0"])
        cv.hline(1, 14, 1, H["c2"]); cv.vline(1, 1, 14, H["c1"])
        cv.vline(7, 1, 14, H["r0"]); cv.hline(1, 14, 8, H["r0"]); cv.set(7, 8, H["r1"])
    return cv


def crates_face(i: int) -> Canvas:
    """CratesFace: the front of the stacked cargo above a walkable tile."""
    cv = quay(7001 + i)
    obj = tile()
    if i in (0, 1):     # one tall crate: lid on top, planked front with a brace
        obj.rect(1, 0, 14, 3, H["w2"]); obj.hline(1, 14, 0, H["w3"]); obj.hline(1, 14, 3, H["w0"])
        obj.rect(1, 4, 14, 14, H["w2"])
        for y in (7, 11):
            obj.hline(1, 14, y, H["w1"])
        for k in range(10):
            obj.set(2 + k, 4 + k, H["w3"]); obj.set(3 + k, 4 + k, H["w1"])
        obj.vline(1, 4, 14, H["w3"]); obj.vline(14, 4, 14, H["w1"])
        if i == 1:
            obj.rect(9, 9, 12, 11, H["ban0"]); obj.hline(9, 12, 9, H["ban1"])
    elif i == 2:        # small crate on a barrel
        obj.rect(1, 0, 14, 2, H["w3"]); obj.hline(1, 14, 0, H["w4"])
        obj.rect(2, 3, 13, 7, H["w2"]); obj.hline(2, 13, 5, H["w1"]); obj.vline(2, 3, 7, H["w3"])
        obj.rect(4, 8, 11, 14, H["w3"]); obj.vline(4, 8, 14, H["w4"]); obj.vline(11, 8, 14, H["w1"])
        obj.hline(4, 11, 9, H["i1"]); obj.hline(4, 11, 13, H["i1"])
    else:               # sacks against the crate wall
        obj.rect(1, 0, 14, 4, H["w2"]); obj.hline(1, 14, 0, H["w4"]); obj.hline(1, 14, 4, H["w1"])
        for (x, y) in ((4.5, 10), (11, 10)):
            obj.ellipse(x, y, 3.6, 3.6, H["sand1"])
            obj.ellipse(x - 1, y - 1, 2.0, 1.8, H["sand2"])
            obj.set(int(x), int(y - 4), H["c1"])
    finish(obj, H, rim_top=False)
    return place(cv, obj, 0.55, dx=0, dy=1)


def lantern_post(i: int) -> Canvas:
    cv = quay(7101 + i)
    glow(cv, 11, 6, 9, H["warm"], 0.45)
    obj = tile()
    obj.vline(5, 2, 14, H["w3"]); obj.vline(6, 2, 14, H["w1"])
    obj.hline(4, 7, 14, H["s1"])
    obj.hline(5, 11, 2, H["w3"]); obj.hline(6, 11, 3, H["w1"])        # arm
    obj.vline(11, 3, 4, H["r0"])
    obj.rect(9, 5, 13, 10, H["i1"])
    obj.rect(10, 6, 12, 9, H["lamp"])
    obj.set(11, 7, H["f3"]); obj.set(11, 8, H["f3"])
    obj.hline(9, 13, 5, H["i2"])
    if i == 1:
        obj.rect(10, 6, 12, 6, H["ban2"])    # red paper shade band
    finish(obj, H, rim_left=False)
    return place(cv, obj, 0.4)


def salt_cobble(i: int) -> Canvas:
    """Red Salt market cobbles: rounded setts in staggered 4 px courses, warm
    grey-brown, a few reddish, each with a lit top edge and a shaded foot,
    red and white salt caught in the joints. 0-3 common, 4-5 rare (a spill of
    red salt, a scatter of white crystals)."""
    rng = noise_rng(7301 + i)
    cv = tile(H["c0"])
    tones = ["c1", "c2", "c2", "c2", "c1", "c2"]
    for row in range(4):
        y0 = row * 4
        x = -2 * (row % 2) - rng.randrange(0, 2)
        while x < T:
            w = rng.choice([4, 5, 5, 6])
            tone = H[rng.choice(tones)]
            for yy in range(y0, y0 + 3):
                for xx in range(x, x + w - 1):
                    if not 0 <= xx < T:
                        continue
                    end = xx in (x, x + w - 2)
                    if end and yy != y0 + 1:
                        continue            # rounded ends
                    c = tone
                    if yy == y0:
                        c = mix(tone, H["c3"], 0.45)
                    elif yy == y0 + 2:
                        c = mix(tone, H["c0"], 0.30)
                    cv.set(xx, yy, c)
            x += w
    for _ in range(2 + (8 if i == 4 else 0)):      # salt in the joints
        x, y = rng.randrange(0, T), rng.randrange(0, T)
        if cv.get(x, y) == H["c0"]:
            cv.set(x, y, H[rng.choice(["rs2", "rs3"] if i == 4 else ["rs1", "rs1", "rs2"])])
    if i == 4:
        for _ in range(9):
            x, y = 8 + int(rng.gauss(0, 2.4)), 8 + int(rng.gauss(0, 1.6))
            if 2 <= x < T - 2 and 2 <= y < T - 2:
                cv.set(x, y, H[rng.choice(["rs2", "rs3", "rs4"])])
    elif i == 5:
        for _ in range(6):
            x, y = rng.randrange(2, 14), rng.randrange(2, 14)
            cv.set(x, y, H[rng.choice(["salt1", "salt2"])])
    return cv


def packed_earth(i: int) -> Canvas:
    """Packed earth lanes between the houses: trodden sandy ground in soft
    patches and a few pebbles. 0-3 common, 4 rare (a little salt and straw)."""
    rng = noise_rng(7401 + i)
    n = smooth_noise(rng, passes=2)
    cv = tile()
    ramp = ["c1", "sand0", "sand0", "sand1"]
    for y in range(T):
        for x in range(T):
            v = 1.6 + 1.8 * n[y][x] + (0.12 if checker(x, y) else -0.12)
            cv.set(x, y, H[ramp[max(0, min(3, int(round(v))))]])
    for _ in range(rng.randrange(1, 3)):            # pebbles
        x, y = rng.randrange(1, 15), rng.randrange(1, 14)
        cv.set(x, y, H["c2"])
        tint(cv, x, y + 1, H["c0"], 0.4)
    if i == 4:
        for _ in range(6):
            x, y = rng.randrange(2, 14), rng.randrange(2, 14)
            cv.set(x, y, H[rng.choice(["salt1", "r1", "r2"])])
    return cv


def build_harbor():
    groups = [
        ("WaterDeep", [water("WaterDeep", 4001 + i, glints=1 if i >= 4 else 0) for i in range(6)], 4),
        ("WaterCalm", [water("WaterCalm", 4101 + i, glints=1 if i >= 4 else 0) for i in range(6)], 4),
        ("WaterFoam", [foam(i) for i in range(6)], None),
        ("WaterShallow", [water("WaterShallow", 4201 + i, glints=1 if i >= 4 else 0) for i in range(6)], 4),
        ("BridgePlank", [bridge_plank(i) for i in range(6)], 4),
        ("BridgeCable", [bridge_cable(i) for i in range(3)], None),
        ("BridgeBrokenEnd", [bridge_broken(i) for i in range(2)], None),
        ("QuayStone", [quay_stone(i) for i in range(9)], 5),
        ("MooringPost", [mooring_post(0)], None),
        ("Brazier", [brazier(i) for i in range(2)], None),
        ("RepairStall", [repair_stall(0)], None),
        ("TenderBoat", [tender_boat(0)], None),
        ("SaltStall", [salt_stall(0)], None),
        ("SaltSacks", [salt_sacks(0)], None),
        ("Crates", [crates_top(i) for i in range(5)], 3),
        ("LanternPost", [lantern_post(i) for i in range(2)], None),
        ("Footprint", [quay_stone(i) for i in range(5)], None),
        ("SaltCobble", [salt_cobble(i) for i in range(6)], 4),
        ("PackedEarth", [packed_earth(i) for i in range(5)], 4),
        ("CobbleFootprint", [salt_cobble(i) for i in range(4)], None),
        ("EarthFootprint", [packed_earth(i) for i in range(4)], None),
        ("CratesFace", [crates_face(i) for i in range(4)], None),
        ("QuayLedge", [quay_ledge(i) for i in range(3)], None),
        ("BridgeUnderside", [bridge_underside(i) for i in range(2)], None),
    ]
    waters = ["WaterDeep", "WaterCalm", "WaterFoam", "WaterShallow"]
    extra = {
        "kinds": HARBOR_KINDS,
        "walls": ["Crates"],
        "faces": [{"wall": "Crates", "face": "CratesFace"}],
        "ledges": [
            {"upper": ["QuayStone", "MooringPost", "Brazier", "RepairStall", "SaltStall",
                       "SaltSacks", "LanternPost", "Crates", "Footprint", "SaltCobble",
                       "PackedEarth", "CobbleFootprint", "EarthFootprint"],
             "lower": waters, "group": "QuayLedge"},
            {"upper": ["BridgePlank", "BridgeCable"], "lower": waters, "group": "BridgeUnderside"},
        ],
    }
    return groups, extra


# ================================================================== output

def write_skin(name: str, groups, extra) -> dict:
    sh = Sheet(cell=16, columns=16)
    rare = []
    for group, canvases, rare_from in groups:
        for i, cv in enumerate(canvases):
            assert cv.w == T and cv.h == T, (group, i)
            sh.add(f"{group}_{i}", cv, group=group)
        if rare_from is not None and rare_from < len(canvases):
            rare.append({"group": group, "from": rare_from})
    png, js = OUT / f"{name}.png", OUT / f"{name}.json"
    sh.build(png, js)
    meta = json.loads(js.read_text(encoding="utf-8"))
    names = {g for g, _, _ in groups}
    for k in extra["kinds"]:
        assert k in names, k
    meta.update(extra)
    meta["rare"] = rare
    js.write_text(json.dumps(meta, ensure_ascii=False, indent=1), encoding="utf-8")
    return meta


# ------------------------------------------------------------------ previews

def h32(x: int, y: int, salt: int = 0) -> int:
    n = (x * 374761393 + y * 668265263 + salt * 2246822519) & 0xFFFFFFFF
    n = ((n ^ (n >> 13)) * 1274126177) & 0xFFFFFFFF
    return n ^ (n >> 16)


def render_map(groups, extra, grid, walkable_shadow=True):
    """grid[y][x] = kind name, y = 0 at the BOTTOM (Unity). Applies the same
    rules the runtime uses: hash variants, ~8% rare, wall faces, ledges, and a
    4-row soft shadow on non-wall tiles directly under a wall."""
    from PIL import Image
    import numpy as np
    sprites = {g: cvs for g, cvs, _ in groups}
    rare = {r["group"]: r["from"] for r in extra.get("rare", [])} if "rare" in extra else \
        {g: rf for g, _, rf in groups if rf is not None}
    walls = set(extra["walls"])
    faces = {f["wall"]: f["face"] for f in extra["faces"]}
    ledges = extra.get("ledges", [])
    H_, W_ = len(grid), len(grid[0])
    img = np.zeros((H_ * T, W_ * T, 4), dtype=np.uint8)
    for y in range(H_):
        for x in range(W_):
            kind = grid[y][x]
            below = grid[y - 1][x] if y > 0 else kind
            above = grid[y + 1][x] if y + 1 < H_ else kind
            group = kind
            if kind in walls and below not in walls and kind + "Face" in sprites:
                group = faces.get(kind, kind)
            for lg in ledges:
                if kind in lg["lower"] and above in lg["upper"]:
                    group = lg["group"]
            vs = sprites[group]
            hv = h32(x, y)
            rf = rare.get(group)
            if rf is not None and rf < len(vs):
                if hv % 1000 < 80:
                    idx = rf + (hv >> 10) % (len(vs) - rf)
                else:
                    idx = (hv >> 10) % rf
            else:
                idx = (hv >> 10) % len(vs)
            px = vs[idx].px.astype(np.float32).copy()
            if walkable_shadow and kind not in walls and above in walls:
                for r, a in enumerate((0.5, 0.36, 0.22, 0.1)):
                    px[r, :, :3] *= (1 - a)
            oy = (H_ - 1 - y) * T
            img[oy:oy + T, x * T:(x + 1) * T] = px.astype(np.uint8)
    return Image.fromarray(img, "RGBA")


def m06_grid():
    # Rough stand-in for the M06 room shapes only (no pillars, channels or
    # props); M06MineCampMapLayout.Build is the authority for the real map.
    W, Hh = 96, 64
    t = [["WallTop"] * W for _ in range(Hh)]

    def carve(x0, y0, w, h):
        for x in range(x0, x0 + w):
            for y in range(y0, y0 + h):
                hh = (x * 19 + y * 29) & 15
                t[y][x] = ("FloorPuddle" if hh == 0 else "FloorCracked" if hh == 4
                           else "FloorMoss" if hh == 9 else "FloorPlain")
    for r in ((6, 6, 22, 12), (34, 6, 28, 12), (68, 8, 22, 18), (6, 26, 26, 16), (38, 26, 32, 20),
              (36, 50, 44, 10), (27, 10, 8, 4), (61, 10, 8, 4), (14, 17, 4, 10), (31, 32, 8, 4),
              (48, 17, 4, 10), (68, 25, 4, 4), (52, 45, 4, 6)):
        carve(*r)
    walk = {"FloorPlain", "FloorCracked", "FloorPuddle", "FloorMoss", "GateOpen", "BellPedestal",
            "WetClothSpot", "ExtractionHatch", "FloorDrain"}
    for x in range(1, W - 1):
        for y in range(1, Hh - 1):
            if t[y][x] == "WallTop" and t[y - 1][x] in walk:
                t[y][x] = "WallMoss" if (x + y) % 5 == 0 else "WallGrating"
    t[38][54] = "FloorDrain"
    t[36][62] = "FloorDrain"
    # Extra kinds the M06 layout itself does not place, dropped in so the
    # preview shows every sprite family in context.
    t[34][18] = "BellPedestal"
    t[30][24] = "WetClothSpot"
    t[12][78] = "ExtractionHatch"
    t[20][80] = "Rubble"; t[20][81] = "Rubble"; t[33][8] = "Rubble"
    for y in range(10, 14):
        t[y][30] = "GateClosed"
    for y in range(10, 14):
        t[y][64] = "GateOpen"
    for x in (44, 58):
        if t[46][x] in ("WallGrating", "WallMoss"):
            t[46][x] = "WallTorch"
    t[18][9] = "WallTorch"
    t[42][20] = "WallCorner"; t[42][26] = "WallCorner"
    return t


def harbor_grid():
    W, Hh = 64, 40
    t = [[None] * W for _ in range(Hh)]
    for x in range(W):
        for y in range(Hh):
            if y < 5:
                k = "WaterDeep"
            elif y < 11:
                k = "WaterCalm"
            elif y < 14:
                k = "WaterFoam" if x % 3 == 0 else "WaterShallow"
            elif x < 3 or y >= Hh - 4:
                k = "Crates"
            else:
                k = "QuayStone"
            t[y][x] = k
    for y in range(2, 14):                 # jetty (M04 style, north-south)
        for x in range(30, 34):
            t[y][x] = "BridgePlank"
    for x in range(30, 34):
        t[1][x] = "BridgeBrokenEnd"
    for x in range(40, 64):                # pontoon bridge (Whitewater style, east-west)
        for y in range(4, 10):
            t[y][x] = "BridgeCable" if y in (4, 9) else "BridgePlank"
    for (x, y, k) in ((12, 14, "MooringPost"), (24, 14, "MooringPost"), (36, 14, "MooringPost"),
                      (18, 12, "TenderBoat"), (8, 20, "Brazier"), (38, 16, "Brazier"),
                      (16, 18, "LanternPost"), (44, 18, "LanternPost"), (48, 24, "RepairStall"),
                      (20, 30, "SaltStall"), (22, 30, "SaltSacks"), (23, 30, "SaltSacks"),
                      (50, 30, "Crates"), (51, 30, "Crates"), (10, 27, "Crates"), (58, 22, "Brazier")):
        t[y][x] = k
    return t


def previews(out_dir: Path, ug, hb) -> None:
    from PIL import Image
    out_dir.mkdir(parents=True, exist_ok=True)
    full = render_map(ug[0], ug[1], m06_grid())
    full.save(out_dir / "underground_m06_full.png")
    # 64x40-tile sample around the pump hall and barracks (Unity y 20..59, x 4..67)
    sample = full.crop((4 * T, (64 - 60) * T, 68 * T, (64 - 20) * T))
    sample.save(out_dir / "underground_m06_sample.png")
    zoom = full.crop((30 * T, (64 - 48) * T, 70 * T, (64 - 26) * T))
    zoom.resize((zoom.width * 2, zoom.height * 2), Image.NEAREST).save(out_dir / "underground_zoom2x.png")
    # one in-game screen (20 x 11.25 tiles at 3x) around the pump hall's north wall
    game = full.crop((40 * T, (64 - 50) * T, 60 * T, (64 - 50) * T + 180))
    game.resize((960, 540), Image.NEAREST).save(out_dir / "underground_gamescreen.png")
    game = full.crop((4 * T, (64 - 44) * T, 24 * T, (64 - 44) * T + 180))
    game.resize((960, 540), Image.NEAREST).save(out_dir / "underground_gamescreen_b.png")
    hp = render_map(hb[0], hb[1], harbor_grid())
    hp.save(out_dir / "harbor_sample.png")
    hz = hp.crop((0, 14 * T, 40 * T, 34 * T))
    hz.resize((hz.width * 2, hz.height * 2), Image.NEAREST).save(out_dir / "harbor_zoom2x.png")
    game = hp.crop((6 * T, (40 - 21) * T, 26 * T, (40 - 21) * T + 180))
    game.resize((960, 540), Image.NEAREST).save(out_dir / "harbor_gamescreen.png")
    game = hp.crop((36 * T, (40 - 26) * T, 56 * T, (40 - 26) * T + 180))
    game.resize((960, 540), Image.NEAREST).save(out_dir / "harbor_gamescreen_b.png")
    contact(out_dir / "underground_contact.png", ug[0])
    contact(out_dir / "harbor_contact.png", hb[0])


def contact(out_path: Path, groups, scale: int = 4) -> None:
    """Every sprite at `scale`x, one group per row, with the group name."""
    from PIL import Image, ImageDraw
    rows = len(groups)
    cols = max(len(c) for _, c, _ in groups)
    lw = 150
    img = Image.new("RGBA", (lw + cols * (T * scale + 4), rows * (T * scale + 4)), (40, 40, 48, 255))
    d = ImageDraw.Draw(img)
    for r, (g, cvs, rf) in enumerate(groups):
        y = r * (T * scale + 4)
        d.text((4, y + 4), g + (f" rare>={rf}" if rf is not None else ""), fill=(230, 230, 230, 255))
        for c, cv in enumerate(cvs):
            im = cv.image().resize((T * scale, T * scale), Image.NEAREST)
            img.paste(im, (lw + c * (T * scale + 4), y), im)
    img.save(out_path)


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--preview", type=Path, default=None, help="write preview renders to this folder")
    args = ap.parse_args()
    ug = build_underground()
    hb = build_harbor()
    ug_meta = write_skin("underground_skin", *ug)
    hb_meta = write_skin("harbor_skin", *hb)
    ug[1]["rare"] = ug_meta["rare"]
    hb[1]["rare"] = hb_meta["rare"]
    print("wrote", OUT / "underground_skin.png", len(ug_meta["sprites"]), "sprites")
    print("wrote", OUT / "harbor_skin.png", len(hb_meta["sprites"]), "sprites")
    if args.preview:
        previews(args.preview, ug, hb)
        print("previews in", args.preview)


if __name__ == "__main__":
    main()
