---
name: prototype-fast
description: Tests a game mechanic quickly with a playable prototype, or scopes a vertical slice for a pitch. Use for a throwaway greybox, deciding what needs to be real, or whether to keep a prototype. Not for delivering a finished game (game-loop), jam deadlines (game-jam) or level blockouts (level-design).
---

Read [the full guide](../../../third_party/awesome-gamedev-agent-skills/skills/workflows/prototype-fast/SKILL.md) and follow it. Paths it gives, such as `references/...`, are relative to that folder.

In this repo:
- Repo rules win over this guide: `AGENTS.md` and `python3 tools/repo_rules/check.py`. The project is Unity 6000.6 (the guide targets 6000.3). Unity compile and tests run only in the Unity ORK P0 workflow, so skip the guide's local Editor and `unity` CLI steps and report what stays unverified.
- Repo rule overrides: build experiments in a throwaway scene or folder kept out of shipping content, and add no dedicated minigame or sandbox without the user's go-ahead (BASELINE).
