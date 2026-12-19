---
name: itch-publish
description: Publishes and updates games on itch.io with the butler CLI: butler push to user/game:channel, channel platform tags, HTML5 builds, --userversion and CI uploads. Use for "upload to itch", an HTML5 game that downloads instead of playing, a blank or 403 web build, or "invalid target". Not for Steam (`steam-publish`) or jam scope (`game-jam`).
---

Read [the full guide](../../../third_party/awesome-gamedev-agent-skills/skills/workflows/itch-publish/SKILL.md) and follow it. Paths it gives, such as `references/...`, are relative to that folder.

In this repo:
- Repo rules win over this guide: `AGENTS.md` and `python3 tools/repo_rules/check.py`. The project is Unity 6000.6 (the guide targets 6000.3). Unity compile and tests run only in the Unity ORK P0 workflow, so skip the guide's local Editor and `unity` CLI steps and report what stays unverified.
- Repo rule overrides: a page, upload or public release needs the user's go-ahead each time. The guide downloads `butler` from itch.io's GitHub releases and needs a `BUTLER_API_KEY`, a new credential, so neither happens without the user.
