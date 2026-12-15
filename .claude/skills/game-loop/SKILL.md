---
name: game-loop
description: Builds a complete playable game from a short idea, or keeps playing and improving an existing game autonomously. Use for "make me a game", "surprise me with a game", Game Loop, or repeated build, playtest and polish requests in any engine. Not for coding an update/render loop, one focused fix, a throwaway prototype (prototype-fast) or browser QA alone (web-game-playtest).
---

Read [the full guide](../../../third_party/awesome-gamedev-agent-skills/skills/workflows/game-loop/SKILL.md) and follow it. Paths it gives, such as `references/...`, are relative to that folder.

In this repo:
- Repo rules win over this guide: `AGENTS.md` and `python3 tools/repo_rules/check.py`. The project is Unity 6000.6 (the guide targets 6000.3). Unity compile and tests run only in the Unity ORK P0 workflow, so skip the guide's local Editor and `unity` CLI steps and report what stays unverified.
- Repo rules override its autonomy: improve the existing game only, keep the canon (`STORY_OUTLINE.md`, BASELINE's decided items) and never promote provisional items, one change per branch and PR. Unity runs only in CI, so never claim a playtest you could not run; record gaps in `production/KNOWN_ISSUES.md`. `game_loop.py` is standard-library Python with no network; keep its journal outside the repo. No schedulers or paid jobs.
