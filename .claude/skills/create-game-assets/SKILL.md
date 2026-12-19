---
name: create-game-assets
description: Plans, generates or sources, and validates consistent game art: style guides, sprites, pixel art, tilesets, icons and textures, with QA and licence records. Use when making or AI-generating game art, fixing fake transparency, or checking Steam AI disclosure. Not for engine import (`godot-tilemap`, `godot-animation`, `unity-tilemap-2d`), UI layout (`game-ui-ux`) or sound (`audio-design`).
---

Read [the full guide](../../../third_party/awesome-gamedev-agent-skills/skills/disciplines/create-game-assets/SKILL.md) and follow it. Paths it gives, such as `references/...`, are relative to that folder.

In this repo:
- Repo rules win over this guide: `AGENTS.md` and `python3 tools/repo_rules/check.py`. The project is Unity 6000.6 (the guide targets 6000.3). Unity compile and tests run only in the Unity ORK P0 workflow, so skip the guide's local Editor and `unity` CLI steps and report what stays unverified.
- World art is strict pixel art at 16 PPU with Point filtering (`pixel` check); UI art under a `UI/` folder is exempt. No paid image services (standing user decision). Its two scripts need Pillow from PyPI; `build_preview_sheet.py` writes the sheet to `--out`, so keep that path outside `Assets/`. Record each asset's source and licence.
