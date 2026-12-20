import unittest
from pathlib import Path
import subprocess
import tempfile

from tools.localization.check_candidate_ids import ASSETS, check_repository, find_collisions, parse_saved_table


def table(entries):
    return {
        "keys": {i: key for i, key, _, _ in entries},
        "en": {i: en for i, _, en, _ in entries if en is not None},
        "zh": {i: zh for i, _, _, zh in entries if zh is not None},
    }


class CandidateIdTests(unittest.TestCase):
    def setUp(self):
        self.old = table([(1, "unchanged", "ok", "好"), (2, "diagnostic.fallback", "fallback", None)])

    def test_two_independent_additions_conflict_but_stale_unchanged_values_do_not(self):
        qa = table([(1, "unchanged", "ok", "好"), (3, "m16.quilts", "Quilts", "被子")])
        qb = table([(1, "unchanged", "ok", "好"), (3, "m10.errands", "Errands", "杂事")])
        out = find_collisions(self.old, [("west", self.old, qa), ("m10", self.old, qb)])
        self.assertEqual(out, [{"kind": "same-id-different-key", "id": 3,
                                "claims": [("m10", "m10.errands"), ("west", "m16.quilts")]}])

    def test_stacked_exact_addition_is_not_a_conflict(self):
        a = table([(1, "unchanged", "ok", "好"), (3, "west", "Street", "街道")])
        self.assertEqual(find_collisions(self.old, [("first", self.old, a), ("stack", a, a)]), [])
        self.assertEqual(find_collisions(self.old, [("first", self.old, a), ("second", self.old, a)]), [])

    def test_already_landed_id_cannot_be_reused_by_old_branch(self):
        a = table([(1, "unchanged", "ok", "好"), (3, "west", "Street", "街道")])
        main = table([(1, "unchanged", "ok", "好"), (3, "m10", "Hall", "商会")])
        self.assertEqual(find_collisions(main, [("west", self.old, a)])[0]["id"], 3)

    def test_same_key_different_ids_is_a_conflict(self):
        a = table([(3, "west", "Street", "街道")])
        b = table([(4, "west", "Street", "街道")])
        self.assertEqual(find_collisions(self.old, [("a", self.old, a), ("b", self.old, b)])[0]["kind"],
                         "same-key-different-id")

    def test_same_added_id_and_key_but_different_translation(self):
        a = table([(3, "west", "Street", "街道")])
        b = table([(3, "west", "Alley", "巷道")])
        self.assertEqual(find_collisions(self.old, [("a", self.old, a), ("b", self.old, b)])[0]["kind"],
                         "different-new-translation")

    def test_parallel_addition_cannot_silently_disagree_with_landed_translation(self):
        main = table([(1, "unchanged", "updated", "已改"),
                      (2, "diagnostic.fallback", "fallback", None),
                      (3, "m09.notice", "Ship arrived", "船到了")])
        stale = table([(1, "unchanged", "ok", "好"),
                       (2, "diagnostic.fallback", "fallback", None),
                       (3, "m09.notice", "Ship delayed", "船晚到")])
        self.assertEqual(find_collisions(main, [("quay", self.old, stale)]),
                         [{"kind": "different-new-translation", "id": 3,
                           "key": "m09.notice", "candidates": ["main", "quay"]}])
        self.assertEqual(find_collisions(main, [("synced", self.old, main)]), [])
        self.assertEqual(find_collisions(main, [("inherited", self.old, self.old)]), [])

    def test_incomplete_candidate_and_malformed_yaml_fail_closed(self):
        incomplete = table([(3, "west", "Street", None)])
        with self.assertRaisesRegex(ValueError, "lacks a language"):
            find_collisions(self.old, [("a", self.old, incomplete)])
        for text in ("unrelated", "  - m_Id: 1\n    m_Key: a\n  - m_Id: 1\n    m_Key: b",
                     "  - m_Id: 1\n    m_Key: a\n  - m_Id: 2\n    m_Key: a"):
            with self.subTest(text=text), self.assertRaises(ValueError):
                parse_saved_table(text, "m_Key")

    def test_git_replay_differentiates_a_new_key_from_inherited_old_table(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)

            def git(*args):
                return subprocess.run(["git", "-C", directory, *args], check=True,
                                      capture_output=True, text=True).stdout.strip()

            def put(extra=None):
                strings = [(1, "old", "old", "旧")]
                if extra is not None:
                    strings.append(extra)
                for lang, file in ASSETS.items():
                    path = root / file
                    path.parent.mkdir(parents=True, exist_ok=True)
                    field, index = ("m_Key", 1) if lang == "keys" else (
                        ("m_Localized", 2) if lang == "en" else ("m_Localized", 3))
                    path.write_text("".join(f"  - m_Id: {row[0]}\n    {field}: {row[index]}\n"
                                            for row in strings), encoding="utf-8")
                git("add", "--all")
                git("commit", "-qm", "fixture")
                return git("rev-parse", "HEAD")

            git("init", "-q")
            git("config", "user.name", "Fixture")
            git("config", "user.email", "fixture@example.invalid")
            ancestor = put()
            main = put((2, "new.main", "Main", "主线"))
            git("checkout", "-q", "--detach", ancestor)
            pending = put((2, "new.pending", "Pending", "待定"))
            report = check_repository(root, main, [("pending", pending)])
            self.assertEqual(report["candidates"][0]["merge_base"], ancestor)
            self.assertEqual(report["collisions"][0]["id"], 2)
            descendant = put((3, "new.pending", "Pending", "待定"))
            tip = check_repository(root, main, [("pending", pending), ("remapped", descendant)])
            self.assertEqual(tip["collisions"], [])
            self.assertEqual(tip["candidates"][0]["covered_by"], ["remapped"])

            git("checkout", "-q", "--detach", ancestor)
            independent = put((3, "new.independent", "Unrelated", "无关"))
            with_other = check_repository(root, main, [
                ("pending", pending), ("remapped", descendant), ("independent", independent)
            ])
            self.assertEqual(with_other["collisions"], [{
                "kind": "same-id-different-key", "id": 3,
                "claims": [("independent", "new.independent"), ("remapped", "new.pending")],
            }])
            # Reproduce the local reviewer checkout: both exact candidate tip
            # objects exist, but a depth-one clone cannot establish ancestry.
            with tempfile.TemporaryDirectory() as shallow_dir:
                git("branch", "review-main", main)
                git("branch", "review-tip", descendant)
                def gsh(*args):
                    return subprocess.run(["git", "-C", shallow_dir, *args], check=True,
                                          capture_output=True, text=True).stdout.strip()
                gsh("clone", "-q", "--depth=1", "--branch", "review-main",
                    "--single-branch", root.as_uri(), ".")
                gsh("fetch", "-q", "--depth=1", "origin",
                    "refs/heads/review-tip:refs/heads/review-tip")
                self.assertEqual(gsh("rev-parse", "--is-shallow-repository"), "true")
                with self.assertRaisesRegex(ValueError, "review: history is shallow"):
                    check_repository(Path(shallow_dir), main, [("review", descendant)])
                gsh("fetch", "-q", "--unshallow", "origin")
                self.assertEqual(check_repository(Path(shallow_dir), main, [("review", descendant)])
                                 ["candidates"][0]["merge_base"], ancestor)
            self.assertEqual(git("status", "--porcelain"), "")
