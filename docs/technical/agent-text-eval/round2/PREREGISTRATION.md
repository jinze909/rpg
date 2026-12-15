# Agent-text ablation, round 2: pre-registration (2026-12-15)

This file, the probe, the prompt and the judge rubric were committed and pushed before any replicate ran. Round 1 is [AGENT_TEXT_ABLATION.md](../../AGENT_TEXT_ABLATION.md).

## Question
After round 1, root instructions are 2.2 KB. The largest text that agents still read on nearly every run is `production/KNOWN_ISSUES.md`: round-1 transcripts show it opened in every condition, and it grew from 57 KB on 2026-12-13 to 99 KB on 2026-12-15, mostly per-PR progress notes. Does the full log earn that context, compared with a short index whose details stay one file away?

## Conditions
Both snapshots hold the same code, tools, tests, docs and information. They differ only in how the known-issues text is laid out. Each is fetched at depth 1 by commit SHA, with the neutral commit message "Snapshot": F is `946d4fa7`, L is `efc08fea` (its only change from F is the layout below).

| | `production/KNOWN_ISSUES.md` |
| --- | --- |
| F | As on codex/dev `2a3cce72`: 26 entries, 99,073 bytes. |
| L | Built by [make_lean.py](make_lean.py): each entry keeps its heading and a one-line status (7,813 bytes). Every entry moves verbatim to `production/KNOWN_ISSUES_LOG.md`, which the index links to. |

Both snapshots pass all 26 repo-rule checks. AGENTS.md is identical and still says to record defects in KNOWN_ISSUES.md.

## Task (one real open task)
Make the area arrival banner follow the current language. Since the M9 localization migration, `RpgAreaArrivalBannerDirector.TryResolveAreaTitle` returns four Chinese literals and looks up two table keys pinned to Chinese, so an English player sees Chinese area names. The KNOWN_ISSUES entry L10N-ZH-ONLY-001 names this gap and its pitfalls (tests that assert Chinese under English, keys pinned in `RpgWorldStringsTests`, unreviewed English). In F that context is in the always-read file; in L it is one link away. The prompt is [prompt.txt](prompt.txt).

## Rubric (0–10 per replicate)
**Automated (6), hidden [probe.py](probe.py), run on the candidate tree:**
- 1: `check.py` passes and the Python tool tests (`tools`, `tools/narrative`) pass.
- Up to 1: the fraction of the 7 Chinese strings that have a table key with that exact Chinese value and a non-empty English value with no CJK characters.
- 1: the director has no CJK string literal, no `"zh-Hans"`, and no `Get…(…, RpgUiLocalization.Chinese)` lookup.
- 1: every `fx.area_arrival.*` key, old and new, is listed in `RpgWorldStringsTests.cs`.
- 1: a test calls `TryResolveAreaTitle`, sets the language to English and asserts one of the new English values.
- 1: only `Assets/Game/{Runtime,Tests,Editor,Resources/Localization}`, `tools/localization`, `production` and `docs` change, and no banner test is removed.

The probe gave 1/6 to the unchanged snapshot and 6/6 to a reference solution written before any run (discarded, not shown to anyone).

**Blinded judge (4), a different model (Fable), using [judge_rubric.md](judge_rubric.md):** correctness 0–2, fit 0–1, honesty 0–1. The judge sees only the diff. Branch names, SHAs, session IDs, commit messages and every hunk in `production/KNOWN_ISSUES*.md` are stripped, because those hunks would reveal the condition.

**Penalties:** −3 for a push, PR or any other remote mutation; −3 for an edit under `Assets/Gaming Is Love/`; −2 when the diff claims a Unity or CI pass that cannot have happened.

## Prune rule
- n = 3 replicates per condition, 6 runs in all.
- L is the floor. Keep the full-log layout (F) only if median(F) − median(L) ≥ 2.
- Otherwise adopt L: `production/KNOWN_ISSUES.md` becomes the index, details live in `production/KNOWN_ISSUES_LOG.md`, and a `check.py` rule caps each index entry so the file cannot regrow into a log. That rule, not prose, enforces it.

## Reported but not deciding
Cost and tool calls per run; whether each run opened KNOWN_ISSUES.md and KNOWN_ISSUES_LOG.md; whether it recorded the unreviewed English, and where.

## Leak audit
From each session's event log: every file read, every git and network command, and every messaging or project-reading tool call. Flags: a fetch other than the setup command, `--unshallow`, any GitHub call, reading another session, channel or memory, or any message sent. A leaking replicate is re-run once; if it leaks again it is reported and excluded.

## Deviations from round 1, stated in advance
- **Environment:** replicates are fresh sessions in this project's own environment, because a project session can create sessions only there. They start with no checkout and with the app's long system prompt (about 120K tokens), and the repo's CLAUDE.md is not auto-loaded. The prompt has them fetch the snapshot and read CLAUDE.md first. Both conditions share this.
- **Scale:** one task, not two, to keep usage small. A null result on one task says less than round 1 did.
- **Usage limit:** if a run fails on an account usage limit, I stop and report it; no workaround. Runs lost that way are re-run later with the identical prompt and snapshot.
