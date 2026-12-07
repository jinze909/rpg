# M9 localization migration: single-sourcing Soundwell UI copy

Status (2026-12-03, base `f5c25af2` plus the batches below): the Soundwell UGUI copy is
**partly** single-sourced. The saved Unity Localization StringTables hold 367 keys (369 at `codex/dev` `7dde55cf`, 2026-12-07; the inventory below was not re-counted); about
2,310 lines of runtime C# in 142 files still carry inline Chinese literals (most of them
paired with an inline English twin). The player's first hour (S00 Whitewater prologue,
M00 roll call and Han Qiao meeting) is migrated, apart from the M00 memorial square. This page is the recipe for moving one group of strings
into the tables and the per-file inventory of what is left. It is a technical
reference, not a priority queue; pick the next file by player value as
[AGENTS.md](../../AGENTS.md) describes.

Scope: this covers **Soundwell UGUI copy only**. ORK and Makinom texts keep their own
authority. Map/zone data records that carry `DisplayNameEn` / `DisplayNameZh` fields
are data, not UI copy (see "Not UI copy" below).

## How the pieces fit

| Piece | Path | Role |
| --- | --- | --- |
| Shared key registry | `Assets/Game/Resources/Soundwell/Localization/SoundwellUI-Shared.asset` | `SharedTableData`, collection "Soundwell UI". One `m_Entries` item per key: `m_Id` (numeric) + `m_Key` (string). |
| English table | `.../SoundwellUI-en.asset` | `StringTable`, `m_LocaleId: en`. `m_TableData` items: `m_Id` + `m_Localized`. |
| Chinese table | `.../SoundwellUI-zh-Hans.asset` | Same, `m_LocaleId: zh-Hans`. A key missing here falls back to English (only `diagnostic.fallback` is intentionally missing). |
| Runtime lookup | `Assets/Game/Soundwell/SoundwellUiLocalization.cs` | `Get(key)` reads the current language; `Get(key, languageCode)` reads one locale whatever the current language. Both load the tables from `Resources` and fall back to English, then to the key itself. `Changed` fires when the player switches language. |
| Setup / validator | `Assets/Game/Editor/SoundwellLocalizationSetup.cs` | `Entries` pins `(key, en, zh)` triples. `Prepare()` (only under `-rpgPrepareDefaults`) appends missing keys; `Validate()` (every CI run, from `P0BootstrapTests.SavedConfigurationAndWiringAreValid`) throws `Incorrect saved Soundwell UI key: <key>` if any pinned triple differs from the saved assets. |
| Authoring tool | `tools/localization/add_soundwell_strings.py` | Appends keys to the Shared table with the next sequential `m_Id` and writes/updates the en and zh values. Existing ids are never changed. |
| String batches | `tools/localization/strings/*.json` | One JSON file per migrated group: `{"key": {"en": "...", "zh": "..."}}`. The reviewable source for that batch. |
| Coverage tests | `Assets/Game/Tests/Editor/SoundwellWorldStringsTests.cs`, `SoundwellLocalizedRescueCopyTests.cs` | Every key in the Shared table must have non-empty en and zh, with the same `{n}` placeholders in both. `SoundwellWorldStringsTests.Keys` pins migrated keys and checks `Get(key, locale)` returns them. |

Placeholders: the project uses plain `string.Format` with `{0}`, `{1}`, ... (see
`entry.contacts`, `walk.*.arrive`). Entries are **not** Smart Strings; do not add
Smart Format syntax. Both languages must use exactly the same placeholder set.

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
   `python3 tools/localization/add_soundwell_strings.py tools/localization/strings/<group>.json`.
   This adds one Shared entry per new key (next `m_Id` after the current maximum,
   sequential, unique) and an en and zh entry with the same id. Check the diff: three
   `.asset` files, the same number of new entries in each, no changed existing ids.
6. **Pin the keys in the validator.** Append the same `(key, en, zh)` triples to
   `SoundwellLocalizationSetup.Entries`, with a comment naming the batch file. The
   strings must match the JSON exactly, or CI fails with
   `Incorrect saved Soundwell UI key`.
7. **Pin them in the coverage test.** Add the keys to
   `SoundwellWorldStringsTests.Keys`.
8. **Replace the inline choice in code** with
   `SoundwellUiLocalization.Get("key")` (current language), or
   `SoundwellUiLocalization.Get("key", chinese ? Chinese : English)` where a public
   API already takes a language flag. Keep public method signatures, `Text`/`Button`
   GameObject names and refresh-on-`Changed` behaviour as they were, so existing
   tests that assert on exact copy still pass.
9. **Check existing tests** that assert on the exact copy of that screen (search the
   test folder for the English and Chinese strings); they should pass unchanged.
10. **Re-run the inventory** (below) and update the table here.

The first two batches done this way are `s00_battle_hud.json` (S00 battle hints) and
`m04_fog_m06_hud.json` (M04 fog crossing, M06 mine-camp HUD); the second also pins its
keys in the validator, which earlier batches did not.

### Batch `m04_fog_m06_hud.json` (40 keys, ids 94572955267486 to 94572955267525)

- `Assets/Game/Soundwell/FogListeningView.cs`: heading, the six helm/focus button
  labels, the two continue labels, and all of `FogListeningCopy` (status lines, last
  result, bearing/clarity line, faint-sound hint, receiver lamp, leg cleared/failed,
  bearings, cue kinds, resolutions): `m04.fog.*`. `FogListeningCopy` keeps its
  `bool chinese` API.
- `Assets/Game/Soundwell/FogSeaStage.cs`: no player-visible copy (only GameObject and
  texture names); nothing to migrate.
- `Assets/Game/Soundwell/M06MineCampExplorationHost.cs`: corridor fallback name,
  plan-settled status, recon progress (`Recon {0}/{1}`) and the six interact prompts:
  `m06.hud.*` and `explore.prompt.inspect`. District names stay with the map zone data
  (`RpgMapZone.DisplayNameEn/Zh`).

### First-hour batches (168 keys, ids 94572955267526 to 94572955267693)

Three batch files, one per group. Every value was extracted from the original C#
literals (concatenations joined, `"a" + x + "b"` turned into `"a{0}b"`) and checked
byte for byte against them, so the existing copy assertions in the tests still hold.
Multi-line story text that was one literal with `\n` keeps the `\n` in the value; where
code joined two lines (`followUp + "\n" + response`, the aftermath retreat hint) the
newline stays in code.

- `s00_whitewater_prologue.json` (139 keys):
  - `WhitewaterPrelude.cs`: chapter card, buttons, speaker names given to the pager,
    every narration line, instruction, station cue and dialogue choice: `s00.*`.
    `Copy(key)` keeps the live-binding rewrite (`WASD / left stick`, `E / Pad A`,
    `Esc / Pad B` and their Chinese forms are replaced after the lookup), so the table
    text keeps those default labels. Choices go through `ShowChoiceKeys`, which still
    stores both locales so a language switch re-renders an open decision.
    The Ma Xiaoliu beat is `s00.rollcall.ma_xiaoliu` with the roll-call reply as `{0}`.
  - `WhitewaterDefenseEncounter.cs`: status-card names, readouts and the five command
    captions: `s00.bridgehead.*`. `SetReadout(string, string)` keeps its signature.
  - `WhitewaterCrossingBattleHost.cs`: stage title and six status lines:
    `s00.crossing.*` (the host now stores the status key).
  - `SoundwellRescueAftermath.cs`: the eight surveyor prompts and the retreat hint:
    `s00.aftermath.prompt.*`, `{0}` = the live control label.
- `m00_rollcall_meeting.json` (25 keys): `M00RollCallDialogue.cs` and
  `M00RollCallView.cs` (`m00.rollcall.*`; `m00.rollcall.call` takes the call number,
  written in words in Chinese by `ChineseNumber`), `M00HanQiaoMeeting.cs`
  (`m00.meeting.*`). Both `Describe(sequence, bool chinese)` APIs are unchanged.
- `settings_text_speed.json` (4 keys): `SoundwellTextSpeed.Caption`:
  `settings.text_speed.*`.

Deliberately left inline: the eight `PlayerCopy*` constants in
`WhitewaterDefenseEncounter.cs` (a test reads them as compile-time constants); the
control-label words in `WhitewaterPrelude`'s binding rewrite (`手柄`, `／`, `返回`,
`互动`, the `WASD／左摇杆` match patterns; same treatment as
`SoundwellUiLocalization.WithRetryControls`); `ChineseNumber` (一/二/三);
the M00 identity-reveal fact values (`应声第1遍` ...) in `M00RollCallSequence.cs` and
`M00RollCallFacts.cs`, which are narrative fact data, not display copy.

## Inventory of remaining inline copy

Counts from base `f5c25af2` plus the batches above. **CJK lines**: non-comment lines in the
file containing a string literal with Chinese characters or full-width punctuation
(an upper bound: it includes a few exception messages and data records).
**Selectors**: lines that read `SoundwellUiLocalization.Language` or call `Copy(`
(in migrated files `Copy(key)` is a table lookup, not an inline choice).
**Get**: lines already calling `SoundwellUiLocalization.Get(`. Excludes `Tests/` and
`Editor/`. Files marked *in progress* are being edited elsewhere; do not migrate them
in parallel.

Re-run with:

```sh
python3 - <<'EOF'
import re
from pathlib import Path
lit = re.compile(r'"(?:[^"\\\n]|\\.)*[一-鿿　-〿＀-￯](?:[^"\\\n]|\\.)*"')
for p in sorted(Path("Assets/Game").rglob("*.cs")):
    s = str(p)
    if "/Tests/" in s or "/Editor/" in s: continue
    lines = p.read_text(encoding="utf-8").splitlines()
    n = sum(1 for l in lines if lit.search(l) and not l.strip().startswith("//"))
    if n: print(n, s)
EOF
```

### 1. Title, entry and shared UI

| File | CJK lines | Selectors | Get | Notes |
| --- | ---: | ---: | ---: | --- |
| `SoundwellEntrance.cs` | 11 | 2 | 18 | Title screen; mostly migrated. |
| `SoundwellView.cs` | 2 | 1 | 71 | Trial HUD; mostly migrated. |
| `SoundwellUiLocalization.cs` | 3 | 0 | 0 | Retry control label words ("Pad", "Retry"). |
| `SoundwellTextSpeed.cs` | 0 | 5 | 1 | **Done** (`settings_text_speed.json`). |
| `RpgStoryPauseView.cs` | 8 | 1 | 0 | *In progress elsewhere.* |
| `SoundwellDialoguePager.cs` | 13 | 0 | 0 | *In progress elsewhere.* |

### 2. S00 Whitewater prologue and the signal trial

| File | CJK lines | Selectors | Get | Notes |
| --- | ---: | ---: | ---: | --- |
| `WhitewaterPrelude.cs` | 13 | 95 | 4 | **Done** (`s00_whitewater_prologue.json`); the 13 lines left are control-label words of the live binding rewrite. |
| `WhitewaterDefenseEncounter.cs` | 8 | 7 | 16 | **Done**; the 8 lines left are the `PlayerCopy*` consts a test pins as constants. |
| `WhitewaterCrossingBattleHost.cs` | 0 | 0 | 2 | **Done**. |
| `SoundwellRescueAftermath.cs` | 0 | 1 | 9 | **Done**; the selector left is the prompt refresh cache. |

### 3. M00 to M06 (main story, in order)

| File | CJK lines | Selectors | Get | Notes |
| --- | ---: | ---: | ---: | --- |
| `M00MemorialSquare.cs` | 45 | 43 | 0 | *In progress elsewhere.* |
| `M00RollCallDialogue.cs` | 3 | 12 | 1 | **Done** (`m00_rollcall_meeting.json`); 一/二/三 left in `ChineseNumber`. |
| `M00RollCallView.cs` | 0 | 1 | 3 | **Done**. |
| `M00RollCallSequence.cs` | 5 | 0 | 0 | Identity-reveal fact values (data, not display copy); stay. |
| `M00RollCallFacts.cs` | 5 | 0 | 0 | Identity-reveal fact values (data, not display copy); stay. |
| `M00HanQiaoMeeting.cs` | 0 | 11 | 1 | **Done**. |
| `M00HanQiaoMeetingView.cs` | 2 | 1 | 0 | *In progress elsewhere.* |
| `M01WestLaneView.cs` | 17 | 1 | 0 | |
| `M01DockBriefing.cs` | 8 | 0 | 0 | |
| `M01DockBriefingView.cs` | 4 | 1 | 0 | |
| `M01HomecomingResponse.cs` | 6 | 0 | 0 | |
| `LinchaoTownWalk.cs` | 7 | 1 | 0 | |
| `LinchaoDoorCast.cs` | 4 | 0 | 0 | |
| `RpgStageWalk.cs` | 1 | 4 | 1 | Walk objectives already from tables. |
| `M02BridgeInquiryView.cs` | 10 | 1 | 0 | |
| `M02BridgeInquiry.cs` | 7 | 0 | 0 | |
| `M02HarborDesk.cs` | 9 | 0 | 0 | |
| `M02HarborDeskView.cs` | 5 | 1 | 0 | |
| `M02MissingReturnReview.cs` | 6 | 0 | 0 | |
| `M02MissingReturnView.cs` | 5 | 1 | 0 | |
| `M02QiQueNight.cs` | 5 | 0 | 0 | |
| `M02QiQueNightView.cs` | 6 | 1 | 0 | |
| `M03LuJunEncounter.cs` | 30 | 0 | 0 | |
| `M03LuJunView.cs` | 9 | 1 | 0 | |
| `M04DepartureReadinessView.cs` | 33 | 1 | 0 | |
| `M04RosterReconciliationView.cs` | 28 | 1 | 0 | |
| `M04CastOffView.cs` | 15 | 1 | 0 | |
| `M04DockPreflightView.cs` | 12 | 1 | 0 | |
| `M04DockVerification.cs` | 15 | 1 | 0 | *In progress elsewhere.* |
| `M04QiQueCupEncounter.cs` | 13 | 0 | 0 | |
| `M04QiQueCupView.cs` | 4 | 1 | 0 | |
| `M04XiaodouFarewell.cs` | 9 | 0 | 0 | |
| `M04XiaodouFarewellView.cs` | 3 | 1 | 0 | |
| `FogListeningView.cs` | 0 | 1 | 9 | **Done** (this batch); the selector left only picks the locale for `FogListeningCopy`. |
| `M05LandingObservationView.cs` | 19 | 1 | 0 | |
| `M05HarborWalkView.cs` | 9 | 1 | 0 | |
| `M05LandingCheckView.cs` | 9 | 1 | 0 | |
| `M05SeranLettersView.cs` | 9 | 1 | 0 | |
| `RedSaltHarborExplorationHost.cs` | 7 | 1 | 0 | Same prompt pattern as M06; reuse `explore.prompt.inspect`. |
| `M06PumpRoomReunionView.cs` | 30 | 1 | 0 | |
| `M06PumpRoomReunionSession.cs` | 14 | 0 | 0 | |
| `M06MineCampReconSession.cs` | 8 | 0 | 0 | |
| `M06MineCampMapLayout.cs` | 6 | 0 | 0 | Zone display names (data). |
| `M06MineCampReconView.cs` | 2 | 1 | 0 | |
| `M06MineCampExplorationHost.cs` | 0 | 1 | 9 | **Done** (this batch); the selector left picks zone data names. |

`ReturnOpeningContinuation.cs` and `M04ToM05SeaCrossingHost.cs` are also *in progress
elsewhere* (no inline Chinese found by the count, but do not touch them in parallel).

### 4. M07 to M16 (main story, later chapters)

| File | CJK lines | Selectors | Get |
| --- | ---: | ---: | ---: |
| `M07ExtractionNightView.cs` | 27 | 1 | 0 |
| `M07ExtractionNightSession.cs` | 2 | 0 | 0 |
| `M08FirstWinchOrderView.cs` | 13 | 1 | 0 |
| `M08DockTruthView.cs` | 12 | 1 | 0 |
| `M08FirstWorldNoticeView.cs` | 4 | 1 | 0 |
| `M09EastShoreNightCrossingView.cs` | 23 | 1 | 0 |
| `M09BerthTableView.cs` | 11 | 1 | 0 |
| `M10AssemblyView.cs` | 28 | 1 | 0 |
| `M10WorldNoticeThreeView.cs` | 3 | 1 | 0 |
| `M11ReverseRescueView.cs` | 30 | 1 | 0 |
| `M12BridgeTruthView.cs` | 23 | 1 | 0 |
| `M13DepartureRiskView.cs` | 15 | 1 | 0 |
| `M14FinalPassageView.cs` | 26 | 1 | 0 |
| `M15FinalRollCallView.cs` | 18 | 1 | 0 |
| `M15FinalRollCallSession.cs` | 1 | 0 | 0 |
| `M16EpilogueView.cs` | 34 | 1 | 0 |
| `ReturnStoryLedgerView.cs` | 28 | 1 | 0 |

### 5. Side stories and regional chapters

| File | CJK lines | Selectors | Get |
| --- | ---: | ---: | ---: |
| `ST01TheaterChoiceView.cs` | 8 | 1 | 0 |
| `ST02RiverLanternsView.cs` | 23 | 1 | 0 |
| `ST03BathhouseView.cs` | 24 | 1 | 0 |
| `ST04EchoValleyView.cs` | 28 | 1 | 0 |
| `ST05TwoDoorsView.cs` | 24 | 1 | 0 |
| `ST06TaoJiHomecomingView.cs` | 15 | 1 | 0 |
| `RC01ChenYanView.cs` | 21 | 1 | 0 |
| `RC02ZhengYuanView.cs` | 21 | 1 | 0 |
| `RC03BaijiMineView.cs` | 17 | 1 | 0 |
| `RC04ReefListeningView.cs` | 11 | 1 | 0 |
| `RC04ReefResolutionView.cs` | 8 | 1 | 0 |
| `RC05ThirdSquadView.cs` | 20 | 1 | 0 |

### 6. Combat

| File | CJK lines | Selectors | Get |
| --- | ---: | ---: | ---: |
| `RoleCombatView.cs` | 23 | 1 | 0 |
| `BattleRoleAndChoreography.cs` | 18 | 0 | 0 |
| `CombatLockBreakHudView.cs` | 12 | 1 | 0 |
| `TacticalEncounterLoop.cs` | 11 | 0 | 0 |
| `BattleFeelAndTelegraphDirector.cs` | 10 | 2 | 0 |
| `OrkRoleEncounter.cs` | 7 | 1 | 0 |
| `BattleClashVfxDirector.cs` | 3 | 0 | 0 |
| `CombatLockBreakRuntimeDirector.cs` | 3 | 0 | 0 |
| `CombatLockBreakRules.cs` | 2 | 0 | 0 |

### 7. Large-map systems and HUD panels (`RpgMap*`, `RpgLargeMap*`, `RpgWorld*`)

These mostly build bilingual records (`DisplayNameEn` / `DisplayNameZh`, `TitleZh`,
...) rather than choosing at display time. Migrating them means moving those records
into a table (likely a second StringTable collection, "Soundwell World"), not one key
per HUD label; plan that as its own increment.

| File | CJK lines |
| --- | ---: |
| `RpgWorldLandmarksAndQuests.cs` | 206 |
| `RpgMapFieldNpcsAndAmbientEvents.cs` | 103 |
| `RpgMapCachesAndShortcuts.cs` | 86 |
| `RpgMapBestiaryAndThreatCodex.cs` | 39 |
| `RpgMapFieldBountyAndSupplyService.cs` | 33 |
| `RpgMapFieldSupplyUseService.cs` | 26 |
| `RpgMapCampProvisioningService.cs` | 25 |
| `RpgMapFieldReconScannerService.cs` | 25 |
| `RpgMapWeatherAndTimeOfDay.cs` | 24 |
| `RpgMapDistrictProgressTracker.cs` | 23 |
| `RpgMapDangerTacticalBriefHudPanel.cs` | 22 |
| `RpgMapCacheAndShortcutHudPanel.cs` | 22 |
| `RpgMapBountyBoardHudPanel.cs` | 22 |
| `RpgMapCampfireJournalDigestService.cs` | 22 |
| `RpgMapCartographyReputationHudPanel.cs` | 22 |
| `RpgMapWorldGazetteerHudPanel.cs` | 22 |
| `RpgMapLayouts.cs` | 21 |
| `RpgMapExpeditionMilestonesHudPanel.cs` | 19 |
| `RpgMapCampMerchantHudPanel.cs` | 19 |
| `RpgMapExpeditionReadinessService.cs` | 19 |
| `RpgMapSaveSlotHudPanel.cs` | 19 |
| `RpgMapExpeditionReadinessHudPanel.cs` | 18 |
| `SoundwellLargeMapExplorationHost.cs` | 18 |
| `RpgMapBestiaryHudPanel.cs` | 18 |
| `RpgMapFieldRumorAndLoreHudPanel.cs` | 18 |
| `RpgMapQuickMenuDockHud.cs` | 16 |
| `RpgMapSaveSlotManager.cs` | 15 |
| `RpgMapRegionalReputationService.cs` | 15 |
| `RpgMapExpeditionDigestHudPanel.cs` | 15 |
| `RpgMapWaypointNavigator.cs` | 15 |
| `RpgMapWorldGazetteerService.cs` | 15 |
| `RpgMapDangerVictoryRewardService.cs` | 14 |
| `RpgMapWorldAtlasPortalService.cs` | 14 |
| `RpgMapReconPulseHudBar.cs` | 13 |
| `RpgMapExpeditionMilestoneService.cs` | 13 |
| `RpgMapFastTravelRoutePlanner.cs` | 12 |
| `RpgMapWorldAtlasHudPanel.cs` | 12 |
| `RpgMapTravelItineraryHudPanel.cs` | 12 |
| `RpgLargeMapLayouts.cs` | 12 |
| `RpgMapCampHavenService.cs` | 11 |
| `RpgMapWeatherTravelAdvisoryService.cs` | 11 |
| `RpgMapQuestJournalPanel.cs` | 11 |
| `RpgMapFastTravelBeaconHudPanel.cs` | 11 |
| `RpgMapDangerZoneTacticalBriefService.cs` | 10 |
| `RpgMapDiscoveryBannerAndLedger.cs` | 9 |
| `RpgMapFieldSupplyHotbarHud.cs` | 9 |
| `RpgMapFastTravelItineraryService.cs` | 7 |
| `RpgMapWeatherAdvisoryHudBadge.cs` | 4 |
| `RpgLargeMapMinimapAndBeaconHud.cs` | 4 |
| `RpgMapMinimapHud.cs` | 4 |
| `RpgMapPlayabilityMaintenanceGate.cs` | 4 |
| `RpgMapPlayModeController.cs` | 3 |
| `RpgMapWorldActivityDirector.cs` | 3 |
| `RpgMapGrandRuntimeFacade.cs` | 3 |
| `RpgMapStatusOverlayHud.cs` | 2 |
| `RpgMapRuntimeDriver.cs` | 1 |

## Not UI copy

- ORK/Makinom texts (combatant names, items, quests) stay in their databases.
- Long-form story dialogue (`*Dialogue.cs`, story `*Session.cs` lines) is UI copy
  for this purpose. The S00/M00 story lines went into the "Soundwell UI" collection
  with `s00.*` / `m00.*` keys; if a separate "Soundwell Story" collection is wanted
  later, move whole key namespaces, keeping the key names.
- GameObject names, exception messages, save keys and log lines are not translated.

## Risks to check on every batch

- `SoundwellLocalizationSetup.Validate()` compares the pinned triples with the saved
  assets **exactly**; a stray space, a different full-width punctuation mark or a
  different middle dot fails CI with `Incorrect saved Soundwell UI key`.
- `SoundwellLocalizedRescueCopyTests` requires every Shared key to have non-empty en
  and zh values with identical `{n}` placeholder sets.
- `Get(key)` returns the key itself when a key is missing from both tables; a typo in
  code shows the key on screen instead of failing. Pin each new key in
  `SoundwellWorldStringsTests.Keys`.
- The tool picks ids by `max(existing) + 1`; two branches adding keys in parallel will
  collide on ids. Rebase the later branch, delete its added entries and re-run the
  tool, rather than hand-merging ids.
