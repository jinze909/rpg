---
name: rpg
description: Designs RPG progression and combat numbers in any engine: stats with a modifier stack, XP curves, damage formulas, items and equipment (slots, rarity, affixes) and quests. Use for a JRPG or Diablo-style looter, or stats wrong after unequipping. Pair with `save-systems` to save characters and inventory. Not for crafting and carry weight (`survival-crafting`) or dialogue (`dialogue-systems`).
---

Read [the full guide](../../../third_party/awesome-gamedev-agent-skills/skills/genres/rpg/SKILL.md) and follow it. Paths it gives, such as `references/...`, are relative to that folder.

In this repo:
- Repo rules win over this guide: `AGENTS.md` and `python3 tools/repo_rules/check.py`. The project is Unity 6000.6 (the guide targets 6000.3). Unity compile and tests run only in the Unity ORK P0 workflow, so skip the guide's local Editor and `unity` CLI steps and report what stays unverified.
- ORK owns stats, combat, items, equipment and quests: use this guide for target numbers and balance tables, and build them in ORK data, not a new stat or quest system. Record new targets in `docs/gameplay/BASELINE.md` as provisional; the user is not a review gate.
