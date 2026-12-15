#!/usr/bin/env python3
"""List game C# files that still carry inline Chinese UI literals (M9 migration backlog).

usage: python3 tools/localization/inline_copy_inventory.py [--top N]
Prints "<lines> <file>" sorted by count, then a total. A line counts when it is not a
// comment and holds a string literal with CJK characters or full-width punctuation; this
is an upper bound (a few exception messages and data records match too). Tests/ and
Editor/ are excluded. See docs/technical/LOCALIZATION_MIGRATION.md for the recipe.
"""
import argparse
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
LITERAL = re.compile(r'"(?:[^"\\\n]|\\.)*[一-鿿　-〿＀-￯](?:[^"\\\n]|\\.)*"')


def inventory(root: Path = ROOT) -> list[tuple[int, str]]:
    rows = []
    for p in sorted((root / "Assets/Game").rglob("*.cs")):
        rel = p.relative_to(root).as_posix()
        if "/Tests/" in rel or "/Editor/" in rel:
            continue
        n = sum(1 for line in p.read_text(encoding="utf-8").splitlines()
                if LITERAL.search(line) and not line.strip().startswith("//"))
        if n:
            rows.append((n, rel))
    return sorted(rows, key=lambda r: (-r[0], r[1]))


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--top", type=int, default=0, help="show only the N largest files")
    rows = inventory()
    for n, rel in rows[:ap.parse_args().top or None]:
        print(n, rel)
    print(f"total: {sum(n for n, _ in rows)} lines in {len(rows)} files")


if __name__ == "__main__":
    main()
