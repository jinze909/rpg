# awesome-gamedev-agent-skills (vendored subset)

- Upstream: https://github.com/gamedev-skills/awesome-gamedev-agent-skills
- Pinned commit: `b673603e9cbb12c02bf8efe8f21881bbfeeae2e5` (2026-12-15). Apache-2.0; see `LICENSE` and `NOTICE`.
- The `skills/` folders here are byte-for-byte copies at that commit, minus the Codex `agents/` files. Not modified.
- Claude Code loads them through the short wrappers in `.claude/skills/<name>/SKILL.md` (kept under the repo's skill size budget), which add the repo rules that override each guide.

## Included (17)
unity-csharp-scripting, unity-input-system, unity-animation, unity-tilemap-2d, unity-physics, unity-scriptableobjects, unity-build-pipeline, unity-build-size, game-ui-ux, dialogue-systems, game-feel, camera-systems, audio-design, level-design, performance-optimization, create-game-assets, rpg.

## Bundled scripts (none run on install; none run in CI)
- **unity-csharp-scripting:** `check_unity_project.py` reads `.meta` files, scenes, prefabs and `.cs` files and reports GUID and missing-script problems; `check_test_results.py` reads a Unity NUnit XML file. Standard-library Python, read-only, no network.
- **unity-build-size:** `check_unity_build_size.py` reads import settings, audio, textures and glTF headers; `build_report.py` reads the Build Report in an Editor log. Standard-library Python, read-only, no network. Its fix lines and `references/gltf-textures.md` suggest `npx @gltf-transform/cli@4`, which downloads that tool from npm when someone runs it.
- **create-game-assets:** `asset_report.py` reads images and reports size, alpha and colour count; `build_preview_sheet.py` writes one contact-sheet image to the `--out` path. Both need Pillow (`>=10,<14`), installed from PyPI with `uv run` or `pip install -r scripts/requirements.txt`.
- **performance-optimization:** `assets/frame_stats.gd` is a Godot script; it does not apply to this project.

## Left out
- **save-systems:** tells you to write save files yourself; ORK/Makinom own saves and runtime code never writes files (`filewrites` check).
- **unity-navmesh:** NavMesh bakes 3D geometry and needs the AI Navigation package, which the project does not have; for a 2D tile game it would point NPC chase and patrol work at the wrong tool.
- **router:** routes to the full 83-skill set (most not installed here) and to autonomous Game Loop; the skill line in `AGENTS.md` does the routing instead.
- Godot, Unreal, Roblox, web, Ebitengine and other engines; other genres; workflows (game-loop, game-jam, publishing, game-docs, prototype-fast); game-ai, behavior trees, procedural-gen, shaders, physics-tuning, input-systems, game-visuals.

## Updating
Copy the same folders from a newer upstream commit, read every changed file first, update the pin above, and keep each wrapper's description in step with the upstream `description:`.
