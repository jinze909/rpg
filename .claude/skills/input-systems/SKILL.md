---
name: input-systems
description: Engine-neutral input architecture with Godot InputMap code: named actions, stick deadzones, buffered presses and rebinding with conflict checks. Use for controller support or a rebind menu, or a drifting stick, WASD on AZERTY, or a dropped press. Not for coyote time (`platformer`) or Unity and Unreal input assets (`unity-input-system`, `unreal-enhanced-input`).
---

Read [the full guide](../../../third_party/awesome-gamedev-agent-skills/skills/disciplines/input-systems/SKILL.md) and follow it. Paths it gives, such as `references/...`, are relative to that folder.

In this repo:
- Repo rules win over this guide: `AGENTS.md` and `python3 tools/repo_rules/check.py`. The project is Unity 6000.6 (the guide targets 6000.3). Unity compile and tests run only in the Unity ORK P0 workflow, so skip the guide's local Editor and `unity` CLI steps and report what stays unverified.
- Repo rule overrides: input goes through `RpgInputAdapter` (`input` check), and saved rebinds go through ORK/Makinom saves, never file writes or PlayerPrefs (`save` check). Use it for buffering, coyote time, rebinding and accessibility; the Godot code does not apply.
