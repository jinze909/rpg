---
name: ai-behavior-trees-utility-ai
description: Engine-neutral behavior tree and utility AI code for NPCs in any language: Blackboard, reactive composites, decorators and response-curve scoring. Use when an enemy keeps chasing after losing sight, restarts its action every frame or flip-flops between choices. Not for FSMs, steering or pathfinding (`game-ai`) or Unreal BT, EQS and StateTree (`unreal-behavior-trees`).
---

Read [the full guide](../../../third_party/awesome-gamedev-agent-skills/skills/disciplines/ai-behavior-trees-utility-ai/SKILL.md) and follow it. Paths it gives, such as `references/...`, are relative to that folder.

In this repo:
- Repo rules win over this guide: `AGENTS.md` and `python3 tools/repo_rules/check.py`. The project is Unity 6000.6 (the guide targets 6000.3). Unity compile and tests run only in the Unity ORK P0 workflow, so skip the guide's local Editor and `unity` CLI steps and report what stays unverified.
- Field and NPC AI only: ORK owns combat decisions. Write plain C# under `Assets/Game/Runtime`, tests under `Assets/Game/Tests` with `[Test]`; ask before adding a behavior-tree package such as `com.unity.behavior`.
