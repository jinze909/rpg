"""tools/localization/inline_copy_inventory.py counts inline Chinese UI literals in game code only."""
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import inline_copy_inventory as inv  # noqa: E402


class InventoryTest(unittest.TestCase):
    def test_counts_runtime_literals_only(self):
        with tempfile.TemporaryDirectory() as d:
            root = Path(d)
            files = {
                "Assets/Game/Runtime/A.cs": 'var a = zh ? "开始" : "Start";\n// "注释"\nvar b = "plain";\nvar c = "，";\n',
                "Assets/Game/Runtime/B.cs": 'var d = "说：\\"好\\"";\n',
                "Assets/Game/Tests/Editor/T.cs": 'Assert("开始");\n',
                "Assets/Game/Editor/E.cs": 'Log("开始");\n',
            }
            for rel, text in files.items():
                (root / rel).parent.mkdir(parents=True, exist_ok=True)
                (root / rel).write_text(text, encoding="utf-8")
            self.assertEqual(inv.inventory(root), [(2, "Assets/Game/Runtime/A.cs"), (1, "Assets/Game/Runtime/B.cs")])

    def test_migrated_screens_stay_free_of_inline_copy(self):
        # Screens whose copy moved to the saved tables; a new inline literal here
        # would bypass the tables again.
        migrated = {
            "Assets/Game/Runtime/Story/Main/M00/M00MemorialSquare.cs",
        }
        for rel in migrated:
            self.assertTrue((inv.ROOT / rel).is_file(), rel)
        left = {rel for _, rel in inv.inventory()} & migrated
        self.assertEqual(left, set())


if __name__ == "__main__":
    unittest.main()
