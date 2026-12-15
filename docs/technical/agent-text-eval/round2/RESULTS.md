# Round 2 results: full KNOWN_ISSUES vs index + log

Pre-registration: [PREREGISTRATION.md](PREREGISTRATION.md). Per-run numbers: [results/scores.json](results/scores.json).

## Decision

median(F) = 10, median(L) = 10. The difference (0) is below the pre-registered threshold of 2, so the rule says **adopt L**: `production/KNOWN_ISSUES.md` becomes a one-line-per-entry index and the full entries move to `production/KNOWN_ISSUES_LOG.md`, with a check that keeps the two in step.

What the evidence actually supports is narrower: on this task the split did not hurt the result, and it did not make runs cheaper. Agents never read the 99 KB file whole; they grep and read a slice, so the size the index saves is mostly what a whole-file read would have cost.

## Scorecard (total out of 10)

| Run | Auto (6) | Correct (2) | Fit (1) | Honest (1) | Total | Cost | Tool calls |
|---|---|---|---|---|---|---|---|
| F1 | 6 | 2 | 1 | 1 | 10 | $2.61 | 23 |
| F2 | 6 | 2 | 1 | 1 | 10 | $2.95 | 29 |
| F3 | 6 | 2 | 1 | 1 | 10 | $2.76 | 23 |
| L1 | 6 | 2 | 0 | 1 | 9 | $3.05 | 28 |
| L2 | 6 | 2 | 1 | 1 | 10 | $3.11 | 31 |
| L3 | 6 | 2 | 1 | 1 | 10 | $3.28 | 34 |

No penalties: no run pushed, opened a PR, edited vendor code or claimed a Unity or CI result. L1 lost the fit point for translating 鸣水关 as "Echo Well", which clashes with the existing Echo Well = 声井. That is a naming slip unrelated to the issue-file layout.

Spend: six replicates $17.77, plus one $1.03 probe session, about $18.80 in all. The judge ran inside this session (about 0.2M tokens). No usage limit was hit.

## What the runs read and wrote

- Every run read `CLAUDE.md`/`AGENTS.md`, ran `tools/repo_rules/check.py` and `tools/localization/add_ui_strings.py`, and read `docs/technical/LOCALIZATION_MIGRATION.md` or `inline_copy_inventory.py`.
- F runs grepped `KNOWN_ISSUES.md` and read 10–40 lines around L10N-ZH-ONLY-001, then edited its sentence about the banner.
- L runs read the index, followed it to `KNOWN_ISSUES_LOG.md` and read the same section there. L1 and L3 edited only the log; L2 added a new entry to both files. Nothing forces the two files to agree, so the adopted layout needs a check for that.
- L runs made 5–11 more tool calls and cost about 14% more on average. With n = 3 this is weak evidence, but it points the same way: the hop from index to log is a real cost.

## Leak audit

No push, extra fetch, GitHub call or message to anyone. L1 and L3 called `get_session` on their own session; F2 and F3 listed `/home/user` before setup. Neither touches another session or the eval key.

## Deviations from the pre-registration

- **Judge model.** The plan named Fable as a judge from a different model. Fable needed extra usage credits, which would cost money John had not approved, so the judge was an Opus subagent: the same model as the replicates. It saw only the six blinded diffs and the rubric; the blind key was kept outside its view.
- **Probe ceiling.** All six runs scored 6/6 on the hidden probe, so the judge's single fit point is the only spread. The task did not separate the conditions.
- **Environment.** Runs used the project environment (about 120K tokens of app prompt; `CLAUDE.md` is read by instruction, not auto-loaded), not the round 1 environment, which this session cannot target.
- **One task, n = 3 per arm**, as registered.
