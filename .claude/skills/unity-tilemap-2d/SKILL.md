---
name: unity-tilemap-2d
description: Unity 6.3 LTS 2D tilemaps. Use for the Tile Palette, Rule Tiles, runtime SetTile, hex and isometric grids and TilemapCollider2D issues including gaps, characters falling through tiles and Composite Collider setup. Not for level design (`level-design`), algorithms (`procedural-gen`) or Godot tile layers (`godot-tilemap`).
---

Read [the full guide](../../../third_party/awesome-gamedev-agent-skills/skills/unity/unity-tilemap-2d/SKILL.md) and follow it. Paths it gives, such as `references/...`, are relative to that folder.

In this repo:
- Repo rules win over this guide: `AGENTS.md` and `python3 tools/repo_rules/check.py`. The project is Unity 6000.6 (the guide targets 6000.3). Unity compile and tests run only in the Unity ORK P0 workflow, so skip the guide's local Editor and `unity` CLI steps and report what stays unverified.
- World tiles are strict pixel art at 16 PPU with Point filtering (`pixel` check). 2D Tilemap Extras 9.0.1 is already in the manifest; ask before adding any other package.
