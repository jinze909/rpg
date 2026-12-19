---
name: procedural-gen
description: Engine-neutral procedural generation in Python with Godot and Unity mappings: seeded RNG, dungeon layouts, wave function collapse, noise terrain and loot tables. Use for a dungeon generator, WFC or Perlin terrain, or seeds that give different maps. Not for roguelike run structure (`roguelike`), deckbuilders (`card-game`) or painting tiles (`godot-tilemap`, `unity-tilemap-2d`).
---

Read [the full guide](../../../third_party/awesome-gamedev-agent-skills/skills/disciplines/procedural-gen/SKILL.md) and follow it. Paths it gives, such as `references/...`, are relative to that folder.

In this repo:
- Repo rules win over this guide: `AGENTS.md` and `python3 tools/repo_rules/check.py`. The project is Unity 6000.6 (the guide targets 6000.3). Unity compile and tests run only in the Unity ORK P0 workflow, so skip the guide's local Editor and `unity` CLI steps and report what stays unverified.
- Repo rule overrides: maps are hand-authored (`docs/gameplay/BASELINE.md`), and large-scale generated content needs the user's go-ahead. Use it for editor-time helpers or seeded variation; any seed or generated state is saved through ORK. Its Python examples are not runtime code.
