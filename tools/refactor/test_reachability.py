"""Tests for tools/refactor/reachability.py.

Run: python3 -m unittest discover -s tools -p 'test_*.py'
  or python3 -m unittest discover -s tools/refactor -p 'test_reachability.py'
"""
import io
import os
import sys
import tempfile
import unittest
from contextlib import redirect_stdout
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import reachability as rc  # noqa: E402

ALLOWLIST = Path(rc.ROOT) / "tools/refactor/unreachable_allowlist.txt"


def nodes_of(sources):
    """Parse {path: text} into type nodes."""
    nodes = {}
    for path, text in sources.items():
        rc.parse_source(path, text, nodes)
    return nodes


def reached(sources, roots):
    return set(rc.walk(rc.build_edges(nodes_of(sources)), roots))


class LexerTests(unittest.TestCase):
    def test_comments_are_blanked_and_line_breaks_kept(self):
        src = "class A { // B here\n/* C\nD */ E e; }"
        code, lits = rc.strip_csharp(src)
        self.assertEqual(len(code), len(src))
        self.assertEqual(code.count("\n"), 2)
        for word in ("B", "C", "D"):
            self.assertNotIn(word, code.split())
        self.assertIn("E", code)
        self.assertEqual(lits.strip(), "")

    def test_string_contents_go_to_literals_not_code(self):
        code, lits = rc.strip_csharp('var x = "Alpha \\" // not a comment"; var y = @"Be""ta"; Gamma g;')
        self.assertNotIn("Alpha", code)
        self.assertIn("Gamma", code)
        self.assertIn("Alpha", lits)
        self.assertIn("not a comment", lits)
        self.assertIn('Be""ta', lits)

    def test_interpolation_holes_stay_code(self):
        code, lits = rc.strip_csharp('var s = $"text {Helper.Name(\'}\')} more {{Literal}} {x:N2}";')
        self.assertIn("Helper", code)
        self.assertNotIn("text", code)
        self.assertNotIn("Literal", code)
        self.assertIn("Literal", lits)
        self.assertEqual(code.count("{"), code.count("}"))

    def test_nested_interpolated_string(self):
        code, lits = rc.strip_csharp('var s = $"a {Outer($"b {Inner} c")} d"; Tail t;')
        self.assertIn("Outer", code)
        self.assertIn("Inner", code)
        self.assertIn("Tail", code)
        self.assertNotIn(" a ", code)

    def test_char_literals_do_not_open_strings(self):
        code, _ = rc.strip_csharp("char q = '\"'; char b = '{'; Next n;")
        self.assertIn("Next", code)
        self.assertNotIn("{", code)


class DeclarationTests(unittest.TestCase):
    def test_top_level_types_only(self):
        src = """
        using X;
        namespace Rpg.Runtime {
            [Serializable] public struct Frame { public int A; }
            public sealed class Host : MonoBehaviour where T : class {
                private enum Nested { One }
                private sealed class Inner { }
            }
            public enum Kind : byte { A, B }
            public record Point(int X, int Y);
            public interface IThing { }
        }
        """
        code, _ = rc.strip_csharp(src)
        self.assertEqual(rc.top_level_types(code), ["Frame", "Host", "Kind", "Point", "IThing"])

    def test_file_scoped_namespace(self):
        code, _ = rc.strip_csharp("namespace Rpg.Runtime;\npublic static class Tools { }\n")
        self.assertEqual(rc.top_level_types(code), ["Tools"])

    def test_comment_and_string_mentions_are_not_declarations(self):
        code, _ = rc.strip_csharp('// class Ghost {}\nvar s = "class Phantom { }"; class Real { }')
        self.assertEqual(rc.top_level_types(code), ["Real"])


class GraphTests(unittest.TestCase):
    def test_root_reaches_a_chain_and_skips_an_orphan(self):
        sources = {
            "Root.cs": "class Root { Middle m; }",
            "Middle.cs": "class Middle { Leaf Make() => new Leaf(); }",
            "Leaf.cs": "class Leaf { }",
            "Orphan.cs": "class Orphan { Leaf l; Root r; }",
        }
        self.assertEqual(reached(sources, {"Root"}), {"Root", "Middle", "Leaf"})

    def test_comment_mentions_are_not_references(self):
        sources = {
            "Root.cs": "class Root { /* Commented */ // Commented\n }",
            "Commented.cs": "class Commented { }",
        }
        self.assertEqual(reached(sources, {"Root"}), {"Root"})

    def test_string_mentions_are_references(self):
        sources = {
            "Root.cs": 'class Root { void A() { Type.GetType("Rpg.Runtime.ByName"); } }',
            "ByName.cs": "class ByName { }",
        }
        self.assertEqual(reached(sources, {"Root"}), {"Root", "ByName"})

    def test_partial_class_is_one_node_across_files(self):
        sources = {
            "Root.cs": "class Root { Split s; }",
            "Split.A.cs": "public partial class Split { }",
            "Split.B.cs": "public partial class Split { Helper h; }",
            "Helper.cs": "class Helper { }",
        }
        nodes = nodes_of(sources)
        self.assertEqual(nodes["Split"].files, {"Split.A.cs", "Split.B.cs"})
        self.assertEqual(reached(sources, {"Root"}), {"Root", "Split", "Helper"})

    def test_extension_method_call_reaches_its_static_class(self):
        sources = {
            "Root.cs": "class Root { void A(Thing t) { t.Polish(); } }",
            "Ext.cs": "static class ThingExtensions { public static void Polish(this Thing t) { } }",
            "Thing.cs": "class Thing { }",
        }
        self.assertIn("ThingExtensions", reached(sources, {"Root"}))

    def test_orphan_type_in_a_live_file_stays_unreachable(self):
        sources = {
            "Root.cs": "class Root { Frame f; }",
            "Controller.cs": "struct Frame { }\nclass Controller : MonoBehaviour { }",
        }
        self.assertEqual(reached(sources, {"Root"}), {"Root", "Frame"})

    def test_subsystem_registration_reset_is_not_a_root(self):
        reset = ("class Fx { [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]"
                 " static void Reset() { s = null; } }")
        install = ("class Hook { [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]"
                   " static void Init() { SceneManager.sceneLoaded += On; } }")
        after = ("class Boot { [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]"
                 " static void Init() { } }")
        nodes = nodes_of({"Fx.cs": reset, "Hook.cs": install, "Boot.cs": after})
        self.assertFalse(nodes["Fx"].runtime_root)
        self.assertTrue(nodes["Hook"].runtime_root)
        self.assertTrue(nodes["Boot"].runtime_root)


class FixtureRepoTests(unittest.TestCase):
    """End to end on a tiny project tree: scene GUID roots, sandbox exclusion, ratchet."""

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.root = Path(self.tmp.name)
        self.write("ProjectSettings/EditorBuildSettings.asset",
                   "EditorBuildSettings:\n  m_Scenes:\n"
                   "  - enabled: 1\n    path: Assets/Game/Scenes/Main.unity\n    guid: 0\n"
                   "  - enabled: 0\n    path: Assets/Game/Scenes/Off.unity\n    guid: 0\n"
                   "  - enabled: 1\n    path: Assets/Game/Scenes/Sandbox/Trial.unity\n    guid: 0\n")
        self.script("Title/Entry.cs", "a" * 32, "class Entry : MonoBehaviour { Chapter c; }")
        self.script("Story/Chapter.cs", "b" * 32, "class Chapter { }")
        self.script("Story/Later.cs", "c" * 32, "class Later : MonoBehaviour { }")
        self.script("Sandbox/TrialDriver.cs", "d" * 32, "class TrialDriver : MonoBehaviour { Shared s; }")
        self.script("Core/Shared.cs", "e" * 32, "class Shared { }")
        self.script("Core/Named.cs", "f" * 32, "class Named { }")
        scene = "  m_Script: {{fileID: 11500000, guid: {}, type: 3}}\n"
        self.write("Assets/Game/Scenes/Main.unity", scene.format("a" * 32))
        self.write("Assets/Game/Scenes/Off.unity", scene.format("c" * 32))
        self.write("Assets/Game/Scenes/Sandbox/Trial.unity", scene.format("d" * 32))
        # ORK/Makinom data stores strings hex-encoded in byteData.
        self.write("Assets/Data/Schematic.asset", "  byteData: " + b"\x04Named".hex() + "\n")

    def tearDown(self):
        self.tmp.cleanup()

    def write(self, rel_path, text):
        path = self.root / rel_path
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding="utf-8")

    def script(self, rel_path, guid, text):
        self.write(f"{rc.RUNTIME}/{rel_path}", text)
        self.write(f"{rc.RUNTIME}/{rel_path}.meta", f"fileFormatVersion: 2\nguid: {guid}\n")

    def test_roots_and_unreachable_files(self):
        analysis = rc.analyze(self.root)
        self.assertEqual(analysis.scenes, ["Assets/Game/Scenes/Main.unity"])
        self.assertIn("Entry", analysis.roots)
        self.assertIn("Named", analysis.roots)  # decoded byteData mention
        self.assertNotIn("TrialDriver", analysis.roots)
        # Shared is only used by the sandbox; Later is only in a disabled scene;
        # sandbox files themselves are never reported.
        self.assertEqual(analysis.unreachable, [f"{rc.RUNTIME}/Core/Shared.cs", f"{rc.RUNTIME}/Story/Later.cs"])

    def test_check_is_a_ratchet(self):
        analysis = rc.analyze(self.root)
        later, shared = f"{rc.RUNTIME}/Story/Later.cs", f"{rc.RUNTIME}/Core/Shared.cs"
        self.assertEqual(rc.check(analysis, sorted([shared, later]), self.root), [])
        missing = rc.check(analysis, [shared], self.root)
        self.assertEqual(len(missing), 1)
        self.assertIn("new unreachable runtime file", missing[0])
        stale = rc.check(analysis, sorted([shared, later, f"{rc.RUNTIME}/Story/Chapter.cs"]), self.root)
        self.assertTrue(any("now reachable" in p for p in stale), stale)
        gone = rc.check(analysis, sorted([shared, later, f"{rc.RUNTIME}/Gone.cs"]), self.root)
        self.assertTrue(any("no longer exists" in p for p in gone), gone)
        self.assertTrue(rc.check(analysis, [later, shared], self.root))  # unsorted

    def test_main_check_exit_codes(self):
        allow = self.root / "allow.txt"
        allow.write_text(f"# header\n{rc.RUNTIME}/Core/Shared.cs\n", encoding="utf-8")
        with redirect_stdout(io.StringIO()):
            self.assertEqual(rc.main(["--root", str(self.root), "--check", str(allow)]), 1)
        allow.write_text(f"{rc.RUNTIME}/Core/Shared.cs\n{rc.RUNTIME}/Story/Later.cs\n", encoding="utf-8")
        with redirect_stdout(io.StringIO()):
            self.assertEqual(rc.main(["--root", str(self.root), "--check", str(allow)]), 0)


class RepositoryTests(unittest.TestCase):
    """The real tree: the allowlist is current and the known entry chain is live."""

    @classmethod
    def setUpClass(cls):
        cls.analysis = rc.analyze(rc.ROOT)

    def test_tree_passes_the_allowlist_check(self):
        problems = rc.check(self.analysis, rc.read_allowlist(ALLOWLIST))
        self.assertEqual(problems, [], "\n" + "\n".join(problems) + "\nSee production/KNOWN_ISSUES.md "
                         "RUNTIME-REACH-001: wire new runtime code into the player flow; remove stale lines.")

    def test_bootstrap_is_the_only_scene_root(self):
        self.assertEqual(self.analysis.scenes, ["Assets/Game/Scenes/Bootstrap.unity"])

    def test_player_entry_chain_is_reachable(self):
        for name in ("RpgTitleEntrance", "WhitewaterPrelude", "ReturnOpeningContinuation",
                     "M00MemorialSquare", "M07ExtractionNightHost", "ReturnCampaignEntryHost",
                     "RpgMapPlayModeController", "RpgCampaignRoute", "RpgCampaignMapHud",
                     "M16EpilogueHost", "OrkPartyBridge", "PartyMovement2D"):
            with self.subTest(name=name):
                self.assertTrue(self.analysis.chain(name), f"{name} should be reachable from a player root")
        self.assertIn("RpgTitleEntrance", self.analysis.roots)

    def test_known_orphans_are_reported(self):
        # Guards against the analysis silently becoming too lenient.
        for name in ("RpgMapIntegrityValidator", "M04VoyageBatchPlan"):
            with self.subTest(name=name):
                self.assertEqual(self.analysis.chain(name), [])


if __name__ == "__main__":
    unittest.main()
