import hashlib
from pathlib import Path
import sys
import tempfile
import unittest
from unittest import mock

sys.path.insert(0, str(Path(__file__).resolve().parent))
import prepare_cjk_font as font_mod


class PrepareCjkFontTests(unittest.TestCase):
    def test_committed_ui_font_has_the_pinned_hash_and_ttf_header(self):
        root = Path(__file__).resolve().parents[1]
        font_mod.verify_font((root / font_mod.FONT_PATH).read_bytes())

    def test_wrong_header_and_same_size_tampering_are_rejected(self):
        data = b"OTTOwrong-header"
        with mock.patch.object(font_mod, "EXPECTED_SIZE", len(data)), \
             mock.patch.object(font_mod, "EXPECTED_SHA256", hashlib.sha256(data).hexdigest()):
            with self.assertRaisesRegex(ValueError, "TrueType"):
                font_mod.verify_font(data)
            with self.assertRaisesRegex(ValueError, "SHA-256 mismatch"):
                font_mod.verify_font(data[::-1])

    def test_existing_pinned_font_reuses_without_network(self):
        payload = b"\x00\x01\x00\x00pinned-font-bytes"
        digest = hashlib.sha256(payload).hexdigest()
        with tempfile.TemporaryDirectory() as tmp:
            font_path = Path(tmp) / "Fonts/RpgCjk.ttf"
            font_path.parent.mkdir(parents=True, exist_ok=True)
            font_path.write_bytes(payload)
            with mock.patch.object(font_mod, "EXPECTED_SIZE", len(payload)), \
                 mock.patch.object(font_mod, "EXPECTED_SHA256", digest), \
                 mock.patch.object(font_mod, "read_committed_font") as read_mock:
                font_mod.main(font_path)
                read_mock.assert_not_called()

    def test_existing_mismatched_font_is_rejected(self):
        with tempfile.TemporaryDirectory() as tmp:
            font_path = Path(tmp) / "Fonts/RpgCjk.ttf"
            font_path.parent.mkdir(parents=True, exist_ok=True)
            font_path.write_bytes(b"corrupt")
            with mock.patch.object(font_mod, "read_committed_font", return_value=b"\x00\x01\x00\x00valid"):
                with self.assertRaisesRegex(ValueError, "not the pinned OFL blob"):
                    font_mod.main(font_path)

    def test_symlink_font_path_is_rejected(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            outside = root / "outside.ttf"
            outside.write_bytes(b"fake")
            font_path = root / "Fonts/RpgCjk.ttf"
            font_path.parent.mkdir(parents=True, exist_ok=True)
            font_path.symlink_to(outside)
            with self.assertRaisesRegex(RuntimeError, "must not be a symlink"):
                font_mod.main(font_path)

    def test_corrupt_restore_never_reaches_the_asset_directory(self):
        with tempfile.TemporaryDirectory() as tmp:
            font_path = Path(tmp) / "Fonts/RpgCjk.ttf"
            with mock.patch.object(font_mod, "read_committed_font", return_value=b"corrupt"):
                with self.assertRaisesRegex(ValueError, "not the pinned OFL blob"):
                    font_mod.main(font_path)
            self.assertFalse(font_path.exists())

    def test_stages_committed_font_atomically_when_missing(self):
        payload = b"\x00\x01\x00\x00fresh-pinned-font"
        with tempfile.TemporaryDirectory() as tmp:
            resource_root = Path(tmp) / "EchoWell"
            resource_root.mkdir(parents=True, exist_ok=True)
            font_path = resource_root / "Fonts/EchoWellChinese.ttf"
            with mock.patch.object(font_mod, "EXPECTED_SIZE", len(payload)), \
                 mock.patch.object(font_mod, "EXPECTED_SHA256", hashlib.sha256(payload).hexdigest()), \
                 mock.patch.object(font_mod, "read_committed_font", return_value=payload):
                font_mod.main(font_path)
            self.assertEqual(font_path.read_bytes(), payload)
            # No leftover staging temp files remain in Fonts/
            self.assertEqual([p.name for p in font_path.parent.iterdir()], ["EchoWellChinese.ttf"])


if __name__ == "__main__":
    unittest.main()
