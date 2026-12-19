---
name: game-ui-ux
description: Designs a game's HUD and menu flow. Use for scaling between screens, readable health bars, accessible controller navigation through submenus, event-driven HUDs and safe areas across devices. For one engine's widgets, layout properties, styling or focus APIs start with `godot-ui-control` or `roblox-ui`. Not for rebinding (`input-systems`) or button feedback (`game-feel`).
---

Read [the full guide](../../../third_party/awesome-gamedev-agent-skills/skills/disciplines/game-ui-ux/SKILL.md) and follow it. Paths it gives, such as `references/...`, are relative to that folder.

In this repo:
- Repo rules win over this guide: `AGENTS.md` and `python3 tools/repo_rules/check.py`. The project is Unity 6000.6 (the guide targets 6000.3). Unity compile and tests run only in the Unity ORK P0 workflow, so skip the guide's local Editor and `unity` CLI steps and report what stays unverified.
- UI is UGUI with UGUI `Text` and the pixel fonts: no UI Toolkit or TextMeshPro (`ugui`, `tmp`, `fonts` checks). Player-facing strings go in the localization tables (`localization` checks).
