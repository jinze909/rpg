---
name: unity-physics
description: Unity 6.3 LTS dynamic bodies in 3D and 2D. Use for Rigidbody and Rigidbody2D forces, linearVelocity, triggers, the layer collision matrix and raycasts. For a TilemapCollider2D problem start with `unity-tilemap-2d`. Not for general tunnelling trade-offs (`physics-tuning`) or pathfinding (`unity-navmesh`).
---

Read [the full guide](../../../third_party/awesome-gamedev-agent-skills/skills/unity/unity-physics/SKILL.md) and follow it. Paths it gives, such as `references/...`, are relative to that folder.

In this repo:
- Repo rules win over this guide: `AGENTS.md` and `python3 tools/repo_rules/check.py`. The project is Unity 6000.6 (the guide targets 6000.3). Unity compile and tests run only in the Unity ORK P0 workflow, so skip the guide's local Editor and `unity` CLI steps and report what stays unverified.
- The game uses 2D physics only. ORK owns combat, so physics never decides hits or damage.
