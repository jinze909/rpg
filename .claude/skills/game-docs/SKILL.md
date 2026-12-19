---
name: game-docs
description: Writes and maintains a game's design docs: a one-page GDD with a feature index and short feature notes, kept true to the code by a link and status checker. Use for "draft a GDD", "spec out this mechanic", or updating docs after a playtest or code change. Not for building a game when no docs were asked for (`prototype-fast`, `game-jam`), READMEs or level layouts (`level-design`).
---

Read [the full guide](../../../third_party/awesome-gamedev-agent-skills/skills/workflows/game-docs/SKILL.md) and follow it. Paths it gives, such as `references/...`, are relative to that folder.

In this repo:
- Repo rules win over this guide: `AGENTS.md` and `python3 tools/repo_rules/check.py`. The project is Unity 6000.6 (the guide targets 6000.3). Unity compile and tests run only in the Unity ORK P0 workflow, so skip the guide's local Editor and `unity` CLI steps and report what stays unverified.
- Repo rule overrides its layout: canon is `docs/narrative/STORY_OUTLINE.md` and `docs/gameplay/BASELINE.md`, edited in place; keep the decided / provisional / unvalidated split and add no `GDD.md` tree. `check.py` checks doc links; `check_docs.py` is optional and read-only.
