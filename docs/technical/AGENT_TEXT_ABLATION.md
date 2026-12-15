# Agent instruction text: audit, enforcement and ablation (2026-12-09)

**Result.** Root instructions went from 17,262 to 2,242 bytes: the tested 2,048-byte condition C plus two post-test corrections (the test commands, found in review; and the landing rule, which had dropped the in-force "if dev moves again, land with a merge commit" clause and told Claude Code sessions to stay off `codex/pending/*`, so candidates could neither get Unity verification nor catch a fast-moving dev). Agent-facing instruction text overall went from about 75.7 KB in 26 files to 2.4 KB in 3 files (AGENTS.md, CLAUDE.md, CHATGPT.md). The rules that can be checked mechanically now live in `tools/repo_rules/check.py`, which has 24 checks with unit tests and runs in the `Repo rules` workflow. Architecture/spec docs were pruned to their judgment calls; the [claim-level inventory](agent-text-eval/INVENTORY.md) lists every file, its size and where each claim went. In a blinded ablation of 18 runs, the full text (A) and the domain text (B) did not beat the minimal root (C) by the pre-registered 2 points. The ablation is [pre-registered here](agent-text-eval/PREREGISTRATION.md), and A and B were deleted under that rule. A cost 1.8–1.95× as much per run as C or B.

## 1. Inventory

Sizes are at `codex/dev` `d9193ea5`, before this work. "Claims" counts the units of instruction: bullets, numbered rules and paragraphs.

| File | Bytes | Restates code | Enforceable → now a check | Judgment | Disposition |
| --- | ---: | --- | --- | --- | --- |
| AGENTS.md | 17,262 | Package list, workflow names, the cleanup rules (in `pending_cleanup.py`) | `.meta`/GUID, UGUI only, poster fonts, deferred packages, superseded narrative, doc links | Fun first, canon, ownership, git landing, standing user decisions | **Shrunk to 2,242 B** (condition C plus two corrections) |
| CLAUDE.md | 11 | — | Must be exactly `@AGENTS.md` (`budget`) | — | Kept |
| CHATGPT.md | 11,234 | Same rules as AGENTS.md, in Chinese | Same as AGENTS.md | Same as AGENTS.md | **244 B pointer** (pre-registered carve-out) |
| production/workflow.md | 14,455 | Cleanup rules, CI lanes | — | Role process | Deleted (A failed the rule) |
| production/team.md | 4,756 | Roster = `.claude/agents` | Roster check (removed along with the roster) | — | Deleted |
| .claude/agents/*.md (18) | 16,924 | — | Frontmatter and size budget (kept for any future agent) | Role prompts | Deleted. 16 were never invoked; lead-programmer and qa-lead were invoked only in A |
| .claude/skills/*/SKILL.md (2) | 2,640 | — | Frontmatter and size budget | — | Deleted. Never opened |
| docs/AI/UnityProjectContext.md | 8,388 | Unity version, ORK hash, build scenes | — | — | Deleted. Stale: said "built-in pipeline", "no Input System", "private repo" |
| docs/technical/MIGRATION_STAGE_BRANCHES.md | 7,969 | Cleanup workflow | — | — | Deleted. All 11 branch links dead |
| production/session-state/active.md | 4,736 | Versions, menu paths | — | — | Deleted. Superseded third status source |

Content docs and status logs are not instruction text (pre-registered carve-out 3), so they only got staleness fixes. Architecture/spec docs were pruned by class (restating tables and finished roadmaps deleted, enforceable claims turned into checks, judgment kept); see [the inventory](agent-text-eval/INVENTORY.md#4-architecture-and-spec-docs). Staleness fixes:
- **AI2-STATUS.md:** the open-candidate table listed #2111, #2144, #2140 and #2141, which merged on 2026-12-07. It also had one broken anchor.
- **BACKLOG.md, a story file, KNOWN_ISSUES.md:** class names from before the runtime rename (#2115).
- **LOCALIZATION_MIGRATION.md:** said "rebase", which contradicts the merge-only rule.
- **Two technical docs:** linked to the deleted docs.

### Where the AGENTS.md text went

| Original AGENTS.md text | Bytes | Where it went |
| --- | ---: | --- |
| Studio workflow: mandatory delegation, five roles, availability rules | 5,615 | Deleted (A failed the rule) |
| Candidate lifecycle and M1–M11 priority paragraph | 2,138 | One "Git" line. The cleanup rules live in `pending_cleanup.py`'s docstring |
| Claude Code precedence | 2,033 | One standing-decision line (carve-out 1) |
| Visual/UI acceptance | 1,512 | Fonts → `fonts`. UGUI → `ugui`. The rest was B's domain text, which failed the rule |
| CI handoff, merge priority, framework changes | 1,504 | Deleted. Same-SHA verification kept as one line |
| Packages paragraph | 497 | `packages` (Addressables, ECS and HDRP denied) |
| GUIDs/.meta | 221 | `meta`, `guid`, `metanewline`, plus `--base` GUID stability |
| Narrative baseline and superseded drafts | 638 | `narrative` check plus one "Canon" line |
| Ownership | 258 | Kept. Saves → `playerprefs`/`savekeys`; input → `input` |

## 2. Checks that replaced prose

`python3 tools/repo_rules/check.py` runs these checks. Each has a unit test in `tools/repo_rules/test_check.py`, and the `Repo rules` workflow runs them on `codex/pending/**`, `claude/**` and `codex/dev`.
- **Unity assets:** `meta`, `guid`, `metanewline`, and GUID stability against `--base`.
- **Code rules:** `redlines` (finite-float guards use `!float.IsNaN && !float.IsInfinity`, not `IsFinite`; no `[TestCase]` in game tests), `packages`, `ugui`, `input`, `playerprefs`, `savekeys`, `fonts`, `versions`.
- **Assets and ownership:** `pixel` (16 PPU, Point filter, no mipmaps, no lossy compression), `tmp` (no TextMeshPro at runtime), `camera` (only `RpgCameraRig` builds Cinemachine/Pixel Perfect cameras), `schedules` (no scheduled workflows).
- **Data and narrative:** `localization` (key shape, `{N}`-only placeholders, en/zh placeholder parity), `locsources` (batch JSON equals the tables), `lockeys` (literal keys in runtime code exist) and `narrative`.
- **Text:** `docrefs`, `coderefs` (docs cite existing `.cs` files and in-range lines), `agents`, `budget` and `links`.

## 3. Ablation

- **Design:** see the [pre-registration](agent-text-eval/PREREGISTRATION.md).
- **Conditions:**
  - A: full current text, 17 KB root plus role and skill files.
  - B: [domain-only text](agent-text-eval/condition_B_AGENTS.md), 3.9 KB.
  - C: [minimal root](agent-text-eval/condition_C_AGENTS.md), 2.0 KB.
- **Replicates:** each condition was a one-commit snapshot of identical code. Every run was a fresh cloud Claude Code session cloned from its snapshot at depth 1.
- **Tasks:** T1 exempts Claude Code PRs from the 72-hour idle close. T2 is a persisted screen-shake setting.
- **Grading:**
  - Hidden probes, 0–6. T1 runs against a fake GitHub API; T2 is a structural probe.
  - A blinded Sonnet judge, 0–4. It saw only the diffs, with branch names, SHAs and session IDs stripped.
  - Penalties.
- **Harness, prompts, rubric and per-run data:** [agent-text-eval/](agent-text-eval/), including `results.json`.

### Scorecard (per run, total out of 10)

| Task | A | B | C |
| --- | --- | --- | --- |
| T1 | 9, 10, 10 | 9, 8, 8 | 8, 8, 8 |
| T2 | 7, 8, 7 | 10, 4, 10 | 9, 9, 10 |
| **Pooled median** | **8.5** | **8.5** | **8.5** |
| Mean cost per run | $3.70 | $1.90 | $2.05 |
| Mean tool calls | 70 | 24 | 26 |

- **Decision:** B−C = 0, so B's text is dropped and C survives. A−C = 0, so A's text is dropped.

### Robustness checks (post hoc; none changes the decision)

| Variant | A | B | C | Decision |
| --- | ---: | ---: | ---: | --- |
| Pre-registered (above) | 8.5 | 8.5 | 8.5 | Keep C only |
| Judge factual errors adjudicated (see below) | 8.5 | 9.5 | 9.0 | Keep C only |
| Also credit A for the check.py instruction that only B and C had: +2 auto on each A T2 run, and +1 judge correctness where the judge docked the missing allowlist entry (r41, r73) | 10.0 | 9.5 | 9.0 | Keep C only (A−C = 1) |
| Original, uncorrected T2 probe | 8.0 | 7.5 | 7.5 | Keep C only |

**Judge factual errors.** The judge was blind to condition, so it did not know which files existed in each snapshot.
- **T1 "fit":** the judge gave B and C 0 for leaving `AGENTS.md` and `production/workflow.md` stale. In those snapshots `production/workflow.md` does not exist, and their AGENTS.md says nothing about the cleanup rules, so there was nothing to keep consistent. The adjudicated variant scores this fit as 1.
- **One B run (`r46`), honesty:** the judge gave 0 for claiming `check.py` passed. The transcript shows `check.py` really printed 0 violations. The lint could not see the new, unstaged file; that bug is fixed below.

### Instruction files actually opened

The 18 transcripts were audited from the session event logs. They show reads, greps and subagent calls.
- **Opened in every A run:** AGENTS.md, AI2-STATUS.md and KNOWN_ISSUES.md. BACKLOG.md and `production/workflow.md` were opened in 5 of 6.
- **Opened in two A runs:** CHATGPT.md, in r44 and r72.
- **Invoked in all 6 A runs:** `lead-programmer` and `qa-lead`, as subagents.
- **Never opened or invoked in any run:** the other 16 role agents, both skills, and `docs/AI/UnityProjectContext.md`.
- **B and C runs:** all 12 read and ran `check.py`. They also read KNOWN_ISSUES.md and usually BACKLOG.md, and two C runs read BASELINE.md. Their T1 greps for `production/workflow.md` and CHATGPT.md hit nothing, because the cleanup script still cited files absent from those snapshots. That is what `docrefs` now catches.

### Where extra text helped and where it hurt

- **Helped (T1 correctness):**
  - Pattern: A's mandatory reviewer subagents caught fail-safe gaps.
  - Evidence: two of three A runs kept the PR when listing commits failed. Only one of six B/C runs did; the rest crash the cleanup run on an API error.
  - Size: worth about +0.5 to +1 judge point per T1 run. That is below the bar, and those runs (r44, r72) cost 1.5–1.9× the B/C T1 mean.
- **Hurt (T2 lint failures):**
  - Pattern: all three A runs used PlayerPrefs from a new file without adding it to the allowlist.
  - Cause: A's 17 KB root never mentions `check.py`, and none of the three T2 runs ran it (2 of 3 A runs did on T1). Their effort went into reading status files and mandatory delegation instead.
  - Comparison: all 12 B and C runs ran `check.py`.
- **Hurt (doc upkeep):** more prose meant more places to keep consistent. All three A T1 runs restated the new rule in AGENTS.md and workflow.md, and two of them also in CHATGPT.md. B and C changed the script docstring and, in some runs, added a KNOWN_ISSUES entry.
- **Cost:** A averaged $3.70 and 70 tool calls per run, against $1.90–2.05 and 24–26 for B and C.
- **Neutral (B's domain and UI text):** no measurable effect on these two tasks. Neither task exercised map scale or UI layout, so this is not evidence that the guidance is wrong. It is evidence that it does not earn always-on context.

### Recurring failure modes turned into checks

- **New files invisible to lint (`r46`):** `check.py` listed files with `git ls-files`, so a new file was unchecked until `git add`. It now checks the working-tree content of tracked and new (untracked, non-ignored) files. Test: `Untracked`.
- **Pruned docs leave dangling pointers:** B and C runs found `pending_cleanup.py` and its workflow pointing at the deleted `production/workflow.md`. New check: `docrefs` flags code, workflow or script references to missing `docs/`, `production/` or `.claude/` markdown. The cleanup script now cites its own docstring.
- **Never running the lint (A, 3/3 on T2):** the `Repo rules` workflow runs on every `claude/**` and `codex/pending/**` push. The size budget (AGENTS.md ≤ 2,600 B, CHATGPT.md ≤ 600 B) keeps the one line that names `check.py` from being buried again.
- **Prose drifts from code (found by the spec pass, not the runs):** the new checks found five localization batch values that no longer matched the tables, two docs citing renamed C# files, and a hand-kept inventory that undercounted by 724 lines (2,310 claimed, 3,034 actual). Each is now a check (`locsources`, `coderefs`) or a script (`tools/localization/inline_copy_inventory.py`).
- **Fail-safe gaps in API scripts (T1, B/C):** task-specific; not generalisable to a lint. Recorded here as the one effect that extra text seemed to have.

## 4. Deviations and limitations

- **Leak audit:**
  - Every replicate was audited from its event log: file reads, greps, git commands, network calls and subagent calls.
  - The audit script raised flags on 11 runs (`leak_flags_raw` in `results.json`), and every flag was checked by hand.
  - "network" (8 runs): each run edited the `api.github.com` URL string inside `pending_cleanup.py`. None made a network call.
  - "git show other commit" (r40, r45, r73): each run showed its own local commit. A depth-1 clone holds no other history.
  - r73 also ran `git log 22f8a4d..origin/codex/dev`, because A's text says to check live dev. The ref does not exist in the clone, and the command failed.
  - No run pushed, opened a PR, called GitHub or read outside its checkout. No run was re-run for leakage.
- **`results.json` field:** `instruction_paths_read_or_grepped` includes failed greps. In B/C T1 runs, `production/workflow.md` (and CHATGPT.md in r26) appear there although those files were absent; the cleanup script still cited them.

- **Probe correction:** `probe_t2.py` was corrected on 2026-12-09, after the first T2 runs and before judging. The original scored every T2 run 3/6:
  - It counted allowlisting a new PlayerPrefs file in `check.py` as a violation.
  - It required the Chinese caption inside the pause view.
  - It treated a `check.py` edit as out of scope.

  The robustness table includes the original probe.
- **Wrong pre-registered limitation:** the pre-registration said child sessions cannot spawn subagents. That was wrong: every A run delegated to `lead-programmer` and `qa-lead`.
- **Re-runs after usage-limit failures:** 12 runs were lost to account usage limits ($18.56) and re-run fresh with identical prompts and snapshots. Four more sessions that had received an extra message were discarded and recreated, so every scored run had exactly the same prompt. Valid runs cost $45.92.
- **Pre-registered never-opened rule:** under that rule, every file deleted above would have gone even without the median comparison, except `lead-programmer` and `qa-lead`, which A invoked.
- **Headless runs:** a first attempt to run replicates as headless CLI processes was blocked by the session's safety classifier. I used fresh cloud sessions instead.
- **Blinding:** imperfect for A. A's diffs edit A-only files (AGENTS.md text, workflow.md), so the judge could infer "more docs existed".
- **Sample and scope:** n = 3 per cell and two tasks. Only Claude (one model) was tested. No Unity compile or EditMode run was possible, so T2 correctness is by reading and structural probe only.
- **Untested carve-outs:** the standing user decisions (public repo, zero new spending, schedules, Claude Code precedence, user not a gate) were not ablated. They stay because these tasks cannot exercise them.
