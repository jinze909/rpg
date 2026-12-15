#!/usr/bin/env python3
"""Rebuild the static Unity font from Google Fonts with fonttools==4.61.1.

Only for asset authors. The game and CI use the verified, committed TTF.
Run from the repository root: python3 tools/build_ui_font.py [local-upstream.ttf]
"""
import hashlib
import io
from pathlib import Path
import sys
import urllib.request

from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont

from prepare_cjk_font import FONT_PATH

REVISION = "a85815a42757630ce188fdad368c2dfc444d4773"
URL = f"https://raw.githubusercontent.com/google/fonts/{REVISION}/ofl/notosanssc/NotoSansSC%5Bwght%5D.ttf"
SOURCE_SHA256 = "a3041811a78c361b1de50f953c805e0244951c21c5bd412f7232ef0d899af0da"


def build(data):
    if hashlib.sha256(data).hexdigest() != SOURCE_SHA256:
        raise ValueError("Unexpected Noto Sans SC source font")
    font = TTFont(io.BytesIO(data), recalcTimestamp=False)
    # Legacy UGUI uses a single static face. Medium weight for small labels
    # against the dark HUD. Keep the complete upstream character repertoire.
    instantiateVariableFont(font, {"wght": 500}, inplace=True)
    # Keep single-line slots usable at 12–18 px with the face ascender used
    # by Unity. The CJK ink sits around +0.38 em relative to the baseline.
    assert font["head"].unitsPerEm == 1000
    font["hhea"].ascent = font["OS/2"].sTypoAscender = 1030
    font["hhea"].descent = font["OS/2"].sTypoDescender = -270
    font["hhea"].lineGap = font["OS/2"].sTypoLineGap = 0
    # Identify this derivative without claiming the original family name.
    names = font["name"]
    for key in (1, 2, 3, 4, 6, 16, 17, 25):
        names.removeNames(nameID=key)
    for key, value in {1: "Return Sans", 2: "Regular", 3: "Return Sans 1.0",
                       4: "Return Sans", 6: "ReturnSans-Regular"}.items():
        names.setName(value, key, 3, 1, 0x409)
    out = io.BytesIO()
    font.save(out)
    return out.getvalue()


if __name__ == "__main__":
    if len(sys.argv) == 2:
        raw = Path(sys.argv[1]).read_bytes()
    else:
        with urllib.request.urlopen(URL, timeout=90) as response:
            raw = response.read()
    result = build(raw)
    FONT_PATH.write_bytes(result)
    print(FONT_PATH, len(result), hashlib.sha256(result).hexdigest())
