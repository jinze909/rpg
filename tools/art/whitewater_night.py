"""Generate the Whitewater crossing night tileset and props.

Run:  python3 tools/art/whitewater_night.py
Writes Assets/Game/Resources/World/Whitewater/whitewater_night.png + .json.
Pixel art is drawn in code from one fixed palette, 16 px tiles, 16 PPU.
"""
from __future__ import annotations

import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from pixelkit import Canvas, Sheet, noise_rng, rgba  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/Game/Resources/World/Whitewater"

P = {k: rgba(v) for k, v in {
    # water
    "deep0": "0a1828", "deep1": "0f2236", "deep2": "15304a", "deep3": "1d4260",
    "glint": "3f7896", "glint2": "7fb2c6", "foam": "a9cfdc", "foam2": "6f9fb4",
    "shal0": "12304a", "shal1": "183c56", "shal2": "1f4a64",
    # ground
    "g0": "141f19", "g1": "1b2a21", "g2": "24372a", "g3": "324a35", "g4": "466246",
    "m0": "221a16", "m1": "2d231d", "m2": "3a2e25", "m3": "4a3b2f", "pud": "1a2735",
    "p0": "3b3228", "p1": "463b2f", "p2": "524537", "p3": "665641", "pe": "3a3127",
    # wood and rope
    "w0": "1c120c", "w1": "3a2618", "w2": "553823", "w3": "724b2f", "w4": "8f6440",
    "nail": "a7865c", "r0": "5e4c32", "r1": "85704a", "r2": "a8925f",
    # cloth, metal, stone
    "c0": "3a3428", "c1": "534a38", "c2": "6d634b", "c3": "8a7e60",
    "ban0": "4e1a18", "ban1": "7a2a24", "ban2": "a33b2c",
    "i0": "1c1e24", "i1": "30333b", "i2": "4b4f59", "i3": "6c717c",
    "s0": "23262d", "s1": "343943", "s2": "4b525d", "s3": "666e79",
    "sand0": "4d4332", "sand1": "6b5e45", "sand2": "8a7b5a",
    # fire and light
    "f0": "c2452a", "f1": "f08a34", "f2": "ffc55a", "f3": "fff0b0",
    "lamp": "ffd77a",
    # outline and moon rim
    "ink": "080b10", "rim": "8ea6bb",
}.items()}

T = 16


def tile() -> Canvas:
    return Canvas(T, T)


def checker(x: int, y: int) -> bool:
    return (x + y) % 2 == 0


# ---------------------------------------------------------------- water

def water(frame: int, frames: int, shallow: bool) -> Canvas:
    """Seamless, looping river surface. Current runs top to bottom."""
    cv = tile()
    base = ["shal0", "shal1", "shal2", "deep3"] if shallow else ["deep0", "deep1", "deep2", "deep3"]
    ph = 2 * math.pi * frame / frames
    for y in range(T):
        for x in range(T):
            # Two periodic wave trains, both with period 16 so tiles repeat.
            v = (math.sin(2 * math.pi * (x * 1 + y * 2) / T + ph) * 0.55
                 + math.sin(2 * math.pi * (x * -2 + y * 1) / T - ph * 2 + 1.3) * 0.35
                 + math.sin(2 * math.pi * (y * 3) / T + ph * 3) * 0.10)
            # Ordered dither between neighbouring shades.
            d = 0.18 if checker(x, y) else -0.18
            i = int(round((v + 1) * 1.5 + d))
            i = max(0, min(3, i))
            cv.set(x, y, P[base[i]])
    # A few moonlight glints that drift with the current.
    rng = noise_rng(7)
    for _ in range(3):
        gx, gy = rng.randrange(T), rng.randrange(T)
        gy = (gy + frame * 4) % T
        cv.set(gx, gy, P["glint2" if not shallow else "foam2"])
        cv.set((gx + 1) % T, gy, P["glint"])
    return cv


def shore(side: str, frame: int) -> Canvas:
    """Overlay for a water tile that touches land on `side` (n/s/e/w)."""
    cv = tile()
    for i in range(T):
        wob = 1 if (i + frame) % 5 == 0 else 0
        for d in range(4):
            colour = (P["foam"] if d == 0 else P["foam2"] if d == 1 and (i + frame) % 2 == 0
                      else P["shal2"] if d <= 2 else P["shal1"])
            if d == 3 and checker(i, d):
                continue
            dd = d + wob if d == 0 else d
            x, y = {
                "n": (i, dd), "s": (i, T - 1 - dd),
                "w": (dd, i), "e": (T - 1 - dd, i),
            }[side]
            cv.set(x, y, colour)
    return cv


def bank_lip(side: str) -> Canvas:
    """Overlay for a land tile whose `side` faces water: wet dark edge."""
    cv = tile()
    for i in range(T):
        for d in range(3):
            if d == 2 and i % 3 == 0:
                continue
            c = P["m0"] if d == 0 else P["m1"] if d == 1 else P["m2"]
            x, y = {
                "n": (i, d), "s": (i, T - 1 - d),
                "w": (d, i), "e": (T - 1 - d, i),
            }[side]
            cv.set(x, y, c)
    return cv


# ---------------------------------------------------------------- ground

def grass(seed: int, dark: bool = False) -> Canvas:
    cv = tile()
    rng = noise_rng(seed)
    lo, mid, hi = ("g0", "g0", "g1") if dark else ("g0", "g1", "g2")
    for y in range(T):
        for x in range(T):
            r = rng.random()
            cv.set(x, y, P[mid] if r < 0.55 else P[lo] if r < 0.8 else P[hi])
    for _ in range(9):
        x, y = rng.randrange(T), rng.randrange(2, T)
        h = rng.choice([1, 2, 2, 3])
        for k in range(h):
            cv.set(x, y - k, P["g3"] if k < h - 1 else P["g4"])
    if seed % 3 == 0:
        x, y = rng.randrange(2, T - 2), rng.randrange(2, T - 2)
        cv.set(x, y, P["sand1"])
    return cv


def mud(seed: int) -> Canvas:
    cv = tile()
    rng = noise_rng(seed)
    for y in range(T):
        for x in range(T):
            r = rng.random()
            cv.set(x, y, P["m1"] if r < 0.6 else P["m0"] if r < 0.85 else P["m2"])
    # Wheel ruts and a puddle.
    ry = rng.randrange(4, 12)
    for x in range(T):
        if rng.random() < 0.85:
            cv.set(x, ry, P["m0"])
            cv.set(x, ry + 1, P["m2"] if x % 3 else P["m3"])
    if seed == 20:
        px, py = rng.randrange(4, 11), rng.randrange(4, 11)
        cv.ellipse(px, py, 2.0, 1.0, P["pud"])
    return cv


def path(seed: int) -> Canvas:
    cv = tile()
    rng = noise_rng(seed)
    for y in range(T):
        for x in range(T):
            r = rng.random()
            cv.set(x, y, P["p1"] if r < 0.6 else P["p0"] if r < 0.8 else P["p2"])
    for _ in range(5):
        x, y = rng.randrange(1, T - 1), rng.randrange(1, T - 1)
        cv.set(x, y, P["p3"])
        cv.set(x + 1, y + 1, P["p0"])
    return cv


def fringe(side: str, seed: int) -> Canvas:
    """Grass tufts spilling over a cell edge, to hide hard terrain borders.

    Drawn on the NON-grass cell; `side` is the side where the grass is.
    """
    cv = tile()
    rng = noise_rng(seed)
    for i in range(T):
        depth = 2 + int(2 * (0.5 + 0.5 * math.sin(i * 0.9 + seed))) + rng.choice([0, 0, 1])
        for d in range(depth):
            if d == depth - 1 and rng.random() < 0.5:
                continue
            c = P["g1"] if d < depth - 2 else P["g2"] if (i + d) % 3 else P["g0"]
            x, y = {
                "n": (i, d), "s": (i, T - 1 - d),
                "w": (d, i), "e": (T - 1 - d, i),
            }[side]
            cv.set(x, y, c)
        if rng.random() < 0.35:            # a taller blade
            x, y = {"n": (i, depth), "s": (i, T - 1 - depth),
                    "w": (depth, i), "e": (T - 1 - depth, i)}[side]
            cv.set(x, y, P["g3"])
    return cv


# ---------------------------------------------------------------- bridge

def deck(seed: int, lane: str = "edge") -> Canvas:
    """Pontoon deck. The bridge runs left-right, planks are laid top-bottom.

    lane "edge": the outer rows, darker and wetter from spray.
    lane "mid":  the two centre rows the column walked, worn pale and muddy.
    lane "joint": the seam between two pontoon sections, iron strapped.
    """
    cv = tile()
    rng = noise_rng(seed)
    base = {"edge": ["w1", "w2", "w2", "w1"], "mid": ["w2", "w3", "w3", "w2", "w4"],
            "joint": ["w1", "w2"]}[lane]
    x = 0
    while x < T:
        width = rng.choice([3, 4, 4, 5])
        width = min(width, T - x)
        tone = rng.choice(base)
        for px in range(x, x + width):
            for y in range(T):
                c = P[tone]
                if px == x + width - 1:
                    c = P["w0"]                    # gap between planks
                elif px == x and y % 7 != 3:
                    c = P["w3"] if tone in ("w1", "w2") else P["w4"]  # lit edge
                cv.set(px, y, c)
        # grain: short darker streaks along each plank
        for _ in range(rng.randrange(1, 4)):
            gy = rng.randrange(T - 3)
            gx = x + rng.randrange(max(1, width - 1))
            for k in range(rng.randrange(2, 4)):
                cv.set(gx, gy + k, P["w1"] if tone != "w1" else P["w0"])
        if width >= 3:
            cv.set(x + 1, 1, P["nail"])
            cv.set(x + 1, T - 2, P["nail"])
        x += width
    if lane == "edge":
        # spray keeps the outer planks dark and glinting
        if seed % 3 == 0:
            cv.set(rng.randrange(T), rng.randrange(T), P["w4"])
        for y in range(T):
            if rng.random() < 0.08:
                cv.set(rng.randrange(T), y, P["w0"])
    elif lane == "mid":
        # trodden mud and boot scuffs from the retreat
        for _ in range(rng.randrange(2, 5)):
            bx, by = rng.randrange(1, T - 2), rng.randrange(1, T - 3)
            cv.rect(bx, by, bx + 1, by + 1, P[rng.choice(["m1", "m2"])])
        if seed % 5 == 0:
            cv.ellipse(8, 8, 4, 2, P["pud"])
            cv.hline(6, 9, 7, P["glint"])
    else:
        # double gap and two iron straps holding the sections together
        cv.vline(7, 0, T - 1, P["w0"])
        cv.vline(8, 0, T - 1, P["w0"])
        for y0 in (3, 11):
            cv.rect(5, y0, 10, y0 + 1, P["i1"])
            cv.hline(5, 10, y0, P["i2"])
            cv.set(6, y0 + 1, P["i3"])
            cv.set(9, y0 + 1, P["i3"])
    return cv


def debris(kind: str) -> Canvas:
    """Flat things the retreat left on the planks. Bottom pivot."""
    cv = Canvas(16, 8)
    if kind == "arrows":
        for (x0, y0, x1) in ((1, 5, 12), (3, 2, 14)):
            for x in range(x0, x1):
                cv.set(x, y0 + (x - x0) // 6, P["w3"])
            cv.set(x1, y0 + (x1 - x0) // 6, P["i3"])
            cv.set(x0, y0, P["c2"]); cv.set(x0 - 1 if x0 else 0, y0, P["c3"])
    elif kind == "helmet":
        cv.ellipse(7.5, 4.5, 4, 2.5, P["i2"])
        cv.hline(4, 11, 3, P["i3"])
        cv.hline(3, 12, 6, P["i1"])
    elif kind == "rope":
        cv.ellipse(7.5, 4, 5, 3, P["r1"])
        cv.ellipse(7.5, 4, 3, 1.6, P["r0"])
        cv.ellipse(7.5, 4, 1.5, 0.8, P["w1"])
        cv.hline(12, 15, 5, P["r1"])
    elif kind == "bundle":
        cv.ellipse(7.5, 4.5, 5, 3, P["c1"])
        cv.hline(4, 11, 3, P["c2"])
        cv.vline(7, 2, 7, P["r0"])
    elif kind == "plank":
        cv.rect(1, 3, 14, 5, P["w2"])
        cv.hline(1, 14, 3, P["w3"])
        cv.hline(1, 14, 6, P["w0"])
        cv.set(4, 4, P["nail"])
    return finish(cv)


def rail(side: str) -> Canvas:
    """Deck edge with posts and a sagging hand rope. side n or s."""
    cv = deck(91 if side == "n" else 92)
    edge_rows = range(0, 3) if side == "n" else range(T - 3, T)
    for y in edge_rows:
        for x in range(T):
            cv.set(x, y, P["w1"] if y in (0, T - 1) else P["w2"])
    post_x = 7
    top = 0 if side == "n" else T - 9
    for y in range(top, top + 9):
        cv.set(post_x, y, P["w3"])
        cv.set(post_x + 1, y, P["w1"])
    cv.set(post_x, top, P["w4"])
    # rope sags between posts at x=7 and the next tile's post
    for x in range(T):
        sag = int(round(2 * math.sin(math.pi * ((x - post_x) % T) / T)))
        ry = (top + 2 + sag) if side == "n" else (top + 2 + sag)
        cv.set(x, ry, P["r1"])
        cv.set(x, ry + 1, P["r0"])
    return cv


def pontoon(side: str, frame: int) -> Canvas:
    """Water beside the deck with a float barrel half under the planks."""
    cv = water(frame, 4, shallow=False)
    cy = 2 if side == "n" else T - 3
    cv.ellipse(7.5, cy, 6, 3, P["w1"])
    cv.ellipse(7.5, cy, 5, 2, P["w2"])
    cv.hline(3, 12, cy, P["w3"])
    for x in (4, 11):
        cv.vline(x, cy - 2, cy + 2, P["i1"])
    # foam where the current hits the float
    fy = cy + 4 if side == "n" else cy - 4
    for x in range(2, 14):
        if (x + frame) % 3:
            cv.set(x, fy, P["foam2"])
    return cv


# ---------------------------------------------------------------- overlays

def reeds(seed: int) -> Canvas:
    cv = tile()
    rng = noise_rng(seed)
    for _ in range(7):
        x = rng.randrange(1, T - 1)
        h = rng.randrange(6, 13)
        lean = rng.choice([-1, 0, 0, 1])
        for k in range(h):
            xx = x + (lean if k > h * 0.6 else 0)
            cv.set(xx, T - 1 - k, P["g3"] if k < h - 2 else P["g4"])
        if rng.random() < 0.5:
            cv.set(x + lean, T - h - 1, P["m3"])
            cv.set(x + lean, T - h, P["m3"])
    return cv


def stones(seed: int) -> Canvas:
    cv = tile()
    rng = noise_rng(seed)
    for _ in range(3):
        x, y = rng.randrange(3, 13), rng.randrange(4, 13)
        rx = rng.choice([1.5, 2.0, 2.5])
        cv.ellipse(x, y, rx, rx * 0.7, P["s1"])
        cv.set(int(x - rx / 2), int(y - 1), P["s3"])
    return cv


# ---------------------------------------------------------------- props

def finish(cv: Canvas, rim_top: bool = True) -> Canvas:
    """Dark outline plus a cool moonlight rim on the upper edges."""
    if rim_top:
        for x in range(cv.w):
            for y in range(cv.h):
                if cv.opaque(x, y) and not cv.opaque(x, y - 1):
                    r, g, b, a = cv.get(x, y)
                    cr, cg, cb, _ = P["rim"]
                    cv.set(x, y, (int(r * 0.55 + cr * 0.45), int(g * 0.55 + cg * 0.45),
                                  int(b * 0.55 + cb * 0.45), 255))
                    break
    cv.outline(P["ink"])
    return cv


def tent() -> Canvas:
    cv = Canvas(32, 26)
    # side slope (shadow side), drawn first
    for y in range(4, 22):
        span = (y - 4) * 13 // 18
        cv.hline(16, 16 + span + 2, y, P["c1"])
    # front triangle
    for y in range(4, 22):
        half = (y - 4) * 12 // 18
        cv.hline(16 - half - 1, 16, y, P["c2"])
        cv.set(16 - half - 1, y, P["c3"])
    # door
    for y in range(12, 22):
        half = (y - 12) * 4 // 10
        cv.hline(11 - half, 11 + half, y, P["c0"] if y > 13 else P["c1"])
    cv.vline(11, 12, 21, P["ink"])
    # ridge pole and guy ropes
    cv.vline(16, 2, 4, P["w3"])
    cv.hline(16, 29, 4, P["w2"])
    for k in range(6):
        cv.set(2 + k, 21 - k * 3, P["r1"])
        cv.set(29 - k // 2, 5 + k * 3, P["r1"])
    cv.hline(3, 30, 22, P["c0"])
    for x in (2, 30):
        cv.vline(x, 21, 23, P["w1"])
    return finish(cv)


def brazier() -> Canvas:
    cv = Canvas(16, 20)
    cv.ellipse(7.5, 7, 6, 2.5, P["i2"])
    cv.ellipse(7.5, 7, 5, 1.6, P["f0"])
    cv.hline(3, 12, 8, P["i1"])
    cv.hline(4, 11, 9, P["i0"])
    for x, lean in ((5, -1), (10, 1), (8, 0)):
        for k in range(9):
            cv.set(x + (lean * k) // 4, 10 + k, P["i1"] if k < 8 else P["i2"])
    cv.set(7, 6, P["f2"])
    cv.set(8, 6, P["f3"])
    return finish(cv, rim_top=False)


def flame(frame: int) -> Canvas:
    cv = Canvas(16, 16)
    rng = noise_rng(100 + frame)
    for layer, (col, w, h) in enumerate(((P["f0"], 5.5, 9), (P["f1"], 4, 7), (P["f2"], 2.6, 5), (P["f3"], 1.2, 3))):
        sway = math.sin(frame * 1.7 + layer) * 1.2
        for y in range(16 - h, 16):
            t = (y - (16 - h)) / h
            half = w * math.sin(math.pi * t * 0.5 + 0.15) * (0.6 + 0.4 * t)
            cx = 7.5 + sway * (1 - t)
            for x in range(16):
                if abs(x - cx) <= half and rng.random() > 0.05:
                    cv.set(x, y, col)
    for _ in range(2):
        cv.set(rng.randrange(4, 12), rng.randrange(0, 5), P["f2"])
    return cv


def sandbags(seed: int) -> Canvas:
    cv = Canvas(16, 13)
    rng = noise_rng(seed)
    for row, (y, xs) in enumerate(((9, (3, 8, 13)), (4, (5.5, 10.5)))):
        for x in xs:
            cv.ellipse(x, y, 3.2, 2.4, P["sand1"])
            cv.hline(int(x) - 2, int(x) + 2, y + 2, P["sand0"])
            cv.set(int(x) - 1, y - 1, P["sand2"])
            cv.set(int(x) + rng.choice([-1, 1]), y, P["sand0"])
    return finish(cv)


def crate() -> Canvas:
    cv = Canvas(14, 14)
    cv.rect(0, 2, 13, 13, P["w2"])
    cv.rect(0, 0, 13, 2, P["w3"])
    for y in (5, 9):
        cv.hline(0, 13, y, P["w1"])
    for k in range(11):
        cv.set(1 + k, 3 + k, P["w1"])
    cv.rect(0, 3, 1, 13, P["w1"])
    cv.rect(12, 3, 13, 13, P["w1"])
    return finish(cv)


def barrel() -> Canvas:
    cv = Canvas(12, 14)
    cv.rect(1, 2, 10, 12, P["w2"])
    cv.ellipse(5.5, 2, 4.5, 1.6, P["w3"])
    cv.ellipse(5.5, 2, 3, 0.8, P["w1"])
    for y in (4, 10):
        cv.hline(1, 10, y, P["i1"])
    cv.vline(2, 3, 12, P["w3"])
    cv.vline(9, 3, 12, P["w1"])
    return finish(cv)


def banner() -> Canvas:
    cv = Canvas(16, 32)
    cv.vline(4, 1, 31, P["w2"])
    cv.vline(5, 1, 31, P["w1"])
    cv.hline(4, 13, 2, P["w3"])
    for y in range(3, 22):
        right = 13 if y < 18 else 13 - (y - 18) * 2
        cv.hline(6, max(6, right), y, P["ban1"])
        cv.set(6, y, P["ban2"])
    # torn edge
    for x in range(6, 14, 2):
        cv.set(x, 21 - (x % 3), (0, 0, 0, 0))
    # emblem: a simple bridge mark
    cv.hline(7, 12, 9, P["c3"])
    for x in (8, 11):
        cv.vline(x, 9, 12, P["c3"])
    cv.rect(4, 30, 6, 31, P["s1"])
    return finish(cv)


def lantern_post() -> Canvas:
    cv = Canvas(16, 30)
    cv.vline(7, 2, 29, P["w2"])
    cv.vline(8, 2, 29, P["w1"])
    cv.hline(7, 12, 3, P["w3"])
    cv.vline(12, 3, 6, P["r0"])
    cv.rect(10, 7, 14, 12, P["i1"])
    cv.rect(11, 8, 13, 11, P["lamp"])
    cv.set(12, 9, P["f3"])
    cv.rect(6, 28, 9, 29, P["s1"])
    return finish(cv)


def cable_anchor() -> Canvas:
    cv = Canvas(18, 22)
    cv.rect(5, 2, 12, 20, P["w2"])
    cv.vline(5, 2, 20, P["w3"])
    cv.vline(12, 2, 20, P["w1"])
    cv.ellipse(8.5, 2, 3.5, 1.4, P["w3"])
    for y in (5, 15):
        cv.hline(5, 12, y, P["i2"])
        cv.hline(5, 12, y + 1, P["i1"])
    # coiled cable around the post
    for k in range(4):
        y = 8 + k * 2
        cv.hline(3, 14, y, P["r1"])
        cv.hline(3, 14, y + 1, P["r0"])
    cv.ellipse(8.5, 20, 8, 1.6, P["r0"])
    return finish(cv)


def rowboat() -> Canvas:
    cv = Canvas(32, 14)
    for y in range(3, 11):
        inset = abs(y - 7) // 2 + (3 if y in (3, 10) else 0)
        cv.hline(2 + inset, 29 - inset, y, P["w2"])
    cv.hline(5, 26, 3, P["w3"])
    cv.rect(7, 5, 24, 8, P["w1"])
    for x in (12, 19):
        cv.vline(x, 4, 9, P["w3"])
    cv.hline(1, 6, 7, P["w4"])          # oar
    cv.hline(25, 31, 7, P["w4"])
    return finish(cv)


def willow(seed: int) -> Canvas:
    cv = Canvas(32, 40)
    rng = noise_rng(seed)
    cv.rect(14, 24, 17, 39, P["w1"])
    cv.vline(14, 24, 39, P["w2"])
    cv.ellipse(15.5, 14, 14, 12, P["g1"])
    cv.ellipse(14, 11, 11, 9, P["g2"])
    cv.ellipse(12, 9, 6, 5, P["g3"])
    for _ in range(22):          # drooping strands
        x = rng.randrange(3, 29)
        y0 = rng.randrange(10, 20)
        for k in range(rng.randrange(6, 14)):
            cv.set(x, y0 + k, P["g2"] if k % 3 else P["g1"])
    return finish(cv)


def spear_rack() -> Canvas:
    cv = Canvas(16, 22)
    cv.hline(1, 14, 12, P["w2"])
    cv.hline(1, 14, 18, P["w2"])
    for x in (2, 13):
        cv.vline(x, 11, 21, P["w1"])
    for x in (4, 7, 10):
        cv.vline(x, 1, 20, P["w3"])
        cv.set(x, 0, P["i3"])
        cv.set(x, 1, P["i2"])
    return finish(cv)


def rock(seed: int) -> Canvas:
    cv = Canvas(16, 10)
    rng = noise_rng(seed)
    cv.ellipse(7.5, 6, 7, 3.6, P["s1"])
    cv.ellipse(6, 4.5, 4.5, 2.2, P["s2"])
    cv.set(rng.randrange(4, 8), 3, P["s3"])
    return finish(cv)


# ---------------------------------------------------------------- build

def white() -> Canvas:
    """Plain white block for tinted markers (safe line, cable glints)."""
    return Canvas(4, 4, fill=(255, 255, 255, 255))


def mist(seed: int) -> Canvas:
    """Soft low-alpha fog bank drifting over the river."""
    rng = noise_rng(seed)
    cv = Canvas(48, 16)
    for y in range(cv.h):
        for x in range(cv.w):
            d = ((x - 23.5) / 24.0) ** 2 + ((y - 7.5) / 8.0) ** 2
            if d < 1.0:
                a = int(70 * (1.0 - d) ** 1.5 * (0.8 + 0.4 * rng.random()))
                if a > 4:
                    cv.set(x, y, (170, 196, 214, a))
    return cv


def build() -> None:
    sh = Sheet(cell=16, columns=16)
    for f in range(4):
        sh.add(f"water_deep_{f}", water(f, 4, False), group="water_deep")
    for f in range(4):
        sh.add(f"water_shallow_{f}", water(f, 4, True), group="water_shallow")
    for side in "nsew":
        for f in range(4):
            sh.add(f"shore_{side}_{f}", shore(side, f), group=f"shore_{side}")
    for side in "nsew":
        sh.add(f"lip_{side}", bank_lip(side), group="lip")
    for side in "nsew":
        for i in range(2):
            sh.add(f"fringe_{side}_{i}", fringe(side, 200 + i * 7 + "nsew".index(side)), group=f"fringe_{side}")
    for i in range(4):
        sh.add(f"grass_{i}", grass(10 + i), group="grass")
    for i in range(2):
        sh.add(f"grass_dark_{i}", grass(14 + i, dark=True), group="grass_dark")
    for i in range(3):
        sh.add(f"mud_{i}", mud(20 + i), group="mud")
    for i in range(3):
        sh.add(f"path_{i}", path(30 + i), group="path")
    for i in range(6):
        sh.add(f"deck_{i}", deck(42 + i, "edge"), group="deck")
    for i in range(5):
        sh.add(f"deck_mid_{i}", deck(60 + i, "mid"), group="deck_mid")
    sh.add("deck_joint_0", deck(70, "joint"), group="deck_joint")
    sh.add("deck_joint_1", deck(71, "joint"), group="deck_joint")
    sh.add("rail_n", rail("n"), group="rail")
    sh.add("rail_s", rail("s"), group="rail")
    for side in "ns":
        for f in range(4):
            sh.add(f"pontoon_{side}_{f}", pontoon(side, f), group=f"pontoon_{side}")
    for i in range(3):
        sh.add(f"reeds_{i}", reeds(50 + i), pivot=(0.5, 0.0), group="reeds")
    for i in range(2):
        sh.add(f"stones_{i}", stones(60 + i), group="stones")
    sh.add("tent", tent(), pivot=(0.5, 0.08), group="prop")
    sh.add("brazier", brazier(), pivot=(0.5, 0.05), group="prop")
    for f in range(4):
        sh.add(f"flame_{f}", flame(f), pivot=(0.5, 0.0), group="flame")
    sh.add("sandbags_0", sandbags(70), pivot=(0.5, 0.1), group="prop")
    sh.add("sandbags_1", sandbags(71), pivot=(0.5, 0.1), group="prop")
    for kind in ("arrows", "helmet", "rope", "bundle", "plank"):
        sh.add(f"debris_{kind}", debris(kind), pivot=(0.5, 0.1), group="prop")
    sh.add("crate", crate(), pivot=(0.5, 0.05), group="prop")
    sh.add("barrel", barrel(), pivot=(0.5, 0.05), group="prop")
    sh.add("banner", banner(), pivot=(0.3, 0.02), group="prop")
    sh.add("lantern_post", lantern_post(), pivot=(0.5, 0.02), group="prop")
    sh.add("cable_anchor", cable_anchor(), pivot=(0.5, 0.08), group="prop")
    sh.add("rowboat", rowboat(), pivot=(0.5, 0.5), group="prop")
    sh.add("willow_0", willow(80), pivot=(0.5, 0.02), group="prop")
    sh.add("willow_1", willow(81), pivot=(0.5, 0.02), group="prop")
    sh.add("spear_rack", spear_rack(), pivot=(0.5, 0.05), group="prop")
    sh.add("rock_0", rock(90), pivot=(0.5, 0.2), group="prop")
    sh.add("rock_1", rock(91), pivot=(0.5, 0.2), group="prop")
    sh.add("white", white(), group="fx")
    sh.add("mist_0", mist(100), group="mist")
    sh.add("mist_1", mist(101), group="mist")
    sh.build(OUT / "whitewater_night.png", OUT / "whitewater_night_atlas.json")


if __name__ == "__main__":
    build()
    print("wrote", OUT / "whitewater_night.png")
