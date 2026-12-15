# M9 localization migration: single-sourcing Rpg UI copy

The game's UGUI copy is **partly** single-sourced in the saved Unity Localization tables. What is
left is listed by `python3 tools/localization/inline_copy_inventory.py` (741 candidate lines in
98 files on 2026-12-13, most of them catalog data and speaker tokens; 3,034 in 160 on 2026-12-09; the hand-kept per-file inventory this page used to carry had drifted and
was removed). This page is the recipe. It is a technical reference, not a priority queue; pick the
next file by player value.

Scope: this covers **game UGUI copy only**. ORK and Makinom texts keep their own
authority. Map/zone data records that carry `DisplayNameEn` / `DisplayNameZh` fields
are data, not UI copy (see "Not UI copy" below).

## How the pieces fit

| Piece | Path | Role |
| --- | --- | --- |
| Shared key registry | `Assets/Game/Resources/Localization/RpgUI-Shared.asset` | `SharedTableData`, collection "Rpg UI". One `m_Entries` item per key: `m_Id` (numeric) + `m_Key` (string). |
| English table | `.../RpgUI-en.asset` | `StringTable`, `m_LocaleId: en`. `m_TableData` items: `m_Id` + `m_Localized`. |
| Chinese table | `.../RpgUI-zh-Hans.asset` | Same, `m_LocaleId: zh-Hans`. A key missing here falls back to English (only `diagnostic.fallback` is intentionally missing). |
| Runtime lookup | `Assets/Game/Runtime/Core/Localization/RpgUiLocalization.cs` | `Get(key)` reads the current language; `Get(key, languageCode)` reads one locale whatever the current language. Both load the tables from `Resources` and fall back to English, then to the key itself. `Changed` fires when the player switches language. |
| Setup / validator | `Assets/Game/Editor/RpgLocalizationSetup.cs` | `Entries` pins `(key, en, zh)` triples. `Prepare()` (only under `-rpgPrepareDefaults`) appends missing keys; `Validate()` (every CI run, from `P0BootstrapTests.SavedConfigurationAndWiringAreValid`) throws `Incorrect saved Rpg UI key: <key>` if any pinned triple differs from the saved assets. |
| Authoring tool | `tools/localization/add_ui_strings.py` | Appends keys to the Shared table with the next sequential `m_Id` and writes/updates the en and zh values. Existing ids are never changed. |
| String batches | `tools/localization/strings/*.json` | One JSON file per migrated group: `{"key": {"en": "...", "zh": "..."}}`. The reviewable source for that batch. |

Placeholders are plain `string.Format` `{0}`, `{1}`, ...; entries are **not** Smart Strings.
`python3 tools/repo_rules/check.py` enforces the key shape, `{N}`-only placeholders with the same
set in both languages, batch JSON equal to the tables, and that every literal key in runtime code
exists.

## Recipe: migrate one group of inline strings

1. **Find the strings.** In the target file, list every `zh ? "..." : "..."`,
   `chinese ? ...`, `Copy("en", "zh")` and `$"..."` with Chinese. Leave GameObject
   names, exception messages, comments and save keys alone.
2. **Name the keys.** Use stable, namespaced, lowercase keys:
   `<chapter>.<feature>.<element>[.<variant>]`, for example `m04.fog.helm.port`,
   `m06.hud.recon`. Chapters: `entry`, `s00`/`battle.s00`, `m00` ... `m16`, `st01`...,
   `rc01`.... Copy used by several screens gets a feature-neutral key
   (`explore.prompt.inspect`). Never rename or reuse an existing key.
3. **Keep the wording identical.** Copy the English and Chinese text byte for byte.
   Where code concatenated pieces around numbers, turn the whole line into one
   format string (`"Leg step: {0}/{1}; ..."`) so translators see the full sentence,
   and keep line breaks in code (`AppendLine`) rather than inside the value, so the
   output is unchanged on every platform.
4. **Write the batch file** `tools/localization/strings/<group>.json`.
5. **Write the tables:**
   `python3 tools/localization/add_ui_strings.py tools/localization/strings/<group>.json`.
   This adds one Shared entry per new key (next `m_Id` after the current maximum,
   sequential, unique) and an en and zh entry with the same id. Check the diff: three
   `.asset` files, the same number of new entries in each, no changed existing ids.
6. **Pin the keys in the validator.** Append the same `(key, en, zh)` triples to
   `RpgLocalizationSetup.Entries`, with a comment naming the batch file. The
   strings must match the JSON exactly, or CI fails with
   `Incorrect saved Rpg UI key`.
7. **Pin them in the coverage test.** Add the keys to
   `RpgWorldStringsTests.Keys`.
8. **Replace the inline choice in code** with
   `RpgUiLocalization.Get("key")` (current language), or
   `RpgUiLocalization.Get("key", chinese ? Chinese : English)` where a public
   API already takes a language flag. Keep public method signatures, `Text`/`Button`
   GameObject names and refresh-on-`Changed` behaviour as they were, so existing
   tests that assert on exact copy still pass.
9. **Check existing tests** that assert on the exact copy of that screen (search the
   test folder for the English and Chinese strings); they should pass unchanged.
10. **Re-run** `tools/localization/inline_copy_inventory.py` to confirm the file dropped out.

## Deliberately left inline

The eight `PlayerCopy*` constants in
`WhitewaterDefenseEncounter.cs` (a test reads them as compile-time constants); the
control-label words in `WhitewaterPrelude`'s binding rewrite (`手柄`, `／`, `返回`,
`互动`, the `WASD／左摇杆` match patterns; same treatment as
`RpgUiLocalization.WithRetryControls`); `ChineseNumber` (一/二/三);
the M00 identity-reveal fact values (`应声第1遍` ...) in `M00RollCallSequence.cs` and
`M00RollCallFacts.cs`, which are narrative fact data, not display copy.

## Not UI copy

- ORK/Makinom texts (combatant names, items, quests) stay in their databases.
- Long-form story dialogue (`*Dialogue.cs`, story `*Session.cs` lines) is UI copy
  for this purpose. The S00/M00 story lines went into the "Rpg UI" collection
  with `s00.*` / `m00.*` keys; if a separate "Rpg Story" collection is wanted
  later, move whole key namespaces, keeping the key names.
- GameObject names, exception messages, save keys and log lines are not translated.

## Risks to check on every batch

- `RpgLocalizationSetup.Validate()` compares the pinned triples with the saved
  assets **exactly**; a stray space, a different full-width punctuation mark or a
  different middle dot fails CI with `Incorrect saved Rpg UI key`.
- `RpgUiLocalizationTests` requires every Shared key to have non-empty en
  and zh values with identical `{n}` placeholder sets.
- `Get(key)` returns the key itself when a key is missing from both tables. `check.py`
  (`lockeys`) catches a typo in a literal key; for keys built at runtime, pin each new key in
  `RpgWorldStringsTests.Keys`.
- The tool picks ids by `max(existing) + 1`; two branches adding keys in parallel will
  collide on ids. Merge `codex/dev` into the later branch, delete its added entries and re-run the
  tool, rather than hand-merging ids.
