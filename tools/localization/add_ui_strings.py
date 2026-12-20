"""Add or update Rpg UI strings in the saved Unity Localization tables (M9).

The EchoWell StringTables are the single source of player-visible UI copy.
This appends keys to RpgUI-Shared and writes the English and Chinese
values into RpgUI-en / RpgUI-zh-Hans, keeping existing IDs.
New IDs are derived from the key rather than from a branch-local counter.

usage: python3 tools/localization/add_ui_strings.py STRINGS.json
STRINGS.json: {"key": {"en": "...", "zh": "..."}, ...}
"""
import hashlib
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
FOLDER = ROOT / "Assets/Game/Resources/Localization"
SHARED = FOLDER / "RpgUI-Shared.asset"
TABLES = {"en": FOLDER / "RpgUI-en.asset", "zh": FOLDER / "RpgUI-zh-Hans.asset"}


def quoted(text: str) -> str:
    return json.dumps(text, ensure_ascii=False)


def shared_ids(text: str) -> dict:
    return {m.group(2): int(m.group(1)) for m in
            re.finditer(r"  - m_Id: (\d+)\n    m_Key: (.+)\n", text)}


def insert_before(text: str, marker: str, block: str) -> str:
    index = text.index(marker)
    return text[:index] + block + text[index:]


def stable_new_id(key: str) -> int:
    """Use a positive, exactly representable 53-bit ID, stable across branches."""
    domain = b"return-rpg:ui-string-table:v1\0"
    digest = hashlib.sha256(domain + key.encode("utf-8")).digest()
    return (1 << 52) | (int.from_bytes(digest[:8], "big") & ((1 << 52) - 1))


def allocate_new_ids(existing, keys):
    """Reserve the whole batch before any YAML is written; never probe on collision."""
    ids = dict(existing)
    owners = {}
    for key, entry_id in ids.items():
        if entry_id in owners:
            raise ValueError(f"StringTable ID {entry_id} is already shared by {owners[entry_id]!r} and {key!r}")
        owners[entry_id] = key
    for key in keys:
        if key in ids:
            continue
        entry_id = stable_new_id(key)
        if entry_id in owners:
            owner = owners[entry_id]
            raise ValueError(f"StringTable ID {entry_id} for {key!r} is already owned by {owner!r}")
        ids[key] = entry_id
        owners[entry_id] = key
    return ids


def main(path: str) -> None:
    strings = json.loads(Path(path).read_text(encoding="utf-8"))
    shared = SHARED.read_text(encoding="utf-8")
    existing = shared_ids(shared)
    ids = allocate_new_ids(existing, strings)
    added = ""
    for key in strings:
        if key not in existing:
            added += f"  - m_Id: {ids[key]}\n    m_Key: {key}\n    m_Metadata:\n      m_Items: []\n"
    if added:
        shared = insert_before(shared, "  m_Metadata:\n    m_Items: []\n  m_KeyGenerator:", added)
    # Render every table before writing any; an incomplete translation or
    # unexpected YAML in one locale must not leave the saved tables out of sync.
    rendered = {SHARED: shared} if added else {}
    for lang, table_path in TABLES.items():
        table = table_path.read_text(encoding="utf-8")
        for key, values in strings.items():
            value = values[lang]
            entry_id = ids[key]
            pattern = re.compile(rf"  - m_Id: {entry_id}\n    m_Localized: .*\n")
            line = f"  - m_Id: {entry_id}\n    m_Localized: {quoted(value)}\n"
            if pattern.search(table):
                table = pattern.sub(lambda _: line, table, count=1)
            else:
                table = insert_before(table, "  references:\n",
                                      line + "    m_Metadata:\n      m_Items: []\n")
        rendered[table_path] = table
    for table_path, table in rendered.items():
        table_path.write_text(table, encoding="utf-8")


if __name__ == "__main__":
    if len(sys.argv) != 2:
        raise SystemExit(__doc__)
    main(sys.argv[1])
