"""Add or update Soundwell UI strings in the saved Unity Localization tables (M9).

The Soundwell StringTables are the single source of player-visible UI copy.
This appends keys to SoundwellUI-Shared and writes the English and Chinese
values into SoundwellUI-en / SoundwellUI-zh-Hans, keeping existing IDs.

usage: python3 tools/localization/add_soundwell_strings.py STRINGS.json
STRINGS.json: {"key": {"en": "...", "zh": "..."}, ...}
"""
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
FOLDER = ROOT / "Assets/Game/Resources/Soundwell/Localization"
SHARED = FOLDER / "SoundwellUI-Shared.asset"
TABLES = {"en": FOLDER / "SoundwellUI-en.asset", "zh": FOLDER / "SoundwellUI-zh-Hans.asset"}


def quoted(text: str) -> str:
    return json.dumps(text, ensure_ascii=False)


def shared_ids(text: str) -> dict:
    return {m.group(2): int(m.group(1)) for m in
            re.finditer(r"  - m_Id: (\d+)\n    m_Key: (.+)\n", text)}


def insert_before(text: str, marker: str, block: str) -> str:
    index = text.index(marker)
    return text[:index] + block + text[index:]


def main(path: str) -> None:
    strings = json.loads(Path(path).read_text(encoding="utf-8"))
    shared = SHARED.read_text(encoding="utf-8")
    ids = shared_ids(shared)
    next_id = max(ids.values()) + 1
    added = ""
    for key in strings:
        if key not in ids:
            ids[key] = next_id
            next_id += 1
            added += f"  - m_Id: {ids[key]}\n    m_Key: {key}\n    m_Metadata:\n      m_Items: []\n"
    if added:
        shared = insert_before(shared, "  m_Metadata:\n    m_Items: []\n  m_KeyGenerator:", added)
        SHARED.write_text(shared, encoding="utf-8")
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
        table_path.write_text(table, encoding="utf-8")


if __name__ == "__main__":
    if len(sys.argv) != 2:
        raise SystemExit(__doc__)
    main(sys.argv[1])
