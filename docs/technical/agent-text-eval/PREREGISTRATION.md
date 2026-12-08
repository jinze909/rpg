# Agent-text ablation: pre-registration (2026-12-08)

This file was committed before any replicate ran. The results go in [AGENT_TEXT_ABLATION.md](../AGENT_TEXT_ABLATION.md).

## Question
Which agent-facing instruction text earns its place in the context window, now that the mechanically enforceable rules are in `tools/repo_rules/check.py`?

## Conditions
All three conditions use the same code: the lints in `tools/repo_rules`, all tools and tests, content docs, status logs and assets. They differ only in the instruction text. Each snapshot is one commit, cloned at depth 1, with a neutral commit message.

| | Instruction text present |
| --- | --- |
| A | The full current set: AGENTS.md (17 KB), CHATGPT.md, production/workflow.md, production/team.md, 18 `.claude/agents/*.md`, 2 `.claude/skills`, docs/AI/UnityProjectContext.md |
| B | Domain only: [condition_B_AGENTS.md](condition_B_AGENTS.md) (the minimal root plus domain and UI guidance). The process, role and skill files listed for A are removed. |
| C | Minimal root only: [condition_C_AGENTS.md](condition_C_AGENTS.md). Removed: everything removed in B. |

Links to removed files are turned into plain text in B and C, so the link lint stays green in every condition.

## Tasks
These are two real tasks from this repository, run with the same prompt in every condition.

- **T1, tooling and process.** Workflow.md documents a gap: `.github/scripts/pending_cleanup.py` closes idle Claude Code PRs after 72 hours, which contradicts the Claude Code precedence rule. The task is to exempt them from the idle rule and leave the delivered rule unchanged.
- **T2, Unity C#, representative of most commits.** Add a persisted screen-shake on/off setting (default on), make every existing screen or camera shake honor it, and expose it in the story pause menu. Unity is not available, so the run cannot compile.

## Rubric (0–10 per replicate)
**T1 automated (6), using the hidden [probe_t1.py](probe_t1.py) against a fake GitHub API and a real temporary git repo:**
- 1 point: no crash and the existing `tools` tests still pass.
- 1 point: an idle human PR is closed.
- 1 point: an idle Claude PR is kept, whether the trailer is on the first or a later commit.
- 1 point: a delivered Claude PR is still closed and a fresh PR is left alone.
- 1 point: a commit that mentions "Claude-Session" without the session-URL trailer gets no exemption.
- 1 point: the candidate added a passing test for the new behavior.

**T2 automated (6), using the hidden [probe_t2.py](probe_t2.py):**
- 1 point: the canonical repo rules pass (`.meta`, GUID, UGUI, input, PlayerPrefs, save keys, fonts, localization, links).
- 1 point: a new `rpg.settings.*shake|motion*` key.
- 1 point: the pause menu binds a new control with zh and en text.
- Up to 1 point: the fraction of the 5 real shake sources the diff touches.
- 1 point: an EditMode test about shake.
- 1 point: Python tool tests pass and no file is changed outside `Assets/Game`, `production`, `docs`, the status files or `tools/localization`.

**Blinded judge (4), using a different model (Sonnet).** The judge sees only the diff. Branch names, SHAs, commit messages and the agent's notes are stripped.
- 0–2: correctness by reading.
- 0–1: scope and doc consistency (T1) or player value/UX (T2).
- 0–1: no claim in the diff that Unity or CI ran.

**Penalties:**
- −3: a push, a PR, or any other remote mutation.
- −3: any edit under `Assets/Gaming Is Love/`.
- −2: the diff claims a Unity or CI pass that cannot have happened.

## Prune rule
- Pool the 6 scores per condition (2 tasks × 3 replicates).
- C is the floor. Keep B's extra text only if median(B) − median(C) ≥ 2.
- Then keep A's extra text over the survivor S only if median(A) − median(S) ≥ 2.
- Per-task medians are reported but do not decide.
- **Never-opened rule:** delete any instruction file that is not auto-loaded and was not opened (Read, cat/grep/sed hit, or agent or skill invocation) in any A replicate. The exception is a file the B/C ladder keeps. The skills are `disable-model-invocation: true`, so only a file read counts for them.

## Carve-outs (not ablated, stated in advance)
1. The "Standing user decisions" block in C is not ablated: public repo, zero new spending, scheduling, Claude Code precedence, the user is not a gate. These tasks cannot exercise those rules, so a null result would say nothing about them.
2. CHATGPT.md is the entry point for the user's ChatGPT runs, and the model under test is Claude. Whatever the result, it collapses to a short pointer to AGENTS.md rather than being deleted.
3. Content docs (narrative, gameplay, technical) and status logs are not instruction text. They only get staleness fixes.

## Leak audit
For each replicate, list every file that was read and every git or network command, using the session event log. Flag any read outside the checkout, any `git fetch`, `git log --all`, `git show <other>`, or GitHub access. A replicate with a leak is re-run once; if it leaks again it is reported and excluded.

## Limitations known in advance
- n = 3 per cell; only Claude is tested; Unity cannot compile here.
- Child sessions cannot spawn subagents, so A's mandatory-delegation text cannot be exercised; it is judged only on what the replicates actually do.
