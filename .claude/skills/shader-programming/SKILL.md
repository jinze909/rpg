---
name: shader-programming
description: Engine-neutral shader technique in GLSL with HLSL equivalents: how dissolve, outline, fresnel rim and post effects work, and porting GLSL to HLSL. Use when the math of an effect is the question, or for specks or mobile shimmer. To write a shader in one engine, its skill alone is enough (`godot-shaders`, `threejs-materials-lighting`, `pixijs-rendering`). Not for particles (`unreal-niagara`).
---

Read [the full guide](../../../third_party/awesome-gamedev-agent-skills/skills/disciplines/shader-programming/SKILL.md) and follow it. Paths it gives, such as `references/...`, are relative to that folder.

In this repo:
- Repo rules win over this guide: `AGENTS.md` and `python3 tools/repo_rules/check.py`. The project is Unity 6000.6 (the guide targets 6000.3). Unity compile and tests run only in the Unity ORK P0 workflow, so skip the guide's local Editor and `unity` CLI steps and report what stays unverified.
- The project renders with URP 2D (`Assets/Game/Rendering/URP2D`): write URP HLSL or Shader Graph and keep pixel art crisp (16 PPU, Point filter, `pixel` check). HDRP is deferred (`packages` check). The `glslangValidator` and `naga` checks are optional local tools, not installed here.
