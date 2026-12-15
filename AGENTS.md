# RPG — agent instructions

Unity 6 2D party RPG (working title 《归来》/Return) built on ORK Framework 3 and Makinom 2. Fun comes first: state what the player does, discovers or cares about. Green CI or an automated run never proves that something is fun.

## Before every commit
- `python3 tools/repo_rules/check.py` — Unity `.meta`/GUIDs, UGUI-only UI, input and save ownership, fonts, localization tables, version pins, doc links. Fix violations; never weaken a rule to pass.
- `python3 -m unittest discover -s tools -p 'test_*.py'` and the same with `-s tools/narrative`; narrative changes also run `tools/narrative/lint_scripts.py` with the arguments in `.github/workflows/narrative-validation.yml`.
- Unity compile and EditMode/PlayMode tests run only in the "Unity ORK P0" workflow. Report a Unity result only if you saw it for the exact final SHA; otherwise say it is unverified.

## Skills
Before working, read `.claude/skills/<name>/SKILL.md`: code: unity-csharp-scripting; UI: game-ui-ux; dialogue: dialogue-systems; feel: game-feel; camera: camera-systems; input: unity-input-system; audio: audio-design; art: create-game-assets; tiles: unity-tilemap-2d; maps: level-design; balance: rpg; FPS: performance-optimization. Saves: ORK.

## Ownership
ORK owns combatants, combat, inventory, equipment, quests and saves. Makinom owns interactions and story schematics. Unity owns 2D rendering, physics, input and animation. Keep each gameplay state in exactly one place.

## Canon
Story: `docs/narrative/STORY_OUTLINE.md` and its companion drafts. Gameplay: `docs/gameplay/BASELINE.md` — keep its decided / provisional / unvalidated distinction; never silently promote the latter two.

## Git
One fix = one `codex/pending/<topic>` branch = one PR (a Claude Code session may develop on its given branch, then moves it to `codex/pending/*` so Unity ORK P0 runs). Land on `codex/dev` only by fast-forward to the SHA that passed Unity ORK P0; if dev moved, merge dev in and re-verify; if it moves again meanwhile, land that verified candidate with a merge commit. Never squash, rebase or cherry-pick onto dev.

## Standing user decisions
- Keep the repository public. No new paid services, licenses, credentials or CI spend. Do not change schedules.
- Claude Code sessions (commits with a `Claude-Session:` trailer) take precedence: other agents never revert, close or overwrite their work and record disagreements in `production/KNOWN_ISSUES.md`.
- The user is not a playtest or review gate. Record defects, unknowns and evidence you could not obtain in `production/KNOWN_ISSUES.md`.
