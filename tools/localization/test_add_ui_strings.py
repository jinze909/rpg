import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

from tools.localization import add_ui_strings as strings


class StableStringIdTests(unittest.TestCase):
    def test_independent_branches_and_reversed_order_use_same_ids(self):
        shared = {"old": 94572955270524}
        orange = strings.allocate_new_ids(shared, ["story.orange"])
        blue = strings.allocate_new_ids({"old": shared["old"], "branch.local": 94572955270529}, ["story.blue"])
        forward = strings.allocate_new_ids(shared, ["story.orange", "story.blue"])
        reverse = strings.allocate_new_ids(shared, ["story.blue", "story.orange"])
        self.assertEqual(forward, reverse)
        self.assertEqual(forward["story.orange"], orange["story.orange"])
        self.assertEqual(forward["story.blue"], blue["story.blue"])
        self.assertNotEqual(forward["story.orange"], forward["story.blue"])
        self.assertEqual(forward["old"], shared["old"])
        for key in ("story.orange", "story.blue"):
            self.assertLessEqual(1 << 52, forward[key])
            self.assertLess(forward[key], 1 << 53)

    def test_collision_fails_without_writing_any_table(self):
        with tempfile.TemporaryDirectory() as tmp:
            p = Path(tmp)
            shared = p / "shared"
            rtl = {"en": p / "en", "zh": p / "zh"}
            source = p / "source.json"
            shared.write_text("  - m_Id: 12\n    m_Key: old\n", encoding="utf-8")
            for file in rtl.values():
                file.write_text("sentinel", encoding="utf-8")
            source.write_text(json.dumps({"new": {"en": "A", "zh": "甲"}}), encoding="utf-8")
            with patch.multiple(strings, SHARED=shared, TABLES=rtl), patch.object(strings, "stable_new_id", return_value=12):
                with self.assertRaisesRegex(ValueError, "old"):
                    strings.main(str(source))
            self.assertEqual(shared.read_text(encoding="utf-8"), "  - m_Id: 12\n    m_Key: old\n")
            self.assertTrue(all(path.read_text(encoding="utf-8") == "sentinel" for path in rtl.values()))

    def test_two_languages_share_new_id_and_updates_do_not_reallocate(self):
        with tempfile.TemporaryDirectory() as tmp:
            p = Path(tmp)
            shared = p / "shared"
            rtl = {"en": p / "en", "zh": p / "zh"}
            source = p / "source.json"
            shared.write_text("  - m_Id: 12\n    m_Key: old\n  m_Metadata:\n    m_Items: []\n  m_KeyGenerator:\n", encoding="utf-8")
            for file in rtl.values():
                file.write_text("  references:\n", encoding="utf-8")
            with patch.multiple(strings, SHARED=shared, TABLES=rtl):
                source.write_text(json.dumps({"new": {"en": "A", "zh": "甲"}}), encoding="utf-8")
                strings.main(str(source))
                saved = shared.read_text(encoding="utf-8")
                got = strings.shared_ids(saved)
                self.assertEqual(got["old"], 12)
                self.assertIn(f'm_Id: {got["new"]}\n    m_Localized: "A"', rtl["en"].read_text(encoding="utf-8"))
                self.assertIn(f'm_Id: {got["new"]}\n    m_Localized: "甲"', rtl["zh"].read_text(encoding="utf-8"))
                source.write_text(json.dumps({"new": {"en": "B", "zh": "乙"}}), encoding="utf-8")
                strings.main(str(source))
                self.assertEqual(shared.read_text(encoding="utf-8"), saved)
                self.assertIn(f'm_Id: {got["new"]}\n    m_Localized: "B"', rtl["en"].read_text(encoding="utf-8"))
                self.assertIn(f'm_Id: {got["new"]}\n    m_Localized: "乙"', rtl["zh"].read_text(encoding="utf-8"))

    def test_failed_render_leaves_every_table_unchanged(self):
        for failing_chinese in (None, "invalid Chinese table"):
            with self.subTest(failing_chinese=failing_chinese), tempfile.TemporaryDirectory() as tmp:
                folder = Path(tmp)
                shared = folder / "shared"
                en = folder / "en"
                zh = folder / "zh"
                input_file = folder / "source.json"
                tables = {"en": en, "zh": zh}
                old = {
                    shared: "  - m_Id: 12\n    m_Key: old\n  m_Metadata:\n    m_Items: []\n  m_KeyGenerator:\n",
                    en: "  references:\n",
                    zh: failing_chinese or "  references:\n",
                }
                for path, content in old.items():
                    path.write_text(content, encoding="utf-8")
                values = {"en": "A", **({"zh": "甲"} if failing_chinese else {})}
                input_file.write_text(json.dumps({"story.new": values}), encoding="utf-8")
                with patch.multiple(strings, SHARED=shared, TABLES=tables):
                    with self.assertRaises((KeyError, ValueError)):
                        strings.main(str(input_file))
                self.assertEqual({path: path.read_text(encoding="utf-8") for path in old}, old)
