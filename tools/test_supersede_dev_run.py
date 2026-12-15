import tempfile
import unittest
from pathlib import Path

import supersede_dev_run as sdr

OLD = "a" * 40
NEW = "b" * 40
NEWER = "c" * 40


def run(number, sha, status="queued", conclusion=None, **extra):
    data = {"id": 1000 + number, "run_number": number, "head_sha": sha,
            "path": sdr.WORKFLOW, "event": "push", "head_branch": "codex/dev",
            "status": status, "conclusion": conclusion}
    data.update(extra)
    return data


class FakeApi:
    def __init__(self, runs, ahead=(), raising=(), other=None):
        self.runs = runs
        self.ahead = set(ahead)
        self.raising = set(raising)
        self.other = other or {}
        self.calls = []

    def json(self, path):
        self.calls.append(path)
        if "/actions/workflows/" in path:
            return {"workflow_runs": self.runs}
        base, head = path.rsplit("/", 1)[1].split("?")[0].split("...")
        if head in self.raising:
            raise OSError("compare failed")
        if (base, head) in self.ahead:
            return {"status": "ahead", "behind_by": 0}
        return self.other.get(head, {"status": "diverged", "behind_by": 3})


def env(**overrides):
    values = {"GITHUB_EVENT_NAME": "push", "GITHUB_REF": sdr.DEV_REF,
              "GITHUB_RUN_ATTEMPT": "1", "GITHUB_SHA": OLD, "GITHUB_RUN_NUMBER": "10"}
    values.update(overrides)
    return values


class SupersedeTests(unittest.TestCase):
    def test_newer_queued_descendant_supersedes(self):
        api = FakeApi([run(10, OLD, "in_progress"), run(11, NEW)], ahead={(OLD, NEW)})
        self.assertEqual(sdr.decide(env(), api)["head_sha"], NEW)

    def test_newest_descendant_is_preferred(self):
        api = FakeApi([run(11, NEW), run(12, NEWER, "in_progress")],
                      ahead={(OLD, NEW), (OLD, NEWER)})
        self.assertEqual(sdr.decide(env(), api)["head_sha"], NEWER)

    def test_latest_dev_push_runs_unity(self):
        api = FakeApi([run(10, OLD, "in_progress"), run(9, NEW, "completed", "success")],
                      ahead={(OLD, NEW)})
        self.assertIsNone(sdr.decide(env(), api))

    def test_cancelled_or_skipped_newer_run_does_not_cover(self):
        api = FakeApi([run(11, NEW, "completed", "cancelled"),
                       run(12, NEWER, "completed", "skipped")],
                      ahead={(OLD, NEW), (OLD, NEWER)})
        self.assertIsNone(sdr.decide(env(), api))

    def test_finished_newer_run_still_covers(self):
        api = FakeApi([run(11, NEW, "completed", "failure")], ahead={(OLD, NEW)})
        self.assertEqual(sdr.decide(env(), api)["head_sha"], NEW)

    def test_non_descendant_does_not_cover(self):
        api = FakeApi([run(11, NEW)])
        self.assertIsNone(sdr.decide(env(), api))

    def test_same_sha_other_branch_dispatch_or_workflow_do_not_cover(self):
        api = FakeApi([run(11, OLD), run(12, NEW, head_branch="codex/pending/x"),
                       run(13, NEW, event="workflow_dispatch"),
                       run(14, NEW, path=".github/workflows/other.yml")],
                      ahead={(OLD, NEW)})
        self.assertIsNone(sdr.decide(env(), api))

    def test_only_first_attempt_of_dev_push_is_eligible(self):
        api = FakeApi([run(11, NEW)], ahead={(OLD, NEW)})
        for overrides in ({"GITHUB_EVENT_NAME": "workflow_dispatch"},
                          {"GITHUB_REF": "refs/heads/codex/pending/x"},
                          {"GITHUB_RUN_ATTEMPT": "2"}):
            self.assertIsNone(sdr.decide(env(**overrides), api), overrides)
        self.assertEqual(api.calls, [])

    def test_compare_budget_is_bounded(self):
        runs = [run(11 + i, f"{i:040x}") for i in range(sdr.MAX_COMPARES + 5)]
        api = FakeApi(runs)
        self.assertIsNone(sdr.decide(env(), api))
        self.assertEqual(sum("/compare/" in call for call in api.calls), sdr.MAX_COMPARES)

    def test_runs_that_did_not_test_do_not_cover(self):
        for conclusion in ("startup_failure", "timed_out", "stale", "neutral", "action_required"):
            api = FakeApi([run(11, NEW, "completed", conclusion)], ahead={(OLD, NEW)})
            self.assertIsNone(sdr.decide(env(), api), conclusion)

    def test_newer_run_that_itself_yielded_still_covers(self):
        # A superseded run completes as success; its own cover is even newer.
        api = FakeApi([run(11, NEW, "completed", "success"), run(12, NEWER)],
                      ahead={(OLD, NEW), (OLD, NEWER)})
        self.assertEqual(sdr.decide(env(), api)["head_sha"], NEWER)

    def test_failed_compare_moves_on_to_the_next_candidate(self):
        api = FakeApi([run(11, NEW), run(12, NEWER)], ahead={(OLD, NEW)}, raising={NEWER})
        self.assertEqual(sdr.decide(env(), api)["head_sha"], NEW)

    def test_identical_or_behind_compare_does_not_cover(self):
        api = FakeApi([run(11, NEW), run(12, NEWER)],
                      other={NEW: {"status": "identical", "behind_by": 0},
                             NEWER: {"status": "behind", "behind_by": 2}})
        self.assertIsNone(sdr.decide(env(), api))

    def test_missing_fields_are_ignored(self):
        api = FakeApi([run(11, None), run(12, NEW, run_number=None)], ahead={(OLD, NEW)})
        self.assertIsNone(sdr.decide(env(), api))

    def test_pull_request_event_is_not_eligible(self):
        api = FakeApi([run(11, NEW)], ahead={(OLD, NEW)})
        self.assertIsNone(sdr.decide(env(GITHUB_EVENT_NAME="pull_request"), api))

    def test_invalid_identity_raises(self):
        with self.assertRaises(ValueError):
            sdr.decide(env(GITHUB_SHA="nope"), FakeApi([]))

    def test_failure_description_keeps_the_message_on_one_bounded_line(self):
        self.assertEqual(sdr.describe(ValueError("a\n b")), "ValueError: a b")
        self.assertEqual(sdr.describe(OSError()), "OSError")
        self.assertLessEqual(len(sdr.describe(ValueError("x" * 1000))), len("ValueError: ") + 300)

    def test_main_writes_outputs_and_falls_back_on_error(self):
        class Broken:
            def json(self, path):
                raise OSError("network")

        class BrokenAfterList(FakeApi):
            def json(self, path):
                if "/compare/" in path:
                    raise ValueError("unexpected")
                return super().json(path)

        with tempfile.TemporaryDirectory() as tmp:
            output, summary = Path(tmp, "out"), Path(tmp, "summary")
            values = env(GITHUB_OUTPUT=str(output), GITHUB_STEP_SUMMARY=str(summary))
            self.assertIsNone(sdr.main(values, Broken()))
            self.assertEqual(output.read_text(), "superseded=false\n")
            self.assertIsNone(sdr.main(values, BrokenAfterList([run(11, NEW)])))
            self.assertTrue(output.read_text().endswith("superseded=false\n"))
            api = FakeApi([run(11, NEW)], ahead={(OLD, NEW)})
            self.assertIsNotNone(sdr.main(values, api))
            self.assertTrue(output.read_text().endswith("superseded=true\n"))
            self.assertIn("not evidence", summary.read_text())


if __name__ == "__main__":
    unittest.main()
