"""Regression tests for tools/repo_rules/check.py: each rule fails on a seeded violation."""
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import check  # noqa: E402

GUID_A = "a" * 32
GUID_B = "b" * 32


def meta(guid):
    return f"fileFormatVersion: 2\nguid: {guid}\n"


class Repo(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.root = Path(self.tmp.name)
        self.git("init", "-q")
        self.git("config", "user.email", "t@example.invalid")
        self.git("config", "user.name", "t")
        self.old_root = check.ROOT
        check.ROOT = self.root

    def tearDown(self):
        check.ROOT = self.old_root
        self.tmp.cleanup()

    def git(self, *args):
        return subprocess.run(["git", *args], cwd=self.root, check=True,
                              capture_output=True, text=True).stdout

    def write(self, rel, text):
        p = self.root / rel
        p.parent.mkdir(parents=True, exist_ok=True)
        p.write_text(text, encoding="utf-8")
        self.git("add", "-f", rel)

    def asset(self, rel, text="x", guid=GUID_A, folder_guids=True):
        self.write(rel, text)
        self.write(rel + ".meta", meta(guid))
        if folder_guids:
            d = os.path.dirname(rel)
            n = 0
            while d and d != "Assets":
                n += 1
                if not (self.root / (d + ".meta")).exists():
                    self.write(d + ".meta", meta(f"{n:032x}"))
                d = os.path.dirname(d)


class MetaAndGuid(Repo):
    def test_clean_asset_passes(self):
        self.asset("Assets/Game/A.cs")
        self.assertEqual(check.check_meta(), [])
        self.assertEqual(check.check_guid_unique(), [])

    def test_missing_meta(self):
        self.write("Assets/Game.meta", meta("1" * 32))
        self.write("Assets/Game/A.cs", "x")
        self.assertTrue(any("missing Assets/Game/A.cs.meta" in v for v in check.check_meta()))

    def test_missing_folder_meta_and_orphan(self):
        self.write("Assets/Game/A.cs", "x")
        self.write("Assets/Game/A.cs.meta", meta(GUID_A))
        self.write("Assets/Game/Gone.png.meta", meta(GUID_B))
        found = check.check_meta()
        self.assertTrue(any("folder meta Assets/Game.meta" in v for v in found))
        self.assertTrue(any("orphan Assets/Game/Gone.png.meta" in v for v in found))

    def test_duplicate_guid(self):
        self.asset("Assets/Game/A.cs", guid=GUID_A)
        self.asset("Assets/Game/B.cs", guid=GUID_A)
        self.assertTrue(any("duplicates" in v for v in check.check_guid_unique()))

    def test_guid_change_against_base(self):
        self.asset("Assets/Game/A.cs", guid=GUID_A)
        self.git("commit", "-qm", "base")
        self.write("Assets/Game/A.cs.meta", meta(GUID_B))
        self.assertTrue(any("changed GUID" in v for v in check.check_guid_stable("HEAD")))

    def test_rename_keeping_guid_passes(self):
        self.asset("Assets/Game/A.cs", text="content " * 20, guid=GUID_A)
        self.git("commit", "-qm", "base")
        self.git("mv", "Assets/Game/A.cs", "Assets/Game/B.cs")
        self.git("mv", "Assets/Game/A.cs.meta", "Assets/Game/B.cs.meta")
        self.assertEqual(check.check_guid_stable("HEAD"), [])


class Architecture(Repo):
    def test_ui_toolkit_rejected(self):
        self.asset("Assets/Game/Runtime/UI/Menu.cs", "using UnityEngine.UIElements;\nclass M {}")
        self.asset("Assets/Game/Runtime/UI/Menu.uxml", "<ui/>", guid=GUID_B)
        self.assertEqual(len(check.check_ugui_only()), 2)

    def test_ui_toolkit_in_comment_ignored(self):
        self.asset("Assets/Game/Runtime/UI/Menu.cs", "// not UnityEngine.UIElements\nclass M {}")
        self.assertEqual(check.check_ugui_only(), [])

    def test_legacy_input_rejected(self):
        self.asset("Assets/Game/Runtime/World/Walk.cs", "if (Input.GetKeyDown(KeyCode.Space)) {}")
        self.assertEqual(len(check.check_input_owner()), 1)

    def test_input_system_allowed(self):
        self.asset("Assets/Game/Runtime/World/Walk.cs", "var v = RpgInputAdapter.Move; actions.Input.Enable();")
        self.assertEqual(check.check_input_owner(), [])

    def test_playerprefs_outside_allowlist(self):
        self.asset("Assets/Game/Runtime/Story/Quest.cs", 'PlayerPrefs.SetInt("rpg.story.q.v1", 1);')
        self.assertEqual(len(check.check_playerprefs()), 1)

    def test_playerprefs_allowlisted(self):
        self.asset("Assets/Game/Runtime/Core/Audio/RpgAudioBus.cs", "PlayerPrefs.Save();")
        self.assertEqual(check.check_playerprefs(), [])

    def test_runtime_file_writes_rejected(self):
        self.asset("Assets/Game/Runtime/Story/Save.cs", 'System.IO.File.WriteAllText(path, data);')
        self.asset("Assets/Game/Runtime/Story/Stream.cs", "using var s = new FileStream(p, FileMode.Create);",
                   guid=GUID_B)
        self.assertEqual(len(check.check_file_writes()), 2)

    def test_runtime_file_reads_and_comments_allowed(self):
        self.asset("Assets/Game/Runtime/Story/Read.cs",
                   "// File.WriteAllText is ORK's job\nvar t = File.ReadAllText(p); bool e = File.Exists(p);")
        self.asset("Assets/Game/Tests/Editor/Backup.cs", "File.WriteAllText(p, x);", guid=GUID_B)
        self.assertEqual(check.check_file_writes(), [])

    def test_runtime_file_move_copy_delete_replace_rejected(self):
        self.asset("Assets/Game/Runtime/Story/Move.cs", "System.IO.File.Move(a, b);")
        self.asset("Assets/Game/Runtime/Story/Copy.cs", "File.Copy(a, b, true);", guid=GUID_B)
        self.asset("Assets/Game/Runtime/Story/Delete.cs", "File.Delete(a);",
                   guid="cccccccccccccccccccccccccccccccc")
        self.asset("Assets/Game/Runtime/Story/Replace.cs", "File.Replace(a, b, c);",
                   guid="dddddddddddddddddddddddddddddddd")
        self.assertEqual(len(check.check_file_writes()), 4)

    def test_runtime_directory_and_metadata_tampering_rejected(self):
        hits = {
            "DirDelete": "System.IO.Directory.Delete(dir, true);",
            "DirMove": "Directory.Move(a, b);",
            "Attrs": "File.SetAttributes(p, FileAttributes.Hidden);",
            "Stamp": "File.SetLastWriteTimeUtc(p, t);",
            "Encrypt": "File.Encrypt(p);",
            "Info": "new FileInfo(p).Delete();",
            "DirInfo": "new DirectoryInfo(d).MoveTo(e);",
            "FileUtil": "UnityEditor.FileUtil.DeleteFileOrDirectory(p);",
        }
        for i, (name, body) in enumerate(hits.items()):
            self.asset(f"Assets/Game/Runtime/Story/{name}.cs", body, guid=f"{i + 1:x}" * 32)
        self.assertEqual(len(check.check_file_writes()), len(hits))

    def test_destructive_lookalikes_comments_and_tests_allowed(self):
        self.asset("Assets/Game/Runtime/Story/Look.cs",
                   "// Directory.Delete(d) and new FileInfo(p) are ORK's call\n"
                   "bool e = Directory.Exists(d); Profile.Delete(id); MyDirectory.Move(a);\n"
                   "x = Mathf.MoveTowards(x, 1f, d); arr.CopyTo(other, 0); var f = File.ReadAllBytes(p);")
        self.asset("Assets/Game/Tests/Editor/Cleanup.cs",
                   "Directory.Delete(tmp, true); new FileInfo(p).Delete(); File.SetAttributes(p, a);", guid=GUID_B)
        self.assertEqual(check.check_file_writes(), [])

    def test_save_key_namespace(self):
        self.asset("Assets/Game/Runtime/A.cs", 'const string K = "rpg.misc.thing.v1"; const string J = "rpg.story";')
        self.assertEqual(len(check.check_save_keys()), 2)
        self.asset("Assets/Game/Runtime/B.cs", 'const string K = "rpg.world.thing.v1";', guid=GUID_B)
        self.assertEqual(len(check.check_save_keys()), 2)

    def test_banned_font(self):
        self.asset("Assets/Game/Resources/Fonts/ZCOOLQingKeHuangYou.ttf", "bin")
        self.assertEqual(len(check.check_fonts()), 1)

    def test_camera_built_only_by_rig(self):
        self.asset("Assets/Game/Runtime/World/Camera/RpgCameraRig.cs", "go.AddComponent<CinemachineCamera>();")
        self.asset("Assets/Game/Runtime/Story/Host.cs",
                   "go.AddComponent<Unity.Cinemachine.CinemachineBrain>(); go.AddComponent(typeof(PixelPerfectCamera));"
                   " var c = FindObjectsByType<CinemachineCamera>();", guid=GUID_B)
        self.assertEqual(check.check_camera_owner(),
                         ["camera: Assets/Game/Runtime/Story/Host.cs adds a Cinemachine/PixelPerfect component; "
                          "only Assets/Game/Runtime/World/Camera/RpgCameraRig.cs builds cameras"])

    def test_no_textmeshpro_in_runtime(self):
        self.asset("Assets/Game/Runtime/UI/Label.cs", "using TMPro; // TMPro\nclass L { TMP_Text t; }")
        self.asset("Assets/Game/Tests/Editor/T.cs", "Type.GetType(\"TMPro.TMP_Text\");", guid=GUID_B)
        self.assertEqual(check.check_no_tmp(), ["ugui: TextMeshPro used in Assets/Game/Runtime/UI/Label.cs"])

    def test_no_schedule_triggers(self):
        self.write(".github/workflows/a.yml", "on:\n  push:\n  workflow_dispatch:\n")
        self.write(".github/workflows/b.yml", "on:\n  schedule:\n    - cron: '0 * * * *'\n")
        self.assertEqual(check.check_no_schedules(), ["ci: .github/workflows/b.yml has a schedule trigger"])

    def test_version_pin_mismatch(self):
        self.write("ProjectSettings/ProjectVersion.txt", "m_EditorVersion: 6000.6.8f1\n")
        self.write(".github/workflows/ci.yml", "engine: 6000.6.8f1\nold: 6000.5.1f1\n")
        self.write("tools/test_x.py", "v = '6000.1.0f1'")
        found = check.check_version_pins()
        self.assertEqual(found, ["version: .github/workflows/ci.yml pins Unity 6000.5.1f1, ProjectVersion.txt is 6000.6.8f1"])


class RedLines(Repo):
    def test_isfinite_and_testcase(self):
        self.asset("Assets/Game/Runtime/A.cs", "bool ok = float.IsFinite(x); // Mathf.IsFinite fine in comment")
        self.asset("Assets/Game/Tests/Editor/T.cs", "[TestCase(1)] public void T(int a) {}", guid=GUID_B)
        self.assertEqual(len(check.check_code_red_lines()), 2)

    def test_unity_object_null_coalescing_throw(self):
        self.asset("Assets/Game/Runtime/Bad.cs", "class B { Transform p; B(Transform parent) { p = parent ?? throw new System.ArgumentNullException(); } }")
        self.asset("Assets/Game/Runtime/Good.cs", "class G { Transform p; G(Transform parent) { if (parent == null) throw new System.ArgumentNullException(); p = parent; } }", guid=GUID_B)
        self.assertEqual(
            check.check_code_red_lines(),
            ["code: Assets/Game/Runtime/Bad.cs uses `parent ?? throw` on a Unity Object; use `if (parent == null) throw`"],
        )

    def test_meta_newline(self):
        self.write("Assets/Game/A.cs.meta", "fileFormatVersion: 2\nguid: " + GUID_A)
        self.assertEqual(len(check.check_meta_newline()), 1)

    def test_pixel_art_import(self):
        good = ("TextureImporter:\n  mipmaps:\n    enableMipMap: 0\n  filterMode: 0\n  spritePixelsToUnits: 16\n"
                "  platformSettings:\n  - textureCompression: 0\n  - textureCompression: 0\n")
        self.write("Assets/Game/Art/a.png.meta", good)
        self.write("Assets/Game/Art/b.png.meta", good.replace("spritePixelsToUnits: 16", "spritePixelsToUnits: 100")
                   .replace("- textureCompression: 0\n  - textureCompression: 0", "- textureCompression: 0\n  - textureCompression: 1"))
        self.write("Assets/Game/UI/hud.png.meta", good.replace("spritePixelsToUnits: 16", "spritePixelsToUnits: 100"))
        self.assertEqual(check.check_pixel_art(),
                         ["pixel: Assets/Game/Art/b.png.meta spritePixelsToUnits 100, want 16",
                          "pixel: Assets/Game/Art/b.png.meta textureCompression 0/1, want 0"])

    def test_deferred_packages(self):
        self.write("Packages/manifest.json", '{"dependencies": {"com.unity.addressables": "2.0.0", "com.unity.ugui": "2.0.0"}}')
        self.assertEqual(check.check_packages(), ["packages: com.unity.addressables is deferred until a need is demonstrated"])


class Localization(Repo):
    def tables(self, zh_ids):
        loc = "Assets/Game/Resources/Localization/"
        self.write(loc + "RpgUI-Shared.asset", "  - m_Id: 1\n    m_Key: a.b\n  - m_Id: 2\n    m_Key: diagnostic.fallback\n")
        self.write(loc + "RpgUI-en.asset", "  - m_Id: 1\n  - m_Id: 2\n")
        self.write(loc + "RpgUI-zh-Hans.asset", "".join(f"  - m_Id: {i}\n" for i in zh_ids))

    def test_complete_with_english_only_exemption(self):
        self.tables([1])
        self.assertEqual(check.check_localization(), [])

    def test_missing_translation_and_stray_id(self):
        self.tables([9])
        found = check.check_localization()
        self.assertIn("loc: RpgUI-zh-Hans.asset missing a.b", found)
        self.assertIn("loc: RpgUI-zh-Hans.asset has id 9 not in RpgUI-Shared", found)

    def real_tables(self, en_a, zh_a, key="a.b"):
        loc = "Assets/Game/Resources/Localization/"
        entry = "  - m_Id: 1\n    m_Localized: {}\n    m_Metadata:\n      m_Items: []\n"
        self.write(loc + "RpgUI-Shared.asset", f"  - m_Id: 1\n    m_Key: {key}\n    m_Metadata:\n")
        self.write(loc + "RpgUI-en.asset", entry.format(en_a))
        self.write(loc + "RpgUI-zh-Hans.asset", entry.format(zh_a))

    def test_placeholders_and_key_shape(self):
        self.real_tables('"Hits: {0} of {1}"', "命中：{0}", key="Bad Key")
        found = check.check_localization()
        self.assertIn("loc: key 'Bad Key' is not dotted lower_snake (area.thing.detail)", found)
        self.assertIn("loc: Bad Key placeholders differ: en ['{0}', '{1}'] zh ['{0}']", found)
        self.real_tables("Hits: {count}", "命中：{count}")
        self.assertEqual(len(check.check_localization()), 2)
        self.real_tables("'It''s {0}'", '"第\\n{0}"')
        self.assertEqual(check.check_localization(), [])
        self.assertEqual(check._loc_values("RpgUI-en.asset"), {"1": "It's {0}"})
        self.assertEqual(check._loc_values("RpgUI-zh-Hans.asset"), {"1": "第\n{0}"})

    def test_english_copy_uses_straight_quotes(self):
        self.real_tables('"Qi Que said, \u201cI see.\u201d"', '"祁雀说：\u201c知道了。\u201d"')
        self.assertEqual(check.check_localization(),
                         ["loc: RpgUI-en.asset a.b uses curly quotes or …; RpgCjk draws them as CJK "
                          "punctuation, so English copy uses straight ' and \" and ..."])
        self.real_tables('"Return to title\u2026"', '"返回标题界面\u2026"')
        self.assertEqual(len(check.check_localization()), 1)
        self.real_tables('"Qi Que said, \\"I see,\\" and didn\u2019t ask."', '"知道了。"')
        self.assertEqual(len(check.check_localization()), 1)
        self.real_tables('"Qi Que said, \\"I see,\\" and didn\'t ask."', '"祁雀说：\u201c知道了。\u201d"')
        self.assertEqual(check.check_localization(), [])

    def test_english_heading_separator_follows_chinese(self):
        self.real_tables('"ZHONGLING \u2014 THE OLD BELL"', '"\u949f\u5cad \u00b7 \u5e9f\u949f"')
        self.assertEqual(check.check_localization(),
                         ["loc: a.b heading separates with \u2014 where Chinese uses \u00b7; "
                          "English story headings use ' \u00b7 ' like the Chinese"])
        self.real_tables('"ZHONGLING \u00b7 THE OLD BELL"', '"\u949f\u5cad \u00b7 \u5e9f\u949f"')
        self.assertEqual(check.check_localization(), [])
        self.real_tables('"He paused \u2014 then left."', '"\u4ed6\u505c\u4e86\u505c\u3002"')
        self.assertEqual(check.check_localization(), [])

    def test_source_json_matches_tables(self):
        self.real_tables("Inspect", "查看")
        self.write("tools/localization/strings/x.json", '{"a.b": {"en": "[Interact] Inspect", "zh": "查看"}, "c.d": {"en": "x"}}')
        self.assertEqual(check.check_localization_sources(),
                         ["loc: tools/localization/strings/x.json a.b [en] differs from the table",
                          "loc: tools/localization/strings/x.json key c.d is not in RpgUI-Shared"])
        self.write("tools/localization/strings/x.json", '{"a.b": {"en": "Inspect", "zh": "查看"}}')
        self.assertEqual(check.check_localization_sources(), [])

    def test_code_keys_exist(self):
        self.real_tables("x", "x")
        self.asset("Assets/Game/Runtime/UI/Hud.cs",
                   'RpgUiLocalization.Get("a.b"); RpgUiLocalization.Format("a.c", 1); // RpgUiLocalization.Get("z.z")')
        self.assertEqual(check.check_localization_code_keys(), ["loc: Assets/Game/Runtime/UI/Hud.cs asks for missing key a.c"])


class InlineEnglish(Repo):
    def test_english_literals_use_straight_punctuation(self):
        self.write("Assets/Game/Runtime/A.cs",
                   'class A { string a = "Lu Jun\u2019s ledger"; string b = "Resolving\u2026";\n'
                   '  string c = "\u97e9\u5ce4\uff1a\u201c\u5728\u3002\u201d"; char d = \'\u201c\';\n'
                   '  // "a comment\u2019s fine"\n'
                   '  string e = "Lu Jun\'s \\"ledger\\"..."; }\n')
        found = check.check_english_inline_punctuation()
        self.assertEqual(len(found), 2, found)
        self.assertTrue(all(f.startswith("loc: Assets/Game/Runtime/A.cs English literal") for f in found))


class Untracked(Repo):
    def test_new_files_are_checked_before_git_add(self):
        path = check.ROOT / "Assets/Game/Runtime/UI/NewSetting.cs"
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text('class S { void F() { UnityEngine.PlayerPrefs.SetInt("rpg.settings.x", 1); } }\n')
        self.assertTrue(any("NewSetting.cs" in v for v in check.check_playerprefs()))


class TextRules(Repo):
    def test_conflict_markers(self):
        self.write("production/LOG.md", "# Log\n\n<<<<<<< HEAD\n- ours\n=======\n- theirs\n>>>>>>> origin/dev\n")
        self.write("Assets/Game/A.cs", "class A {}\n")
        self.write("docs/heading.md", "Title\n=======\n\nnot a marker: <<<<<<< inline\n")
        self.assertEqual(check.check_conflict_markers(),
                         ["conflict: production/LOG.md:3 has a merge-conflict marker"])

    def test_superseded_narrative(self):
        self.write("docs/narrative/SCENE_SCRIPT_P0_M00.md", "old")
        self.assertEqual(len(check.check_superseded()), 1)

    def test_agent_frontmatter_and_budget(self):
        self.write(".claude/agents/qa-lead.md", "---\nname: qa\ndescription: d\n---\n")
        self.write(".claude/agents/big.md", "---\nname: big\ndescription: d\n---\n" + "x" * check.AGENT_BUDGET)
        found = "\n".join(check.check_agents_and_skills())
        self.assertIn("qa-lead.md frontmatter name", found)
        self.assertIn("big.md exceeds", found)

    def test_skill_frontmatter(self):
        self.write(".claude/skills/dev-story/SKILL.md", "---\nname: other\n---\n")
        self.assertEqual(len(check.check_agents_and_skills()), 1)

    def test_budget(self):
        self.write("AGENTS.md", "x" * (check.ROOT_INSTRUCTION_BUDGET["AGENTS.md"] + 1))
        self.write("CLAUDE.md", "@AGENTS.md\nmore")
        self.write("CHATGPT.md", "x" * (check.ROOT_INSTRUCTION_BUDGET["CHATGPT.md"] + 1))
        self.assertEqual(len(check.check_budget()), 3)

    def test_known_issues_keeps_only_open_entries(self):
        headings = ["OPS-1 · 闲置规则仍会关闭 PR（2026-12-09）", "M07-1 · 回航待办（2026-12-11 更新）",
                    "FX-1 · 飘字字体（2026-12-09，已修）", "TITLE-1 · 标题（2026-12-07，2026-12-12 关闭）",
                    "S00-1 · 残留（2026-12-09，2026-12-11 清理完成）"]
        self.write("production/KNOWN_ISSUES.md", "# t\n\n" + "".join(f"## {h}\n\n- x\n\n" for h in headings))
        self.write("production/KNOWN_ISSUES_LOG.md", "# t\n\n" + "".join(f"## {h}\n\n- x\n- y\n\n" for h in headings))
        found = check.check_known_issues()
        self.assertEqual([f.split("'")[1] for f in found], ["FX-1", "TITLE-1", "S00-1"])

    def test_known_issues_index_is_one_line_per_entry_and_matches_log(self):
        self.write("production/KNOWN_ISSUES.md", "# t\n\n## A-1 · ok\n\n- one line\n\n"
                   "## B-1 · long\n\n- " + "长" * 300 + "\n\n## C-1 · two\n\n- a\n- b\n\n## D-1 · no log\n\n- a\n")
        self.write("production/KNOWN_ISSUES_LOG.md", "## A-1 · ok\n\n- x\n\n## B-1\n\n- x\n\n## C-1\n\n- x\n\n## E-1 · orphan\n\n- x\n")
        found = check.check_known_issues()
        self.assertEqual(sorted(f.split("'")[1] for f in found), ["B-1", "C-1", "D-1", "E-1"])
        self.write("production/KNOWN_ISSUES.md", "## A-1 · ok\n\n- one line\n")
        self.write("production/KNOWN_ISSUES_LOG.md", "## A-1 · ok\n\n- x\n")
        self.assertEqual(check.check_known_issues(), [])

    def test_code_cites_only_existing_docs(self):
        self.write("docs/kept.md", "x")
        self.write(".github/scripts/job.py", '"""Rules: docs/kept.md and production/gone.md."""\n')
        self.assertEqual(check.check_doc_refs(), [".github/scripts/job.py".join(["docrefs: ", ":1 cites missing production/gone.md"])])
        self.write(".github/scripts/job.py", "# ../docs/kept.md docs/kept.md.bak Assets/docs/x.md ./production/gone.md.\n")
        self.assertEqual(check.check_doc_refs(), ["docrefs: .github/scripts/job.py:1 cites missing production/gone.md"])
        self.write("production/ci/run.sh", "# see docs/gone.md\n")
        self.assertIn("docrefs: production/ci/run.sh:1 cites missing docs/gone.md", check.check_doc_refs())

    def test_code_citations(self):
        self.asset("Assets/Game/Runtime/A.cs", "class A {}\nclass B {}\n")
        self.write("docs/x.md", "See `A.cs:2`, `A.cs:40`, `Gone.cs`, `RpgLive*Overhaul.cs`, docs/a.cs.\n")
        self.assertEqual(check.check_code_citations(),
                         ["coderefs: docs/x.md:1 cites A.cs:40, past the end of the file",
                          "coderefs: docs/x.md:1 cites missing Gone.cs"])
        self.write("third_party/lib/SKILL.md", "Upstream cites `Gone.cs`.\n")
        self.assertEqual(len(check.check_code_citations()), 2)

    def test_links_and_cjk_anchors(self):
        self.write("docs/a.md", "## 合入 dev 的方式（2026-12-07）\n## Repeat\n## Repeat\n")
        self.write("README.md", "[ok](docs/a.md#合入-dev-的方式2026-12-07) [dup](docs/a.md#repeat-1) "
                                "[web](https://example.com) `[code](nope.md)`\n")
        self.assertEqual(check.check_links(), [])
        self.write("B.md", "[gone](docs/missing.md) [bad](docs/a.md#nope)\n")
        self.assertEqual(len(check.check_links()), 2)
        self.write("third_party/lib/template.md", "[example](features/x/design.md)\n")
        self.write("C.md", "[vendored](third_party/lib/gone.md)\n")
        self.assertEqual(len(check.check_links()), 3)


class LiveTree(unittest.TestCase):
    def test_repository_passes_all_rules(self):
        self.assertEqual(check.main([]), 0)


if __name__ == "__main__":
    unittest.main()
