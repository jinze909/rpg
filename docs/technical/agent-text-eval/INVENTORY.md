# Agent-facing text inventory (claim level)

Companion to [the ablation report](../AGENT_TEXT_ABLATION.md). Baseline: `codex/dev` `d9193ea5` (2026-12-08), before this work. "Now" is this branch.

**Scope.** Every Markdown/text file an agent could be pointed at: root instructions, `.claude/` role and skill files, architecture/spec docs, status logs, canon and licences. There were **no** Cursor rules (`.cursor/`, `.cursorrules`), Copilot instructions (`.github/copilot-instructions.md`), Windsurf, Cline or Gemini files at the baseline; `check.py` does not need a rule for them.

**Classes.** RS = restates code or types (delete). EN = mechanically enforceable (now a check; prose deleted). JU = irreducible judgment (kept only if concise and, for instructions, only if it survived the ablation). ST = stale or historical (deleted or fixed).

## 1. Every file

| File | Bytes at `d9193ea5` | Bytes now | Type | Disposition |
| --- | ---: | ---: | --- | --- |
| .claude/skills/dev-story/SKILL.md | 1,367 | deleted | instruction | Deleted: never opened in any run |
| .claude/skills/story-done/SKILL.md | 1,273 | deleted | instruction | Deleted: never opened in any run |
| AGENTS.md | 17,262 | 2,242 | instruction | Shrunk (ablation: C kept, A and B failed the prune rule); see claim table |
| AI2-STATUS.md | 10,616 | 10,464 | status / evidence log | Kept; stale PR table and role references fixed |
| BACKLOG.md | 10,267 | 10,172 | status / evidence log | Kept; pre-rename names, deleted-role and anchor references fixed |
| CHATGPT.md | 11,234 | 244 | instruction | Pointer to AGENTS.md (carve-out) |
| CLAUDE.md | 11 | 11 | instruction | Kept; `budget` pins it to `@AGENTS.md` |
| ProjectSettings/ProjectVersion.txt | 83 | 83 | data (read by tools) | Kept (`versions` reads ProjectVersion.txt) |
| README.md | 7,524 | 7,455 | readme | Kept; development section rewritten, dead links removed |
| docs/AI/UnityProjectContext.md | 8,388 | deleted | status / evidence log | Deleted: stale snapshot, never opened in any run |
| docs/CLAUDE_CODE_GAME_STUDIOS_LICENSE.txt | 1,066 | 1,066 | license | Kept (licence notice; now unreferenced, see KNOWN_ISSUES AGENT-TEXT-001) |
| docs/gameplay/BASELINE.md | 7,801 | 7,775 | design spec (canon) | Kept; strict-pixel import enforced by `pixel`; camera owner by `camera` |
| docs/gameplay/COMBAT_LOCKBREAK_AND_OBJECTIVES.md | 4,763 | 4,763 | design spec (canon) | Kept (design canon; runtime rules covered by Unity tests) |
| docs/gameplay/FIRST_PLAYABLE.md | 12,560 | 12,560 | design spec (canon) | Kept (design canon; runtime rules covered by Unity tests) |
| docs/gameplay/WORLD_500X_EXPANSION_PLAN.md | 13,231 | 13,185 | design spec (canon) | Kept; red lines enforced by `redlines`/`metanewline`; stale file name fixed by `coderefs` |
| docs/licenses/THIRD_PARTY_NOTICES.md | 794 | 794 | license | Kept |
| docs/licenses/fusion-pixel-font-OFL.txt | 4,555 | 4,555 | license | Kept |
| docs/narrative/BANTER_LINES.md | 5,178 | 5,178 | canon content | Kept (story canon; `lint_scripts.py` + `links`) |
| docs/narrative/CHARACTERS.md | 18,581 | 18,581 | canon content | Kept (story canon; `lint_scripts.py` + `links`) |
| docs/narrative/EDITING_RULES.md | 4,514 | 3,304 | instruction (narrative process) | Pruned: lint rules point at `lint_scripts.py`; finished rollout removed; pending decisions kept |
| docs/narrative/HANDOFF_FOR_CODEX.md | 13,335 | 12,313 | instruction (narrative process) | Pruned: §四 1–2 point at checks; §九 (repeated §四 and AGENTS.md) removed |
| docs/narrative/NARRATIVE_FACTS.md | 18,758 | 18,758 | canon content | Kept (story canon; `lint_scripts.py` + `links`) |
| docs/narrative/NARRATIVE_GUIDE.md | 22,276 | 22,276 | canon content | Kept (story canon; `lint_scripts.py` + `links`) |
| docs/narrative/OPEN_QUESTIONS.md | 8,039 | 8,039 | canon content | Kept (story canon; `lint_scripts.py` + `links`) |
| docs/narrative/PITCH_AND_HOOK.md | 9,445 | 9,445 | canon content | Kept (story canon; `lint_scripts.py` + `links`) |
| docs/narrative/REGIONAL_STORIES.md | 15,198 | 15,198 | canon content | Kept (story canon; `lint_scripts.py` + `links`) |
| docs/narrative/ROSTER_CASES.md | 13,523 | 13,523 | canon content | Kept (story canon; `lint_scripts.py` + `links`) |
| docs/narrative/STORY_OUTLINE.md | 55,389 | 55,389 | canon content | Kept (story canon; `lint_scripts.py` + `links`) |
| docs/narrative/VALIDATION_PLAN.md | 25,637 | 25,637 | canon content | Kept (story canon; `lint_scripts.py` + `links`) |
| docs/ork-integration.md | 3,447 | 3,447 | status / evidence log | Kept as provenance record (cited by KNOWN_ISSUES ENG-003) |
| docs/technical/LOCALIZATION_MIGRATION.md | 20,283 | 6,907 | architecture / tech spec | Pruned: 220-line inventory replaced by `inline_copy_inventory.py`; recipe kept; "rebase" fixed |
| docs/technical/MIGRATION_STAGE_BRANCHES.md | 7,969 | deleted | status / evidence log | Deleted: all 11 branch links dead |
| docs/technical/MODERNIZATION_VERIFIED_STATUS.md | 7,801 | 7,721 | status / evidence log | Kept as dated evidence; renamed file citation fixed |
| docs/technical/MODERN_2D_RPG_STACK.md | 24,878 | 11,292 | architecture / tech spec | Pruned: inventories, finished roadmap, link list removed; constraints, recipe, definition of done kept |
| docs/unity-p0-ci.md | 5,381 | 1,530 | architecture / tech spec | Pruned to the judgment calls; behaviour lives in the workflows and tools |
| licenses/ZCOOLQingKeHuangYou-OFL.txt | 4,419 | 4,419 | license | Kept |
| production/KNOWN_ISSUES.md | 24,183 | 25,904 | status / evidence log | Kept; new entries for this work |
| production/ci/p0-mode.txt | 7 | 7 | data (read by tools) | Kept |
| production/session-state/active.md | 4,736 | deleted | status / evidence log | Deleted: superseded third status source |
| production/stories/001-ork-bootstrap.md | 1,701 | 1,701 | status / evidence log | Kept; pre-rename names fixed |
| production/stories/002-soundwell-signal.md | 3,407 | 3,406 | status / evidence log | Kept; pre-rename names fixed |
| production/stories/003-soundwell-turn-rescue.md | 5,414 | 5,414 | status / evidence log | Kept; pre-rename names fixed |
| production/team.md | 4,756 | deleted | instruction | Deleted (roster of the deleted role files) |
| production/workflow.md | 14,455 | deleted | instruction | Deleted (part of A; failed the prune rule). Cleanup rules live in `pending_cleanup.py` |
| tools/refactor/README.md | 6,786 | 6,958 | architecture / tech spec | Kept (tool docs); key domains now enforced by `savekeys` |
| .claude/agents/*.md (18 files) | 16,924 | deleted | instruction | Deleted: 16 never invoked; lead-programmer and qa-lead invoked only in condition A, which failed the prune rule |
| docs/narrative/SCENE_SCRIPT_*.md (29 files) | 417,441 | 417,441 | canon content | Kept; format enforced by `lint_scripts.py --require-complete` |
| **Total (92 files)** | **896,656** | **779,018** | | |

## 2. Root instructions: AGENTS.md (17,262 B → 2,242 B)

| # | Claim (abridged) | Class | Now |
| --- | --- | --- | --- |
| 1 | Fun comes first; state what the player does, discovers or cares about; automation does not prove fun | JU | Kept (one line) |
| 2 | Narrative canon is STORY_OUTLINE.md and companions | JU | Kept ("Canon") |
| 3 | Never restore superseded drafts | EN | `narrative` |
| 4 | Narrative P0, technical P0 and Unity S00 are distinct; preserve midpoint reunion etc. | JU | Lives in STORY_OUTLINE/HANDOFF; dropped from root (B text, failed rule) |
| 5 | Read gameplay BASELINE before gameplay work; keep decided/provisional/unvalidated | JU | Kept ("Canon") |
| 6 | Resolve live dev HEAD; read AI2-STATUS, BACKLOG, team roster before editing | JU | Dropped (A text; no score gain) |
| 7 | Follow studio workflow: producer/specialists/lead-programmer/qa-lead | JU | Deleted (A failed the rule) |
| 8 | ORK/Makinom/Unity ownership; one place per state | JU | Kept ("Ownership") |
| 9 | G1 uses UGUI and SpriteRenderer/Tilemap | EN | `ugui`, `tmp` |
| 10 | Keep asset GUIDs; commit assets with `.meta` | EN | `meta`, `guid`, `metanewline`, `--base` GUID stability |
| 11 | Licensed dependencies stay out of Git unless the licence allows | JU | Covered by `tools/verify_ork.py` provenance + KNOWN_ISSUES ENG-003; dropped from root |
| 12 | Land on dev by fast-forward to the verified SHA; merge dev in if it moved; merge commit if it moves again; never squash/rebase/cherry-pick | JU | Kept ("Git"); the merge-commit clause was restored after the ablation |
| 13 | Superseded dev runs are not evidence | RS | `tools/supersede_dev_run.py`; one line in unity-p0-ci.md |
| 14 | Keep the repo public; public ≠ redistribution rights | JU | Kept (standing decisions) |
| 15 | User manages scheduling; do not change schedules | EN | `schedules` |
| 16 | User works from ChatGPT; follow CHATGPT.md | ST | CHATGPT.md is now a pointer |
| 17 | Claude Code precedence (who, conflicts, MUST/MAY lists) | JU | One standing-decision line (carve-out; not ablated) |
| 18 | Mandatory subagent delegation, five stages, availability rules | JU | Deleted (A failed the rule; delegation cost 1.8–1.95× with no score gain) |
| 19 | Full-scale explorable maps; UI must not cover the world; no duplicated titles; no debug-text walls | JU | Dropped from root (B text, failed rule); screenshot review stays in MODERN_2D_RPG_STACK §2.1 step 6 |
| 20 | No poster-style display fonts (ZCOOL) | EN | `fonts` |
| 21 | Framework changes allowed after isolated validation | JU | MODERN_2D_RPG_STACK §1.1 |
| 22 | User is not a playtest/review gate; record unknowns in KNOWN_ISSUES | JU | Kept (standing decisions) |
| 23 | Merge ready candidates before governance work; reuse evidence only for identical SHA | JU/RS | Reuse rules in `tools/reuse_unity_evidence.py`; priority dropped |
| 24 | Prefer official free packages; defer Addressables/ECS/HDRP | EN | `packages` |
| 25 | No paid services or extra CI spend | JU | Kept (standing decisions) |
| 26 | CI queue blocks only that SHA; no fake activity | JU | Dropped (A text) |
| 27 | No fixed M1–M11-before-story priority | ST | Kept in MODERN_2D_RPG_STACK §5 / BACKLOG |
| 28 | One fix = one `codex/pending/*` branch = one PR; reuse PRs; close on landing | JU | Kept ("Git") |
| 29 | Automatic cleanup rules (delivered, 72 h idle, closed, 48 h archive) | RS | `.github/scripts/pending_cleanup.py` docstring |
| 30 | Migration stage index is historical | ST | Index deleted |
| 31 | Run `check.py` and the unit tests before every commit | JU | Kept (the only process rule the checks need) |

## 3. Other instruction files

| File | Claims | Class | Now |
| --- | --- | --- | --- |
| CHATGPT.md (11,234 B) | Same rules as AGENTS.md in Chinese: product, sources, framework, candidates and merging, CI handoff, acceptance, relay | RS (duplicates AGENTS.md) | 244 B pointer |
| production/workflow.md (14,455 B) | Zero-cost gate, framework validation, autonomous verification, Prepare/Implement/Verify/Handoff, same-SHA acceptance, merge-to-dev steps, CI-running rule, task selection, branch cleanup | JU (process) + RS (cleanup = `pending_cleanup.py`, same-SHA = `collect_unity_p0.py`) | Deleted with condition A; same-SHA and merge rules survive as AGENTS.md "Git" |
| production/team.md (4,756 B) | 18-role roster | RS (= `.claude/agents/`) | Deleted |
| .claude/agents/*.md (18) | Role prompts (scope, review checklists) | JU | Deleted: never opened except two in A |
| .claude/skills/dev-story, story-done | "Follow workflow.md; select roles; update story/AI2-STATUS/BACKLOG" | RS (restate workflow.md/AGENTS.md) | Deleted: never opened |
| docs/narrative/EDITING_RULES.md | Two-layer format; who writes what | JU | Kept |
| | Lint rules 1–8 (meta-talk, tags, backticks, chapter terms, 12 %, 2000/1500 chars, dialogue exemption, registered facts) | RS (`lint_scripts.py` docstring and code) | Pointer to the script |
| | Why (39 % rule text etc.) and rollout order | ST | One sentence; rollout deleted (done 2026-12-01) |
| | Five branch-reduction proposals | JU (pending user decision) | Kept |
| docs/narrative/HANDOFF_FOR_CODEX.md | §四 1–2: import done; keep files/links/chapter numbering | EN | `narrative`, `links`, `lint_scripts.py --require-complete` |
| | §四 3–6: evidence boundaries, facts are suggestions, no new lore | JU | Kept |
| | §九 relay prompt | RS (repeats §四 and AGENTS.md "Canon") | Deleted |

## 4. Architecture and spec docs

| File | Restates code (deleted) | Enforceable (now a check) | Judgment (kept) | Stale (fixed) |
| --- | --- | --- | --- | --- |
| MODERN_2D_RPG_STACK.md (24,878 → 11,292 B) | §2.1 package/tech inventory (manifest, ProjectSettings); §2.3 atlas tables (`RpgWorldSpriteAssetsTests`); `Sprite.Create` table with line numbers; M10 marker table (`ProfilerMarkerHotPathTests`); M11 profile table (`RpgBuildProfilesSetup.Validate`); §3 roadmap (all installed); §6 link list | UGUI only `ugui`; no TMP `tmp`; deferred packages `packages`; one camera controller `camera`; no legacy input `input`; no schedules `schedules`; line citations `coderefs` | §1 constraints; §2.1 area recipe; §4 definition of done; §5 priority decision; how to read Profiler markers | `EchoWellView.cs:177` line drift (table removed) |
| LOCALIZATION_MIGRATION.md (20,283 → 6,907 B) | Per-file inventory (now `tools/localization/inline_copy_inventory.py`; claimed 2,310 lines/142 files, actual 3,034/160); batch histories (the JSON files) | Key shape, `{N}`-only placeholders with en/zh parity `localization`; batch JSON = tables `locsources`; literal keys exist `lockeys`; unique ids `localization` | Recipe; what is not UI copy; deliberately inline strings; id-collision handling | "rebase" → merge; five `m06.hud.prompt.*` batch values carried a prefix the code adds |
| unity-p0-ci.md (5,381 → 1,530 B) | Lanes, modes, image pin, story-frames ref, reuse/supersede logic, retention, licence method (all in the workflows and tools) | No new schedules `schedules` | Only final-SHA `verify` counts; how to fetch story frames; tests ≠ player input; queues are normal | #2078 queue history |
| MODERNIZATION_VERIFIED_STATUS.md | `passed-clean-candidate` | — | "merged ≠ closed ≠ experienced" | renamed `SoundwellMemoryProbe` → `EchoWellMemoryProbe.cs` (found by `coderefs`) |
| tools/refactor/README.md | Flags, check list (in `rename_runtime.py`) | Key domains `savekeys` | Which domain a new key belongs in; never hand-edit the rename commit | — |
| docs/gameplay/BASELINE.md | — | 16 PPU / Point / no mipmap / no lossy compression `pixel`; single camera `camera` | Everything else (design canon) | — |
| docs/gameplay/WORLD_500X_EXPANSION_PLAN.md | — | NaN/Infinity guard style, no `[TestCase]` `redlines`; `.meta` final newline `metanewline` | Milestones, acceptance targets (Unity tests) | pre-merge name `RpgWorldOrkIntegrationBridge` → `RpgWorldOrkExplorationBridge.cs` (found by `coderefs`) |
| docs/AI/UnityProjectContext.md | Unity version, ORK hash, build scenes | — | — | Whole file (built-in pipeline, no Input System, private repo): deleted |

## 5. Enforceable claims deliberately not turned into checks

| Claim | Why not |
| --- | --- |
| `manifest.json` changes must come with a `packages-lock.json` change | Only Unity regenerates the lock; a cloud agent without Unity could not comply. The Unity P0 `prepare` job writes it back. |
| Never remove a Shared localization key | Replaced by `lockeys` (code never asks for a missing literal key), which catches the harm without a `--base` diff. |
| Versions quoted in docs equal `manifest.json` | The version quotes were deleted instead. |
| A `<file>.cs:N` citation names a line containing the cited token | Docs rarely say which token; `coderefs` checks the file exists and the line is in range. |
| Runtime behaviour claims (chunk limits, fast travel unlock, combat intent truthfulness) | Need the Unity runtime; they are Unity EditMode/PlayMode tests, run only by "Unity ORK P0". |
