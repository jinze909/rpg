---
name: dialogue-systems
description: Implements branching dialogue in Ink, Yarn Spinner or JSON. Use for conversation trees, choices, conditions, variables, localization IDs, bark triggers, .ink or .yarn files, or dead ends. Not for writing lines of dialogue alone, visual-novel backlog and skip (`visual-novel`), quests (`rpg`) or text box widgets (`game-ui-ux`).
---

Read [the full guide](../../../third_party/awesome-gamedev-agent-skills/skills/disciplines/dialogue-systems/SKILL.md) and follow it. Paths it gives, such as `references/...`, are relative to that folder.

In this repo:
- Repo rules win over this guide: `AGENTS.md` and `python3 tools/repo_rules/check.py`. The project is Unity 6000.6 (the guide targets 6000.3). Unity compile and tests run only in the Unity ORK P0 workflow, so skip the guide's local Editor and `unity` CLI steps and report what stays unverified.
- Makinom owns story schematics; scenes show lines through `RpgDialoguePager` and choices through `RpgStoryChoiceCardView`, with text in the localization tables. Never add Ink, Yarn or a new runner: use the guide for graph checks such as dead ends, line IDs and costs on the choice. Story canon is `docs/narrative/STORY_OUTLINE.md`.
