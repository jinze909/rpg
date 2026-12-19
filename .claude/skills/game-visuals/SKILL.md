---
name: game-visuals
description: Turns everyday requests for a game's look into lighting, materials, particles and rendering choices. Use for "make it feel rainy", "sparkles in the air", "wet streets that reflect the signs", light bouncing off walls, cinematic atmosphere, global illumination or ray-traced reflections on a target device. Not for drawing new assets (create-game-assets), shader math (shader-programming), or a known engine API fix such as a broken Niagara emitter (unreal-niagara).
---

Read [the full guide](../../../third_party/awesome-gamedev-agent-skills/skills/disciplines/game-visuals/SKILL.md) and follow it. Paths it gives, such as `references/...`, are relative to that folder.

In this repo:
- Repo rules win over this guide: `AGENTS.md` and `python3 tools/repo_rules/check.py`. The project is Unity 6000.6 (the guide targets 6000.3). Unity compile and tests run only in the Unity ORK P0 workflow, so skip the guide's local Editor and `unity` CLI steps and report what stays unverified.
- Use the URP 2D Renderer and Light 2D; HDRP and ray tracing are deferred (`packages` check). Keep strict pixel art (16 PPU, Point filter); the camera stays with `RpgCameraRig` (`camera` check).
