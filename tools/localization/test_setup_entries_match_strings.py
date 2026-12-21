"""The editor localization setup must hold the same copy as tools/localization/strings.

Assets/Game/Editor/RpgLocalizationSetup.cs keeps its own inline Entries list, and
the Unity ORK P0 bootstrap check (RpgLocalizationSetup.Validate) fails when a saved
table value differs from it. A string edited only in strings/*.json and the saved
tables passes every local check and then fails P0 (#3252's first run). This test
catches that before a push.
"""
import json
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SETUP = ROOT / "Assets/Game/Editor/RpgLocalizationSetup.cs"
STRINGS = ROOT / "tools/localization/strings"

_LITERAL = r'"(?:[^"\\]|\\.)*"'
_ENTRY = re.compile(
    r'^\s*\((' + _LITERAL + r'),\s*(' + _LITERAL + r'),\s*(' + _LITERAL + r'|null)\),?\s*$',
    re.M)


def setup_entries(text):
    """(key, en, zh-or-None) for each inline tuple line of the setup."""
    entries = {}
    for match in _ENTRY.finditer(text):
        key = json.loads(match.group(1))
        en = json.loads(match.group(2))
        zh = None if match.group(3) == "null" else json.loads(match.group(3))
        entries[key] = (en, zh)
    return entries


def string_files():
    copy = {}
    for path in sorted(STRINGS.glob("*.json")):
        for key, value in json.loads(path.read_text(encoding="utf-8")).items():
            copy[key] = (value.get("en"), value.get("zh"), path.name)
    return copy


class SetupEntriesMatchStringsTest(unittest.TestCase):
    def test_every_tuple_line_parses(self):
        text = SETUP.read_text(encoding="utf-8")
        tuple_lines = len(re.findall(r'^\s*\("', text, re.M))
        self.assertGreater(tuple_lines, 1000)
        self.assertEqual(len(setup_entries(text)), tuple_lines,
                         "an Entries line the parser cannot read would go unchecked")

    def test_setup_copy_equals_the_strings_files(self):
        entries = setup_entries(SETUP.read_text(encoding="utf-8"))
        copy = string_files()
        mismatched = []
        for key, (en, zh) in entries.items():
            if key not in copy:
                continue
            file_en, file_zh, name = copy[key]
            if en != file_en or zh != file_zh:
                mismatched.append(f"{key} ({name})")
        self.assertEqual(mismatched, [],
                         "update RpgLocalizationSetup.cs Entries to the strings file value")

    def test_parser_reads_escapes_and_null(self):
        text = '            ("a.b", "Say \\"hi\\"\\nnow", null),\n            ("c", "x", "中\\n文"),\n'
        self.assertEqual(setup_entries(text),
                         {"a.b": ('Say "hi"\nnow', None), "c": ("x", "中\n文")})


if __name__ == "__main__":
    unittest.main()
