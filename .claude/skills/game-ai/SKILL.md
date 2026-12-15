---
name: game-ai
description: Designs engine-neutral enemy and NPC AI: picks FSM, behavior tree, utility or GOAP, and builds perception, steering and A* pathfinding. Use for patrol and chase, "find a path to the player", agents stuck on corners or AI that sees through walls. Not for BT or utility code (`ai-behavior-trees-utility-ai`), Unreal AI (`unreal-behavior-trees`) or Unity NavMesh (`unity-navmesh`).
---

Read [the full guide](../../../third_party/awesome-gamedev-agent-skills/skills/disciplines/game-ai/SKILL.md) and follow it. Paths it gives, such as `references/...`, are relative to that folder.

In this repo:
- Repo rules win over this guide: `AGENTS.md` and `python3 tools/repo_rules/check.py`. The project is Unity 6000.6 (the guide targets 6000.3). Unity compile and tests run only in the Unity ORK P0 workflow, so skip the guide's local Editor and `unity` CLI steps and report what stays unverified.
- Use it for field NPCs (patrol, chase, perception); ORK owns battle AI, and `RpgMapPatrolAndEncounterDirector` already drives map patrols. Pathfinding is A* on the 2D tile grid, not NavMesh. Port the Godot snippets to C#.
