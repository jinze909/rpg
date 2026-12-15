"""Generate the M03 old-guard camp tileset and props: tidal flats at dusk.

Run:  python3 tools/art/oldguard_dusk.py
Writes Assets/Game/Resources/World/OldGuardCamp/oldguard_dusk.png + oldguard_dusk_atlas.json.

Same pipeline as linchao_day.py / whitewater_night.py: pixel art drawn in
code from one fixed palette, 16 px tiles, 16 PPU, props with bottom pivots,
a dark outline and a low sunset rim on their top and WEST edges (the sun is
going down over Linchao, in the west). Shadow sides are cool blue-grey.

Ground groups are named for the codes RpgStageMap.GroundGroup knows. The
atlas is per world, so here the shared codes are drawn as:
    m  "mud"           wet tidal mud with sunset sky reflections
    n  "sand"          packed upper-beach sand (the camp)
    g  "grass"         dune sand with marram grass
    d  "grass_dark"    dense dune crest grass
    e  "earth"         the trampled muster ground (firm damp sand-mud)
    p  "path"          the cart track from Linchao
    c  "cobble"        a shingle bank of pebbles and shell
    s  "water_shallow" ankle-deep water over the mud (animated)
    w  "water_deep"    the dusk sea (animated)
Animated groups follow the runtime naming rule (water_*, shore_*). The
prop named "brazier" plus the "flame" group are what RpgStageWorld lights
and animates when a world's PropsCastLight is on.
"""
from __future__ import annotations

import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from pixelkit import Canvas, Sheet, noise_rng, rgba  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/Game/Resources/World/OldGuardCamp"

P = {k: rgba(v) for k, v in {
    # dusk sea: slate blue-violet with the sunset caught on the swell
    "sea0": "1e2443", "sea1": "273058", "sea2": "313d69", "sea3": "3e4c7a", "sea4": "5a648f",
    "sglow0": "8c6f8e", "sglow1": "c98a86", "sglow2": "efb489",
    # shallow water over mud: browner, mirror of the sky
    "sh0": "34385a", "sh1": "3f4468", "sh2": "4c5276", "sh3": "62658a", "sh4": "8f7f99",
    "foam": "e8d6c8", "foam2": "b8a2ac",
    # wet tidal mud (cool, dark) and its sky reflections (warm)
    "m0": "322c32", "m1": "3f383d", "m2": "4a4246", "m3": "594f4f", "m4": "6c5f59",
    "rf0": "6f5a75", "rf1": "9c6f7d", "rf2": "c98a80", "rf3": "eaaa82", "rf4": "f8d39a",
    # pool water (standing, mirror bright)
    "pl0": "424a6a", "pl1": "56608a", "pl2": "6f7299", "pl3": "b08a95", "pl4": "e2ab8c",
    # sand at dusk
    "sa0": "6c5d5c", "sa1": "86766d", "sa2": "9c8a7c", "sa3": "b09d8a", "sa4": "c6b096",
    "sa5": "dcc6a6",
    # muster ground: trampled firm mud-sand
    "e0": "433b42", "e1": "524850", "e2": "5d5257", "e3": "6c5f5f", "e4": "7f6f69",
    # track
    "p0": "6a5c5a", "p1": "82726a", "p2": "93837a", "p3": "a8978a",
    # dune grass
    "dg0": "2f3637", "dg1": "3f4940", "dg2": "56604a", "dg3": "727851", "dg4": "9c955f",
    "dg5": "cdb675",
    # shingle
    "sg0": "3d3a44", "sg1": "56535c", "sg2": "726c72", "sg3": "938a8a", "sg4": "b8aaa0",
    # wood, bamboo, rope
    "w0": "2a1a17", "w1": "432a20", "w2": "5e3c29", "w3": "7c5134", "w4": "9c6b44", "w5": "c08e5c",
    "bb0": "4e4a33", "bb1": "6c6740", "bb2": "8f8752", "bb3": "b5a76a", "bb4": "d9c88a",
    "dw0": "5b5554", "dw1": "7c7470", "dw2": "a39890", "dw3": "c8bcae",
    "r0": "6a5843", "r1": "8c7557", "r2": "ad936c",
    # tent canvas
    "cv0": "524a4b", "cv1": "6e6460", "cv2": "8c7f71", "cv3": "ab9b84", "cv4": "c9b796",
    "cv5": "e2d0a8",
    "pt0": "5b4f5e", "pt1": "77677a",            # dark patch cloth
    # faded old-army blue
    "fb0": "34465f", "fb1": "4a6079", "fb2": "6a8096", "fb3": "93a5b4",
    # net twine, sacks
    "nt0": "5d5a55", "nt1": "857b6d", "nt2": "a99a82",
    "sk0": "6d5c4b", "sk1": "8d7760", "sk2": "ab9478",
    # iron and stone
    "i0": "1f1d24", "i1": "34323b", "i2": "4d4a55", "i3": "6d6a74",
    "st0": "3f3c45", "st1": "57535c", "st2": "736d74", "st3": "948b8c",
    # paper and ink
    "pa0": "a99b86", "pa1": "cfbfa0", "pa2": "eadcbc", "ink2": "3a3038", "seal": "a8423a",
    # clothes on the line
    "cl0": "7a4b45", "cl1": "a36552", "cl2": "5d6a5e", "cl3": "c9b38f",
    # fire
    "f0": "b8361e", "f1": "e8662a", "f2": "ffa840", "f3": "ffe6a0", "ember": "ff7a32",
    "soot": "2b2426",
    # outline and low sunset rim
    "ink": "1c1418", "sun": "ffc58e", "cool": "7d86b0",
}.items()}

SHADOW = (34, 30, 64)          # cool shadow tint used with alpha
T = 16


def tile() -> Canvas:
    return Canvas(T, T)


def checker(x: int, y: int) -> bool:
    return (x + y) % 2 == 0


def side_xy(side: str, i: int, d: int) -> tuple[int, int]:
    """Pixel i along an edge, d pixels in from that edge."""
    return {"n": (i, d), "s": (i, T - 1 - d), "w": (d, i), "e": (T - 1 - d, i)}[side]


def mix(a, b, k):
    return tuple(int(a[i] * (1 - k) + b[i] * k) for i in range(3)) + (255,)


# ---------------------------------------------------------------- water

def water(frame: int, frames: int, shallow: bool) -> Canvas:
    """Seamless dusk swell. Bands are wide and horizontal (a calm sea at
    low tide); the sunset lies on the crests in rose and peach."""
    cv = tile()
    base = ["sh0", "sh1", "sh2", "sh3"] if shallow else ["sea0", "sea1", "sea2", "sea3"]
    ph = 2 * math.pi * frame / frames
    for y in range(T):
        for x in range(T):
            v = (math.sin(2 * math.pi * (2 * y + x) / T + ph) * 0.42
                 + math.sin(2 * math.pi * (y * 3 - x) / T - ph + 0.8) * 0.28
                 + math.sin(2 * math.pi * y / T + ph) * 0.30)
            d = 0.18 if checker(x, y) else -0.18
            i = max(0, min(3, int(round((v + 1) * 1.5 + d))))
            cv.set(x, y, P[base[i]])
    rng = noise_rng(31 if shallow else 23)
    # crest glints in sunset colours, two short streaks that drift west-east
    for k in range(3 if shallow else 2):
        gx, gy = rng.randrange(T), rng.randrange(T)
        gx = (gx + frame * (2 + k)) % T
        gy = (gy + (frame // 2)) % T
        cols = ("sh4", "rf3") if shallow else ("sglow0", "sglow1")
        ln = 2 + (k + frame) % 3
        for j in range(ln):
            cv.set((gx + j) % T, gy, P[cols[1] if j == ln // 2 and (frame + k) % 2 == 0 else cols[0]])
    if not shallow and frame % 2 == 0:
        cv.set((9 + frame * 3) % T, (4 + frame) % T, P["sglow2"])
    return cv


def shore(side: str, frame: int) -> Canvas:
    """A thin silty lap on a water cell that touches mud or sand on `side`."""
    cv = tile()
    for i in range(T):
        reach = 1.0 + 1.0 * math.sin(2 * math.pi * (2 * i) / T + frame * math.pi / 2)
        depth = int(round(1 + reach))
        for d in range(depth + 3):
            if d < depth:
                c = P["m2"] if d == 0 else P["foam2"] if (i + frame) % 4 else P["foam"]
            elif d == depth:
                c = P["foam"] if (i * 3 + frame) % 5 == 0 else P["foam2"]
            else:
                if checker(i, d) or d > depth + 1:
                    continue
                c = P["sh3"]
            cv.set(*side_xy(side, i, d), c)
    return cv


# ---------------------------------------------------------------- ground

def soft(seed: int):
    """A seamless low-frequency field over one tile, in -1..1. Integer
    frequencies keep it periodic so neighbouring tiles join."""
    rng = noise_rng(seed)
    waves = [(rng.choice([1, 1, 2]), rng.choice([0, 1, 1, 2]), rng.random() * 6.28, rng.uniform(0.3, 0.6))
             for _ in range(3)]
    norm = sum(wv[3] for wv in waves)

    def f(x, y):
        return sum(a * math.sin(2 * math.pi * (fx * x + fy * y) / T + ph) for fx, fy, ph, a in waves) / norm
    return f


def ramp(cv: Canvas, seed: int, cols, dither: float = 0.0) -> None:
    """Fill a tile with its base colour (cols[1]) and scatter short
    horizontal dabs of the darker / lighter tones: texture without
    per-pixel static and without a pattern that lines up tile to tile."""
    rng = noise_rng(seed)
    base = cols[1]
    for y in range(T):
        for x in range(T):
            cv.set(x, y, P[base])
    n = 26 + int(dither * 20)
    for _ in range(n):
        x, y = rng.randrange(T), rng.randrange(T)
        c = rng.choice(cols)
        ln = rng.choice([1, 2, 2, 3])
        for j in range(ln):
            cv.set((x + j) % T, y, P[c])


def streak(cv: Canvas, x, y, ln, col, hi=None) -> None:
    for j in range(ln):
        cv.set(x + j, y, P[col])
    if hi:
        cv.set(x + ln // 2, y, P[hi])


def mud(kind: str, seed: int) -> Canvas:
    """Wet tidal mud. kind: base / wet / ripple / holes / dry / weed.
    Cool blue-grey mud; the warm colour comes only from the sky caught in
    its wet surface, as long low streaks."""
    cv = tile()
    rng = noise_rng(seed)
    # every variant shares the base tone (m1) so clusters of them never
    # read as a checkerboard; they differ in their dabs and details
    if kind == "dry":
        ramp(cv, seed, ("m2", "m1", "m3", "m3", "m2"), dither=0.6)
    elif kind == "wet":
        ramp(cv, seed, ("m0", "m1", "m0", "m2"))
    else:
        ramp(cv, seed, ("m0", "m1", "m2", "m2"))
    if kind == "ripple":                     # ebb ripple marks, periodic in x
        for k in range(3):
            y0 = 2 + k * 5
            for x in range(T):
                y = y0 + int(round(1.0 * math.sin(2 * math.pi * x / T * 2 + k)))
                cv.set(x, y % T, P["m2"])
                if x % 3:
                    cv.set(x, (y + 1) % T, P["m0"])
    if kind == "dry":                        # drying crust with hairline cracks
        x, y = rng.randrange(T), rng.randrange(T)
        for _ in range(18):
            cv.set(x % T, y % T, P["m1"])
            if rng.random() < 0.55:
                x += rng.choice([-1, 1])
            else:
                y += rng.choice([-1, 1])
    if kind == "holes":                      # crab holes and worm casts
        for _ in range(4):
            hx, hy = rng.randrange(1, T - 2), rng.randrange(2, T - 1)
            cv.set(hx, hy, P["m0"]); cv.set(hx + 1, hy, P["m0"])
            cv.set(hx, hy - 1, P["m3"])
        for _ in range(2):
            hx, hy = rng.randrange(2, T - 2), rng.randrange(2, T - 2)
            cv.set(hx, hy, P["m4"]); cv.set(hx + 1, hy + 1, P["m3"])
    if kind == "weed":                       # a strand of wrack
        y0 = rng.randrange(4, 12)
        for x in range(2, 14):
            y = y0 + int(round(math.sin(x * 0.9 + seed)))
            cv.set(x, y, P["dg1"])
            if x % 3 == 0:
                cv.set(x, y - 1, P["dg2"])
    # Sky in the wet surface: long, low streaks that stay off the tile edge.
    spec = {"wet": ((5, 8, "rf1", "rf3"), (3, 5, "rf0", "rf2"), (3, 4, "rf0", None)),
            "base": ((4, 7, "rf0", "rf1"),) if seed % 2 else (),
            "ripple": ((3, 5, "rf0", None),),
            "holes": ((3, 4, "rf0", None),),
            "weed": ((3, 5, "rf0", None),),
            "dry": ()}[kind]
    used = set()
    for (lo, hi_, col, hi) in spec:
        for _ in range(8):
            ln = rng.randrange(lo, hi_ + 1)
            sx, sy = rng.randrange(1, T - ln), rng.randrange(1, T - 1)
            if any(abs(sy - u) < 3 for u in used):
                continue
            used.add(sy)
            streak(cv, sx, sy, ln, col, hi)
            cv.set(sx + 1, sy + 1, P["m0"])
            break
    return cv


def sand(seed: int) -> Canvas:
    cv = tile()
    rng = noise_rng(seed)
    ramp(cv, seed + 7, ("sa1", "sa2", "sa2", "sa3"))
    for k in range(2):                       # wind ripples, periodic in x
        y0 = 3 + k * 7 + seed % 3
        for x in range(T):
            y = y0 + int(round(math.sin(2 * math.pi * x / T + seed)))
            cv.set(x, y % T, P["sa1"])
            if x % 2:
                cv.set(x, (y - 1) % T, P["sa3"] if x % 5 else P["sa4"])
    v = seed % 4
    if v == 0:                               # a shell
        cv.set(5, 10, P["sa5"]); cv.set(6, 10, P["rf2"]); cv.set(5, 11, P["sa0"])
    elif v == 1:                             # pebbles
        cv.set(11, 6, P["sg2"]); cv.set(12, 6, P["sg3"]); cv.set(3, 12, P["sg2"])
    elif v == 2:                             # a bare footprint pair
        for (fx, fy) in ((4, 5), (8, 9)):
            cv.set(fx, fy, P["sa0"]); cv.set(fx, fy + 1, P["sa1"]); cv.set(fx + 1, fy, P["sa1"])
    return cv


def dune_grass(seed: int, dense: bool) -> Canvas:
    """Sand thick with marram grass; tips lit gold by the low sun."""
    cv = tile()
    rng = noise_rng(seed)
    if dense:
        ramp(cv, seed, ("dg0", "dg1", "dg1", "dg2"))
    else:
        ramp(cv, seed, ("dg1", "dg2", "sa1", "sa2"), dither=0.6)
    for _ in range(22 if dense else 16):
        x, y = rng.randrange(T), rng.randrange(3, T)
        h = rng.choice([2, 3, 3, 4, 5])
        lean = rng.choice([0, 1, 1])           # the wind is off the sea
        for k in range(h):
            c = "dg5" if k == h - 1 else "dg4" if k == h - 2 else "dg3" if k else "dg1"
            cv.set((x + (lean * k) // 2) % T, y - k, P[c])
        cv.set((x + 1) % T, y, P["dg0"])
    return cv


def muster(seed: int) -> Canvas:
    """The trampled muster ground: firm damp sand-mud, boot prints in rows."""
    cv = tile()
    rng = noise_rng(seed)
    ramp(cv, seed + 3, ("e1", "e2", "e2", "e3"))
    for _ in range(2 + seed % 3):            # boot prints, heel and sole
        x, y = rng.randrange(1, T - 3), rng.randrange(2, T - 3)
        cv.set(x, y, P["e0"]); cv.set(x + 1, y, P["e0"])
        cv.set(x, y + 2, P["e0"])
        cv.set(x, y - 1, P["e4"])
    if seed % 4 == 1:                        # a small wet sheen
        sx, sy = rng.randrange(2, 9), rng.randrange(2, 14)
        streak(cv, sx, sy, 5, "rf0", "rf1")
    if seed % 4 == 3:                        # a scuff of pale sand
        sx, sy = rng.randrange(2, 12), rng.randrange(2, 12)
        cv.hline(sx, sx + 2, sy, P["e4"]); cv.hline(sx + 1, sx + 3, sy + 1, P["e3"])
    return cv


def track(seed: int) -> Canvas:
    """Cart track; two ruts run east-west at fixed rows so tiles join."""
    cv = tile()
    rng = noise_rng(seed)
    for y in range(T):
        for x in range(T):
            r = rng.random()
            cv.set(x, y, P["p1"] if r < 0.6 else P["p0"] if r < 0.8 else P["p2"])
    for ry in (4, 11):
        for x in range(T):
            if rng.random() < 0.8:
                cv.set(x, ry, P["p0"])
            if x % 3 == 0:
                cv.set(x, ry + 1, P["p3"])
    for _ in range(3):
        x, y = rng.randrange(1, T - 1), rng.randrange(6, 10)
        cv.set(x, y, P["p3"])
    if seed % 3 == 1:
        cv.hline(6, 8, 8, P["rf0"])
    return cv


def shingle(seed: int) -> Canvas:
    """A bank of pebbles and broken shell between the camp sand and the mud."""
    cv = tile()
    rng = noise_rng(seed)
    for y in range(T):
        for x in range(T):
            cv.set(x, y, P["sa1"] if rng.random() < 0.6 else P["sa0"])
    for _ in range(22):
        x, y = rng.randrange(T), rng.randrange(T)
        c = rng.choice(["sg1", "sg2", "sg2", "sg3", "sg0"])
        cv.set(x, y, P[c])
        if rng.random() < 0.6:
            cv.set((x + 1) % T, y, P[c])
            cv.set(x, (y + 1) % T, P["sg0"])
        if rng.random() < 0.25:
            cv.set(x, (y - 1) % T, P["sg4"])
    for _ in range(2):
        cv.set(rng.randrange(T), rng.randrange(T), P["sa5"])
    return cv


# ---------------------------------------------------------------- edges and decals

def sand_lip(side: str, seed: int) -> Canvas:
    """Sand washing over onto a mud / muster / shingle cell (sand on `side`)."""
    cv = tile()
    rng = noise_rng(seed)
    # an irregular wash line: a random walk, not a regular scallop
    depth = 3 + rng.randrange(3)
    for i in range(T):
        depth = max(1, min(6, depth + rng.choice([-1, 0, 0, 1])))
        for d in range(depth):
            if d == depth - 1 and rng.random() < 0.4:
                continue
            c = P["sa2"] if d < depth - 2 else P["sa1"] if d == depth - 2 else P["sa0"]
            cv.set(*side_xy(side, i, d), c)
        if rng.random() < 0.2:
            cv.set(*side_xy(side, i, depth + 1), P["sa1"])
    return cv


def mud_lip(side: str, seed: int) -> Canvas:
    """Mud seeping into the trampled muster ground (mud on `side`)."""
    cv = tile()
    rng = noise_rng(seed)
    for i in range(T):
        reach = 7 + 3 * math.sin(2 * math.pi * i / T * 2 + seed)
        for d in range(12):
            if rng.random() < max(0.0, 1 - d / reach) ** 1.1:
                cv.set(*side_xy(side, i, d), P[rng.choice(["m2", "m1", "m2", "m3"])])
    return cv


def fringe(side: str, seed: int) -> Canvas:
    """Marram tufts spilling over the edge of a sand cell (grass on `side`)."""
    cv = tile()
    rng = noise_rng(seed)
    for i in range(T):
        depth = 2 + int(2 * (0.5 + 0.5 * math.sin(i * 0.9 + seed))) + rng.choice([0, 0, 1])
        for d in range(depth):
            if d == depth - 1 and rng.random() < 0.5:
                continue
            c = P["dg2"] if d < depth - 2 else P["dg3"] if (i + d) % 3 else P["dg1"]
            cv.set(*side_xy(side, i, d), c)
        if rng.random() < 0.35:
            cv.set(*side_xy(side, i, depth), P["dg5"])
    return cv


def blend(side: str, seed: int) -> Canvas:
    """Open marram dithering into a dense-crest cell (open grass on `side`)."""
    cv = tile()
    rng = noise_rng(seed)
    for i in range(T):
        for d in range(9):
            if rng.random() < (1 - d / 9.0) ** 1.3:
                cv.set(*side_xy(side, i, d), P[rng.choice(["dg2", "sa1", "dg3", "dg2", "sa2"])])
    return cv


def pool(mask: int) -> Canvas:
    """Standing water in the mud mirroring the sunset. 4-bit autotile:
    bit 1 n, 2 e, 4 s, 8 w set where the neighbour is also pool. Open
    edges wobble (the wobble depends only on the position along that
    edge, so joined tiles still meet) and open corners are rounded."""
    cv = tile()
    n, e, s, w = bool(mask & 1), bool(mask & 2), bool(mask & 4), bool(mask & 8)

    def margin(i, phase):
        return 3 + int(round(1.3 * math.sin(2 * math.pi * i / T + phase)))

    for y in range(T):
        for x in range(T):
            dx0 = x - margin(y, 0.5) if not w else 99
            dx1 = T - 1 - x - margin(y, 2.1) if not e else 99
            dy0 = y - margin(x, 1.3) if not n else 99
            dy1 = T - 1 - y - margin(x, 3.7) if not s else 99
            if min(dx0, dx1, dy0, dy1) < 0:
                continue
            cxd, cyd = min(dx0, dx1), min(dy0, dy1)
            if cxd < 3 and cyd < 3 and (3 - cxd) ** 2 + (3 - cyd) ** 2 > 9:
                continue
            # the mirrored sky: a soft rose-violet body, lighter streaks
            h = (x * 7 + y * 13 + (x * y) % 5) % 11
            c = "pl2" if h == 0 or (h == 3 and checker(x, y)) else "pl1"
            cv.set(x, y, P[c])
    for (y0, x0, ln, c, hi) in ((5, 3, 7, "pl2", "pl3"), (10, 9, 4, "pl3", None)):
        for j in range(ln):
            xx = (x0 + j) % T
            if cv.opaque(xx, y0):
                cv.set(xx, y0, P[hi] if hi and j == ln // 2 else P[c])
    # a dark wet rim on the inside edge so the pool sits in the mud; the
    # far (north) edge catches the sky brightest
    rim = []
    for y in range(T):
        for x in range(T):
            if not cv.opaque(x, y):
                continue
            for ddx, ddy in ((0, -1), (1, 0), (-1, 0), (0, 1)):
                nx, ny = x + ddx, y + ddy
                if 0 <= nx < T and 0 <= ny < T and not cv.opaque(nx, ny):
                    rim.append((x, y, ddy))
                    break
    for (x, y, ddy) in rim:
        cv.set(x, y, P["pl4"] if ddy < 0 and x % 3 else P["m0"] if ddy > 0 else P["pl0"])
    return cv


def planks(axis: str, seed: int) -> Canvas:
    """Mud planks laid end to end, a fishermen's walkway across the flat."""
    cv = tile()
    rng = noise_rng(seed)
    if axis == "v":
        for x in range(4, 12):
            for y in range(T):
                c = "w3" if x in (5, 9) else "w2" if x not in (4, 11) else "w1"
                cv.set(x, y, P[c])
        joint = 6 + seed % 5
        cv.hline(4, 11, joint, P["w0"])
        cv.hline(4, 11, joint + 1, P["w4"])
        cv.vline(4, 0, T - 1, P["w0"]); cv.vline(11, 0, T - 1, P["m0"])
        cv.set(7, rng.randrange(1, 5), P["w4"])
        cv.vline(7, 0, T - 1, P["w1"])
    else:
        for y in range(5, 11):
            for x in range(T):
                c = "w3" if y == 6 else "w2" if y not in (5, 10) else "w1"
                cv.set(x, y, P[c])
        joint = 5 + seed % 6
        cv.vline(joint, 5, 10, P["w0"])
        cv.hline(0, T - 1, 8, P["w1"])
        cv.hline(0, T - 1, 11, P["m0"])
    for _ in range(3):                       # mud smeared on the boards
        cv.set(rng.randrange(4, 12) if axis == "v" else rng.randrange(T),
               rng.randrange(T) if axis == "v" else rng.randrange(6, 10), P["m2"])
    return cv


def prints(seed: int, on: str) -> Canvas:
    """Bare and booted footprints; on = 'mud' or 'sand'."""
    cv = tile()
    rng = noise_rng(seed)
    dark, lip = (P["m0"], P["rf1"]) if on == "mud" else (P["sa0"], P["sa3"])
    x, y = rng.randrange(3, 6), 14
    for k in range(4):
        px = x + (3 if k % 2 else 0) + rng.choice([0, 1])
        py = y - k * 4
        cv.set(px, py, dark); cv.set(px, py - 1, dark); cv.set(px + 1, py - 1, dark)
        cv.set(px, py + 1, lip)
    return cv


def wrack(seed: int) -> Canvas:
    """A tide-line of seaweed and shell bits."""
    cv = tile()
    rng = noise_rng(seed)
    y0 = rng.randrange(5, 11)
    for x in range(T):
        y = y0 + int(round(1.3 * math.sin(x * 0.7 + seed)))
        if rng.random() < 0.8:
            cv.set(x, y, P["dg1"])
        if rng.random() < 0.3:
            cv.set(x, y + 1, P["dg0"])
        if rng.random() < 0.12:
            cv.set(x, y - 1, P["sa5"])
    return cv


def sheen(seed: int) -> Canvas:
    """Translucent sunset glaze over very wet mud: long soft streaks that
    break the flat into lit and unlit stretches at a larger scale."""
    cv = tile()
    rng = noise_rng(seed)
    for k in range(4):
        y = 2 + k * 4 + rng.randrange(-1, 2)
        x0 = rng.randrange(-4, 6)
        ln = rng.randrange(7, 15)
        for j in range(ln):
            x = x0 + j
            if 0 <= x < T:
                a = int(120 * math.sin(math.pi * j / ln))
                col = P["rf3"] if k == 1 and abs(j - ln // 2) < 2 else P["rf2"] if k % 2 else P["rf1"]
                cv.set(x, y, (*col[:3], max(30, a)))
                if a > 70 and checker(x, y):
                    cv.set(x, y + 1, (*P["rf0"][:3], 60))
    return cv


def shells(seed: int) -> Canvas:
    cv = tile()
    rng = noise_rng(seed)
    for _ in range(4):
        x, y = rng.randrange(2, 14), rng.randrange(2, 14)
        cv.set(x, y, P["sa5"]); cv.set(x + 1, y, P["rf2"] if rng.random() < 0.5 else P["sa4"])
        cv.set(x, y + 1, P["sa0"])
    return cv


def scorch() -> Canvas:
    """Ash and scorched sand around a cook fire."""
    cv = tile()
    for y in range(T):
        for x in range(T):
            d = ((x - 7.5) / 7.5) ** 2 + ((y - 9.5) / 5.5) ** 2
            if d < 1 and (d < 0.5 or checker(x, y)):
                cv.set(x, y, (*mix(P["soot"], P["sa0"], d)[:3], int(200 * (1 - d * 0.6))))
    cv.set(4, 9, P["ember"]); cv.set(11, 11, P["st2"])
    return cv


def shade(kind: str) -> Canvas:
    """Translucent cool shadows. Dusk shadows are long and fall EAST."""
    cv = tile()
    for y in range(T):
        for x in range(T):
            if kind == "long_e":
                a = int(70 * max(0.0, 1 - x / 15.0) ** 0.7)
            elif kind == "long_e2":
                a = int(40 * max(0.0, 1 - x / 15.0) ** 1.2)
            elif kind == "blob":
                d = ((x - 9.5) / 7.5) ** 2 + ((y - 11.5) / 3.0) ** 2
                a = int(80 * max(0.0, 1 - d)) if d < 1 else 0
            else:
                a = 0
            if a > 3:
                cv.set(x, y, (*SHADOW, a))
    return cv


def shadow_blob() -> Canvas:
    cv = Canvas(16, 6)
    for y in range(6):
        for x in range(16):
            d = ((x - 7.5) / 7.5) ** 2 + ((y - 2.5) / 3.0) ** 2
            if d < 1:
                cv.set(x, y, (*SHADOW, int(110 * (1 - d) ** 0.7)))
    return cv


# ---------------------------------------------------------------- props

def finish(cv: Canvas, rim_top: bool = True, rim_left: bool = True, cool_right: bool = True) -> Canvas:
    """Low sunset rim on top and west edges, cool shade on the east edge,
    then the dark outline."""
    def tint(x, y, col, k):
        r, g, b, a = cv.get(x, y)
        cr, cg, cb, _ = col
        cv.set(x, y, (int(r * (1 - k) + cr * k), int(g * (1 - k) + cg * k), int(b * (1 - k) + cb * k), a))

    solid = lambda x, y: cv.opaque(x, y) and cv.px[y, x, 3] == 255  # noqa: E731
    if rim_top:
        for x in range(cv.w):
            for y in range(cv.h):
                if solid(x, y):
                    if not cv.opaque(x, y - 1):
                        tint(x, y, P["sun"], 0.38)
                    break
    if rim_left:
        for y in range(cv.h):
            for x in range(cv.w):
                if solid(x, y):
                    if not cv.opaque(x - 1, y):
                        tint(x, y, P["sun"], 0.34)
                    break
    if cool_right:
        for y in range(cv.h):
            for x in range(cv.w - 1, -1, -1):
                if solid(x, y):
                    if not cv.opaque(x + 1, y):
                        tint(x, y, P["cool"], 0.25)
                    break
    cv.outline(P["ink"])
    return cv


def guy(cv: Canvas, x0, y0, x1, y1, c) -> None:
    n = max(abs(x1 - x0), abs(y1 - y0))
    for k in range(n + 1):
        cv.set(int(round(x0 + (x1 - x0) * k / n)), int(round(y0 + (y1 - y0) * k / n)), c)


def ridge_tent(w: int, h: int, ragged: bool = False, seed: int = 0) -> Canvas:
    """A-frame canvas tent seen from the south-front: a lit west roof face,
    a shaded east face and the front gable with the door flap."""
    cv = Canvas(w, h)
    rng = noise_rng(300 + seed)
    cx = w // 2 - 2
    top, base = 5, h - 3
    half = w // 2 - 5
    # roof faces
    for y in range(top, base + 1):
        t = (y - top) / (base - top)
        hw = int(round(half * t)) + 1
        for x in range(cx - hw, cx + hw + 6):
            if x < cx:
                c = "cv3" if (x + y) % 7 else "cv4"
            elif x <= cx + 1:
                c = "cv2"
            else:
                c = "cv1" if (x - y) % 9 else "cv2"
            cv.set(x, y, P[c])
    # front gable: a darker triangle with the door opening
    for y in range(top + 6, base + 1):
        t = (y - top - 6) / max(1, (base - top - 6))
        hw = int(round((half - 4) * t))
        for x in range(cx - hw, cx + hw + 1):
            cv.set(x, y, P["cv2"] if x < cx else P["cv1"])
    dt = top + 11
    for y in range(dt, base + 1):
        hw = int(round((y - dt) * 0.45)) + 1
        cv.hline(cx - hw, cx + hw, y, P["i1"] if y > dt + 1 else P["cv0"])
    # the flap tied back on the west side
    for y in range(dt, base):
        k = (y - dt) // 2
        cv.set(cx - 2 - k, y, P["cv4"])
        cv.set(cx - 3 - k, y, P["cv3"])
    # seams on the lit face
    for k in range(3):
        sx = cx - 4 - k * 5
        for y in range(top + 4 + k * 3, base):
            if cv.opaque(sx - (y - top) // 3, y):
                cv.set(sx - (y - top) // 3, y, P["cv2"])
    # ridge pole ends and guy ropes, pegs
    cv.vline(cx, 1, top + 1, P["w3"])
    cv.vline(cx + 5, 2, top + 1, P["w2"])
    cv.hline(cx, cx + 5, top - 1, P["w2"])
    guy(cv, cx, 2, 1, base, P["r1"])
    guy(cv, cx + 5, 3, w - 2, base - 2, P["r0"])
    cv.set(1, base + 1, P["w1"]); cv.set(w - 2, base - 1, P["w1"])
    cv.hline(cx - half, cx + half + 5, base + 1, P["cv0"])
    if ragged:
        # patches, a torn flap, a hole and sag
        for (px, py, pw, ph, c) in ((cx - 9, top + 9, 4, 3, "pt1"), (cx + 6, top + 12, 5, 4, "pt0"),
                                    (cx - 13, top + 15, 3, 3, "fb1"), (cx + 9, top + 6, 3, 2, "sk1")):
            for y in range(py, py + ph):
                for x in range(px, px + pw):
                    if cv.opaque(x, y):
                        cv.set(x, y, P[c])
            cv.set(px, py, P["ink2"]); cv.set(px + pw - 1, py + ph - 1, P["ink2"])
        for k in range(5):                     # torn hem
            hx = cx - half + 2 + k * 5 + rng.randrange(2)
            cv.set(hx, base + 1, (0, 0, 0, 0))
            cv.set(hx + 1, base, P["cv0"])
        cv.rect(cx + 8, top + 3, cx + 9, top + 4, P["i0"])          # a hole
        # the sag in the ridge
        cv.set(cx + 2, top - 1, (0, 0, 0, 0)); cv.set(cx + 3, top - 1, (0, 0, 0, 0))
        cv.set(cx + 2, top, P["cv2"]); cv.set(cx + 3, top, P["cv2"])
    return finish(cv)


def bell_tent() -> Canvas:
    """A larger tent with low walls and a stepped roof; Lu Jun's own."""
    cv = Canvas(64, 42)
    # walls
    cv.rect(8, 22, 55, 38, P["cv2"])
    cv.rect(8, 22, 31, 38, P["cv3"])
    for x in range(10, 56, 6):
        cv.vline(x, 23, 38, P["cv1"] if x > 31 else P["cv2"])
    # roof
    for y in range(4, 23):
        t = (y - 4) / 18
        hw = int(round(4 + 26 * t))
        for x in range(32 - hw, 32 + hw + 1):
            c = "cv4" if x < 30 else "cv3" if x < 34 else "cv1"
            if (x + y * 2) % 11 == 0:
                c = "cv2" if x < 32 else "cv0"
            cv.set(x, y, P[c])
    cv.hline(4, 59, 22, P["cv0"])
    cv.hline(5, 58, 23, P["cv1"])
    # door with a faded blue strip sewn over it
    cv.rect(26, 26, 37, 38, P["i1"])
    cv.rect(26, 26, 29, 38, P["cv4"])
    cv.rect(34, 26, 37, 38, P["cv1"])
    cv.hline(26, 37, 25, P["fb1"]); cv.hline(26, 37, 24, P["fb2"])
    cv.rect(30, 30, 33, 38, P["i0"])
    # pole top, guys, pegs
    cv.vline(32, 0, 4, P["w3"]); cv.set(32, 0, P["fb2"]); cv.set(33, 1, P["fb1"])
    guy(cv, 10, 22, 1, 39, P["r1"]); guy(cv, 54, 22, 62, 39, P["r0"])
    cv.hline(6, 57, 39, P["cv0"])
    # stacked bedrolls by the wall
    for (x, c) in ((11, "fb1"), (16, "sk1"), (45, "cl2"), (50, "fb2")):
        cv.ellipse(x, 36, 3, 2, P[c])
    return finish(cv)


def lean_to() -> Canvas:
    """A tarp on two poles with a bench underneath, open to the south."""
    cv = Canvas(48, 30)
    for x in (4, 42):
        cv.rect(x, 8, x + 1, 29, P["w2"])
        cv.vline(x, 8, 29, P["w4"])
    for y in range(3, 12):
        sag = int(round(2 * math.sin(math.pi * (y - 3) / 9)))
        for x in range(2, 46):
            c = "cv3" if x < 22 else "cv2"
            if (x + y) % 9 == 0:
                c = "cv1"
            cv.set(x, y + sag // 2, P[c])
    cv.hline(2, 45, 12, P["cv1"])
    for x in range(2, 46, 4):                 # scalloped hem
        cv.set(x, 13, P["cv1"])
    cv.rect(8, 22, 38, 23, P["w3"])            # bench
    cv.hline(8, 38, 21, P["w4"])
    for x in (10, 36):
        cv.vline(x, 24, 28, P["w1"])
    cv.ellipse(18, 19, 3, 2, P["sk1"])         # a folded jacket and a bowl
    cv.ellipse(28, 20, 2, 1.2, P["st2"])
    guy(cv, 2, 10, 0, 29, P["r0"]); guy(cv, 45, 10, 47, 29, P["r0"])
    return finish(cv)


def brazier() -> Canvas:
    """An iron fire basket on three short legs, coals glowing. The runtime
    puts the flame 0.72 cells above the feet, on the bowl."""
    cv = Canvas(16, 20)
    cv.ellipse(7.5, 7, 6, 2.5, P["i2"])
    cv.ellipse(7.5, 7, 5, 1.6, P["f0"])
    cv.set(6, 6, P["ember"]); cv.set(9, 7, P["f2"])
    cv.hline(2, 13, 8, P["i1"])
    cv.hline(3, 12, 9, P["i0"])
    for x in (3, 6, 9, 12):
        cv.vline(x, 6, 9, P["i3"] if x < 7 else P["i1"])
    for x, lean in ((5, -1), (10, 1), (8, 0)):
        for k in range(9):
            cv.set(x + (lean * k) // 4, 10 + k, P["i1"] if k < 8 else P["i2"])
    # stones ringing the feet
    for sx in (1, 4, 11, 14):
        cv.set(sx, 18, P["st2"]); cv.set(sx, 19, P["st1"])
    return finish(cv, rim_top=False)


def flame(frame: int) -> Canvas:
    cv = Canvas(16, 16)
    rng = noise_rng(100 + frame)
    for layer, (col, w, h) in enumerate(((P["f0"], 5.5, 10), (P["f1"], 4, 8), (P["f2"], 2.6, 5), (P["f3"], 1.2, 3))):
        sway = math.sin(frame * 1.7 + layer) * 1.2 + 0.5   # leans east: the wind is off the sea
        for y in range(16 - h, 16):
            t = (y - (16 - h)) / h
            half = w * math.sin(math.pi * t * 0.5 + 0.15) * (0.6 + 0.4 * t)
            cx = 7.5 + sway * (1 - t)
            for x in range(16):
                if abs(x - cx) <= half and rng.random() > 0.05:
                    cv.set(x, y, col)
    for _ in range(2):
        cv.set(rng.randrange(5, 13), rng.randrange(0, 5), P["f2"])
    return cv


def cookfire(frame: int = 0) -> Canvas:
    """A low fire in a ring of stones with a pot on a stick tripod."""
    cv = Canvas(24, 30)
    # stones
    for (sx, sy) in ((3, 26), (7, 28), (12, 28), (17, 28), (20, 26), (6, 24), (18, 24)):
        cv.ellipse(sx, sy, 2, 1.4, P["st2"])
        cv.set(sx - 1, sy - 1, P["st3"])
    # logs and embers
    cv.hline(6, 17, 26, P["w1"]); cv.hline(8, 15, 25, P["w2"])
    cv.set(9, 26, P["ember"]); cv.set(13, 25, P["f2"]); cv.set(11, 26, P["f1"])
    # flame (static frame) and the glow on the stones
    rng = noise_rng(140 + frame)
    for col, w, h in ((P["f0"], 4.5, 9), (P["f1"], 3.2, 7), (P["f2"], 2, 4), (P["f3"], 0.9, 2)):
        for y in range(25 - h, 25):
            t = (y - (25 - h)) / h
            half = w * math.sin(math.pi * t * 0.5 + 0.15) * (0.6 + 0.4 * t)
            cx = 11.5 + 0.8 * (1 - t)
            for x in range(24):
                if abs(x - cx) <= half and rng.random() > 0.06:
                    cv.set(x, y, col)
    # tripod and pot
    guy(cv, 3, 27, 11, 2, P["w2"]); guy(cv, 20, 27, 12, 2, P["w1"])
    cv.vline(11, 2, 8, P["i1"])
    cv.ellipse(11.5, 12, 4.5, 3.5, P["i1"])
    cv.ellipse(10.5, 11, 3, 2, P["i2"])
    cv.hline(7, 16, 9, P["i0"])
    cv.set(10, 7, P["dw3"]); cv.set(12, 5, P["dw2"]); cv.set(11, 3, P["dw1"])  # steam
    return finish(cv, rim_top=False)


def cook_pot() -> Canvas:
    """A pot of rice on a stone stand and a stack of bowls (beside a brazier)."""
    cv = Canvas(16, 16)
    cv.ellipse(5, 13, 3, 2, P["st1"]); cv.ellipse(11, 13, 3, 2, P["st2"])
    cv.ellipse(8, 8, 5.5, 4, P["i1"])
    cv.ellipse(7, 6, 4, 1.4, P["i2"])
    cv.ellipse(7, 6, 3, 0.8, P["pa2"])
    cv.hline(2, 13, 9, P["i0"])
    cv.set(5, 2, P["dw2"]); cv.set(7, 1, P["dw3"]); cv.set(6, 3, P["dw1"])
    for k in range(3):
        cv.hline(12, 15, 12 - k, P["pa1"] if k % 2 else P["pa0"])
    return finish(cv)


def net_poles(kind: int) -> Canvas:
    """Bamboo net poles standing in the mud, nets taken in. Each cluster is
    a different count / lean / height so a row never reads as stamped."""
    specs = {
        0: ((5, 0, 40), (9, 1, 34), (12, -1, 28)),
        1: ((6, -2, 36), (10, 2, 38)),
        2: ((7, 0, 44),),
        3: ((3, 0, 24), (6, 1, 30), (10, 0, 22), (13, -1, 27)),
    }[kind]
    h = 46
    cv = Canvas(16, h)
    for (bx, lean, ln) in specs:
        for k in range(ln):
            y = h - 2 - k
            x = bx + int(round(lean * k / ln))
            node = k % 9 == 8
            cv.set(x, y, P["bb3"] if not node else P["bb4"])
            if k < ln - 6:
                cv.set(x + 1, y, P["bb1"] if not node else P["bb2"])
        tip = (bx + lean, h - 1 - ln)
        cv.set(*tip, P["bb2"])
        # mud line on the foot
        cv.set(bx, h - 2, P["m0"]); cv.set(bx + 1, h - 2, P["m0"]); cv.set(bx, h - 3, P["m2"])
    if kind in (0, 2):                       # a bundle of net lashed to a pole
        bx = specs[0][0]
        for y in range(h - 22, h - 12):
            for x in range(bx - 2, bx + 3):
                if (x + y) % 2 == 0 or abs(x - bx) < 2:
                    cv.set(x, y, P["nt1"] if (x + y) % 3 else P["nt0"])
        cv.hline(bx - 2, bx + 2, h - 22, P["r1"]); cv.hline(bx - 2, bx + 2, h - 13, P["r1"])
    if kind == 2:                            # a rag tag on the tallest
        cv.rect(8, h - 42, 11, h - 40, P["fb2"])
        cv.set(12, h - 40, P["fb1"])
    if kind == 1:                            # a cord strung between the two
        for x in range(6, 11):
            cv.set(x, h - 26 + abs(x - 8) // 2, P["nt0"])
    # wet reflection streak at the foot
    cv.hline(2, 13, h - 1, (0, 0, 0, 0))
    out = finish(cv, rim_top=True, rim_left=True)
    for x in range(3, 13, 3):
        out.set(x, h - 1, P["rf1"])
    return out


def net_rack() -> Canvas:
    """A net drying on a two-pole frame; floats along its foot."""
    cv = Canvas(32, 26)
    for x in (2, 29):
        cv.rect(x, 2, x + 1, 25, P["bb2"])
        cv.vline(x, 2, 25, P["bb3"])
    cv.hline(1, 30, 2, P["bb3"])
    for y in range(3, 20):
        sag = int(round(2.5 * math.sin(math.pi * (y - 3) / 17)))
        for x in range(4, 28):
            if (x + y) % 3 == 0 or (x - y) % 3 == 0:
                yy = y + (sag if 7 < x < 24 else 0)
                cv.set(x, yy, P["nt2"] if y < 10 else P["nt1"])
    for x in (7, 13, 19, 25):
        cv.ellipse(x, 20, 1.3, 1.1, P["fb2"] if x % 2 else P["rf2"])
    return finish(cv)


def net_line() -> Canvas:
    """A long line of nets hung over a rope between three bamboo poles."""
    cv = Canvas(48, 28)
    for x in (2, 23, 45):
        cv.rect(x, 3, x + 1, 27, P["bb2"])
        cv.vline(x, 3, 27, P["bb3"])
    for x in range(2, 47):
        seg = (x - 2) % 21
        y = 4 + int(round(2 * math.sin(math.pi * seg / 21)))
        cv.set(x, y, P["r1"])
        drop = 9 + int(round(3 * math.sin(x * 0.4))) + (x % 5 == 0)
        for k in range(1, drop):
            if (x + k) % 2 == 0 or k > drop - 3:
                cv.set(x, y + k, P["nt1"] if k < drop - 3 else P["nt0"])
    for x in (8, 17, 31, 39):
        cv.set(x, 18, P["rf2"]); cv.set(x + 1, 18, P["fb2"])
    return finish(cv)


def lantern_post() -> Canvas:
    """A bamboo pole with a paper lantern on an arm. RpgStageWorld hangs
    its point light 0.2 right / 1.55 up from the feet, on the lantern."""
    cv = Canvas(16, 32)
    cv.vline(6, 2, 31, P["bb3"]); cv.vline(7, 2, 31, P["bb1"])
    for y in (10, 19, 27):
        cv.set(6, y, P["bb4"])
    cv.hline(6, 12, 3, P["bb2"])
    cv.vline(11, 4, 5, P["r1"])
    cv.ellipse(11, 8.5, 2.6, 3.0, P["f1"])
    cv.ellipse(10.5, 8, 1.4, 2.0, P["f2"])
    cv.set(10, 7, P["f3"])
    cv.hline(10, 12, 5, P["w1"]); cv.hline(10, 12, 12, P["w1"])
    cv.ellipse(6.5, 31, 3, 1, P["st2"])
    return finish(cv)


def roll_table() -> Canvas:
    """Lu Jun's plain wooden table: the bound roll book, a string of coins,
    an ink stone and brush, a pay chit under a stone."""
    cv = Canvas(48, 26)
    # top
    cv.rect(3, 8, 44, 14, P["w3"])
    cv.hline(3, 44, 8, P["w4"])
    cv.hline(3, 44, 13, P["w2"])
    for x in (16, 30):
        cv.vline(x, 9, 13, P["w2"])
    # front apron and legs
    cv.rect(3, 15, 44, 17, P["w1"])
    for x in (5, 42):
        cv.rect(x, 18, x + 2, 25, P["w2"])
        cv.vline(x, 18, 25, P["w3"])
    cv.rect(24, 18, 25, 23, P["w1"])
    # the roll book, spine wrapped with cloth strips
    cv.rect(17, 5, 28, 10, P["pa1"])
    cv.rect(23, 5, 28, 10, P["pa2"])
    cv.vline(22, 5, 10, P["w1"])
    for y in (6, 8):
        cv.hline(18, 21, y, P["ink2"])
        cv.hline(24, 27, y, P["pa0"])
    cv.rect(16, 5, 16, 10, P["fb1"])
    # string of coins
    for k, x in enumerate(range(31, 39)):
        cv.set(x, 9 + (k % 2), P["sa4"] if k % 2 else P["dg4"])
    cv.set(39, 10, P["r1"])
    # ink stone and brush
    cv.rect(8, 9, 11, 11, P["i1"]); cv.set(9, 10, P["i0"])
    guy(cv, 12, 7, 15, 11, P["w5"])
    # pay chit with a pebble
    cv.rect(38, 11, 42, 12, P["pa2"]); cv.set(41, 11, P["st2"])
    return finish(cv)


def stool() -> Canvas:
    cv = Canvas(12, 10)
    cv.rect(1, 1, 10, 3, P["w3"]); cv.hline(1, 10, 1, P["w4"])
    for x in (2, 9):
        cv.vline(x, 4, 9, P["w2"])
    return finish(cv)


def crate(mark: int = 0) -> Canvas:
    cv = Canvas(14, 14)
    cv.rect(0, 2, 13, 13, P["w3"])
    cv.rect(0, 0, 13, 2, P["w4"])
    for y in (5, 9):
        cv.hline(0, 13, y, P["w2"])
    for k in range(11):
        cv.set(1 + k, 3 + k, P["w2"])
    cv.rect(0, 3, 1, 13, P["w2"])
    cv.rect(12, 3, 13, 13, P["w1"])
    if mark == 1:                             # a purse of coins on the lid (the carpenter's gift)
        cv.ellipse(7, 0.5, 3, 1.6, P["sk2"])
        cv.set(6, 0, P["sk1"]); cv.set(7, 0, P["r1"])
    if mark == 2:                             # stencilled old-army number, faded
        cv.rect(4, 6, 9, 8, P["fb1"])
    return finish(cv)


def crate_purse() -> Canvas:
    """The crate the carpenter leaves his purse on."""
    cv = Canvas(14, 18)
    cv.blit(crate(0), 0, 4)
    cv.ellipse(7, 3.5, 3.5, 2.4, P["sk1"])
    cv.ellipse(6.5, 3, 2, 1.2, P["sk2"])
    cv.hline(5, 9, 1, P["r1"]); cv.set(7, 0, P["r2"])
    return finish(cv)


def crate_stack() -> Canvas:
    cv = Canvas(30, 28)
    a, b = crate(0), crate(2)
    cv.blit(b, 1, 12)
    cv.blit(a, 15, 12)
    cv.blit(a, 8, 0)
    return cv


def barrel() -> Canvas:
    cv = Canvas(12, 14)
    cv.rect(1, 2, 10, 12, P["w3"])
    cv.ellipse(5.5, 2, 4.5, 1.6, P["w4"])
    cv.ellipse(5.5, 2, 3, 0.8, P["w1"])
    for y in (4, 10):
        cv.hline(1, 10, y, P["i1"])
    cv.vline(2, 3, 12, P["w4"])
    cv.vline(9, 3, 12, P["w2"])
    return finish(cv)


def water_jar() -> Canvas:
    cv = Canvas(12, 14)
    cv.ellipse(5.5, 8, 5, 5, P["st1"])
    cv.ellipse(4.5, 7, 3, 3, P["st2"])
    cv.rect(3, 1, 8, 3, P["st1"]); cv.hline(3, 8, 1, P["st3"])
    cv.ellipse(5.5, 2, 2, 0.8, P["i0"])
    return finish(cv)


def sacks() -> Canvas:
    cv = Canvas(22, 14)
    for (x, y) in ((5, 9), (16, 9), (10.5, 5)):
        cv.ellipse(x, y, 5, 3.6, P["sk1"])
        cv.ellipse(x - 1, y - 1, 3, 2, P["sk2"])
        cv.set(int(x), int(y - 3), P["sk0"])
    return finish(cv)


def basket() -> Canvas:
    """A fisherman's bamboo basket, with a little catch."""
    cv = Canvas(14, 13)
    cv.ellipse(6.5, 7, 6, 5, P["bb2"])
    for y in range(3, 12):
        for x in range(1, 13):
            if cv.opaque(x, y) and (x + y) % 2 == 0:
                cv.set(x, y, P["bb1"])
    cv.ellipse(6.5, 3, 5, 1.6, P["bb3"])
    cv.ellipse(6.5, 3, 4, 0.9, P["i1"])
    cv.set(5, 2, P["dw3"]); cv.set(8, 2, P["dw2"])
    return finish(cv)


def banner_pole() -> Canvas:
    """A short old pole with a faded blue flag, frayed and patched."""
    cv = Canvas(20, 42)
    cv.vline(4, 1, 41, P["w2"]); cv.vline(5, 1, 41, P["w1"])
    cv.vline(4, 1, 41, P["w3"])
    cv.set(4, 0, P["dw3"])
    for y in range(3, 19):
        wave = int(round(1.2 * math.sin(y * 0.7)))
        right = 17 - max(0, (y - 12)) + wave
        for x in range(6, right + 1):
            c = "fb2" if x < 11 else "fb1"
            if (x * 3 + y) % 11 == 0:
                c = "fb3"
            cv.set(x, y, P[c])
    # frayed fly end and a pale square where an insignia was unpicked
    for y in range(4, 19, 2):
        cv.set(18 - max(0, (y - 12)) + int(round(1.2 * math.sin(y * 0.7))), y, (0, 0, 0, 0))
    cv.rect(9, 8, 12, 11, P["fb3"])
    cv.rect(10, 9, 11, 10, P["fb2"])
    # stones at the foot
    cv.ellipse(4.5, 40, 3.5, 1.4, P["st2"])
    return finish(cv)


def driftwood(kind: int) -> Canvas:
    if kind == 0:
        cv = Canvas(32, 10)
        for x in range(2, 30):
            y = 4 + int(round(math.sin(x * 0.2)))
            cv.vline(x, y, y + 3, P["dw1"])
            cv.set(x, y, P["dw3"] if x % 4 else P["dw2"])
            cv.set(x, y + 3, P["dw0"])
        cv.vline(29, 2, 7, P["dw2"]); cv.set(30, 1, P["dw2"])   # root stub
        cv.set(8, 2, P["dw2"]); cv.set(7, 1, P["dw2"])           # broken branch
    else:
        cv = Canvas(20, 14)
        cv.ellipse(9.5, 9, 5, 4, P["dw1"])
        cv.ellipse(8.5, 8, 3, 2, P["dw2"])
        for (dx, dy) in ((-1, -1), (1, -1), (-1, 0), (1, 1)):
            guy(cv, 9 + dx * 3, 8 + dy, 9 + dx * 9, 8 + dy * 6, P["dw2"])
    return finish(cv)


def rope_coil() -> Canvas:
    cv = Canvas(14, 9)
    for r, c in ((6, "r0"), (4.6, "r1"), (3.2, "r2"), (1.8, "r1")):
        cv.ellipse(6.5, 4.5, r, r * 0.6, P[c])
    cv.set(6, 4, P["w1"])
    return finish(cv)


def net_pile() -> Canvas:
    cv = Canvas(18, 10)
    cv.ellipse(8.5, 6, 8, 3.6, P["nt1"])
    for y in range(3, 10):
        for x in range(1, 17):
            if cv.opaque(x, y) and ((x + y) % 3 == 0):
                cv.set(x, y, P["nt0"])
    cv.ellipse(5, 4, 1.4, 1.2, P["fb2"])
    cv.ellipse(12, 5, 1.4, 1.2, P["rf2"])
    return finish(cv)


def boat_beached() -> Canvas:
    """A sampan left on the mud by the tide, heeled over to the east."""
    cv = Canvas(48, 22)
    for y in range(9, 18):
        inset = abs(y - 13) // 2 + (3 if y in (9, 17) else 0)
        tilt = (y - 9) // 3
        cv.hline(4 + inset + tilt, 41 - inset + tilt, y, P["w2"])
    cv.hline(6, 40, 9, P["w4"])
    cv.hline(7, 39, 10, P["w1"])
    cv.hline(5, 42, 13, P["w3"])
    cv.set(3, 8, P["w3"]); cv.set(2, 7, P["w3"]); cv.set(43, 9, P["w3"]); cv.set(44, 8, P["w3"])
    for y in range(2, 10):                    # woven awning
        half = 7 - abs(y - 6) // 2
        for x in range(22 - half, 23 + half):
            cv.set(x, y, P["bb2"] if (x + y) % 2 else P["bb3"])
    cv.hline(16, 28, 2, P["bb4"])
    cv.hline(28, 38, 11, P["w5"])             # oar
    cv.hline(2, 45, 19, P["m0"])              # mud ridge at the waterline
    cv.hline(5, 42, 20, P["rf1"])
    return finish(cv)


def laundry_line() -> Canvas:
    """Civilian clothes on a line: the old guard out of uniform."""
    cv = Canvas(48, 30)
    for x in (1, 46):
        cv.rect(x, 2, x + 1, 29, P["bb2"])
        cv.vline(x, 2, 29, P["bb3"])
    for x in range(2, 46):
        y = 4 + int(round(3 * math.sin(math.pi * (x - 2) / 44)))
        cv.set(x, y, P["r0"])
    for (x0, w, c, h, cuff) in ((5, 7, "cl1", 9, True), (14, 8, "cl3", 11, False),
                                (25, 6, "cl2", 8, True), (34, 8, "sk1", 10, True)):
        top = 4 + int(round(3 * math.sin(math.pi * (x0 - 2) / 44)))
        cv.rect(x0, top + 1, x0 + w - 1, top + h, P[c])
        cv.vline(x0 + w - 1, top + 1, top + h, P["ink2"])
        cv.hline(x0, x0 + w - 1, top + 1, P["sun"])
        if cuff:                               # the faded blue strip on each cuff
            cv.hline(x0, x0 + 1, top + h - 1, P["fb2"])
            cv.hline(x0 + w - 2, x0 + w - 1, top + h - 1, P["fb2"])
    return finish(cv)


def marram(seed: int) -> Canvas:
    """A tall tuft of dune grass, for silhouettes along the dune edge."""
    cv = Canvas(16, 18)
    rng = noise_rng(400 + seed)
    for _ in range(9 + seed * 2):
        x = rng.randrange(3, 13)
        h = rng.randrange(7, 16)
        lean = rng.choice([1, 1, 2, 0, -1])
        for k in range(h):
            xx = x + (lean * k * k) // (h * h // 2 + 1)
            c = "dg5" if k >= h - 2 else "dg4" if k >= h - 5 else "dg2"
            cv.set(xx, 17 - k, P[c])
    return finish(cv, rim_left=False)


def chart_crate() -> Canvas:
    """The informant's crate: a hand-drawn tide chart weighed down with
    pebbles, a charcoal stick, a candle stub."""
    cv = Canvas(22, 18)
    cv.rect(1, 7, 20, 17, P["w2"])
    cv.rect(1, 5, 20, 7, P["w3"])
    cv.hline(1, 20, 12, P["w1"])
    cv.rect(2, 1, 17, 7, P["pa1"])
    cv.rect(10, 1, 17, 7, P["pa2"])
    for (x0, y0) in ((3, 3), (7, 5), (11, 2), (14, 4)):          # channels and reefs
        cv.set(x0, y0, P["ink2"]); cv.set(x0 + 1, y0, P["ink2"]); cv.set(x0 + 2, y0 + 1, P["ink2"])
    cv.set(12, 5, P["seal"]); cv.set(5, 2, P["fb1"])
    cv.set(2, 1, P["st2"]); cv.set(17, 7, P["st2"]); cv.set(17, 1, P["st3"])
    cv.hline(18, 20, 3, P["i0"])                                  # charcoal
    cv.rect(19, 0, 19, 2, P["pa2"]); cv.set(19, 0, P["f2"])       # candle stub
    return finish(cv)


def white() -> Canvas:
    return Canvas(4, 4, fill=(255, 255, 255, 255))


# ---------------------------------------------------------------- build

def pv(w: int, k: int) -> float:
    """pivotX so a w-px-wide sprite's left edge sits k cells left of its cell."""
    return (k + 0.5) * 16 / w


MUD_KINDS = ("base", "base", "wet", "wet", "ripple", "holes", "dry", "weed")


def build() -> None:
    sh = Sheet(cell=16, columns=32)
    for f in range(4):
        sh.add(f"water_deep_{f}", water(f, 4, False), group="water_deep")
    for f in range(4):
        sh.add(f"water_shallow_{f}", water(f, 4, True), group="water_shallow")
    for side in "nsew":
        for f in range(4):
            sh.add(f"shore_{side}_{f}", shore(side, f), group=f"shore_{side}")
    # mud variants: 0,1 base  2,3 wet mirror  4 ripple  5 crab holes  6 drying crust  7 wrack
    for i, kind in enumerate(MUD_KINDS):
        sh.add(f"mud_{i}", mud(kind, 20 + i * 3), group="mud")
    for i in range(4):
        sh.add(f"sand_{i}", sand(60 + i), group="sand")
    for i in range(4):
        sh.add(f"grass_{i}", dune_grass(70 + i, False), group="grass")
    for i in range(3):
        sh.add(f"grass_dark_{i}", dune_grass(80 + i, True), group="grass_dark")
    for i in range(4):
        sh.add(f"earth_{i}", muster(90 + i), group="earth")
    for i in range(3):
        sh.add(f"path_{i}", track(100 + i), group="path")
    for i in range(3):
        sh.add(f"cobble_{i}", shingle(110 + i), group="cobble")
    for side in "nsew":
        for i in range(2):
            sh.add(f"sandlip_{side}_{i}", sand_lip(side, 120 + i * 5 + "nsew".index(side)), group=f"sandlip_{side}")
    for side in "nsew":
        sh.add(f"mudlip_{side}", mud_lip(side, 140 + "nsew".index(side)), group="mudlip")
    for side in "nsew":
        for i in range(2):
            sh.add(f"fringe_{side}_{i}", fringe(side, 150 + i * 7 + "nsew".index(side)), group=f"fringe_{side}")
    for side in "nsew":
        sh.add(f"blend_{side}", blend(side, 160 + "nsew".index(side)), group="blend")
    for mask in range(16):
        sh.add(f"pool_{mask}", pool(mask), group="pool")
    for i in range(2):
        sh.add(f"planks_v_{i}", planks("v", 170 + i), group="planks_v")
        sh.add(f"planks_h_{i}", planks("h", 175 + i), group="planks_h")
    for i in range(2):
        sh.add(f"prints_mud_{i}", prints(180 + i, "mud"), group="decal")
        sh.add(f"prints_sand_{i}", prints(185 + i, "sand"), group="decal")
        sh.add(f"wrack_{i}", wrack(190 + i), group="decal")
        sh.add(f"shells_{i}", shells(195 + i), group="decal")
    for i in range(3):
        sh.add(f"sheen_{i}", sheen(200 + i), group="decal")
    sh.add("scorch", scorch(), group="decal")
    for k in ("long_e", "long_e2", "blob"):
        sh.add(f"shade_{k}", shade(k), group="shade")

    # props: bottom pivots; multi-cell props use pv() so their left edge
    # sits on a cell boundary.
    sh.add("tent_a", ridge_tent(48, 34, seed=1), pivot=(pv(48, 1), 0.0), group="tent")
    sh.add("tent_c", ridge_tent(48, 30, seed=2), pivot=(pv(48, 1), 0.0), group="tent")
    sh.add("tent_ragged", ridge_tent(48, 32, ragged=True, seed=3), pivot=(pv(48, 1), 0.0), group="tent")
    sh.add("tent_bell", bell_tent(), pivot=(pv(64, 1), 0.0), group="tent")
    sh.add("lean_to", lean_to(), pivot=(pv(48, 1), 0.0), group="tent")
    sh.add("brazier", brazier(), pivot=(0.5, 0.05), group="fire")
    for f in range(4):
        sh.add(f"flame_{f}", flame(f), pivot=(0.5, 0.0), group="flame")
    sh.add("cookfire", cookfire(), pivot=(0.5, 0.0), group="fire")
    sh.add("cook_pot", cook_pot(), pivot=(0.5, 0.05), group="fire")
    for k in range(4):
        sh.add(f"net_poles_{k}", net_poles(k), pivot=(0.5, 0.0), group="poles")
    sh.add("net_rack", net_rack(), pivot=(pv(32, 0), 0.0), group="prop")
    sh.add("net_line", net_line(), pivot=(pv(48, 1), 0.0), group="prop")
    sh.add("lantern_post", lantern_post(), pivot=(0.5, 0.02), group="prop")
    sh.add("roll_table", roll_table(), pivot=(pv(48, 1), 0.0), group="prop")
    sh.add("stool", stool(), pivot=(0.5, 0.05), group="prop")
    sh.add("crate", crate(0), pivot=(0.5, 0.05), group="prop")
    sh.add("crate_marked", crate(2), pivot=(0.5, 0.05), group="prop")
    sh.add("crate_purse", crate_purse(), pivot=(0.5, 0.04), group="prop")
    sh.add("crate_stack", crate_stack(), pivot=(0.5, 0.02), group="prop")
    sh.add("barrel", barrel(), pivot=(0.5, 0.05), group="prop")
    sh.add("water_jar", water_jar(), pivot=(0.5, 0.05), group="prop")
    sh.add("sacks", sacks(), pivot=(0.5, 0.1), group="prop")
    sh.add("basket", basket(), pivot=(0.5, 0.08), group="prop")
    sh.add("banner_pole", banner_pole(), pivot=(0.25, 0.0), group="prop")
    sh.add("driftwood_0", driftwood(0), pivot=(pv(32, 0), 0.1), group="prop")
    sh.add("driftwood_1", driftwood(1), pivot=(0.5, 0.1), group="prop")
    sh.add("rope_coil", rope_coil(), pivot=(0.5, 0.1), group="prop")
    sh.add("net_pile", net_pile(), pivot=(0.5, 0.1), group="prop")
    sh.add("boat_beached", boat_beached(), pivot=(pv(48, 1), 0.05), group="prop")
    sh.add("laundry_line", laundry_line(), pivot=(pv(48, 1), 0.0), group="prop")
    for k in range(3):
        sh.add(f"marram_{k}", marram(k), pivot=(0.5, 0.0), group="marram")
    sh.add("chart_crate", chart_crate(), pivot=(0.5, 0.04), group="prop")
    sh.add("shadow_blob", shadow_blob(), pivot=(0.5, 0.5), group="fx")
    sh.add("white", white(), group="fx")
    sh.build(OUT / "oldguard_dusk.png", OUT / "oldguard_dusk_atlas.json")


if __name__ == "__main__":
    build()
    print("wrote", OUT / "oldguard_dusk.png")
