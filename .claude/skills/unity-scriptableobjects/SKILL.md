---
name: unity-scriptableobjects
description: Unity 6.3 LTS data and decoupling with ScriptableObjects: CreateAssetMenu config assets, shared runtime variables, event channels and .asset files made from code. Use for replacing singletons, data-driven items or cards, or values that persist after leaving Play mode. Not for saving progress (`save-systems`) or Godot Resources (`godot-resources`).
---

Read [the full guide](../../../third_party/awesome-gamedev-agent-skills/skills/unity/unity-scriptableobjects/SKILL.md) and follow it. Paths it gives, such as `references/...`, are relative to that folder.

In this repo:
- Repo rules win over this guide: `AGENTS.md` and `python3 tools/repo_rules/check.py`. The project is Unity 6000.6 (the guide targets 6000.3). Unity compile and tests run only in the Unity ORK P0 workflow, so skip the guide's local Editor and `unity` CLI steps and report what stays unverified.
- ORK owns combatants, items, equipment, quests and saves: never model those as ScriptableObjects; use them only for game-owned config. `check.py` already covers `.meta` and GUIDs; the guide's `check_unity_project.py` (in unity-csharp-scripting) is an optional read-only extra.
