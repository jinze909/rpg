#!/usr/bin/env python3
"""Verify the bundled static OFL UI font before Unity imports it.

No CI download, installed system font or fontTools dependency. A missing
working copy can be restored from the checked-out revision. To rebuild the
asset from its pinned upstream manually see build_ui_font.py.
"""
import hashlib
import os
from pathlib import Path
import subprocess
import tempfile

FONT_PATH = Path("Assets/Game/Resources/Fonts/RpgCjk.ttf")
EXPECTED_SIZE = 10589004
EXPECTED_SHA256 = "be217072e950432f77defb8cac1e0deafa9e9287c8fe6ed247aa0660e7ff468d"


def verify_font(data):
    if len(data) != EXPECTED_SIZE or hashlib.sha256(data).hexdigest() != EXPECTED_SHA256:
        raise ValueError("Chinese font is not the pinned OFL blob (size or SHA-256 mismatch).")
    if data[:4] != b"\x00\x01\x00\x00":
        raise ValueError("The UI font is not a TrueType binary.")


def read_committed_font():
    return subprocess.check_output(
        ["git", "show", "HEAD:" + FONT_PATH.as_posix()],
        cwd=Path(__file__).resolve().parents[1],
    )


def main(font_path=None):
    target = FONT_PATH if font_path is None else Path(font_path)
    if target.is_symlink() or target.parent.is_symlink():
        raise RuntimeError("Expected font path must not be a symlink.")
    if target.is_file():
        verify_font(target.read_bytes())
    else:
        if target.exists() or not target.parent.parent.is_dir():
            raise RuntimeError("Expected a regular UI font file under Resources.")
        data = read_committed_font()
        verify_font(data)
        target.parent.mkdir(parents=True, exist_ok=True)
        fd, tmp_name = tempfile.mkstemp(prefix=".font-stage-", dir=target.parent)
        tmp_path = Path(tmp_name)
        try:
            with os.fdopen(fd, "wb") as handle:
                handle.write(data)
            tmp_path.replace(target)
        finally:
            if tmp_path.exists():
                tmp_path.unlink()
    print("Verified bundled OFL UI font:", EXPECTED_SHA256)


if __name__ == "__main__":
    main()
