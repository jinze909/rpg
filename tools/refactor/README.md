# Project rename tooling

`rename_runtime.py` applies `rename_manifest.json` (the technical-director
manifest plus a `supplements` block) to the work tree. It needs **Python 3.12
or newer** and only the standard library; it lives outside `Assets/`, so it has
no `.meta`.

The version floor exists because code-only rules in Python files rely on the
3.12 tokenizer, which splits f-strings so their `{expressions}` count as code.
Older Pythons would silently skip renames inside f-string expressions, so the
script exits with status 2 on them. `test_rename_runtime.py` follows the same
floor: on Python 3.11 or older it skips the mechanism tests, giving the reason,
and only checks that the script refuses to run.

```sh
python3 tools/refactor/rename_runtime.py --apply      # rename this work tree (idempotent)
python3 tools/refactor/rename_runtime.py --check      # read-only; non-zero while anything is pending
python3 tools/refactor/rename_runtime.py --check --baseline <pre-rename SHA>   # full comparison
python3 tools/refactor/rename_runtime.py --reverse --baseline HEAD             # undo an uncommitted apply
python3 -m unittest discover -s tools/refactor                                 # mechanism tests
```

The rename commit must be exactly the script output on its parent: run
`--apply` on a clean checkout of the base, commit, and never hand-edit the
result. Fixes go into the manifest or the script, followed by a fresh run.
`--check --baseline <parent>` reports any file that differs from the pure
script output.

`--reverse` only undoes a work tree that still equals the script output. If a
renamed file was edited afterwards it lists the files and changes nothing.

## Transform order

Per file the order is: moved file/folder paths (longest first), then
`strings` + `supplements.strings` + `supplements.player_copy` (longest first),
then `identifiers` (dotted exact, token exact, generic prefix, fallback;
`supplements.identifiers` adds exact names and path-scoped, optionally
code-only, names). A rule's `paths` may name the file before or after its move.

- In C# files the `exact` and `prefix` string rules only apply inside string
  literals and comments; code is left to the identifier phase. For example, a
  local `soundwell` and its use `soundwell.X` both become `echoWell`. The
  explicit `literal` and `regex` rules, always path-scoped, may edit code. The
  places they change are listed by check 13.
- `supplements.protect` spans are left byte-identical by every phase and by the
  residue check. These spans are links into folders the rename does not touch,
  such as `production/stories/003-soundwell-turn-rescue.md`, and historical
  branch names. A rule with `"always": true` protects its span even when it
  does not mention the old name.
- Scope is the TD `semantics.scope` plus `supplements.extra_scope`, minus
  `semantics.exclude` and `supplements.exclude_scope`. `exclude_scope` lists:
  - `AGENTS.md`, which holds governance rules whose frozen sections must keep
    the pre-rename paths (such as `Assets/Game/Soundwell/`).
  - Documents that record evidence at historical SHAs:
    - `BACKLOG.md`
    - `docs/AI/UnityProjectContext.md`
    - `docs/technical/MODERNIZATION_VERIFIED_STATUS.md`
    - `docs/technical/MIGRATION_STAGE_BRANCHES.md`

## Persistent key space

After the rename, game-owned PlayerPrefs and save keys live in five domains. `python3 tools/repo_rules/check.py` (`savekeys`, `playerprefs`) rejects any other `rpg.*` namespace in runtime code; the table only says which domain a new key belongs in:

| Domain | Contents |
|--------|----------|
| `rpg.settings.*` | Player preferences: language, audio, input bindings, formation. |
| `rpg.story.*` | Story progress (was `rpg.return.*`). |
| `rpg.world.*` | World map progress: markers, quests, cartography fog (was `rpg.return.world.*`). |
| `rpg.trial.*` | The Echo Well signal trial (was `rpg.soundwell.signal-trial.*`), including test-only keys. |
| `rpg.combat.*` | Combat state on ORK combatant variables: `rpg.combat.role-exposed` (was `rpg.role.exposed`; the key appears only in C#, not in ORK data). |

Test fixtures may use other prefixes (`rpg.test.*`, the deliberately foreign
`rpg.other.*`); they are not game keys. Keys built from enum names use the lower-case enum name, for example
`rpg.world.cartography.fog.echowell.block.N` from
`RpgWorldMapId.EchoWell.ToString().ToLowerInvariant()`.

## Checks

Every run checks the following.

**Moves and GUIDs**

- Each file has exactly one destination.
- Moved `.meta` files keep their GUID.
- New folders get deterministic GUIDs.
- Emptied folders lose their `.meta`.

**C# and assemblies**

- The class name equals the file name for Unity object types.
- No new name already existed.
- asmdef references and `InternalsVisibleTo` resolve.
- `Resources.Load` targets exist.
- Quoted `Assets/...` paths exist.

**Residue and idempotency**

- No old name is left in scope.
- A second run changes nothing (idempotency).

**Tests and data**

- The `collect_unity_p0.py` expected-test set matches: the old set mapped through the rules equals the new set.
- In the sprite slice tables, names are renamed in all three tables and `internalID` is unchanged.
- Unity YAML `{fileID, guid}` references are unchanged.
- Vendor data only changes `m_Name`.
- Preserved strings are unchanged.

**13: C# token sequence**

Comments and literals are blanked in each renamed C# file. The non-identifier
tokens must then be identical, and every identifier change must be what the
identifier rules give. No file is exempt as a whole:

- An explicit `literal`/`regex` rule that edited code is applied to the old
  text first, so only its matches may differ.
- A split source is compared without the moved type, and the moved block is
  compared with its new file.

The CI tools steps run named test files only (`-p test_collect_unity_p0.py`
and so on), so they do not run these tests. `python3 -m unittest discover -s
tools` does run them, because `tools/refactor/__init__.py` makes the folder a
test package.

## Branches cut before the rename

1. Merge the last pre-rename `codex/dev` commit (the rename commit's parent)
   into the branch and resolve ordinary conflicts.
2. `git checkout <rename commit> -- tools/refactor` so the branch runs exactly
   the script and manifest that produced the rename.
3. `python3 tools/refactor/rename_runtime.py --migrate` and commit. New files
   under the old folders are placed by the same rules. If no rule matches a
   file, the run stops so the manifest can be extended first.
4. `git merge -X ours <rename commit>`. Both sides made the identical rename,
   so only the branch's own edits remain. Then merge the rest of `codex/dev`
   normally and run `--check`.

   This works only because the rename commit equals the script output. If the
   rename commit had been hand-edited, `-X ours` would silently keep the
   branch's unedited generated version of those hunks.

## Runtime reachability ratchet

`reachability.py` (Python 3 standard library) lists runtime C# under
`Assets/Game/Runtime` that no player entry point can reach: the enabled
non-sandbox build scenes, scripts referenced by GUID from `*.prefab`/`*.asset`,
runtime type names in asset data (including decoded ORK/Makinom `byteData`),
and `RuntimeInitializeOnLoadMethod` hooks that do more than reset statics. The
module docstring states the rules and the excluded sandbox. `--why TYPE`
prints the chain from a root.

```sh
python3 tools/refactor/reachability.py --stats
python3 tools/refactor/reachability.py --check tools/refactor/unreachable_allowlist.txt
```

`unreachable_allowlist.txt` only shrinks: a new orphan file or type fails the
check, and so does an entry that became reachable or was deleted. See
`production/KNOWN_ISSUES.md` RUNTIME-REACH-001. `test_reachability.py` runs
the check as part of `python3 -m unittest discover -s tools`.
