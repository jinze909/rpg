"""Generate the Linchao harbor-town daytime tileset and props.

Run:  python3 tools/art/linchao_day.py
Writes Assets/Game/Resources/World/Linchao/linchao_day.png + linchao_day_atlas.json.
Same pipeline as whitewater_night.py: pixel art drawn in code from one fixed
palette, 16 px tiles, 16 PPU, props with bottom pivots, a dark outline and a
warm late-afternoon sun rim on their upper edges (light comes from the west).

Animated groups follow the runtime naming rule (water_*, shore_*): the
renderer cycles their frames. Every other group is a set of static variants.
"""
from __future__ import annotations

import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from pixelkit import Canvas, Sheet, noise_rng, rgba  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/Game/Resources/World/Linchao"

P = {k: rgba(v) for k, v in {
    # sea
    "sea0": "1c4d72", "sea1": "215e88", "sea2": "28709b", "sea3": "3285ad", "sea4": "4a9dc0",
    "sh0": "2a7c9d", "sh1": "338fab", "sh2": "42a0b6", "sh3": "5cb3c0",
    "glint": "d4f1ea", "foam": "f5faef", "foam2": "bde3dc",
    # sand
    "sa0": "b39566", "sa1": "c9ac78", "sa2": "d9bf8b", "sa3": "e6d2a1", "sa4": "f2e4bd",
    "wet0": "8b7656", "wet1": "a28a61",
    # grass, sunlit
    "g0": "46663a", "g1": "557842", "g2": "66894a", "g3": "7f9f58", "g4": "9fb96b", "g5": "c3d38f",
    "gd0": "3f5e36", "gd1": "4c6f3e", "gd2": "5a7f46",
    # cobble setts (warm granite)
    "c0": "75695e", "c1": "887b6e", "c2": "9a8c7b", "c3": "a89a86", "c4": "b7a891", "c5": "cbbda3",
    # promenade slabs (cooler, smoother)
    "r0": "7f7b73", "r1": "8f8a80", "r2": "a19b8f", "r3": "afa99b", "r4": "c2bbaa",
    # quay granite
    "q0": "50555a", "q1": "686d72", "q2": "7f8488", "q3": "969a9a", "q4": "afb1ac",
    "alg": "4f6b4a",
    # packed earth
    "e0": "7a5d42", "e1": "8d6e4e", "e2": "a1805c", "e3": "b6956b",
    # wood
    "w0": "3a2316", "w1": "573420", "w2": "76492a", "w3": "956135", "w4": "b37e49", "w5": "cf9f65",
    # whitewash
    "wa0": "978c7a", "wa1": "b9ae97", "wa2": "d4cab1", "wa3": "e8e0ca", "wa4": "f6f0de",
    # grey roof tiles
    "rf0": "373d46", "rf1": "4a525c", "rf2": "606973", "rf3": "79838e", "rf4": "98a2ab",
    # terracotta roof tiles
    "tc0": "6a2c1f", "tc1": "883b27", "tc2": "a44f31", "tc3": "bf683f", "tc4": "d78858",
    # festival red and gold
    "red0": "671418", "red1": "911e1e", "red2": "bb3025", "red3": "dd4832", "red4": "f47a52",
    "gold0": "a6762a", "gold1": "d2a23e", "gold2": "f0cc68",
    # memorial stone
    "st0": "585d5a", "st1": "707671", "st2": "8a8f87", "st3": "a5a89c", "st4": "c1c2b3", "st5": "d8d8c8",
    # cloth, leaves, misc
    "bl0": "2a476b", "bl1": "3b618d", "bl2": "5480ad", "bl3": "7da5ca", "bl4": "b6cfe2",
    "cl0": "877557", "cl1": "a7936e", "cl2": "c6b48b", "cl3": "e0d1aa",
    "lf0": "2c5530", "lf1": "3c6e36", "lf2": "538a3f", "lf3": "70a64b", "lf4": "98c463",
    "pk0": "b55571", "pk1": "dc8199", "pk2": "f6b8c8",
    "i0": "2d2f34", "i1": "474a50", "i2": "686c72", "i3": "8e9298",
    "win0": "262732", "win1": "3c3e4e", "glass": "6f8fa0",
    # outline and sun rim
    "ink": "231915", "sun": "fff0bf",
}.items()}

SHADOW = (38, 30, 58)          # cool shadow tint used with alpha
T = 16
CLEAR = (0, 0, 0, 0)


def tile() -> Canvas:
    return Canvas(T, T)


def checker(x: int, y: int) -> bool:
    return (x + y) % 2 == 0


def side_xy(side: str, i: int, d: int) -> tuple[int, int]:
    """Pixel i along an edge, d pixels in from that edge."""
    return {"n": (i, d), "s": (i, T - 1 - d), "w": (d, i), "e": (T - 1 - d, i)}[side]


# ---------------------------------------------------------------- water

def water(frame: int, frames: int, shallow: bool) -> Canvas:
    """Seamless sea surface; swell rolls toward the shore (south to north)."""
    cv = tile()
    base = ["sh0", "sh1", "sh2", "sh3"] if shallow else ["sea0", "sea1", "sea2", "sea3"]
    ph = 2 * math.pi * frame / frames
    for y in range(T):
        for x in range(T):
            v = (math.sin(2 * math.pi * (2 * y + x) / T + ph) * 0.50
                 + math.sin(2 * math.pi * (y - 2 * x) / T - 2 * ph + 1.1) * 0.32
                 + math.sin(2 * math.pi * (3 * y) / T + ph) * 0.18)
            d = 0.2 if checker(x, y) else -0.2
            i = max(0, min(3, int(round((v + 1) * 1.5 + d))))
            cv.set(x, y, P[base[i]])
    # short sun glints riding the crests
    # Sparse sun glints. Deep water tiles repeat across the whole bay, so
    # their glints are dim and blink (frames 1 and 3 only) to avoid a dot grid.
    rng = noise_rng(17 if shallow else 7)
    if shallow:
        for k in range(2):
            gx, gy = rng.randrange(T), rng.randrange(T)
            gy = (gy - frame * 4) % T
            gx = (gx + frame * (1 + k)) % T
            cv.set(gx, gy, P["glint"])
            cv.set((gx + 1) % T, gy, P["foam2"])
    elif frame % 2 == 1:
        gx, gy = (5 + frame * 3) % T, (11 - frame * 4) % T
        cv.set(gx, gy, P["sea4"])
        cv.set((gx + 1) % T, gy, P["sea4"])
    return cv


def shore(side: str, frame: int) -> Canvas:
    """Foam on a water cell that touches sand on `side`; washes in and out."""
    cv = tile()
    for i in range(T):
        reach = 1.6 + 1.4 * math.sin(2 * math.pi * (2 * i) / T + frame * math.pi / 2)
        depth = int(round(1 + reach))
        for d in range(depth + 3):
            if d < depth:
                c = P["foam"] if d < depth - 1 or (i + frame) % 3 else P["foam2"]
            elif d == depth:
                c = P["foam2"]
            else:
                if checker(i, d):
                    continue
                c = P["sh3"]
            cv.set(*side_xy(side, i, d), c)
    return cv


def quay_face(frame: int) -> Canvas:
    """Water cell under the quay: the granite wall face dropping into the sea,
    a dark wet band with weed, and foam slapping against its foot."""
    cv = tile()
    for y in range(0, 10):
        for x in range(T):
            off = 0 if y < 5 else 8
            if y in (4, 9) or (x + off) % 16 == 0:
                c = P["i0"] if y == 9 else P["q0"]
            elif y < 4:
                c = P["q2"] if y == 0 else P["q1"]
            elif y < 7:
                c = P["q1"] if y == 5 else P["q0"]
            else:
                c = P["alg"] if (x * 5 + y) % 4 else P["q0"]
            cv.set(x, y, c)
    for x in range(T):
        up = 1 + int(round(0.5 + 0.5 * math.sin(2 * math.pi * x / 16 * 3 + frame * math.pi / 2)))
        for d in range(up):
            cv.set(x, 10 + d, P["foam"] if d == 0 else P["foam2"])
        if (x * 3 + frame * 5) % 7 < 2:
            cv.set(x, 10 + up, P["foam2"])
    return cv


def coping() -> Canvas:
    """Quay cell above the sea: dressed coping stones along its south edge."""
    cv = tile()
    for x in range(T):
        joint = x % 8 == 7
        cv.set(x, 11, P["q1"])
        cv.set(x, 12, P["q0"] if joint else P["q4"])
        cv.set(x, 13, P["q0"] if joint else P["q3"])
        cv.set(x, 14, P["q0"] if joint else P["q3"])
        cv.set(x, 15, P["q4"] if not joint else P["q2"])
    return cv


def wet_lip(side: str) -> Canvas:
    """Sand cell whose `side` faces the sea: dark wet band."""
    cv = tile()
    for i in range(T):
        depth = 3 + (1 if (i * 5) % 7 < 3 else 0)
        for d in range(depth):
            if d == depth - 1 and checker(i, d):
                continue
            cv.set(*side_xy(side, i, d), P["wet0"] if d < 2 else P["wet1"])
    return cv


# ---------------------------------------------------------------- ground

def cobble(seed: int) -> Canvas:
    """Running-bond granite setts in 4 px courses; joints vary per variant,
    so neighbouring cells never show a repeated 16 px grid."""
    cv = Canvas(T, T, fill=P["c1"])
    rng = noise_rng(seed)
    kind = seed % 7
    for row in range(4):
        y0 = row * 4
        x = rng.randrange(0, 4)
        starts = [x - 6]
        while x < T:
            starts.append(x)
            x += rng.choice([4, 5, 5, 6, 6, 7])
        starts.append(x)
        for a, b in zip(starts, starts[1:]):
            tone = rng.choice(["c2", "c3", "c3", "c3", "c4", "c2"])
            if kind == 6:
                tone = rng.choice(["c3", "c4", "c4", "c5"])
            for yy in range(y0, y0 + 3):
                for xx in range(max(0, a), min(T, b - 1)):
                    c = P[tone]
                    if yy == y0 + 2:
                        c = P["c2"] if tone != "c2" else P["c1"]
                    cv.set(xx, yy, c)
            # rounded corners, sunlit top-left
            for (cx, cy) in ((a, y0), (b - 2, y0), (a, y0 + 2), (b - 2, y0 + 2)):
                if 0 <= cx < T:
                    cv.set(cx, cy, P["c1"])
            if 0 <= a + 1 < T:
                cv.set(a + 1, y0, P["c5"] if tone != "c2" else P["c4"])
            if 0 <= b - 1 < T:
                cv.set(b - 1, y0 + 1, P["c1"])
        for xx in range(T):
            cv.set(xx, y0 + 3, P["c0"] if rng.random() < 0.45 else P["c1"])
    if kind == 4:       # a square flagstone set into the setts
        cv.rect(3, 4, 12, 10, P["c1"])
        cv.rect(4, 4, 11, 9, P["c3"])
        cv.hline(4, 11, 4, P["c4"])
        cv.hline(4, 11, 9, P["c2"])
    elif kind == 5:     # moss in the joints, one sunken dark sett
        for _ in range(5):
            cv.set(rng.randrange(T), rng.choice([3, 7, 11, 15]), P["g1"])
        cv.rect(9, 8, 12, 10, P["c1"])
        cv.set(10, 8, P["c2"])
    elif kind == 3:     # a hairline crack
        x, y = rng.randrange(3, 12), 1
        while y < 14:
            cv.set(x, y, P["c0"])
            x += rng.choice([-1, 0, 1])
            y += 1
    return cv


def road(seed: int) -> Canvas:
    """Promenade: long smooth slabs in two 8 px courses."""
    cv = Canvas(T, T, fill=P["r0"])
    rng = noise_rng(seed)
    for row in range(2):
        y0 = row * 8
        x = rng.randrange(-8, 0)
        while x < T:
            w = rng.choice([7, 9, 10, 12])
            tone = rng.choice(["r2", "r2", "r3", "r3", "r1"])
            for yy in range(y0, y0 + 7):
                for xx in range(max(0, x), min(T, x + w - 1)):
                    c = P[tone]
                    if yy == y0:
                        c = P["r4"] if tone != "r1" else P["r3"]
                    elif yy == y0 + 6:
                        c = P["r1"]
                    elif rng.random() < 0.035:
                        c = P["r1"] if tone != "r1" else P["r2"]
                    cv.set(xx, yy, c)
            if 0 <= x < T:
                cv.vline(x, y0 + 1, y0 + 5, P["r3"] if tone != "r1" else P["r2"])
            x += w
    if seed % 4 == 3:   # worn hollow where everyone steps
        cv.ellipse(8, 11, 3, 1.4, P["r3"])
        cv.hline(6, 10, 10, P["r4"])
    return cv


def quay(seed: int) -> Canvas:
    """Quay granite: 16x8 blocks in a half bond, same joints for every variant."""
    cv = tile()
    rng = noise_rng(seed)
    kind = seed % 4
    for y in range(T):
        for x in range(T):
            off = 0 if y < 8 else 8
            if y in (7, 15) or (x + off) % 16 == 0:
                c = P["q0"]
            elif y in (0, 8):
                c = P["q4"] if (x + off) % 16 > 1 else P["q3"]
            elif y in (6, 14):
                c = P["q1"]
            else:
                r = rng.random()
                c = P["q2"] if r < 0.55 else P["q3"] if r < 0.85 else P["q1"]
            cv.set(x, y, c)
    if kind == 1:       # tar / rope stain
        cv.ellipse(10, 11, 3, 1.5, P["q1"])
        cv.set(9, 11, P["q0"])
    elif kind == 2:     # iron mooring ring
        cv.ellipse(5, 4, 2.4, 1.6, P["i1"])
        cv.ellipse(5, 4, 1.2, 0.6, P["q2"])
        cv.set(4, 3, P["i3"])
    elif kind == 3:     # a crack and a fish scale glint
        for k in range(6):
            cv.set(3 + k, 10 + (k % 2), P["q0"])
        cv.set(12, 4, P["sa4"])
    return cv


def grass(seed: int) -> Canvas:
    cv = tile()
    rng = noise_rng(seed)
    for y in range(T):
        for x in range(T):
            r = rng.random()
            cv.set(x, y, P["g2"] if r < 0.55 else P["g1"] if r < 0.8 else P["g3"])
    for _ in range(10):
        x, y = rng.randrange(T), rng.randrange(2, T)
        h = rng.choice([1, 2, 2, 3])
        for k in range(h):
            cv.set(x, y - k, P["g3"] if k < h - 1 else P["g4"])
        cv.set(x + 1, y, P["g1"])
    flowers = {0: ("gold2", 2), 1: ("wa4", 3), 2: ("pk1", 1)}[seed % 3]
    for _ in range(flowers[1]):
        x, y = rng.randrange(2, T - 2), rng.randrange(2, T - 2)
        cv.set(x, y, P[flowers[0]])
        cv.set(x, y + 1, P["g4"])
    return cv


def grass_dark(seed: int) -> Canvas:
    """Shaded, lusher grass for patches under trees and along walls."""
    cv = tile()
    rng = noise_rng(seed)
    for y in range(T):
        for x in range(T):
            r = rng.random()
            cv.set(x, y, P["gd1"] if r < 0.55 else P["gd0"] if r < 0.8 else P["gd2"])
    for _ in range(12):
        x, y = rng.randrange(T), rng.randrange(2, T)
        for k in range(rng.choice([1, 2, 3])):
            cv.set(x, y - k, P["g2"] if k else P["gd2"])
    return cv


def sand(seed: int) -> Canvas:
    cv = tile()
    rng = noise_rng(seed)
    for y in range(T):
        for x in range(T):
            r = rng.random()
            cv.set(x, y, P["sa2"] if r < 0.6 else P["sa1"] if r < 0.8 else P["sa3"])
    for k in range(2):                       # wind ripples, periodic in x
        y0 = 4 + k * 7 + seed % 3
        for x in range(T):
            y = y0 + int(round(math.sin(2 * math.pi * x / T + seed)))
            cv.set(x, y % T, P["sa1"])
            cv.set(x, (y - 1) % T, P["sa3"])
    if seed % 3 == 0:                        # a shell
        cv.set(5, 10, P["sa4"]); cv.set(6, 10, P["pk2"]); cv.set(5, 11, P["sa0"])
    elif seed % 3 == 1:                      # pebbles
        cv.set(11, 6, P["st2"]); cv.set(12, 6, P["st3"]); cv.set(3, 12, P["st2"])
    return cv


def earth(seed: int) -> Canvas:
    cv = tile()
    rng = noise_rng(seed)
    for y in range(T):
        for x in range(T):
            r = rng.random()
            cv.set(x, y, P["e1"] if r < 0.6 else P["e0"] if r < 0.8 else P["e2"])
    for _ in range(4):
        x, y = rng.randrange(1, T - 1), rng.randrange(1, T - 1)
        cv.set(x, y, P["e3"])
        cv.set(x + 1, y + 1, P["e0"])
    return cv


# ---------------------------------------------------------------- edges

def fringe(side: str, seed: int) -> Canvas:
    """Grass spilling over the edge of a paved or sandy cell (grass on `side`)."""
    cv = tile()
    rng = noise_rng(seed)
    for i in range(T):
        depth = 2 + int(2 * (0.5 + 0.5 * math.sin(i * 0.9 + seed))) + rng.choice([0, 0, 1])
        for d in range(depth):
            if d == depth - 1 and rng.random() < 0.5:
                continue
            c = P["g2"] if d < depth - 2 else P["g3"] if (i + d) % 3 else P["g1"]
            cv.set(*side_xy(side, i, d), c)
        if rng.random() < 0.35:
            cv.set(*side_xy(side, i, depth), P["g4"])
    return cv


def blend(side: str, seed: int) -> Canvas:
    """Sunlit grass dithering into a shaded-grass cell (sunlit grass on `side`)."""
    cv = tile()
    rng = noise_rng(seed)
    for i in range(T):
        for d in range(9):
            if rng.random() < (1 - d / 9.0) ** 1.4:
                cv.set(*side_xy(side, i, d), P[rng.choice(["g2", "g2", "g1", "g3"])])
    return cv


def drift(side: str, seed: int) -> Canvas:
    """Wind-blown sand creeping onto a paved cell (sand on `side`)."""
    cv = tile()
    rng = noise_rng(seed)
    for i in range(T):
        depth = 2 + int(round(1.5 + 1.5 * math.sin(2 * math.pi * i / T * 2 + seed)))
        for d in range(depth):
            if d == depth - 1 and rng.random() < 0.6:
                continue
            cv.set(*side_xy(side, i, d), P["sa2"] if d < depth - 1 else P["sa3"])
    return cv


def kerb(side: str) -> Canvas:
    """Kerb stones where the promenade meets the setts (setts on `side`)."""
    cv = tile()
    for i in range(T):
        joint = i % 8 == 7
        cv.set(*side_xy(side, i, 0), P["c0"])
        cv.set(*side_xy(side, i, 1), P["r0"] if joint else P["r4"])
        cv.set(*side_xy(side, i, 2), P["r0"] if joint else P["r3"])
        cv.set(*side_xy(side, i, 3), P["r1"])
    return cv


# ---------------------------------------------------------------- decals

def confetti(seed: int) -> Canvas:
    """Spent firecracker paper and festival scraps: small curled red slips."""
    cv = tile()
    rng = noise_rng(seed)
    for _ in range(2 + seed % 3):
        x, y = rng.randrange(1, T - 4), rng.randrange(2, T - 3)
        if rng.random() < 0.75:
            cv.hline(x, x + 2, y, P["red3"])
            cv.hline(x, x + 2, y + 1, P["red1"])
            cv.set(x + 1, y, P["red4"])
        else:
            cv.rect(x, y, x + 1, y + 1, P["gold1"])
            cv.set(x, y, P["gold2"])
            cv.set(x + 2, y + 1, P["red2"])
    return cv


def petals(seed: int) -> Canvas:
    cv = tile()
    rng = noise_rng(seed)
    for _ in range(7):
        x, y = rng.randrange(1, T - 1), rng.randrange(1, T - 1)
        cv.set(x, y, P[rng.choice(["pk2", "pk1", "pk1"])])
    for _ in range(2):
        x, y = rng.randrange(1, T - 2), rng.randrange(1, T - 2)
        cv.set(x, y, P["lf3"]); cv.set(x + 1, y, P["lf2"])
    return cv


def drain() -> Canvas:
    cv = tile()
    cv.rect(4, 6, 11, 10, P["i0"])
    for x in range(5, 11, 2):
        cv.vline(x, 7, 9, P["i2"])
    cv.hline(4, 11, 6, P["i1"])
    cv.hline(4, 11, 11, P["c4"])
    return cv


def shade(kind: str) -> Canvas:
    """Translucent shadow overlays. full / fade_e (cast east of a wall) /
    blob (small prop) / blob_l + blob_r (two-cell canopy shadow)."""
    cv = tile()
    for y in range(T):
        for x in range(T):
            if kind == "full":
                a = 64
            elif kind == "fade_e":
                a = int(64 * max(0.0, 1 - x / 14.0) ** 0.8)
            elif kind == "blob":
                d = ((x - 7.5) / 7.0) ** 2 + ((y - 11.5) / 3.2) ** 2
                a = int(78 * max(0.0, 1 - d)) if d < 1 else 0
            else:
                cx = 15.5 if kind == "blob_l" else -0.5
                d = ((x - cx) / 14.0) ** 2 + ((y - 9.5) / 5.5) ** 2
                a = int(70 * min(1.0, 1.6 * (1 - d))) if d < 1 else 0
            if a > 3:
                cv.set(x, y, (*SHADOW, a))
    return cv


def shadow_blob() -> Canvas:
    """Soft contact shadow for characters and loose props (centre pivot)."""
    cv = Canvas(16, 6)
    for y in range(6):
        for x in range(16):
            d = ((x - 7.5) / 7.5) ** 2 + ((y - 2.5) / 3.0) ** 2
            if d < 1:
                cv.set(x, y, (*SHADOW, int(110 * (1 - d) ** 0.7)))
    return cv


# ---------------------------------------------------------------- plinth

def plinth(part: str) -> Canvas:
    """Raised memorial platform, 9-slice. part in nw n ne w c e sw s se.
    Dressed dark granite top with an inset border, a tall sunlit step on the
    south face and a shaded east side, so it reads as raised above the setts."""
    cv = tile()
    rng = noise_rng(sum(ord(ch) * (i + 3) for i, ch in enumerate(part)))
    for y in range(T):
        for x in range(T):
            r = rng.random()
            cv.set(x, y, P["st2"] if r < 0.7 else P["st3"] if r < 0.88 else P["st1"])
    south = part.startswith("s")
    north = part.startswith("n")
    west = part.endswith("w")
    east = part.endswith("e")
    # slab joints
    for x in range(T):
        cv.set(x, 7, P["st1"])
    cv.vline(0, 0, 6, P["st1"])
    cv.vline(8, 8, 15, P["st1"])
    # polished border band, inset 3 px from the outer edge
    if north:
        cv.rect(0, 0, 15, 1, P["st4"])
        cv.hline(0, 15, 2, P["st1"])
        cv.hline(0, 15, 4, P["st3"])
    if west:
        cv.rect(0, 0, 1, 15, P["st4"])
        cv.vline(2, 0, 15, P["st1"])
        cv.vline(4, 3 if north else 0, 15, P["st3"])
    if east:
        cv.rect(12, 0, 15, 15, P["st1"])          # shaded east side face
        cv.vline(12, 0, 15, P["st3"])
        cv.vline(15, 0, 15, P["st0"])
        for y in range(2, 16, 5):
            cv.hline(13, 15, y, P["st0"])
    if south:
        cv.hline(0, 15, 6, P["st3"])
        cv.hline(0, 15, 7, P["st5"])              # sunlit nosing of the step
        cv.rect(0, 8, 15, 12, P["st1"])           # riser
        cv.hline(0, 15, 8, P["st2"])
        for x in range(2, T, 6):
            cv.vline(x, 8, 12, P["st0"])
        cv.hline(0, 15, 13, P["st0"])
        cv.rect(0, 14, 15, 15, (*SHADOW, 110))   # contact shadow on the setts
        if west:
            cv.vline(0, 6, 13, P["st4"])
        if east:
            cv.rect(12, 6, 15, 13, P["st0"])
    return cv


# ---------------------------------------------------------------- pier

def deck(seed: int) -> Canvas:
    """Pier decking. Piers run north-south, planks lie east-west."""
    cv = tile()
    rng = noise_rng(seed)
    for row in range(4):
        y0 = row * 4
        tone = rng.choice(["w3", "w3", "w4", "w2"])
        for y in range(y0, y0 + 4):
            for x in range(T):
                c = P[tone]
                if y == y0 + 3:
                    c = P["w0"]
                elif y == y0 and x % 9 != 4:
                    c = P["w4"] if tone != "w4" else P["w5"]
                cv.set(x, y, c)
        gx = rng.randrange(2, 14)
        cv.hline(gx, gx + 2, y0 + 1, P["w2"])
        cv.set(2, y0 + 1, P["i2"])
        cv.set(13, y0 + 1, P["i2"])
    if seed % 4 == 3:
        cv.ellipse(7, 9, 2.5, 1, P["w2"])       # wet patch
    return cv


def deck_side(side: str) -> Canvas:
    cv = deck(77 if side == "w" else 78)
    x0, x1 = (0, 2) if side == "w" else (13, 15)
    cv.rect(x0, 0, x1, 15, P["w1"])
    cv.vline(x0 if side == "w" else x1, 0, 15, P["w0"])
    for py in (2, 10):                          # pile tops
        cv.rect(x0, py, x1, py + 2, P["w2"])
        cv.set(x0 + 1, py, P["w4"])
    return cv


# ---------------------------------------------------------------- props

def finish(cv: Canvas, rim_top: bool = True, rim_left: bool = True) -> Canvas:
    """Warm sun rim on top and west edges, then the dark outline."""
    sr, sg, sb, _ = P["sun"]

    def warm(x, y, k):
        r, g, b, a = cv.get(x, y)
        cv.set(x, y, (int(r * (1 - k) + sr * k), int(g * (1 - k) + sg * k), int(b * (1 - k) + sb * k), a))

    if rim_top:
        for x in range(cv.w):
            for y in range(cv.h):
                if cv.opaque(x, y) and cv.px[y, x, 3] == 255:
                    if not cv.opaque(x, y - 1):
                        warm(x, y, 0.42)
                    break
    if rim_left:
        for y in range(cv.h):
            for x in range(cv.w):
                if cv.opaque(x, y) and cv.px[y, x, 3] == 255:
                    if not cv.opaque(x - 1, y):
                        warm(x, y, 0.22)
                    break
    cv.outline(P["ink"])
    return cv


def roof(cv: Canvas, x0: int, x1: int, y0: int, y1: int, kind: str, rng, broken: int = 0) -> None:
    """Chinese tiled roof seen from the front-top. Ridge at y0, eave at y1.
    x0..x1 is the eave span; the ridge has up-turned tips."""
    pal = [P[k] for k in (["rf0", "rf1", "rf2", "rf3", "rf4"] if kind == "grey"
                          else ["tc0", "tc1", "tc2", "tc3", "tc4"])]
    h = y1 - y0
    for y in range(y0 + 2, y1 + 1):
        t = (y - y0) / max(1, h)
        inset = int(round((1 - t) * 2))
        lift = 0
        for x in range(x0 + inset, x1 - inset + 1):
            col = (x - x0) % 4
            # barrel tiles: lit crest, mid, dark trough
            c = pal[3] if col == 0 else pal[2] if col in (1, 3) else pal[1]
            if t > 0.75:
                c = pal[2] if col == 0 else pal[1]
            if (y - y0) % 4 == 0 and col != 0:
                c = pal[1] if c != pal[1] else pal[0]
            if y < y0 + 4 and col == 0:
                c = pal[4]
            cv.set(x, y - lift, c)
    # eave: end-cap tiles and the curl at both ends
    for x in range(x0, x1 + 1):
        cv.set(x, y1, pal[0] if (x - x0) % 4 == 0 else pal[1])
        cv.set(x, y1 + 1, P["ink"] if (x - x0) % 4 == 0 else pal[0])
    for k, (dx, dy) in enumerate(((0, -1), (-1, -2), (-1, -3))):
        cv.set(x0 + dx, y1 + dy, pal[2])
        cv.set(x1 - dx, y1 + dy, pal[2])
    # ridge with up-turned tips
    cv.hline(x0 + 1, x1 - 1, y0, pal[0])
    cv.hline(x0 + 1, x1 - 1, y0 + 1, pal[1])
    cv.hline(x0 + 2, x1 - 2, y0, pal[2])
    for tip in (x0, x1):
        d = 1 if tip == x0 else -1
        cv.set(tip, y0 - 1, pal[1])
        cv.set(tip - d, y0 - 2, pal[2])
        cv.set(tip + d, y0, pal[1])
    for _ in range(broken):                  # cracked or missing tiles
        bx, by = rng.randrange(x0 + 3, x1 - 3), rng.randrange(y0 + 3, y1 - 2)
        cv.rect(bx, by, bx + 1, by + 1, pal[0])
        cv.set(bx + 2, by, P["w1"])


def wall(cv, x0, x1, y0, y1, tone="white"):
    """Front wall with eave shadow, corner posts and a stone footing."""
    if tone == "white":
        base, hi, lo = P["wa2"], P["wa3"], P["wa1"]
    elif tone == "wood":
        base, hi, lo = P["w3"], P["w4"], P["w2"]
    else:
        base, hi, lo = P["q3"], P["q4"], P["q2"]
    cv.rect(x0, y0, x1, y1, base)
    rng = noise_rng(x0 * 7 + y0)
    if tone == "wood":
        for x in range(x0, x1 + 1, 4):
            cv.vline(x, y0, y1, P["w1"])
            cv.vline(x + 1, y0, y1, hi)
    else:
        for _ in range((x1 - x0) * (y1 - y0) // 14):
            cv.set(rng.randrange(x0, x1 + 1), rng.randrange(y0, y1 + 1), lo if rng.random() < 0.7 else hi)
    cv.hline(x0, x1, y0, P["wa0"] if tone == "white" else P["w1"])
    cv.hline(x0, x1, y0 + 1, lo)
    cv.rect(x0, y1 - 3, x1, y1, P["st2"])
    for x in range(x0, x1 + 1, 6):
        cv.vline(x, y1 - 3, y1, P["st1"])
    cv.hline(x0, x1, y1 - 3, P["st3"])
    cv.vline(x0, y0, y1 - 4, P["w1"])
    cv.vline(x0 + 1, y0, y1 - 4, P["w2"])
    cv.vline(x1, y0, y1 - 4, P["w0"])
    cv.vline(x1 - 1, y0, y1 - 4, P["w1"])


def side_face(cv, x0, x1, y0, y1):
    """Shaded east gable face (sun is in the west)."""
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            cv.set(x, y, P["wa0"] if (x + y) % 5 else P["wa1"])
    cv.rect(x0, y1 - 3, x1, y1, P["st1"])


def door(cv, x0, y0, w=8, h=13, colour="w2", couplets=True):
    x1, y1 = x0 + w - 1, y0 + h - 1
    cv.rect(x0 - 1, y0 - 1, x1 + 1, y1, P["w0"])
    cv.rect(x0, y0, x1, y1, P[colour])
    cv.vline(x0 + w // 2, y0, y1, P["w0"])
    for x in (x0 + 1, x0 + w // 2 + 1):
        cv.vline(x, y0 + 1, y1 - 1, P["w3"] if colour == "w2" else P["red3"])
    cv.set(x0 + w // 2 - 1, y0 + h // 2, P["gold2"])
    cv.set(x0 + w // 2 + 1, y0 + h // 2, P["gold2"])
    cv.hline(x0 - 1, x1 + 1, y0 - 2, P["w1"])
    if couplets:
        cv.rect(x0 - 4, y0, x0 - 3, y0 + h - 3, P["red2"])
        cv.rect(x1 + 3, y0, x1 + 4, y0 + h - 3, P["red2"])
        for k in range(y0 + 1, y0 + h - 3, 3):
            cv.set(x0 - 4, k, P["gold1"])
            cv.set(x1 + 4, k, P["gold1"])
        cv.rect(x0, y0 - 5, x1, y0 - 3, P["red2"])
        cv.hline(x0 + 1, x1 - 1, y0 - 4, P["gold1"])


def window(cv, x0, y0, w=8, h=7, box=False, open_=False):
    x1, y1 = x0 + w - 1, y0 + h - 1
    cv.rect(x0 - 1, y0 - 1, x1 + 1, y1 + 1, P["w1"])
    cv.rect(x0, y0, x1, y1, P["win0"])
    if open_:
        cv.rect(x0, y0, x1, y0 + 1, P["win1"])
    else:
        for x in range(x0 + 1, x1, 2):
            cv.vline(x, y0, y1, P["w3"])
        cv.hline(x0, x1, y0 + h // 2, P["w3"])
        cv.set(x0 + 1, y0 + 1, P["glass"])
    cv.hline(x0 - 1, x1 + 1, y1 + 1, P["w3"])
    if box:
        cv.rect(x0 - 1, y1 + 2, x1 + 1, y1 + 3, P["w2"])
        for x in range(x0, x1 + 1, 2):
            cv.set(x, y1 + 1, P["lf3"] if x % 4 else P["red3"])
            cv.set(x + 1, y1 + 1, P["lf2"])


def hanging_lantern(cv, x, y):
    cv.set(x, y, P["w0"])
    cv.rect(x - 1, y + 1, x + 1, y + 4, P["red2"])
    cv.vline(x - 2, y + 2, y + 3, P["red1"])
    cv.vline(x + 2, y + 2, y + 3, P["red1"])
    cv.set(x, y + 2, P["red4"])
    cv.hline(x - 1, x + 1, y + 1, P["gold1"])
    cv.hline(x - 1, x + 1, y + 4, P["gold1"])
    cv.set(x, y + 5, P["gold2"])


def house_a() -> Canvas:
    """Whitewashed single-storey house, grey roof, door between two windows."""
    cv = Canvas(48, 56)
    rng = noise_rng(1)
    wall(cv, 3, 41, 28, 55)
    side_face(cv, 42, 44, 30, 55)
    roof(cv, 0, 46, 6, 28, "grey", rng)
    door(cv, 20, 40, 8, 15)
    window(cv, 7, 36, 8, 7, box=True)
    window(cv, 32, 36, 8, 7)
    hanging_lantern(cv, 15, 30)
    hanging_lantern(cv, 32, 30)
    return finish(cv)


def house_b() -> Canvas:
    """Two-storey shophouse, terracotta roof, balcony, open shutters below."""
    cv = Canvas(48, 64)
    rng = noise_rng(2)
    wall(cv, 3, 41, 24, 63)
    side_face(cv, 42, 44, 26, 63)
    roof(cv, 0, 46, 4, 23, "terra", rng)
    # upper floor: balcony rail and two shuttered windows
    window(cv, 8, 28, 8, 7)
    window(cv, 31, 28, 8, 7)
    cv.hline(3, 41, 38, P["w1"])
    cv.hline(3, 41, 39, P["w3"])
    for x in range(4, 41, 3):
        cv.vline(x, 40, 42, P["w2"])
    cv.hline(3, 41, 43, P["w1"])
    cv.hline(3, 41, 44, (*SHADOW, 120))
    # shop front: shutters folded back, goods on the counter
    cv.rect(7, 47, 39, 59, P["win1"])
    cv.rect(7, 47, 39, 48, P["win0"])
    for x in (7, 8, 38, 39):
        cv.vline(x, 47, 59, P["w3"] if x in (7, 38) else P["w2"])
    cv.rect(9, 54, 37, 59, P["w2"])
    cv.hline(9, 37, 54, P["w4"])
    for x in range(11, 36, 4):
        cv.rect(x, 51, x + 2, 53, P[rng.choice(["cl2", "gold1", "bl2", "red3", "lf3"])])
        cv.set(x, 51, P["sun"])
    # signboard under the eaves
    cv.rect(14, 24, 33, 27, P["w0"])
    cv.rect(15, 25, 32, 26, P["red2"])
    for x in range(17, 31, 4):
        cv.hline(x, x + 1, 25, P["gold2"])
    hanging_lantern(cv, 5, 39)
    hanging_lantern(cv, 41, 39)
    return finish(cv)


def house_c() -> Canvas:
    """Wide shop with a blue cloth awning and a tea table out front."""
    cv = Canvas(64, 56)
    rng = noise_rng(3)
    wall(cv, 3, 57, 28, 55)
    side_face(cv, 58, 60, 30, 55)
    roof(cv, 0, 62, 6, 28, "grey", rng)
    window(cv, 8, 35, 10, 7, open_=True)
    window(cv, 44, 35, 10, 7, box=True)
    door(cv, 27, 41, 10, 14, couplets=True)
    # awning: striped blue/white cloth sloping out over the door and window
    for y in range(31, 37):
        for x in range(5, 56):
            c = P["bl2"] if ((x - 5) // 4) % 2 == 0 else P["bl4"]
            if y == 36:
                c = P["bl1"] if ((x - 5) // 4) % 2 == 0 else P["bl3"]
            cv.set(x, y, c)
    for x in range(5, 56, 4):
        cv.set(x + 1, 37, P["bl1"])
        cv.set(x + 2, 37, P["bl1"])
    cv.hline(5, 55, 31, P["bl4"])
    for x in (5, 55):
        cv.vline(x, 37, 52, P["w1"])
    return finish(cv)


def house_d() -> Canvas:
    """Fisherman's plank house, terracotta roof, a net drying on the wall."""
    cv = Canvas(48, 56)
    rng = noise_rng(4)
    wall(cv, 3, 41, 28, 55, tone="wood")
    side_face(cv, 42, 44, 30, 55)
    roof(cv, 0, 46, 8, 28, "terra", rng, broken=2)
    door(cv, 9, 41, 8, 14, colour="w1", couplets=False)
    window(cv, 30, 36, 8, 6)
    # drying net hung on pegs
    for y in range(44, 53):
        for x in range(24, 40):
            if (x + y) % 3 == 0 or (x - y) % 3 == 0:
                cv.set(x, y, P["cl2"] if y < 50 else P["cl1"])
    cv.hline(23, 40, 44, P["w0"])
    for x in (27, 33, 38):
        cv.set(x, 52, P["red2"])     # floats
    return finish(cv)


def han_house() -> Canvas:
    """The small plain house behind the stele where Han Qiao serves a meal."""
    cv = Canvas(48, 48)
    rng = noise_rng(5)
    wall(cv, 4, 40, 24, 47)
    side_face(cv, 41, 43, 26, 47)
    roof(cv, 1, 45, 6, 24, "grey", rng)
    door(cv, 9, 34, 8, 13, couplets=False)
    window(cv, 26, 30, 10, 7)
    # a small chimney with a wisp, and a potted plant by the door
    cv.rect(34, 2, 37, 9, P["st1"])
    cv.hline(33, 38, 2, P["st3"])
    cv.set(35, 0, P["wa3"]); cv.set(36, 1, P["wa4"])
    cv.rect(19, 43, 22, 46, P["tc1"])
    cv.ellipse(20.5, 41, 2.5, 2, P["lf2"])
    cv.set(19, 40, P["lf4"])
    return finish(cv)


def jiang_house() -> Canvas:
    """Jiang Shen's old courtyard house: worn terracotta roof, laundry pole."""
    cv = Canvas(56, 48)
    rng = noise_rng(6)
    wall(cv, 4, 48, 22, 47)
    side_face(cv, 49, 51, 24, 47)
    roof(cv, 1, 53, 4, 22, "terra", rng, broken=3)
    door(cv, 22, 33, 9, 14, couplets=True)
    window(cv, 9, 29, 8, 7, box=True)
    window(cv, 37, 29, 8, 7)
    # a rack of dried fish under the eaves, a water jar
    cv.hline(36, 46, 24, P["w1"])
    for x in range(37, 46, 3):
        cv.vline(x, 25, 27, P["cl1"])
    cv.ellipse(42, 43, 3, 3.5, P["tc2"])
    cv.ellipse(42, 40.5, 2.5, 1, P["tc0"])
    cv.set(41, 42, P["tc4"])
    return finish(cv)


def warehouse() -> Canvas:
    """Harbour warehouse: dark plank gable, big sliding doors, signboard."""
    cv = Canvas(80, 64)
    rng = noise_rng(7)
    wall(cv, 4, 71, 26, 63, tone="wood")
    side_face(cv, 72, 75, 28, 63)
    roof(cv, 0, 78, 4, 26, "grey", rng, broken=1)
    # loft hatch and hoist beam
    cv.rect(34, 28, 45, 35, P["w1"])
    cv.rect(35, 29, 44, 34, P["w0"])
    cv.hline(32, 47, 27, P["w4"])
    cv.vline(39, 36, 39, P["cl1"])
    cv.rect(38, 40, 40, 41, P["i1"])
    # big sliding doors, one rolled open
    cv.rect(18, 44, 61, 63, P["w0"])
    cv.rect(19, 45, 38, 63, P["w2"])
    for x in range(19, 39, 4):
        cv.vline(x, 45, 63, P["w1"])
    for k in range(19):
        cv.set(19 + k, 45 + k, P["w3"])
    cv.rect(40, 45, 60, 63, P["win0"])
    cv.rect(41, 54, 47, 63, P["cl1"])          # sacks inside
    cv.hline(41, 47, 54, P["cl3"])
    cv.rect(50, 56, 57, 63, P["w3"])           # crate inside
    cv.hline(50, 57, 56, P["w5"])
    cv.hline(17, 62, 43, P["i1"])              # door rail
    # signboard: red board, gold marks
    cv.rect(8, 33, 27, 39, P["w0"])
    cv.rect(9, 34, 26, 38, P["red1"])
    for x in range(11, 25, 4):
        cv.rect(x, 35, x + 2, 37, P["gold1"])
    window(cv, 56, 33, 8, 6)
    return finish(cv)


def courtyard_wall_h(broken: bool) -> Canvas:
    """One cell of low courtyard wall seen from the front, tiled coping."""
    cv = Canvas(16, 22)
    cv.rect(0, 6, 15, 21, P["wa2"])
    rng = noise_rng(30 + broken)
    for _ in range(14):
        cv.set(rng.randrange(16), rng.randrange(8, 18), P["wa1"])
    cv.rect(0, 18, 15, 21, P["st2"])
    cv.hline(0, 15, 18, P["st3"])
    cv.vline(6, 18, 21, P["st1"])
    cv.hline(0, 15, 7, P["wa0"])
    # coping of grey tiles
    for x in range(16):
        cv.vline(x, 2, 5, P["rf2"] if x % 3 else P["rf3"])
        cv.set(x, 5, P["rf0"])
    cv.hline(0, 15, 1, P["rf1"])
    if broken:      # broken tile shards pressed on the wall top
        for x, c in ((3, "tc2"), (4, "tc3"), (9, "rf3"), (12, "tc1"), (13, "tc2")):
            cv.set(x, 0, P[c])
        cv.rect(7, 12, 8, 13, P["wa0"])
    else:
        cv.rect(5, 10, 9, 13, P["rf1"])        # a lattice vent
        cv.vline(7, 10, 13, P["wa2"])
    return finish(cv)


def courtyard_wall_v() -> Canvas:
    """A north-south run of courtyard wall: tiled coping seen from above."""
    cv = Canvas(16, 22)
    cv.rect(5, 6, 10, 21, P["wa1"])
    cv.rect(4, 0, 11, 15, P["rf2"])
    for y in range(0, 16, 3):
        cv.hline(4, 11, y, P["rf1"])
    cv.vline(4, 0, 15, P["rf3"])
    cv.vline(11, 0, 15, P["rf0"])
    cv.rect(5, 18, 10, 21, P["st2"])
    return finish(cv)


def courtyard_gate() -> Canvas:
    cv = Canvas(32, 30)
    cv.rect(3, 12, 28, 29, P["w0"])
    cv.rect(5, 14, 26, 29, P["w2"])
    cv.vline(15, 14, 29, P["w0"])
    cv.vline(16, 14, 29, P["w1"])
    for x in (7, 11, 19, 23):
        cv.vline(x, 14, 29, P["w3"])
    cv.set(14, 21, P["gold2"]); cv.set(17, 21, P["gold2"])
    for x in (1, 2, 29, 30):
        cv.vline(x, 8, 29, P["wa1"] if x in (1, 30) else P["wa2"])
    cv.rect(0, 26, 31, 29, P["st2"])
    cv.rect(13, 26, 18, 29, P["st3"])         # threshold stone
    # small gate roof
    rng = noise_rng(8)
    roof(cv, 0, 31, 2, 11, "grey", rng)
    # faded couplets
    cv.rect(5, 15, 6, 25, P["red1"])
    cv.rect(25, 15, 26, 25, P["red1"])
    return finish(cv)


def stage() -> Canvas:
    """The small wooden stage for the children's play: red skirt, valance,
    a painted backdrop and side steps."""
    cv = Canvas(56, 40)
    # posts
    for x in (3, 51):
        cv.rect(x, 1, x + 1, 31, P["w2"])
        cv.vline(x, 1, 31, P["w3"])
    # painted backdrop cloth: a red-railed bridge over blue waves
    cv.rect(5, 6, 50, 21, P["cl3"])
    for y in range(6, 22):
        for x in range(5, 51):
            if (x * 3 + y * 5) % 17 == 0:
                cv.set(x, y, P["cl2"])
    for x in range(5, 51):
        wy = 18 + int(round(math.sin(x / 2.2)))
        cv.vline(x, wy, 21, P["bl2"])
        cv.set(x, wy, P["bl3"])
    for x in range(10, 46):
        by = 12 + int(round(3 * ((x - 28) / 18.0) ** 2))
        cv.set(x, by, P["w1"])
        cv.set(x, by + 1, P["w2"])
        if x % 5 == 0:
            cv.vline(x, by - 3, by, P["red2"])
            cv.vline(x, by + 2, 20, P["w1"])
    cv.hline(10, 45, 9, P["red2"])
    cv.ellipse(43, 9, 2.5, 2.5, P["gold2"])
    cv.vline(5, 6, 21, P["cl1"])
    cv.vline(50, 6, 21, P["cl1"])
    # valance
    cv.rect(2, 0, 53, 5, P["red2"])
    cv.hline(2, 53, 0, P["red3"])
    cv.hline(2, 53, 4, P["gold1"])
    for x in range(3, 53, 4):
        cv.set(x, 5, P["red1"])
        cv.set(x + 1, 6, P["red1"])
        cv.set(x + 2, 5, P["red1"])
    cv.rect(24, 1, 31, 3, P["gold1"])
    cv.hline(25, 30, 2, P["red2"])
    # platform top: planks laid left-right
    for y in range(22, 32):
        for x in range(1, 55):
            c = P["w4"] if (y - 22) % 3 == 0 else P["w3"]
            if (y - 22) % 3 == 2:
                c = P["w2"]
            cv.set(x, y, c)
    for x in range(1, 55, 13):
        cv.set(x + 4, 23, P["w5"])
    cv.hline(1, 54, 22, P["w5"])
    # front face: dark frame and a red skirt with gold trim
    cv.rect(1, 32, 54, 39, P["red1"])
    cv.hline(1, 54, 32, P["w1"])
    cv.hline(1, 54, 33, P["gold1"])
    for x in range(1, 55, 3):
        cv.vline(x, 34, 39, P["red0"])
        cv.set(x + 1, 35, P["red2"])
    cv.hline(1, 54, 39, P["red0"])
    # steps at the front left
    for k, (sx, sy) in enumerate(((6, 33), (5, 35), (4, 37))):
        cv.rect(sx, sy, sx + 8, sy + 1, P["w3"] if k else P["w4"])
        cv.hline(sx, sx + 8, sy, P["w5"])
    return finish(cv)


def stall(colour: str, goods: str) -> Canvas:
    """Market stall with a striped awning. colour: red | blue."""
    cv = Canvas(32, 32)
    a, b = (P["red2"], P["wa4"]) if colour == "red" else (P["bl2"], P["wa4"])
    dark = P["red1"] if colour == "red" else P["bl1"]
    for x in (2, 29):
        cv.rect(x, 6, x + 1, 31, P["w2"])
    # counter with cloth
    cv.rect(1, 20, 30, 31, P["w2"])
    cv.rect(1, 20, 30, 22, P["w4"])
    cv.rect(1, 23, 30, 27, a)
    cv.hline(1, 30, 27, dark)
    for x in range(2, 30, 4):
        cv.vline(x, 28, 31, P["w1"])
    # goods
    rng = noise_rng(40 + len(goods))
    if goods == "fruit":
        for x in range(3, 29, 3):
            c = P[rng.choice(["red3", "gold2", "lf3", "red4"])]
            cv.ellipse(x + 1, 18.5, 1.4, 1.2, c)
            cv.set(x, 17, P["sun"])
    elif goods == "fish":
        for x in range(3, 28, 5):
            cv.hline(x, x + 3, 18, P["bl3"])
            cv.hline(x, x + 3, 19, P["i3"])
            cv.set(x + 4, 18, P["bl2"])
    elif goods == "cloth":
        for x in range(3, 28, 6):
            cv.rect(x, 15, x + 4, 19, P[rng.choice(["red3", "bl2", "gold1", "pk1", "cl2"])])
            cv.hline(x, x + 4, 15, P["wa4"])
    else:  # snacks: steamer baskets
        for x in (5, 14, 23):
            cv.rect(x, 15, x + 5, 19, P["cl1"])
            cv.hline(x, x + 5, 15, P["cl3"])
            cv.set(x + 2, 13, P["wa4"])
            cv.set(x + 3, 12, P["wa3"])
    # awning
    for y in range(0, 9):
        for x in range(0, 32):
            stripe = ((x // 4) % 2 == 0)
            c = a if stripe else b
            if y >= 7:
                c = dark if stripe else P["wa2"]
            cv.set(x, y, c)
    for x in range(0, 32, 4):
        cv.set(x + 1, 9, dark if (x // 4) % 2 == 0 else P["wa2"])
        cv.set(x + 2, 9, dark if (x // 4) % 2 == 0 else P["wa2"])
    cv.hline(0, 31, 0, P["sun"])
    return finish(cv)


def sugar_rack() -> Canvas:
    """A straw bundle on a pole bristling with amber sugar figures."""
    cv = Canvas(18, 32)
    cv.rect(8, 14, 9, 31, P["w2"])
    cv.vline(8, 14, 31, P["w3"])
    cv.ellipse(8.5, 9, 6, 6.5, P["cl1"])
    cv.ellipse(7.5, 7.5, 4.5, 4.5, P["cl2"])
    for y in range(3, 15, 2):
        cv.hline(4, 13, y, P["cl0"] if y % 4 else P["cl1"])
    rng = noise_rng(55)
    for _ in range(9):
        x, y = rng.randrange(2, 15), rng.randrange(1, 13)
        cv.vline(x, y + 1, y + 3, P["cl3"])
        cv.rect(x - 1, y - 2, x + 1, y, P["gold1"])
        cv.set(x, y - 3, P["gold2"])
        cv.set(x - 1, y - 2, P["gold2"])
    # the hero figure on top: caped, sword raised
    cv.rect(7, 0, 9, 3, P["gold0"])
    cv.set(10, 0, P["gold2"]); cv.set(11, 0, P["gold2"])
    cv.rect(5, 28, 12, 31, P["w1"])
    return finish(cv)


def crate(seed: int = 0) -> Canvas:
    cv = Canvas(14, 14)
    cv.rect(0, 2, 13, 13, P["w3"])
    cv.rect(0, 0, 13, 2, P["w4"])
    for y in (5, 9):
        cv.hline(0, 13, y, P["w2"])
    for k in range(11):
        cv.set(1 + k, 3 + k, P["w2"])
    cv.rect(0, 3, 1, 13, P["w2"])
    cv.rect(12, 3, 13, 13, P["w1"])
    if seed:
        cv.rect(4, 6, 9, 8, P["red2"])        # painted mark
    return finish(cv)


def crate_stack() -> Canvas:
    cv = Canvas(28, 26)
    a, b = crate(0), crate(1)
    cv.blit(b, 1, 12)
    cv.blit(a, 14, 12)
    cv.blit(a, 7, 0)
    return cv


def barrel() -> Canvas:
    cv = Canvas(12, 14)
    cv.rect(1, 2, 10, 12, P["w3"])
    cv.ellipse(5.5, 2, 4.5, 1.6, P["w4"])
    cv.ellipse(5.5, 2, 3, 0.8, P["w2"])
    for y in (4, 10):
        cv.hline(1, 10, y, P["i1"])
    cv.vline(2, 3, 12, P["w4"])
    cv.vline(9, 3, 12, P["w2"])
    return finish(cv)


def sacks() -> Canvas:
    cv = Canvas(22, 14)
    for (x, y) in ((5, 9), (16, 9), (10.5, 5)):
        cv.ellipse(x, y, 5, 3.6, P["cl1"])
        cv.ellipse(x - 1, y - 1, 3, 2, P["cl2"])
        cv.set(int(x), int(y - 3), P["cl0"])
    return finish(cv)


def net_rack() -> Canvas:
    """Fishing net drying on a pole rack."""
    cv = Canvas(34, 22)
    for x in (2, 31):
        cv.rect(x, 2, x + 1, 21, P["w2"])
    cv.hline(1, 32, 2, P["w3"])
    for y in range(3, 17):
        sag = int(2 * math.sin(math.pi * y / 17))
        for x in range(4, 30):
            if (x + y) % 3 == 0 or (x - y) % 3 == 0:
                cv.set(x, y + (sag if 8 < x < 26 else 0), P["cl2"] if y < 12 else P["cl1"])
    for x in (8, 16, 24):
        cv.ellipse(x, 16, 1.2, 1.2, P["red3"])
    return finish(cv)


def net_pile() -> Canvas:
    cv = Canvas(18, 10)
    cv.ellipse(8.5, 6, 8, 3.6, P["cl1"])
    for y in range(3, 10):
        for x in range(1, 17):
            if cv.opaque(x, y) and ((x + y) % 3 == 0):
                cv.set(x, y, P["cl0"])
    cv.ellipse(5, 4, 1.4, 1.2, P["red3"])
    cv.ellipse(12, 5, 1.4, 1.2, P["gold2"])
    return finish(cv)


def boat() -> Canvas:
    """Small sampan with a woven awning, for moorings and the beach."""
    cv = Canvas(36, 18)
    for y in range(8, 16):
        inset = abs(y - 11) // 2 + (3 if y in (8, 15) else 0)
        cv.hline(2 + inset, 33 - inset, y, P["w2"])
    cv.hline(4, 31, 8, P["w4"])
    cv.hline(5, 30, 9, P["w1"])
    cv.hline(3, 32, 12, P["w3"])
    # bow curls up
    cv.set(1, 7, P["w3"]); cv.set(0, 6, P["w3"]); cv.set(34, 7, P["w3"]); cv.set(35, 6, P["w3"])
    # woven bamboo awning
    for y in range(1, 9):
        half = 7 - abs(y - 5) // 2
        for x in range(17 - half, 18 + half):
            cv.set(x, y, P["cl1"] if (x + y) % 2 else P["cl2"])
    cv.hline(11, 23, 1, P["cl3"])
    cv.hline(24, 31, 10, P["w5"])            # oar
    return finish(cv)


def tree_big(seed: int) -> Canvas:
    """Broad camphor tree, lit from the west."""
    cv = Canvas(48, 56)
    rng = noise_rng(seed)
    cv.rect(21, 34, 26, 55, P["w1"])
    cv.vline(21, 34, 55, P["w3"])
    cv.vline(22, 34, 55, P["w2"])
    cv.hline(18, 29, 55, P["w1"])
    cv.set(19, 54, P["w2"]); cv.set(28, 54, P["w1"])
    for (cx, cy, rx, ry, c) in ((24, 22, 22, 17, "lf1"), (18, 18, 14, 12, "lf2"),
                                (30, 24, 14, 11, "lf1"), (15, 15, 9, 7, "lf3"),
                                (24, 10, 10, 7, "lf2"), (13, 13, 4, 3, "lf4")):
        cv.ellipse(cx, cy, rx, ry, P[c])
    for _ in range(90):           # leaf clusters
        x, y = rng.randrange(3, 45), rng.randrange(4, 38)
        if cv.opaque(x, y):
            lit = x + y < 34
            cv.set(x, y, P["lf3"] if lit else P["lf0"])
            if lit and rng.random() < 0.4:
                cv.set(x, y - 1, P["lf4"])
    for x in range(4, 45):        # shadowed underside
        for y in range(30, 40):
            if cv.opaque(x, y) and not cv.opaque(x, y + 1):
                cv.set(x, y, P["lf0"])
                cv.set(x, y - 1, P["lf0"])
    return finish(cv)


def tree_blossom() -> Canvas:
    """Small flowering tree (pink), for courtyards and corners."""
    cv = Canvas(32, 40)
    rng = noise_rng(91)
    cv.rect(14, 24, 17, 39, P["w1"])
    cv.vline(14, 24, 39, P["w3"])
    cv.set(12, 26, P["w2"]); cv.set(11, 25, P["w2"]); cv.set(19, 27, P["w1"])
    cv.ellipse(16, 15, 14, 11, P["pk0"])
    cv.ellipse(13, 12, 10, 8, P["pk1"])
    cv.ellipse(11, 10, 5, 4, P["pk2"])
    for _ in range(45):
        x, y = rng.randrange(3, 30), rng.randrange(4, 26)
        if cv.opaque(x, y):
            cv.set(x, y, P["pk2"] if x + y < 24 else P["pk0"])
    for _ in range(14):
        x, y = rng.randrange(4, 28), rng.randrange(8, 25)
        if cv.opaque(x, y):
            cv.set(x, y, P["lf2"])
    return finish(cv)


def pot(seed: int) -> Canvas:
    cv = Canvas(14, 16)
    cv.rect(3, 9, 10, 15, P["tc2"])
    cv.hline(2, 11, 9, P["tc3"])
    cv.vline(10, 10, 15, P["tc1"])
    if seed == 0:
        cv.ellipse(6.5, 5, 5, 4.5, P["lf2"])
        cv.ellipse(5, 4, 3, 2.5, P["lf3"])
        cv.set(4, 3, P["lf4"])
    else:
        for x in (4, 6, 8, 10):
            cv.vline(x, 2 + x % 3, 8, P["lf3"])
        for (x, y) in ((4, 2), (8, 1), (6, 3), (10, 3)):
            cv.set(x, y, P["red3"] if seed == 1 else P["gold2"])
    return finish(cv)


def lantern_pole() -> Canvas:
    """Festival pole with a cross arm and three red lanterns."""
    cv = Canvas(20, 44)
    cv.rect(9, 2, 10, 43, P["w2"])
    cv.vline(9, 2, 43, P["w4"])
    cv.hline(2, 17, 4, P["w3"])
    cv.hline(2, 17, 5, P["w1"])
    for x in (3, 10, 16):
        hanging_lantern(cv, x, 6 if x != 10 else 7)
    cv.rect(10, 15, 13, 27, P["red2"])        # small banner tail
    cv.vline(13, 15, 27, P["red1"])
    cv.set(11, 18, P["gold2"]); cv.set(11, 22, P["gold2"])
    cv.rect(7, 41, 12, 43, P["st2"])
    cv.set(9, 0, P["gold1"]); cv.set(9, 1, P["gold2"])
    return finish(cv)


def lantern_string() -> Canvas:
    """Two poles with a sagging string of lanterns, spans three cells."""
    cv = Canvas(48, 40)
    for x in (1, 46):
        cv.rect(x, 2, x + 1, 39, P["w2"])
        cv.vline(x, 2, 39, P["w4"])
        cv.rect(x - 1, 37, x + 2, 39, P["st2"])
    pts = []
    for x in range(2, 46):
        y = 4 + int(round(6 * math.sin(math.pi * (x - 2) / 44)))
        cv.set(x, y, P["w0"])
        pts.append((x, y))
    for x, y in pts[3::7]:
        hanging_lantern(cv, x, y + 1)
    return finish(cv)


def banner(colour: str = "red") -> Canvas:
    cv = Canvas(16, 36)
    cv.vline(4, 1, 35, P["w2"])
    cv.vline(5, 1, 35, P["w1"])
    cv.hline(4, 13, 2, P["w3"])
    main, edge, dark = (P["red2"], P["red3"], P["red1"]) if colour == "red" else (P["bl2"], P["bl3"], P["bl1"])
    for y in range(3, 26):
        right = 13 if y < 22 else 13 - (y - 22) * 2
        cv.hline(6, max(6, right), y, main)
        cv.set(6, y, edge)
        cv.set(max(6, right), y, dark)
    cv.hline(6, 13, 3, P["gold1"])
    for y in range(7, 20, 4):                 # gold character marks
        cv.hline(8, 11, y, P["gold2"])
        cv.set(9, y + 1, P["gold2"])
    cv.rect(3, 33, 6, 35, P["st2"])
    cv.set(4, 0, P["gold2"])
    return finish(cv)


def well() -> Canvas:
    cv = Canvas(26, 28)
    cv.ellipse(12.5, 16, 11, 5, P["st2"])
    cv.ellipse(12.5, 15, 8.5, 3.4, P["win0"])
    cv.ellipse(12.5, 15.6, 6, 2, P["sea0"])
    cv.rect(2, 16, 23, 24, P["st2"])
    for x in range(2, 24, 5):
        cv.vline(x, 17, 24, P["st1"])
    cv.hline(2, 23, 20, P["st1"])
    cv.hline(2, 23, 16, P["st4"])
    # windlass frame
    for x in (3, 21):
        cv.rect(x, 2, x + 1, 16, P["w2"])
    cv.hline(3, 22, 4, P["w3"])
    cv.rect(11, 3, 14, 6, P["cl1"])
    cv.vline(12, 7, 13, P["cl2"])
    cv.rect(11, 12, 14, 14, P["w3"])
    roof_rng = noise_rng(9)
    roof(cv, 1, 24, 0, 3, "grey", roof_rng)
    return finish(cv)


def bench() -> Canvas:
    cv = Canvas(28, 12)
    cv.rect(0, 2, 27, 5, P["w4"])
    cv.hline(0, 27, 2, P["w5"])
    cv.hline(0, 27, 5, P["w2"])
    for x in (2, 24):
        cv.rect(x, 6, x + 1, 11, P["w1"])
    return finish(cv)


def notice_board() -> Canvas:
    cv = Canvas(26, 30)
    for x in (2, 22):
        cv.rect(x, 4, x + 1, 29, P["w2"])
    cv.rect(0, 6, 25, 20, P["w1"])
    cv.rect(1, 7, 24, 19, P["w3"])
    for (x, y, w, h, c) in ((3, 9, 6, 7, "wa4"), (11, 8, 5, 9, "cl3"), (18, 10, 5, 6, "wa3"), (12, 16, 6, 2, "red3")):
        cv.rect(x, y, x + w - 1, y + h - 1, P[c])
        for k in range(y + 1, y + h - 1, 2):
            cv.hline(x + 1, x + w - 2, k, P["cl0"])
    rng = noise_rng(10)
    roof(cv, 0, 25, 1, 5, "grey", rng)
    return finish(cv)


def name_wall() -> Canvas:
    """Low wall of engraved name tablets flanking the stele, one cell.
    Names run in vertical columns, as they are carved in Linchao."""
    cv = Canvas(16, 22)
    cv.rect(0, 5, 15, 21, P["st2"])
    cv.rect(0, 0, 15, 4, P["st3"])          # coping, top lit
    cv.hline(0, 15, 0, P["st5"])
    cv.hline(0, 15, 4, P["st1"])
    cv.hline(0, 15, 5, P["st0"])            # coping shadow
    cv.rect(1, 7, 14, 17, P["st1"])         # sunk tablet
    cv.hline(1, 14, 7, P["st0"])
    cv.vline(1, 7, 17, P["st0"])
    for x in range(3, 14, 3):
        for y in range(9, 17):
            if (y + x) % 4 != 0:
                cv.set(x, y, P["st3"] if y % 2 else P["st2"])
    cv.rect(0, 18, 15, 21, P["st1"])
    cv.hline(0, 15, 18, P["st3"])
    cv.vline(15, 5, 21, P["st0"])
    return finish(cv)


def name_wall_worn() -> Canvas:
    """The same wall where one name has been rubbed bright by hands."""
    cv = name_wall()
    for y in range(9, 17):
        cv.set(9, y + 1, P["st5"] if y % 2 else P["st4"])
    cv.rect(8, 11, 10, 14, P["st4"])
    cv.vline(9, 11, 14, P["st2"])
    return cv


def incense_burner() -> Canvas:
    cv = Canvas(16, 18)
    cv.rect(3, 9, 12, 14, P["i1"])
    cv.hline(2, 13, 9, P["i2"])
    cv.hline(3, 12, 10, P["i3"])
    cv.set(3, 15, P["i0"]); cv.set(12, 15, P["i0"]); cv.set(7, 15, P["i0"])
    cv.hline(3, 12, 16, P["i0"])
    for x, h in ((6, 5), (8, 6), (10, 4)):
        cv.vline(x, 9 - h, 8, P["red2"])
        cv.set(x, 9 - h, P["gold2"])
    cv.set(7, 1, P["wa3"]); cv.set(8, 0, P["wa4"]); cv.set(9, 2, P["wa3"])
    return finish(cv, rim_top=False)


def offerings() -> Canvas:
    """Flowers and fruit laid at the stele's foot."""
    cv = Canvas(20, 10)
    cv.ellipse(5, 6, 4, 2.6, P["wa3"])
    for (x, y, c) in ((4, 4, "red3"), (6, 5, "gold2"), (5, 6, "red4")):
        cv.ellipse(x, y, 1.2, 1.2, P[c])
    for (x, c) in ((12, "wa4"), (14, "gold2"), (16, "pk1"), (13, "wa4"), (15, "red3")):
        cv.vline(x, 4, 8, P["lf2"])
        cv.set(x, 3 + (x % 2), P[c])
    cv.hline(10, 18, 8, P["red2"])
    return finish(cv)


def gong() -> Canvas:
    cv = Canvas(18, 26)
    for x in (2, 15):
        cv.rect(x, 2, x + 1, 25, P["w2"])
    cv.hline(1, 16, 2, P["w3"])
    cv.hline(1, 16, 3, P["w1"])
    cv.vline(8, 4, 6, P["cl1"])
    cv.ellipse(8.5, 12, 5.5, 5.5, P["gold0"])
    cv.ellipse(8, 11.5, 4.2, 4.2, P["gold1"])
    cv.ellipse(8.5, 12, 1.6, 1.6, P["gold0"])
    cv.set(6, 9, P["gold2"]); cv.set(7, 8, P["sun"])
    return finish(cv)


def bollard() -> Canvas:
    cv = Canvas(10, 12)
    cv.rect(2, 3, 7, 11, P["i1"])
    cv.ellipse(4.5, 3, 3.5, 2, P["i2"])
    cv.vline(2, 3, 11, P["i2"])
    cv.hline(1, 8, 6, P["cl1"])                # rope wrap
    cv.hline(1, 8, 7, P["cl0"])
    return finish(cv)


def rope_coil() -> Canvas:
    cv = Canvas(14, 9)
    for r, c in ((6, "cl0"), (4.6, "cl1"), (3.2, "cl2"), (1.8, "cl1")):
        cv.ellipse(6.5, 4.5, r, r * 0.6, P[c])
    cv.set(6, 4, P["w1"])
    return finish(cv)


def fish_rack() -> Canvas:
    cv = Canvas(28, 24)
    for x in (2, 25):
        cv.rect(x, 3, x + 1, 23, P["w2"])
    for y in (4, 12):
        cv.hline(1, 26, y, P["w3"])
        for x in range(4, 25, 3):
            cv.vline(x, y + 1, y + 5, P["cl1"] if x % 2 else P["cl2"])
            cv.set(x, y + 6, P["cl0"])
    return finish(cv)


def laundry_line() -> Canvas:
    cv = Canvas(48, 30)
    for x in (1, 46):
        cv.rect(x, 2, x + 1, 29, P["w2"])
    for x in range(2, 46):
        y = 4 + int(round(3 * math.sin(math.pi * (x - 2) / 44)))
        cv.set(x, y, P["cl0"])
    for (x0, w, c, h) in ((6, 6, "bl3", 9), (14, 8, "wa4", 11), (25, 6, "cl3", 8), (34, 7, "bl2", 10)):
        top = 4 + int(round(3 * math.sin(math.pi * (x0 - 2) / 44)))
        cv.rect(x0, top + 1, x0 + w - 1, top + h, P[c])
        cv.vline(x0 + w - 1, top + 1, top + h, P["cl1"] if c != "bl2" else P["bl1"])
        cv.hline(x0, x0 + w - 1, top + 1, P["sun"])
    return finish(cv)


def stone_table() -> Canvas:
    cv = Canvas(20, 16)
    cv.ellipse(9.5, 5, 9, 4, P["st3"])
    cv.ellipse(9, 4.5, 7, 2.6, P["st4"])
    cv.rect(7, 8, 12, 15, P["st2"])
    cv.vline(12, 8, 15, P["st1"])
    cv.rect(4, 3, 8, 5, P["i1"])               # the tin box
    cv.hline(4, 8, 3, P["i3"])
    return finish(cv)


def pier_post() -> Canvas:
    cv = Canvas(8, 14)
    cv.rect(2, 1, 5, 13, P["w2"])
    cv.vline(2, 1, 13, P["w4"])
    cv.hline(2, 5, 1, P["w5"])
    cv.hline(2, 5, 10, P["alg"])
    return finish(cv)


def flower_bed() -> Canvas:
    cv = Canvas(32, 14)
    cv.rect(0, 6, 31, 13, P["st2"])
    cv.hline(0, 31, 6, P["st4"])
    cv.hline(0, 31, 13, P["st1"])
    rng = noise_rng(12)
    cv.rect(1, 3, 30, 7, P["lf1"])
    for x in range(1, 31):
        cv.set(x, rng.randrange(1, 4), P["lf2"])
        if rng.random() < 0.45:
            cv.set(x, rng.randrange(1, 5), P[rng.choice(["red3", "gold2", "pk1", "wa4"])])
    return finish(cv)


def white() -> Canvas:
    return Canvas(4, 4, fill=(255, 255, 255, 255))


# ---------------------------------------------------------------- build

def pv(w: int, k: int) -> float:
    """pivotX so a w-px-wide sprite's left edge sits k cells left of its cell."""
    return (k + 0.5) * 16 / w


def build() -> None:
    sh = Sheet(cell=16, columns=32)
    for f in range(4):
        sh.add(f"water_deep_{f}", water(f, 4, False), group="water_deep")
    for f in range(4):
        sh.add(f"water_shallow_{f}", water(f, 4, True), group="water_shallow")
    for side in "nsew":
        for f in range(4):
            sh.add(f"shore_{side}_{f}", shore(side, f), group=f"shore_{side}")
    for f in range(4):
        sh.add(f"shore_quay_{f}", quay_face(f), group="shore_quay")
    for side in "nsew":
        sh.add(f"wet_{side}", wet_lip(side), group="wet")
    sh.add("coping_s", coping(), group="coping")
    for i in range(7):
        sh.add(f"cobble_{i}", cobble(100 + i), group="cobble")
    for i in range(4):
        sh.add(f"road_{i}", road(120 + i), group="road")
    for i in range(4):
        sh.add(f"quay_{i}", quay(140 + i), group="quay")
    for i in range(3):
        sh.add(f"grass_{i}", grass(160 + i), group="grass")
    for i in range(2):
        sh.add(f"grass_dark_{i}", grass_dark(170 + i), group="grass_dark")
    for i in range(3):
        sh.add(f"sand_{i}", sand(180 + i), group="sand")
    for i in range(3):
        sh.add(f"path_{i}", earth(200 + i), group="path")
    for side in "nsew":
        for i in range(2):
            sh.add(f"fringe_{side}_{i}", fringe(side, 220 + i * 7 + "nsew".index(side)), group=f"fringe_{side}")
    for side in "nsew":
        sh.add(f"drift_{side}", drift(side, 240 + "nsew".index(side)), group="drift")
    for side in "nsew":
        sh.add(f"blend_{side}", blend(side, 250 + "nsew".index(side)), group="blend")
    for side in "nsew":
        sh.add(f"kerb_{side}", kerb(side), group="kerb")
    for i in range(3):
        sh.add(f"confetti_{i}", confetti(260 + i), group="decal")
    for i in range(2):
        sh.add(f"petals_{i}", petals(270 + i), group="decal")
    sh.add("drain", drain(), group="decal")
    for k in ("full", "fade_e", "blob", "blob_l", "blob_r"):
        sh.add(f"shade_{k}", shade(k), group="shade")
    for part in ("nw", "n", "ne", "w", "c", "e", "sw", "s", "se"):
        sh.add(f"plinth_{part}", plinth(part), group="plinth")
    for i in range(4):
        sh.add(f"deck_{i}", deck(300 + i), group="deck")
    sh.add("deck_w", deck_side("w"), group="deck_side")
    sh.add("deck_e", deck_side("e"), group="deck_side")

    # Props: pivot = bottom centre of the base, matching the map's cell anchor.
    sh.add("house_a", house_a(), pivot=(pv(48, 1), 0.0), group="building")
    sh.add("house_b", house_b(), pivot=(pv(48, 1), 0.0), group="building")
    sh.add("house_c", house_c(), pivot=(pv(64, 1), 0.0), group="building")
    sh.add("house_d", house_d(), pivot=(pv(48, 1), 0.0), group="building")
    sh.add("han_house", han_house(), pivot=(pv(48, 1), 0.0), group="building")
    sh.add("jiang_house", jiang_house(), pivot=(pv(56, 1), 0.0), group="building")
    sh.add("warehouse", warehouse(), pivot=(pv(80, 2), 0.0), group="building")
    sh.add("stage", stage(), pivot=(0.5, 0.0), group="structure")
    sh.add("courtyard_wall_h", courtyard_wall_h(False), pivot=(0.5, 0.0), group="wall")
    sh.add("courtyard_wall_h_broken", courtyard_wall_h(True), pivot=(0.5, 0.0), group="wall")
    sh.add("courtyard_wall_v", courtyard_wall_v(), pivot=(0.5, 0.0), group="wall")
    sh.add("courtyard_gate", courtyard_gate(), pivot=(pv(32, 0), 0.0), group="wall")
    sh.add("name_wall", name_wall(), pivot=(0.5, 0.0), group="memorial")
    sh.add("name_wall_worn", name_wall_worn(), pivot=(0.5, 0.0), group="memorial")
    sh.add("incense_burner", incense_burner(), pivot=(0.5, 0.05), group="memorial")
    sh.add("offerings", offerings(), pivot=(0.5, 0.1), group="memorial")
    sh.add("stall_red", stall("red", "fruit"), pivot=(pv(32, 0), 0.0), group="prop")
    sh.add("stall_blue", stall("blue", "fish"), pivot=(pv(32, 0), 0.0), group="prop")
    sh.add("stall_red_cloth", stall("red", "cloth"), pivot=(pv(32, 0), 0.0), group="prop")
    sh.add("stall_blue_snacks", stall("blue", "snacks"), pivot=(pv(32, 0), 0.0), group="prop")
    sh.add("sugar_rack", sugar_rack(), pivot=(0.5, 0.0), group="prop")
    sh.add("crate", crate(0), pivot=(0.5, 0.05), group="prop")
    sh.add("crate_marked", crate(1), pivot=(0.5, 0.05), group="prop")
    sh.add("crate_stack", crate_stack(), pivot=(0.5, 0.02), group="prop")
    sh.add("barrel", barrel(), pivot=(0.5, 0.05), group="prop")
    sh.add("sacks", sacks(), pivot=(0.5, 0.1), group="prop")
    sh.add("net_rack", net_rack(), pivot=(pv(34, 0), 0.0), group="prop")
    sh.add("net_pile", net_pile(), pivot=(0.5, 0.1), group="prop")
    sh.add("boat", boat(), pivot=(0.5, 0.3), group="prop")
    sh.add("tree_big", tree_big(70), pivot=(0.5, 0.0), group="prop")
    sh.add("tree_blossom", tree_blossom(), pivot=(0.5, 0.0), group="prop")
    for i in range(3):
        sh.add(f"pot_{i}", pot(i), pivot=(0.5, 0.05), group="prop")
    sh.add("lantern_pole", lantern_pole(), pivot=(0.5, 0.0), group="prop")
    sh.add("lantern_string", lantern_string(), pivot=(pv(48, 1), 0.0), group="prop")
    sh.add("banner_red", banner("red"), pivot=(0.3, 0.02), group="prop")
    sh.add("banner_blue", banner("blue"), pivot=(0.3, 0.02), group="prop")
    sh.add("well", well(), pivot=(0.5, 0.05), group="prop")
    sh.add("bench", bench(), pivot=(pv(28, 0), 0.05), group="prop")
    sh.add("notice_board", notice_board(), pivot=(0.5, 0.0), group="prop")
    sh.add("gong", gong(), pivot=(0.5, 0.0), group="prop")
    sh.add("bollard", bollard(), pivot=(0.5, 0.05), group="prop")
    sh.add("rope_coil", rope_coil(), pivot=(0.5, 0.1), group="prop")
    sh.add("fish_rack", fish_rack(), pivot=(pv(28, 0), 0.0), group="prop")
    sh.add("laundry_line", laundry_line(), pivot=(pv(48, 1), 0.0), group="prop")
    sh.add("stone_table", stone_table(), pivot=(0.5, 0.05), group="prop")
    sh.add("pier_post", pier_post(), pivot=(0.5, 0.1), group="prop")
    sh.add("flower_bed", flower_bed(), pivot=(pv(32, 0), 0.0), group="prop")
    sh.add("shadow_blob", shadow_blob(), pivot=(0.5, 0.5), group="fx")
    sh.add("white", white(), group="fx")
    sh.build(OUT / "linchao_day.png", OUT / "linchao_day_atlas.json")


if __name__ == "__main__":
    build()
    print("wrote", OUT / "linchao_day.png")
