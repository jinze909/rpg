---
name: camera-systems
description: Builds game camera rigs with engine-neutral math, Godot and Cinemachine 3 examples. Use for 2D follow, deadzones, look-ahead, orbit, first-person look, split-screen, jitter, bounds, clipping, or applying a shake offset on top of Camera2D follow. Not for shake timing, intensity and hit-stop (`game-feel`) or physics timestep jitter (`physics-tuning`).
---

Read [the full guide](../../../third_party/awesome-gamedev-agent-skills/skills/disciplines/camera-systems/SKILL.md) and follow it. Paths it gives, such as `references/...`, are relative to that folder.

In this repo:
- Repo rules win over this guide: `AGENTS.md` and `python3 tools/repo_rules/check.py`. The project is Unity 6000.6 (the guide targets 6000.3). Unity compile and tests run only in the Unity ORK P0 workflow, so skip the guide's local Editor and `unity` CLI steps and report what stays unverified.
- `RpgCameraRig` is the only camera controller (`camera` check): change it rather than adding Cinemachine or Pixel Perfect cameras elsewhere.
