# RPG — agent instructions

Unity 6 2D party RPG (working title 《归来》/Return) built on ORK Framework 3 and Makinom 2. Fun comes first: state what the player does, discovers or cares about. Green CI or an automated run never proves that something is fun.

## Before every commit
- `python3 tools/repo_rules/check.py` — Unity `.meta`/GUIDs, UGUI-only UI, input and save ownership, fonts, localization tables, version pins, doc links. Fix violations; never weaken a rule to pass.
- `python3 -m unittest discover -s tools -p 'test_*.py'`; narrative changes also run `tools/narrative/lint_scripts.py` (see `.github/workflows/narrative-validation.yml`).
- Unity compile and EditMode/PlayMode tests run only in the "Unity ORK P0" workflow. Report a Unity result only if you saw it for the exact final SHA; otherwise say it is unverified.

## Ownership
ORK owns combatants, combat, inventory, equipment, quests and saves. Makinom owns interactions and story schematics. Unity owns 2D rendering, physics, input and animation. Keep each gameplay state in exactly one place.

## Canon
Story: `docs/narrative/STORY_OUTLINE.md` and its companion drafts. Gameplay: `docs/gameplay/BASELINE.md` — keep its decided / provisional / unvalidated distinction; never silently promote the latter two.

## Git
One fix = one `codex/pending/<topic>` branch = one PR (a Claude Code session uses the branch it was given). Land on `codex/dev` only by fast-forward to the SHA that passed Unity ORK P0; if dev moved, merge dev in and re-verify. Never squash, rebase or cherry-pick onto dev.

## Standing user decisions
- Keep the repository public. No new paid services, licenses, credentials or CI spend. Do not change schedules.
- Claude Code sessions (commits with a `Claude-Session:` trailer) take precedence: other agents never revert, close or overwrite their work and record disagreements in `production/KNOWN_ISSUES.md`.
- The user is not a playtest or review gate. Record defects, unknowns and evidence you could not obtain in `production/KNOWN_ISSUES.md`.

## Domain guidance
- Story: preserve the midpoint reunion with Shen Li (沈砾), substantial shared adventures afterward, and regional stories that stand on their own. Narrative P0, technical P0 and the Unity S00 prologue are different things. Never restore superseded drafts.
- ORK/Makinom framework code, DLLs, settings and data may be changed when a need is shown. Do it in an isolated candidate, record the baseline, impact and rollback, keep vendor provenance and GUID references, and pass the affected paths on the final SHA. Never introduce a second combat, quest, item or save authority.
- Generate serialized framework data through the real editor or public APIs. Commit every game-owned asset with its `.meta`.
- Prefer released official Unity Registry packages or built-in features. Plan first, and install only in an isolated candidate validated on the same SHA. Defer Addressables, ECS and HDRP until a need is shown.

## Visual and UI acceptance
- Main exploration scenes use full-scale RPG maps with a following camera and distinct zones, never cramped box-like rooms.
- UI must not cover the playable map, walls or characters. Do not show titles from two Canvas layers at once; hide underlying titles, dialogue and entry buttons when combat or a subview opens.
- Never put multiline debug text (such as `BuildBattleReadout`) in the middle of the screen. Show combat through compact status cards, health bars and a command bar in reserved space.
- Body text and buttons use the sharp pixel font (Fusion Pixel), with dark backing panels and thin borders. Every visual change needs real GameView screenshots that you inspect for overlapping titles, buttons covering the map and glyphs running together.
- Strict pixel art: 16 PPU, 320×180 reference, Point filtering, no mipmaps; UGUI stays a high-resolution Screen Space Overlay.
