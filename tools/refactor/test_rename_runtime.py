"""Unit tests for the rename mechanism (run: python3 -m unittest discover -s tools/refactor).

rename_runtime.py requires Python 3.12+. On older Pythons the mechanism tests are
skipped (reason printed) and VersionGateTests checks that the script refuses to run."""
import json
import os
import subprocess
import sys
import tempfile
import unittest
from unittest import mock

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rename_runtime as rr  # noqa: E402

MANIFEST = {
    "semantics": {"scope": ["Assets/Game/**", "tools/**"], "exclude": ["**/*.png"]},
    "moves": {
        "cs_rules": [
            {"regex": r"^(AssemblyInfo\.cs|Rpg\.Soundwell\.asmdef)$", "to_dir": "Assets/Game/Runtime"},
            {"regex": r"^M(\d\d)\w*\.cs$", "to_dir": "Assets/Game/Runtime/Story/M{1}"},
            {"regex": r"^Soundwell\w*\.cs$", "to_dir": "Assets/Game/Runtime/UI"},
        ],
        "folder_meta": {"Assets/Game/Soundwell.meta": "Assets/Game/Runtime.meta"},
        "explicit": [],
        "remove_empty_dirs": ["Assets/Game/Soundwell"],
    },
    "strings": [{"from": "rpg.soundwell.ui.language.v1", "to": "rpg.settings.language.v1"},
                {"kind": "prefix", "from": "soundwell_", "to": "echo_well_"},
                {"kind": "prefix", "from": "soundwell.", "to": "echo-well."}],
    "identifiers": {"exact": [{"from": "Rpg.Soundwell", "to": "Rpg.Runtime"}],
                    "generic_prefix": {"G": ["UiTheme"]}, "types_expanded": {}},
    "supplements": {"checks": {"external_assemblies": [], "collect_script": None},
                    "split_types": [],
                    "identifiers": {"scoped": [{"from": "soundwell", "to": "trial_suite", "code_only": True,
                                                "paths": ["tools/collect.py"]}]}},
}

CS_META = rr.SCRIPT_META


def read_bytes(path):
    with open(path, "rb") as handle:
        return handle.read()


class VersionGateTests(unittest.TestCase):
    def test_refuses_python_older_than_3_12(self):
        with mock.patch.object(rr.sys, "version_info", (3, 11, 9, "final", 0)):
            self.assertEqual(rr.main(["--check", "--root", tempfile.gettempdir()]), 2)


@unittest.skipUnless(sys.version_info >= rr.MIN_PYTHON, "rename_runtime.py requires Python 3.12+")
class MechanismTests(unittest.TestCase):
    def setUp(self):
        self.manifest = rr.Manifest(json.loads(json.dumps(MANIFEST)), "inline")
        self.ids = rr.IdentifierMap(self.manifest)

    def test_always_protect_keeps_span_without_old_name(self):
        data = json.loads(json.dumps(MANIFEST))
        data["supplements"]["protect"] = [
            {"regex": r'const string frozen = "[^"]*";', "paths": ["Assets/Game/A.cs"], "always": True},
            {"regex": r'const string loose = "[^"]*";', "paths": ["Assets/Game/A.cs"]}]
        manifest = rr.Manifest(data, "inline")
        text = 'const string frozen = "rpg.return.x"; const string loose = "rpg.return.y";'
        hidden, saved = manifest.hide_protected("Assets/Game/A.cs", text)
        self.assertEqual(saved, ['const string frozen = "rpg.return.x";'])
        self.assertIn('const string loose = "rpg.return.y";', hidden)
        self.assertEqual(manifest.restore_protected(hidden, saved), text)
        self.assertEqual(manifest.hide_protected("Assets/Game/B.cs", text)[1], [])

    def test_token_mapping(self):
        self.assertEqual(self.ids.map_token("SoundwellUiTheme"), "RpgUiTheme")
        self.assertEqual(self.ids.map_token("SoundwellView"), "EchoWellView")
        self.assertEqual(self.ids.map_token("SOUNDWELL_TESTS"), "ECHO_WELL_TESTS")
        self.assertEqual(self.ids.map_token("soundwellTracker"), "echoWellTracker")
        self.assertEqual(self.ids.map_token("in_soundwell_verify"), "in_echo_well_verify")
        self.assertEqual(self.ids.map_token("soundwell", "", "-"), "echo-well")

    def test_string_rules_skip_csharp_code(self):
        transformer = rr.Transformer(self.manifest, None)
        text = 'class C { int F(M soundwell) => soundwell.X; string s = "soundwell.a"; } // soundwell.b\n'
        out = transformer.transform("Assets/Game/Soundwell/C.cs", text)
        self.assertEqual(out, 'class C { int F(M echoWell) => echoWell.X; string s = "echo-well.a"; } // echo-well.b\n')

    def test_scoped_identifier_is_code_only(self):
        transformer = rr.Transformer(self.manifest, None)
        text = 'soundwell = True  # soundwell\nname = f"{soundwell}-soundwell-x.json" if soundwell else "soundwell"\n'
        self.assertEqual(transformer.transform("tools/collect.py", text),
                         'trial_suite = True  # echoWell\nname = f"{trial_suite}-echo-well-x.json" if trial_suite else "echoWell"\n')
        self.assertEqual(transformer.transform("tools/other.py", "soundwell = 1\n"), "echoWell = 1\n")

    def test_extract_type_keeps_neighbours(self):
        text = ("using UnityEngine;\n\nnamespace Rpg.Runtime\n{\n    public class A : MonoBehaviour\n    {\n"
                "        string s = \"} {\";\n    }\n\n    internal sealed class B : MonoBehaviour\n    {\n"
                "        void M() { }\n    }\n}\n")
        remaining, block, usings, namespace = rr.extract_type(text, "B")
        self.assertTrue(remaining.endswith('"} {";\n    }\n}\n'))
        self.assertIn("class A", remaining)
        self.assertTrue(block.lstrip().startswith("internal sealed class B"))
        self.assertEqual(usings, "using UnityEngine;\n")
        self.assertEqual(namespace, "Rpg.Runtime")

    def test_parse_types_ignores_constraints_and_strings(self):
        text = "namespace N {\n class C<T> where T : class { string s = \"class X {\"; }\n class D : C<int> { class E {} }\n}\n"
        names = {(d["name"], d["top"]) for d in rr.parse_types(text)}
        self.assertEqual(names, {("C", True), ("D", True), ("E", False)})

    def test_apply_check_reverse_round_trip(self):
        with tempfile.TemporaryDirectory() as root:
            def write(path, text):
                full = os.path.join(root, path)
                os.makedirs(os.path.dirname(full), exist_ok=True)
                with open(full, "w", encoding="utf-8", newline="") as handle:
                    handle.write(text)
            write("Assets/Game.meta", rr.FOLDER_META.format(guid="1" * 32))
            write("Assets/Game/Soundwell.meta", rr.FOLDER_META.format(guid="2" * 32))
            write("Assets/Game/Soundwell/Rpg.Soundwell.asmdef", '{\r\n  "name": "Rpg.Soundwell"\r\n}\r\n')
            write("Assets/Game/Soundwell/Rpg.Soundwell.asmdef.meta", CS_META.format(guid="3" * 32))
            write("Assets/Game/Soundwell/SoundwellUiTheme.cs",
                  "﻿namespace Rpg.Soundwell\r\n{\r\n    public class SoundwellUiTheme : UnityEngine.MonoBehaviour"
                  " { const string K = \"rpg.soundwell.ui.language.v1\"; }\r\n}\r\n")
            write("Assets/Game/Soundwell/SoundwellUiTheme.cs.meta", CS_META.format(guid="4" * 32))
            write("Assets/Game/Soundwell/M01Square.cs", "namespace Rpg.Soundwell { class M01Square { string s = \"soundwell_bell\"; } }\n")
            write("Assets/Game/Soundwell/M01Square.cs.meta", CS_META.format(guid="5" * 32))
            # Regression: a string prefix rule must not touch C# code (local `soundwell`, `soundwell.X`).
            write("Assets/Game/Soundwell/M02Gate.cs",
                  "namespace Rpg.Soundwell\n{\n    class M02Gate\n    {\n        int F(Map soundwell)\n        {\n"
                  "            var id = \"soundwell.north\"; // soundwell.north region\n"
                  "            return soundwell.Width + soundwell.Height + id.Length;\n        }\n    }\n}\n")
            write("Assets/Game/Soundwell/M02Gate.cs.meta", CS_META.format(guid="6" * 32))
            write("tools/refactor/rename_manifest.json", json.dumps(MANIFEST))
            subprocess.run(["git", "init", "-q"], cwd=root, check=True)
            subprocess.run(["git", "add", "-A"], cwd=root, check=True)
            subprocess.run(["git", "-c", "user.name=t", "-c", "user.email=t@invalid", "commit", "-qm", "base"],
                           cwd=root, check=True)
            self.assertEqual(rr.main(["--apply", "--root", root]), 0)
            theme = read_bytes(os.path.join(root, "Assets/Game/Runtime/UI/RpgUiTheme.cs"))
            self.assertTrue(theme.startswith(b"\xef\xbb\xbf"))
            self.assertIn(b"namespace Rpg.Runtime\r\n", theme)
            self.assertIn(b"rpg.settings.language.v1", theme)
            self.assertTrue(os.path.exists(os.path.join(root, "Assets/Game/Runtime/Story/M01.meta")))
            self.assertIn(b"echo_well_bell", read_bytes(os.path.join(root, "Assets/Game/Runtime/Story/M01/M01Square.cs")))
            gate = read_bytes(os.path.join(root, "Assets/Game/Runtime/Story/M02/M02Gate.cs")).decode("utf-8")
            self.assertIn("int F(Map echoWell)", gate)
            self.assertIn("return echoWell.Width + echoWell.Height + id.Length;", gate)
            self.assertIn('var id = "echo-well.north"; // echo-well.north region', gate)
            self.assertEqual(rr.main(["--check", "--root", root]), 0)
            self.assertEqual(rr.main(["--apply", "--root", root]), 0)
            self.assertEqual(rr.main(["--check", "--root", root, "--baseline", "HEAD"]), 0)
            # Check 13 catches a code edit the rules did not make.
            gate_path = os.path.join(root, "Assets/Game/Runtime/Story/M02/M02Gate.cs")
            gate_bytes = read_bytes(gate_path)
            with open(gate_path, "wb") as handle:
                handle.write(gate_bytes.replace(b"echoWell.Height", b"echoWell.Depth - 1"))
            self.assertEqual(rr.main(["--check", "--root", root, "--baseline", "HEAD"]), 1)
            with open(gate_path, "wb") as handle:
                handle.write(gate_bytes)
            edited = os.path.join(root, "Assets/Game/Runtime/Story/M01/M01Square.cs")
            original = read_bytes(edited)
            with open(edited, "ab") as handle:
                handle.write(b"// edited after the rename\n")
            self.assertEqual(rr.main(["--reverse", "--root", root, "--baseline", "HEAD"]), 1)
            self.assertTrue(os.path.exists(edited))   # refused: nothing moved back
            with open(edited, "wb") as handle:
                handle.write(original)
            self.assertEqual(rr.main(["--reverse", "--root", root, "--baseline", "HEAD"]), 0)
            status = subprocess.run(["git", "status", "--porcelain"], cwd=root, check=True,
                                    stdout=subprocess.PIPE).stdout.decode()
            self.assertEqual(status, "")


if __name__ == "__main__":
    unittest.main()
