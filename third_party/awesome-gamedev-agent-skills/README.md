# awesome-gamedev-agent-skills (vendored subset)

- Upstream: https://github.com/gamedev-skills/awesome-gamedev-agent-skills
- Pinned commit: `b673603e9cbb12c02bf8efe8f21881bbfeeae2e5` (2026-12-15). Apache-2.0; see `LICENSE` and `NOTICE`.
- The `skills/` folders here are byte-for-byte copies at that commit, minus the Codex `agents/` files. Not modified.
- Claude Code loads them through the short wrappers in `.claude/skills/<name>/SKILL.md` (kept under the repo's skill size budget), which add the repo rules that override each guide.

## Included (13)
unity-input-system, unity-animation, unity-tilemap-2d, unity-physics, unity-scriptableobjects, game-ui-ux, dialogue-systems, game-feel, camera-systems, audio-design, level-design, performance-optimization, rpg.

## Left out
- **save-systems:** tells you to write save files yourself; ORK/Makinom own saves and runtime code never writes files (`filewrites` check).
- **unity-csharp-scripting, unity-build-size:** their workflows run bundled Python scripts, and unity-build-size also runs `npx` from the network.
- **router:** routes to the full 83-skill set (most not installed here) and to autonomous Game Loop; the skill line in `AGENTS.md` does the routing instead.
- **unity-build-pipeline, unity-navmesh:** no shipping builds or 3D navmesh in this project yet.
- Godot, Unreal, Roblox, web, Ebitengine and other engines; other genres; workflows (game-loop, game-jam, publishing, game-docs, prototype-fast); create-game-assets (bundled scripts), game-ai, behavior trees, procedural-gen, shaders, physics-tuning, input-systems, game-visuals.

## Updating
Copy the same folders from a newer upstream commit, read every changed file first, update the pin above, and keep each wrapper's description in step with the upstream `description:`.
