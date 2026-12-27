#!/usr/bin/env python3
"""Collect P0 evidence; preparation is never clean-commit acceptance."""
import argparse
from collections import Counter
import hashlib
import json
import math
import os
import re
from pathlib import Path
import subprocess
import struct
import sys
import xml.etree.ElementTree as ET
import zipfile

EXPECTED_TESTS = {
    "Rpg.Tests.Editor.P0BootstrapTests.SavedConfigurationAndWiringAreValid",
    "Rpg.Tests.Editor.P0BootstrapTests.FirstPlayInitializesFramework",
    "Rpg.Tests.Editor.P0BootstrapTests.SecondPlayInitializesFramework",
    "Rpg.Tests.Editor.P0BootstrapTests.Urp2DRendererIsTheOnlyActivePipeline",
}
URP2D_MARKER = "RPG_URP2D_VALIDATED"
RELEASE_PLAYER_MARKER = "RPG_LINUX_RELEASE_PLAYER_BUILT"
TRIAL_TESTS = {
    "Rpg.Tests.Editor.EchoWellTrialTests.PlayerCanRingWrapRetreatAndRetry",
    "Rpg.Tests.Editor.EchoWellOrkBattleTests.ThreePlayerCombatantsEnterOneOrkTurnBasedBattle",
}
M06_STORY_FRAMES = (
    "m06-mine-camp-map.png",
    "m06-pump-room-reunion.png",
    "m07-extraction-night-over-camp.png",
    "m07-return-voyage-rudder.png",
)
M07_PORTRAIT_FRAMES = (
    ("m07-rus-portrait-reading-zh.png", 320, 800),
    ("m07-rus-portrait-reading-en.png", 320, 800),
    ("m07-rus-portrait-choices-zh.png", 320, 800),
    ("m07-rus-portrait-choices-en.png", 320, 800),
)
# Title Continue after M07: RpgTitleContinueTests and RpgTitleAutosaveTests (Bootstrap title) and
# ReturnStoryResumeTests (resumed voyage / campaign entry), with sizes.
TITLE_CONTINUE_FRAMES = (
    ("entry-title-continue-zh.png", 960, 540),
    ("entry-title-continue-en.png", 960, 540),
    ("entry-title-continue-portrait-zh.png", 320, 800),
    ("entry-title-continue-32x9-zh.png", 1920, 540),
    ("entry-title-start-over-zh.png", 960, 540),
    ("entry-title-start-over-en.png", 960, 540),
    ("entry-title-after-start-over-zh.png", 960, 540),
    ("m07-resumed-voyage-castoff-zh.png", 960, 540),
    ("m08-resumed-campaign-entry-zh.png", 960, 540),
    # Continue at boot from the save file: RpgTitleAutosaveTests.
    ("entry-title-continue-boot-zh.png", 960, 540),
    ("entry-title-continue-boot-en.png", 960, 540),
    ("entry-title-continue-boot-portrait-zh.png", 320, 800),
    ("entry-title-continue-boot-portrait-en.png", 320, 800),
    # Continue at boot into M04 (Xiaodou's farewell): RpgTitleContinueM04Tests
    # and ReturnStoryResumeM04Tests.
    ("entry-title-continue-m04-zh.png", 960, 540),
    ("entry-title-continue-m04-en.png", 960, 540),
    ("entry-title-continue-m04-portrait-zh.png", 320, 800),
    ("entry-title-continue-m04-portrait-en.png", 320, 800),
    ("m04-resumed-xiaodou-farewell-zh.png", 960, 540),
)
# M08 night town: M08LinchaoNightTownLoopTests, in Chinese and English at
# 16:9 and at phone portrait (320x800 captured as the 960x2400 logical
# canvas the shared Expand fit gives it), with sizes.
M08_NIGHT_TOWN_STAGES = (
    "m08-workshop-backdrop",
    "m08-town-night-quay-spawn",
    "m08-town-rest-refused",
    "m08-town-pause",
    "m08-town-dock-truth-on-steps",
    "m08-town-rest-card",
    "m08-town-day-notice-crowd",
    "m08-town-notice-panel",
    "m08-town-walk-to-qi-que",
    "m09-table-at-quay",
    "m09-shipwright-fee-card",
    "m09-table-shipwright-paid",
)
M08_NIGHT_TOWN_FRAMES = tuple(
    (f"{stage}-{language}-{shape}.png", width, height)
    for stage in M08_NIGHT_TOWN_STAGES
    for language in ("zh", "en")
    for shape, width, height in (("16x9", 960, 540), ("portrait", 960, 2400))
)
CAMPAIGN_MAP_FRAMES = tuple(
    (f"campaign-map-{width}x{height}-{lang}.png", width, height)
    for lang in ("zh", "en")
    for width, height in ((960, 540), (1260, 540), (720, 540), (320, 800))
) + (
    ("campaign-rc01-ferry-zh.png", 960, 540),
    ("campaign-rc01-flatbread-zh.png", 960, 540),
    ("campaign-rc01-chen-yan-consent-zh.png", 960, 540),
    ("campaign-rc01-farewell-zh.png", 960, 540),
    ("campaign-rc05-hill-path-zh.png", 960, 540),
    ("campaign-rc05-pass-zh.png", 960, 540),
    ("campaign-rc05-salt-boat-zh.png", 960, 540),
    ("campaign-rc05-count-zh.png", 960, 540),
    ("campaign-rc05-mill-zh.png", 960, 540),
    ("campaign-rc05-mill-en.png", 960, 540),
    ("campaign-rc05-standoff-zh.png", 960, 540),
    ("campaign-rc05-ending-zh.png", 960, 540),
    ("campaign-st06-stage-zh.png", 960, 540),
    ("campaign-st06-well-zh.png", 960, 540),
    ("campaign-st06-well-320x800-zh.png", 320, 800),
    ("campaign-st06-well-en.png", 960, 540),
    ("campaign-st06-chair-zh.png", 960, 540),
    ("campaign-st06-plane-zh.png", 960, 540),
    ("campaign-st06-plane-320x800-zh.png", 320, 800),
    ("campaign-st06-pavilion-zh.png", 960, 540),
    ("campaign-st06-ending-zh.png", 960, 540),
    ("campaign-st01-backstage-door-zh.png", 960, 540),
    ("campaign-st01-backstage-door-en.png", 960, 540),
    ("campaign-st01-drafts-zh.png", 960, 540),
    ("campaign-st01-departure-zh.png", 960, 540),
    ("campaign-st01-departure-en.png", 960, 540),
    ("campaign-st01-curtain-zh.png", 960, 540),
    ("campaign-st01-farewell-zh.png", 960, 540),
    ("campaign-st01-farewell-en.png", 960, 540),
) + tuple(
    (f"st01-playbill-card-{language}-{shape}.png", width, height)
    for language in ("zh", "en")
    for shape, width, height in (("16x9", 960, 540), ("portrait", 960, 2400))
)
# M10 on foot: M10JingwanArrivalTests (Linchao ferry over the town at 16:9
# and phone portrait; the Jingwan quay and its stops as overlays).
M10_JINGWAN_FRAMES = tuple(
    (f"m10-{stage}-{language}-{shape}.png", width, height)
    for stage in ("ferry-notice", "ferry-deadline-card", "crossing-card")
    for language in ("zh", "en")
    for shape, width, height in (("16x9", 960, 540), ("portrait", 960, 2400))
) + tuple(
    (f"m10-{stage}-{language}-{width}x{height}.png", width, height)
    for stage in ("jingwan-quay", "yilei-bench")
    for language in ("zh", "en")
    for width, height in ((960, 540), (320, 800))
) + (
    ("m10-hall-locked-zh-960x540.png", 960, 540),
    ("m10-assembly-at-hall-zh-960x540.png", 960, 540),
) + tuple(
    (f"m10-st01-theater-steps-{language}-960x540.png", 960, 540)
    for language in ("zh", "en")
) + tuple(
    (f"m10-st01-{stage}-{language}-{width}x{height}.png", width, height)
    for stage in ("backstage-argument", "theater-choice")
    for language in ("zh", "en")
    for width, height in ((960, 540), (320, 800))
) + (
    ("m10-st01-portrait-confirm-zh-960x540.png", 960, 540),
) + tuple(
    (f"m10-rc02-intake-window-{language}-{width}x{height}.png", width, height)
    for language in ("zh", "en")
    for width, height in ((960, 540), (320, 800))
) + tuple(
    (f"m10-rc02-shack-night-{language}-960x540.png", 960, 540)
    for language in ("zh", "en")
) + (
    ("m10-rc02-desk-zh-960x540.png", 960, 540),
) + tuple(
    (f"m10-st05-{stage}-{language}-960x540.png", 960, 540)
    for stage in ("courtyard-gate", "ending")
    for language in ("zh", "en")
) + tuple(
    (f"m10-st05-stuck-bed-{language}-{width}x{height}.png", width, height)
    for language in ("zh", "en")
    for width, height in ((960, 540), (320, 800))
) + (
    ("m10-st05-letter-zh-960x540.png", 960, 540),
)
# M16 route C: M16JingwanAfternoonTests (the afternoon card's two ways, the
# crossing, the Jingwan quay and its stops, the evening and the last page).
M16_JINGWAN_FRAMES = tuple(
    (f"m16-{stage}-960x540.png", 960, 540)
    for stage in ("afternoon-card-two-ways-zh", "jingwan-crossing-zh", "jingwan-quay-zh",
                  "jingwan-counting-house-zh", "jingwan-evening-zh", "jingwan-ending-zh",
                  "jingwan-ending-en")
) + (
    ("m16-jingwan-counting-house-zh-320x800.png", 320, 800),
)
# RC-03 by sea: RC03BaijiVoyageTests (the boat at the M09 quay steps, the
# crossing, the Baiji pier, Chairman Luo's rota board and the ending).
RC03_BAIJI_FRAMES = tuple(
    (f"rc03-baiji-{stage}-960x540.png", 960, 540)
    for stage in ("boat-card-zh", "crossing-zh", "pier-zh", "rota-board-zh", "ending-zh", "ending-en")
)
# RC-04 by sea: RC04DingYueVoyageTests (Qi Que's boat at the M09 quay, the
# crossing, listening in the fog, the reef and the ending).
RC04_REEF_FRAMES = tuple(
    (f"rc04-reef-{stage}-960x540.png", 960, 540)
    for stage in ("boat-card-zh", "crossing-zh", "listening-zh", "ding-yue-zh", "ending-zh", "ending-en")
)
# RC-04's two kills: RC04BeastBranchesTests (A Yuan asked to sing, the ORK
# fight and the reef after it, and the ending; without him the crew asked,
# the ambush fight and the ending).
RC04_BEAST_FRAMES = tuple(
    (f"rc04-beast-{stage}-zh-960x540.png", 960, 540)
    for stage in ("song-card", "song-fight", "song-won", "song-reef", "song-ending",
                  "decoy-card", "decoy-crew", "decoy-fight", "decoy-won", "decoy-ending")
)
# ST-02 in the M02 window: ST02LutingLanternDetourTests (the word from Luting,
# the workshops and the old lock over the river at night, and the ending).
ST02_LUTING_FRAMES = tuple(
    (f"st02-luting-{stage}-960x540.png", 960, 540)
    for stage in ("word-zh", "workshops-zh", "old-lock-zh", "ending-zh", "ending-en")
)
# ST-03 in the M02 window: ST03ZhonglingBathhouseDetourTests (the word from
# Zhongling, the closed bathhouse and the plans over Zhongling at night, and
# the ending).
ST03_ZHONGLING_FRAMES = tuple(
    (f"st03-zhongling-{stage}-960x540.png", 960, 540)
    for stage in ("word-zh", "closed-zh", "plans-zh", "ending-zh", "ending-en")
)
# M07 force-breakout pier battle: M07PierBattlePlayTests (the night before
# the fight, a round in, the loss, the win, and the canon sentence after it),
# in Chinese and English at 16:9 and on a phone held upright.
M07_PIER_BATTLE_FRAMES = tuple(
    (f"m07-pier-battle-{stage}-{lang}-{width}x{height}.png", width, height)
    for stage in ("pre-fight", "mid", "defeat", "victory", "after-victory")
    for lang in ("zh", "en")
    for width, height in ((960, 540), (320, 800))
)
# M14 bell-tower stairs: M14BellTowerFightTests (a round in, the loss and the
# win), in Chinese and English at 16:9 and on two phones held upright.
M14_TOWER_FIGHT_FRAMES = tuple(
    (f"m14-tower-fight-{stage}-{lang}-{width}x{height}.png", width, height)
    for stage in ("mid", "defeat", "victory")
    for lang in ("zh", "en")
    for width, height in ((960, 540), (320, 800), (320, 568))
)
# ST-04 in the M02 window: ST04ZhonglingEchoValleyDetourTests (the word from
# the Zhongling road, the road, the mule cart, the valley mouth, the sluice and
# the ending).
ST04_ZHONGLING_FRAMES = tuple(
    (f"st04-zhongling-{stage}-960x540.png", 960, 540)
    for stage in ("word-zh", "road-zh", "cart-zh", "mouth-zh", "beast-fight-zh", "sluice-zh", "ending-zh",
                  "ending-en")
) + tuple(
    (f"st04-zhongling-beast-{stage}-{lang}-320x568.png", 320, 568)
    for stage in ("commands", "won")
    for lang in ("zh", "en")
)
# M02 side trips: M02SideTripWindowTests (the one card naming Luting and
# Zhongling, in both languages).
M02_SIDE_TRIP_FRAMES = tuple(
    (f"m02-side-trips-card-{language}-960x540.png", 960, 540) for language in ("zh", "en")
)
CAMPAIGN_MAP_FRAMES = (CAMPAIGN_MAP_FRAMES + M10_JINGWAN_FRAMES + M16_JINGWAN_FRAMES + RC03_BAIJI_FRAMES +
                       RC04_REEF_FRAMES + RC04_BEAST_FRAMES + ST02_LUTING_FRAMES + ST03_ZHONGLING_FRAMES +
                       ST04_ZHONGLING_FRAMES + M07_PIER_BATTLE_FRAMES + M14_TOWER_FIGHT_FRAMES + M02_SIDE_TRIP_FRAMES)
# M00 pause: M00MemorialSquareTests. The custom pause card on a phone held
# upright (320x800 captured as its 960x2400 logical canvas) in Chinese and
# English, and the unchanged 16:9 card.
M00_PAUSE_FRAMES = (
    ("m00-pause-phone-zh.png", 960, 2400),
    ("m00-pause-phone-en.png", 960, 2400),
    ("m00-memorial-square-pause.png", 960, 540),
)
PNG_SIGNATURE = b"\x89PNG\r\n\x1a\n"


def validate_m06_story_frames(evidence: Path) -> list[str]:
    errors = []
    for filename in M06_STORY_FRAMES:
        frame = evidence / "story" / filename
        if not frame.is_file():
            errors.append(f"Missing M06/M07 GameView frame: {filename}")
            continue
        try:
            data = frame.read_bytes()
        except OSError as error:
            errors.append(f"Could not read M06/M07 GameView frame {filename}: {error}")
            continue
        if len(data) < 1024 or data[:8] != PNG_SIGNATURE:
            errors.append(f"Invalid M06/M07 GameView PNG: {filename}")
            continue
        if len(data) < 24:
            errors.append(f"Truncated M06/M07 GameView PNG: {filename}")
            continue
        width, height = struct.unpack(">II", data[16:24])
        if (width, height) != (960, 540):
            errors.append(
                f"M06/M07 GameView frame {filename} must be 960x540, got {width}x{height}."
            )
    return errors


def validate_m07_portrait_frames(evidence: Path) -> list[str]:
    errors = []
    for filename, expected_width, expected_height in M07_PORTRAIT_FRAMES:
        frame = evidence / "story" / filename
        if not frame.is_file():
            errors.append(f"Missing M07 portrait frame: {filename}")
            continue
        try:
            data = frame.read_bytes()
        except OSError as error:
            errors.append(f"Could not read M07 portrait frame {filename}: {error}")
            continue
        if len(data) < 1024 or data[:8] != PNG_SIGNATURE:
            errors.append(f"Invalid M07 portrait PNG: {filename}")
            continue
        if len(data) < 24:
            errors.append(f"Truncated M07 portrait PNG: {filename}")
            continue
        width, height = struct.unpack(">II", data[16:24])
        if (width, height) != (expected_width, expected_height):
            errors.append(
                f"M07 portrait frame {filename} must be "
                f"{expected_width}x{expected_height}, got {width}x{height}."
            )
    return errors


def validate_title_continue_frames(evidence: Path) -> list[str]:
    return validate_sized_story_frames(evidence, TITLE_CONTINUE_FRAMES, "Title Continue")


def validate_sized_story_frames(evidence: Path, frames, label: str) -> list[str]:
    errors = []
    context = label[0].lower() + label[1:]
    for filename, expected_width, expected_height in frames:
        frame = evidence / "story" / filename
        if not frame.is_file():
            errors.append(f"Missing {context} GameView frame: {filename}")
            continue
        try:
            data = frame.read_bytes()
        except OSError as error:
            errors.append(f"Could not read {context} GameView frame {filename}: {error}")
            continue
        if len(data) < 1024 or data[:8] != PNG_SIGNATURE:
            errors.append(f"Invalid {context} GameView PNG: {filename}")
            continue
        width, height = struct.unpack(">II", data[16:24])
        if (width, height) != (expected_width, expected_height):
            errors.append(
                f"{label} GameView frame {filename} must be "
                f"{expected_width}x{expected_height}, got {width}x{height}."
            )
    return errors


def validate_m08_night_town_frames(evidence: Path) -> list[str]:
    errors = []
    for filename, expected_width, expected_height in M08_NIGHT_TOWN_FRAMES:
        frame = evidence / "story" / filename
        if not frame.is_file():
            errors.append(f"Missing M08 night town GameView frame: {filename}")
            continue
        try:
            data = frame.read_bytes()
        except OSError as error:
            errors.append(f"Could not read M08 night town GameView frame {filename}: {error}")
            continue
        if len(data) < 1024 or data[:8] != PNG_SIGNATURE:
            errors.append(f"Invalid M08 night town GameView PNG: {filename}")
            continue
        width, height = struct.unpack(">II", data[16:24])
        if (width, height) != (expected_width, expected_height):
            errors.append(
                f"M08 night town GameView frame {filename} must be "
                f"{expected_width}x{expected_height}, got {width}x{height}."
            )
    return errors

INPUT_SYSTEM_TESTS = {
    "Rpg.Tests.Editor.RpgInputSystemTests.InputActionsHaveSeparateContextsAndKeepBothBackendsEnabled",
    "Rpg.Tests.Editor.RpgInputSystemTests.EntryAndGameplayContextsRouteLiveKeyboardAndGamepadEvents",
}
ORK_UI_TESTS = {
    "Rpg.Tests.Editor.MakinomUiIntegrationSurfaceTests.UnityUiModuleExposesItsSystemSettingsAndCreationCommands",
}
ORK_UI_MARKER = "RPG_ORK_UI_SURFACE_VALIDATED"
# Additional end-to-end tests are introduced in separate Story 003 candidates.
# Require every test actually declared in the clean candidate; never accept
# partial/skipped results or silently disregard a new UnityTest.
ADDITIONAL_UNITY_TESTS = {
    "Assets/Game/Tests/Editor/CampaignMapTests.cs": {
        "WhiteReedJourneyWritesOnlyChenYanAndReturnsThroughTheMap":
            "Rpg.Tests.Editor.CampaignMapTests.WhiteReedJourneyWritesOnlyChenYanAndReturnsThroughTheMap",
        "CampaignJourneyOpensAfterDawnAndReturnsToTheSameLedger":
            "Rpg.Tests.Editor.CampaignMapTests.CampaignJourneyOpensAfterDawnAndReturnsToTheSameLedger",
        "WhiteReedReturnButtonNamesTheMissedShowInBothLanguages":
            "Rpg.Tests.Editor.CampaignMapTests.WhiteReedReturnButtonNamesTheMissedShowInBothLanguages",
        "WhiteReedRoadAfterTheShowLeavesOnOnePressWithAPlainReturn":
            "Rpg.Tests.Editor.CampaignMapTests.WhiteReedRoadAfterTheShowLeavesOnOnePressWithAPlainReturn",
        "WhiteReedHillPathPlaysTheThirdSquadAndWritesOnlyItsResolution":
            "Rpg.Tests.Editor.CampaignMapTests.WhiteReedHillPathPlaysTheThirdSquadAndWritesOnlyItsResolution",
        "WhiteReedHillPathFightsForTheSaltAndReturnsToTheTalks":
            "Rpg.Tests.Editor.CampaignMapTests.WhiteReedHillPathFightsForTheSaltAndReturnsToTheTalks",
        "WhiteReedStageTakesTaoJiHomeAndWritesOnlyHerFacts":
            "Rpg.Tests.Editor.CampaignMapTests.WhiteReedStageTakesTaoJiHomeAndWritesOnlyHerFacts",
    },
    "Assets/Game/Tests/Editor/M10JingwanArrivalTests.cs": {
        "LinchaoFerryToTheJingwanAssemblyCapturesGameView":
            "Rpg.Tests.Editor.M10JingwanArrivalTests.LinchaoFerryToTheJingwanAssemblyCapturesGameView",
        "JingwanTheaterStepsToTheST01ChoiceCapturesGameView":
            "Rpg.Tests.Editor.M10JingwanArrivalTests.JingwanTheaterStepsToTheST01ChoiceCapturesGameView",
        "JingwanIntakeWindowShackAndAdoptionCapturesGameView":
            "Rpg.Tests.Editor.M10JingwanArrivalTests.JingwanIntakeWindowShackAndAdoptionCapturesGameView",
        "JingwanCourtyardHousewarmingCapturesGameView":
            "Rpg.Tests.Editor.M10JingwanArrivalTests.JingwanCourtyardHousewarmingCapturesGameView",
    },
    "Assets/Game/Tests/Editor/ST01PlaybillDetourTests.cs": {
        "WhiteReedBackstageOpensBetweenM02AndM03AndWritesOnlyTheDeparture":
            "Rpg.Tests.Editor.ST01PlaybillDetourTests.WhiteReedBackstageOpensBetweenM02AndM03AndWritesOnlyTheDeparture",
    },
    "Assets/Game/Tests/Editor/RpgMapSaveSlotHudPanelTests.cs": {
        "SaveBookFocusStartsInThePanelAndDeleteOrOverwriteDefaultsToCancel":
            "Rpg.Tests.Editor.RpgMapSaveSlotHudPanelTests.SaveBookFocusStartsInThePanelAndDeleteOrOverwriteDefaultsToCancel",
    },
    "Assets/Game/Tests/Editor/RpgLazyEffectHostTests.cs": {
        "GlobalHostEntryPointsCreateNothingWhileQuittingInPlayMode":
            "Rpg.Tests.Editor.RpgLazyEffectHostTests.GlobalHostEntryPointsCreateNothingWhileQuittingInPlayMode",
    },
    "Assets/Game/Tests/Editor/RpgMapTravelItineraryHudPanelTests.cs": {
        "TravelItineraryHudPanel_DirectionalFocusStaysInPanelAndReturnsOnClose":
            "Rpg.Tests.Editor.RpgMapTravelItineraryHudPanelTests.TravelItineraryHudPanel_DirectionalFocusStaysInPanelAndReturnsOnClose",
    },
    "Assets/Game/Tests/Editor/FogListeningViewTests.cs": {
        "GamepadCanListenSteerAndCompleteWithoutReusingOnePress":
            "Rpg.Tests.Editor.FogListeningViewTests.GamepadCanListenSteerAndCompleteWithoutReusingOnePress",
    },
    "Assets/Game/Tests/Editor/RpgMapFourRegionDiscoveryBannerLayoutE2ETests.cs": {
        "AllFourRegions_DiscoveryBannerCapturesChineseGameViewEvidence":
            "Rpg.Tests.Editor.RpgMapFourRegionDiscoveryBannerLayoutE2ETests.AllFourRegions_DiscoveryBannerCapturesChineseGameViewEvidence",
    },
    "Assets/Game/Tests/Editor/RpgMapExpeditionDigestHudPanelTests.cs": {
        "ExpeditionDigestRiskBannerCapturesSafeAndHazardousGameView":
            "Rpg.Tests.Editor.RpgMapExpeditionDigestHudPanelTests.ExpeditionDigestRiskBannerCapturesSafeAndHazardousGameView",
    },
    "Assets/Game/Tests/Editor/M10WorldNoticeGameViewEvidenceTests.cs": {
        "LinchaoThirdOmenCapturesChineseAndEnglishGameViewEvidence":
            "Rpg.Tests.Editor.M10WorldNoticeGameViewEvidenceTests.LinchaoThirdOmenCapturesChineseAndEnglishGameViewEvidence",
    },
    "Assets/Game/Tests/Editor/M16JingwanAfternoonTests.cs": {
        "TakingTheBoatSpendsTheAfternoonOnTheJingwanQuay":
            "Rpg.Tests.Editor.M16JingwanAfternoonTests.TakingTheBoatSpendsTheAfternoonOnTheJingwanQuay",
    },
    "Assets/Game/Tests/Editor/RC03BaijiVoyageTests.cs": {
        "TheBoatFromTheQuayStepsSettlesTheCaseOnBaijiIsland":
            "Rpg.Tests.Editor.RC03BaijiVoyageTests.TheBoatFromTheQuayStepsSettlesTheCaseOnBaijiIsland",
    },
    "Assets/Game/Tests/Editor/RC04DingYueVoyageTests.cs": {
        "QiQuesBoatFromTheQuayTakesDingYueAshore":
            "Rpg.Tests.Editor.RC04DingYueVoyageTests.QiQuesBoatFromTheQuayTakesDingYueAshore",
    },
    "Assets/Game/Tests/Editor/RC04BeastBranchesTests.cs": {
        "BothWaysOfKillingTheBeastAreFoughtInOrkAndSaved":
            "Rpg.Tests.Editor.RC04BeastBranchesTests.BothWaysOfKillingTheBeastAreFoughtInOrkAndSaved",
    },
    "Assets/Game/Tests/Editor/ST02LutingLanternDetourTests.cs": {
        "GoingToLutingPlaysTheFestivalAndReadsItsEnd":
            "Rpg.Tests.Editor.ST02LutingLanternDetourTests.GoingToLutingPlaysTheFestivalAndReadsItsEnd",
    },
    "Assets/Game/Tests/Editor/M02SideTripWindowTests.cs": {
        "EachPlaceFromTheCardSetsOffAtOnceThenAsksWhatIsLeft":
            "Rpg.Tests.Editor.M02SideTripWindowTests.EachPlaceFromTheCardSetsOffAtOnceThenAsksWhatIsLeft",
    },
    "Assets/Game/Tests/Editor/ST03ZhonglingBathhouseDetourTests.cs": {
        "GoingToZhonglingPlaysTheBathhouseAndReadsItsEnd":
            "Rpg.Tests.Editor.ST03ZhonglingBathhouseDetourTests.GoingToZhonglingPlaysTheBathhouseAndReadsItsEnd",
    },
    "Assets/Game/Tests/Editor/ST04ZhonglingEchoValleyDetourTests.cs": {
        "WalkingTheZhonglingRoadIntoTheValleySettlesTheLongRoad":
            "Rpg.Tests.Editor.ST04ZhonglingEchoValleyDetourTests.WalkingTheZhonglingRoadIntoTheValleySettlesTheLongRoad",
    },
    "Assets/Game/Tests/Editor/M16EpilogueGameViewEvidenceTests.cs": {
        "DeskLetterReadoutsCaptureChineseAndEnglishGameViewEvidence":
            "Rpg.Tests.Editor.M16EpilogueGameViewEvidenceTests.DeskLetterReadoutsCaptureChineseAndEnglishGameViewEvidence",
    },
    "Assets/Game/Tests/Editor/RpgMapPlayModeControllerTests.cs": {
        "PlayModeController_SupplyHotbarReservesSeparateHudRowAndCapturesEvidence":
            "Rpg.Tests.Editor.RpgMapPlayModeControllerTests.PlayModeController_SupplyHotbarReservesSeparateHudRowAndCapturesEvidence",
    },
    "Assets/Game/Tests/Editor/RpgMapFourRegionPlayModeJournalAndBeaconE2ETests.cs": {
        "TrackingQuestBuildsOneSkinnedJournalRowSet":
            "Rpg.Tests.Editor.RpgMapFourRegionPlayModeJournalAndBeaconE2ETests.TrackingQuestBuildsOneSkinnedJournalRowSet",
    },
    "Assets/Game/Tests/Editor/M06FamilyLetterDeliveryGameViewEvidenceTests.cs": {
        "FamilyLetterHandoffCapturesChineseAndEnglishGameViewEvidence":
            "Rpg.Tests.Editor.M06FamilyLetterDeliveryGameViewEvidenceTests.FamilyLetterHandoffCapturesChineseAndEnglishGameViewEvidence",
    },
    "Assets/Game/Tests/Editor/PlayableRoleBattleTests.cs": {
        "VisibleEntryPlaysRealInterruptAndPunishExchange":
            "Rpg.Tests.Editor.PlayableRoleBattleTests.VisibleEntryPlaysRealInterruptAndPunishExchange",
        "VisibleEntryShowsAndResolvesUninterruptedLunge":
            "Rpg.Tests.Editor.PlayableRoleBattleTests.VisibleEntryShowsAndResolvesUninterruptedLunge",
    },
    "Assets/Game/Tests/Editor/M04PreflightCastOffHandoffTests.cs": {
        "LivePreflightOffersCastOffOnlyWithSavedPhysicalReadiness":
            "Rpg.Tests.Editor.M04PreflightCastOffHandoffTests.LivePreflightOffersCastOffOnlyWithSavedPhysicalReadiness",
        "WalkTheWharfToConfirmAFirstDeparture":
            "Rpg.Tests.Editor.M04PreflightCastOffHandoffTests.WalkTheWharfToConfirmAFirstDeparture",
    },
    "Assets/Game/Tests/Editor/RpgSpriteAtlasDrawCallTests.cs": {
        "AtlasPageAddsNoDrawCallsOverSourceSheets":
            "Rpg.Tests.Editor.RpgSpriteAtlasDrawCallTests.AtlasPageAddsNoDrawCallsOverSourceSheets",
    },
    "Assets/Game/Tests/Editor/M04QiQueCupFactsTests.cs": {
        "CupStateDistinguishesUnplayedDepartureFromCompletedGiftAndNoGift":
            "Rpg.Tests.Editor.M04QiQueCupFactsTests.CupStateDistinguishesUnplayedDepartureFromCompletedGiftAndNoGift",
    },
    "Assets/Game/Tests/Editor/M03LiveCoastHandoffTests.cs": {
        "FinishingQiQueNightOpensLuJunAndPersistsOnlyTheChosenPassage":
            "Rpg.Tests.Editor.M03LiveCoastHandoffTests.FinishingQiQueNightOpensLuJunAndPersistsOnlyTheChosenPassage",
    },
    "Assets/Game/Tests/Editor/M02BridgeInquiryViewTests.cs": {
        "GamepadEnteringArchiveFocusesUnreadDraftBeforeFinish":
            "Rpg.Tests.Editor.M02BridgeInquiryViewTests.GamepadEnteringArchiveFocusesUnreadDraftBeforeFinish",
    },
    "Assets/Game/Tests/Editor/M03LuJunInputTests.cs": {
        "ShipOpeningMovesGamepadFocusOffTheReusedOfficialVoyageButton":
            "Rpg.Tests.Editor.M03LuJunInputTests.ShipOpeningMovesGamepadFocusOffTheReusedOfficialVoyageButton",
        "RefusingSecrecyWithGamepadDoesNotBookAShipUntilASeparateSubmit":
            "Rpg.Tests.Editor.M03LuJunInputTests.RefusingSecrecyWithGamepadDoesNotBookAShipUntilASeparateSubmit",
    },
    "Assets/Game/Tests/Editor/M00HanRansomFactsTests.cs": {
        "PersistsFixedFortyOneAndReadsLegacyMissingAsFortyOne":
            "Rpg.Tests.Editor.M00HanRansomFactsTests.PersistsFixedFortyOneAndReadsLegacyMissingAsFortyOne",
    },
    "Assets/Game/Tests/Editor/PlaythroughM00ToM03Tests.cs": {
        "AControllerPlayerWalksFromTheMemorialToTheEndOfLuJunsCamp":
            "Rpg.Tests.Editor.PlaythroughM00ToM03Tests.AControllerPlayerWalksFromTheMemorialToTheEndOfLuJunsCamp",
    },
    "Assets/Game/Tests/Editor/PlaythroughM04ToM07Tests.cs": {
        "AControllerPlayerTakesTheSideTripsAndPlaysOnToTheVoyageHome":
            "Rpg.Tests.Editor.PlaythroughM04ToM07Tests.AControllerPlayerTakesTheSideTripsAndPlaysOnToTheVoyageHome",
    },
    "Assets/Game/Tests/Editor/PlaythroughM08ToM16Tests.cs": {
        "AControllerPlayerContinuesAfterTheVoyageHomeAndFinishesTheStory":
            "Rpg.Tests.Editor.PlaythroughM08ToM16Tests.AControllerPlayerContinuesAfterTheVoyageHomeAndFinishesTheStory",
    },
    "Assets/Game/Tests/Editor/PlaythroughS00AutopilotTests.cs": {
        "AControllerPlayerGetsFromTheTitleThroughWhitewaterToTheMemorial":
            "Rpg.Tests.Editor.PlaythroughS00AutopilotTests.AControllerPlayerGetsFromTheTitleThroughWhitewaterToTheMemorial",
    },
    "Assets/Game/Tests/Editor/RpgDialoguePagerFocusTests.cs": {
        "PagesWaitingTakeFocusBackFromAHiddenChoice":
            "Rpg.Tests.Editor.RpgDialoguePagerFocusTests.PagesWaitingTakeFocusBackFromAHiddenChoice",
    },
    "Assets/Game/Tests/Editor/M00MemorialSquareTests.cs": {
        "MemorialOpeningIsChainedOnlyAfterTheEarnedThirdBell":
            "Rpg.Tests.Editor.M00MemorialSquareTests.MemorialOpeningIsChainedOnlyAfterTheEarnedThirdBell",
        "MemorialOpeningRequiresPhysicalApproachAndRecordsAuthoredActions":
            "Rpg.Tests.Editor.M00MemorialSquareTests.MemorialOpeningRequiresPhysicalApproachAndRecordsAuthoredActions",
    },
    "Assets/Game/Tests/Editor/M00RollCallFactsTests.cs": {
        "WritesAndReadsAllFiveSettledOutcomesThroughMakinomVariables":
            "Rpg.Tests.Editor.M00RollCallFactsTests.WritesAndReadsAllFiveSettledOutcomesThroughMakinomVariables",
    },
    "Assets/Game/Tests/Editor/EchoWellCompanionActionTests.cs": {
        "OrkAcceptedCompanionAttackChangesOnlyItsPixelPose":
            "Rpg.Tests.Editor.EchoWellCompanionActionTests.OrkAcceptedCompanionAttackChangesOnlyItsPixelPose",
    },
    "Assets/Game/Tests/Editor/PartyFormationFollowerTests.cs": {
        "RotatedTrialFollowersKeepLocalOffsetsAtSpawnAndCheckpoint":
            "Rpg.Tests.Editor.PartyFormationFollowerTests.RotatedTrialFollowersKeepLocalOffsetsAtSpawnAndCheckpoint",
        "MostRecentAcceptedCompanionPoseCannotReplayEarlierAction":
            "Rpg.Tests.Editor.PartyFormationFollowerTests.MostRecentAcceptedCompanionPoseCannotReplayEarlierAction",
        "FollowerExplorationFreezesButBattleCueExpiresDuringPausedOrkClock":
            "Rpg.Tests.Editor.PartyFormationFollowerTests.FollowerExplorationFreezesButBattleCueExpiresDuringPausedOrkClock",
    },
    "Assets/Game/Tests/Editor/RpgPlayerVisualAnimationTests.cs": {
        "LeaderActionAndHitFeedbackExpireDuringPausedOrkClock":
            "Rpg.Tests.Editor.RpgPlayerVisualAnimationTests.LeaderActionAndHitFeedbackExpireDuringPausedOrkClock",
    },
    "Assets/Game/Tests/Editor/RpgMapWorldAtlasHudPanelTests.cs": {
        "WorldAtlasHudPanel_ComposesPortraitWithLiveWorldAndHudAndRestoresInput":
            "Rpg.Tests.Editor.RpgMapWorldAtlasHudPanelTests.WorldAtlasHudPanel_ComposesPortraitWithLiveWorldAndHudAndRestoresInput",
    },
    "Assets/Game/Tests/Editor/RpgTitleContinueTests.cs": {
        "LeavingOrCancelingCheckpointConfirmationProtectsTheUnloadedFile":
            "Rpg.Tests.Editor.RpgTitleContinueTests.LeavingOrCancelingCheckpointConfirmationProtectsTheUnloadedFile",
        "ContinueResumesTheSavedVoyageAndBeginAsksBeforeStartingOver":
            "Rpg.Tests.Editor.RpgTitleContinueTests.ContinueResumesTheSavedVoyageAndBeginAsksBeforeStartingOver",
    },
    "Assets/Game/Tests/Editor/RpgTitleAutosaveTests.cs": {
        "ContinueAppearsAtBootFromTheSavedFile":
            "Rpg.Tests.Editor.RpgTitleAutosaveTests.ContinueAppearsAtBootFromTheSavedFile",
    },
    "Assets/Game/Tests/Editor/RpgTitleContinueM04Tests.cs": {
        "ContinueAtBootResumesM04AndBeginAsks":
            "Rpg.Tests.Editor.RpgTitleContinueM04Tests.ContinueAtBootResumesM04AndBeginAsks",
    },
    "Assets/Game/Tests/Editor/ReturnStoryResumeM04Tests.cs": {
        "ResumedM04KeepsRouteAndReachesTheCrossing":
            "Rpg.Tests.Editor.ReturnStoryResumeM04Tests.ResumedM04KeepsRouteAndReachesTheCrossing",
    },
    "Assets/Game/Tests/Editor/RpgTitleGamepadEntryTests.cs": {
        "GamepadSubmitOnTitleDoesNotEnterTrialOrChangeFormation":
            "Rpg.Tests.Editor.RpgTitleGamepadEntryTests.GamepadSubmitOnTitleDoesNotEnterTrialOrChangeFormation",
    },
    "Assets/Game/Tests/Editor/EchoWellOrkBattleTests.cs": {
        "FixedFormationCanFinishRescueAfterThreeOrkActions":
            "Rpg.Tests.Editor.EchoWellOrkBattleTests.FixedFormationCanFinishRescueAfterThreeOrkActions",
        "BattleStepChangesGateAssignmentFromSameOpening":
            "Rpg.Tests.Editor.EchoWellOrkBattleTests.BattleStepChangesGateAssignmentFromSameOpening",
        "BattleBackCancelEventRetreatsAndReleasesOrkParticipants":
            "Rpg.Tests.Editor.EchoWellOrkBattleTests.BattleBackCancelEventRetreatsAndReleasesOrkParticipants",
    },
    "Assets/Game/Tests/Editor/EchoWellTrialTests.cs": {
        "TrialHudIsSkinnedBeforeTheFirstFallbackScan":
            "Rpg.Tests.Editor.EchoWellTrialTests.TrialHudIsSkinnedBeforeTheFirstFallbackScan",
        "FocusedTrialLanguageButtonKeepsSubmitAndCancelRouting":
            "Rpg.Tests.Editor.EchoWellTrialTests.FocusedTrialLanguageButtonKeepsSubmitAndCancelRouting",
        "BeastKnockbackKeepsCarriedBellWithRescuerOnContactFrame":
            "Rpg.Tests.Editor.EchoWellTrialTests.BeastKnockbackKeepsCarriedBellWithRescuerOnContactFrame",
        "BellOnlyRescueWorksWithoutOptionalCluesOrEscortRope":
            "Rpg.Tests.Editor.EchoWellTrialTests.BellOnlyRescueWorksWithoutOptionalCluesOrEscortRope",
        "PausedEscortRetryClearsWaitingVisualBeforeNextFrame":
            "Rpg.Tests.Editor.EchoWellTrialTests.PausedEscortRetryClearsWaitingVisualBeforeNextFrame",
        "ReturnScreenKeepsRescueOutcomeLocalizedAcrossLanguageChanges":
            "Rpg.Tests.Editor.EchoWellTrialTests.ReturnScreenKeepsRescueOutcomeLocalizedAcrossLanguageChanges",
        "AcceptedOrkLeaderAttackShowsActualPlayerActionClip":
            "Rpg.Tests.Editor.EchoWellTrialTests.AcceptedOrkLeaderAttackShowsActualPlayerActionClip",
    },
    "Assets/Game/Tests/Editor/RpgUiLocalizationTests.cs": {
        "PlayerLanguageChoiceSurvivesFreshPlayAndUpdatesEntryUi":
            "Rpg.Tests.Editor.RpgUiLocalizationTests.PlayerLanguageChoiceSurvivesFreshPlayAndUpdatesEntryUi",
    },
    "Assets/Game/Tests/Editor/P0BootstrapTests.cs": {
        "EchoWellAudioMuteSurvivesSceneRerouting":
            "Rpg.Tests.Editor.P0BootstrapTests.EchoWellAudioMuteSurvivesSceneRerouting",
    },
    "Assets/Game/Tests/Editor/RpgInputSystemTests.cs": {
        "S00DirectAudioFallbackTracksMuteAndRejoinsRealMixer":
            "Rpg.Tests.Editor.RpgInputSystemTests.S00DirectAudioFallbackTracksMuteAndRejoinsRealMixer",
        "GamepadSubmitOnFocusedEntrySfxButtonDoesNotStartTheTrial":
            "Rpg.Tests.Editor.RpgInputSystemTests.GamepadSubmitOnFocusedEntrySfxButtonDoesNotStartTheTrial",
        "WhitewaterCableRepairRequiresRealGamepadStickAndFreshSouthPress":
            "Rpg.Tests.Editor.RpgInputSystemTests.WhitewaterCableRepairRequiresRealGamepadStickAndFreshSouthPress",
        "LargeMapControllerPollsWorldActionsFromTheProjectAsset":
            "Rpg.Tests.Editor.RpgInputSystemTests.LargeMapControllerPollsWorldActionsFromTheProjectAsset",
        "TitleMenuOffersOnlyStoryAndSettingsInEnglish":
            "Rpg.Tests.Editor.RpgInputSystemTests.TitleMenuOffersOnlyStoryAndSettingsInEnglish",
        "TitleMenuOffersOnlyStoryAndSettingsInChinese":
            "Rpg.Tests.Editor.RpgInputSystemTests.TitleMenuOffersOnlyStoryAndSettingsInChinese",
        "TitleCheckpointFocusSkipsUnavailableSlotsAndRecoversWhenSelectionRetires":
            "Rpg.Tests.Editor.RpgInputSystemTests.TitleCheckpointFocusSkipsUnavailableSlotsAndRecoversWhenSelectionRetires",
        "PortraitTitleSettingsHaveReadableLabelsWithoutMovingWideLayout":
            "Rpg.Tests.Editor.RpgInputSystemTests.PortraitTitleSettingsHaveReadableLabelsWithoutMovingWideLayout",
        "BootstrapTitleKeepsFireAndSmokeDormantAndDevEntryStartsRoleEncounter":
            "Rpg.Tests.Editor.RpgInputSystemTests.BootstrapTitleKeepsFireAndSmokeDormantAndDevEntryStartsRoleEncounter",
    },
    "Assets/Game/Tests/Editor/WhitewaterRescueChoiceInputTests.cs": {
        "PlayerAndSoldierRescuesBothRequireAnEarnedStationInteraction":
            "Rpg.Tests.Editor.WhitewaterRescueChoiceInputTests.PlayerAndSoldierRescuesBothRequireAnEarnedStationInteraction",
        "CompletedS00ReplayCanSkipToM00OnlyAfterTheEarnedThirdBell":
            "Rpg.Tests.Editor.WhitewaterRescueChoiceInputTests.CompletedS00ReplayCanSkipToM00OnlyAfterTheEarnedThirdBell",
        "OpenS00ChoicesFollowLocaleWithoutAdvancingOrChangingSelection":
            "Rpg.Tests.Editor.WhitewaterRescueChoiceInputTests.OpenS00ChoicesFollowLocaleWithoutAdvancingOrChangingSelection",
        "BackDuringCableRepairPausesWithoutDroppingTheWalk":
            "Rpg.Tests.Editor.WhitewaterRescueChoiceInputTests.BackDuringCableRepairPausesWithoutDroppingTheWalk",
        "V12RollCallAndTaxCollectorDialogueKeepTheirFullAuthoredCopy":
            "Rpg.Tests.Editor.WhitewaterRescueChoiceInputTests.V12RollCallAndTaxCollectorDialogueKeepTheirFullAuthoredCopy",
        "ThirdBellRequiresAnEarnedDefenseCompletionAndEndsAtTwelveYearsLater":
            "Rpg.Tests.Editor.WhitewaterRescueChoiceInputTests.ThirdBellRequiresAnEarnedDefenseCompletionAndEndsAtTwelveYearsLater",
    },
    "Assets/Game/Tests/Editor/WhitewaterRollCallChoicePersistenceTests.cs": {
        "FinishedRollCallChoicesViaContinuePersistAcrossPortraitAndLocaleSwitches":
            "Rpg.Tests.Editor.WhitewaterRollCallChoicePersistenceTests.FinishedRollCallChoicesViaContinuePersistAcrossPortraitAndLocaleSwitches",
    },
    "Assets/Game/Tests/Editor/M06MineCampSceneHostLifecycleTests.cs": {
        "MineCampBackPausesAndRequiresTwoDistinctReturnPresses":
            "Rpg.Tests.Editor.M06MineCampSceneHostLifecycleTests.MineCampBackPausesAndRequiresTwoDistinctReturnPresses",
    },
    "Assets/Game/Tests/Editor/M15FinalRollCallViewTests.cs": {
        "ReadSteleChoicesStayImmediatelyAvailableAfterLiveLanguageAndAspectSwitch":
            "Rpg.Tests.Editor.M15FinalRollCallViewTests.ReadSteleChoicesStayImmediatelyAvailableAfterLiveLanguageAndAspectSwitch",
    },
    "Assets/Game/Tests/Editor/RpgSceneTransitionCurtainTests.cs": {
        "ReflowTrimInSameTransitionAndRestoreWideThickness":
            "Rpg.Tests.Editor.RpgSceneTransitionCurtainTests.ReflowTrimInSameTransitionAndRestoreWideThickness",
    },
    "Assets/Game/Tests/Editor/M08LinchaoNightTownLoopTests.cs": {
        "NightTownLoopFromTheWorkshopToTheNoticeCapturesGameView":
            "Rpg.Tests.Editor.M08LinchaoNightTownLoopTests.NightTownLoopFromTheWorkshopToTheNoticeCapturesGameView",
        "SplitRouteShipwrightFeeAndPaidBerthsCaptureGameView":
            "Rpg.Tests.Editor.M08LinchaoNightTownLoopTests.SplitRouteShipwrightFeeAndPaidBerthsCaptureGameView",
    },
    "Assets/Game/Tests/Editor/WhitewaterBridgeDefenseJuiceTests.cs": {
        "TwoPlayEntriesResetBridgeVfxCachesWithoutReloadingTheDomain":
            "Rpg.Tests.Editor.WhitewaterBridgeDefenseJuiceTests.TwoPlayEntriesResetBridgeVfxCachesWithoutReloadingTheDomain",
    },
    "Assets/Game/Tests/Editor/WhitewaterCrossingWorldTests.cs": {
        "LivePrologueRendersTheWorldBehindItsDialogue":
            "Rpg.Tests.Editor.WhitewaterCrossingWorldTests.LivePrologueRendersTheWorldBehindItsDialogue",
    },
    "Assets/Game/Tests/Editor/EchoWellThreatPreviewTests.cs": {
        "SideBellLureDisplaysRealPursuitAndExpiresAfterWrapping":
            "Rpg.Tests.Editor.EchoWellThreatPreviewTests.SideBellLureDisplaysRealPursuitAndExpiresAfterWrapping",
    },
    "Assets/Game/Tests/Editor/MainPartyOrkBattleTests.cs": {
        "TwoAlliesDefeatTwoEnemiesThroughOrkBaseAttacks":
            "Rpg.Tests.Editor.MainPartyOrkBattleTests.TwoAlliesDefeatTwoEnemiesThroughOrkBaseAttacks",
    },
    "Assets/Game/Tests/Editor/S00MultiEnemyOrkBattleTests.cs": {
        "ThreeOrkEnemiesTakeHitsAndFallIndependently":
            "Rpg.Tests.Editor.S00MultiEnemyOrkBattleTests.ThreeOrkEnemiesTakeHitsAndFallIndependently",
    },
    "Assets/Game/Tests/Editor/S00BridgeheadTutorialOrkTests.cs": {
        "OptimalLineWinsAndEveryPreviewIsTheOrkDamage":
            "Rpg.Tests.Editor.S00BridgeheadTutorialOrkTests.OptimalLineWinsAndEveryPreviewIsTheOrkDamage",
        "AttackOnlyLosesAndRetryRestoresTheTurnStart":
            "Rpg.Tests.Editor.S00BridgeheadTutorialOrkTests.AttackOnlyLosesAndRetryRestoresTheTurnStart",
        "StopMidBattleLeavesNoTutorialStateInOrk":
            "Rpg.Tests.Editor.S00BridgeheadTutorialOrkTests.StopMidBattleLeavesNoTutorialStateInOrk",
        "StopWhileSpearmenSpawnReleasesThemAndAllowsReentry":
            "Rpg.Tests.Editor.S00BridgeheadTutorialOrkTests.StopWhileSpearmenSpawnReleasesThemAndAllowsReentry",
    },
    "Assets/Game/Tests/Editor/RC05MountainSkirmishTests.cs": {
        "GuardingTheSaltIsAnOrkFightThatOnlyRecordsTheSkirmish":
            "Rpg.Tests.Editor.RC05MountainSkirmishTests.GuardingTheSaltIsAnOrkFightThatOnlyRecordsTheSkirmish",
        "ALostFightRetriesFromItsOpeningAndLeavingRestoresTheParty":
            "Rpg.Tests.Editor.RC05MountainSkirmishTests.ALostFightRetriesFromItsOpeningAndLeavingRestoresTheParty",
        "LeavingTheSkirmishMakesTheStorysOwnOrkGroupActiveAgain":
            "Rpg.Tests.Editor.RC05MountainSkirmishTests.LeavingTheSkirmishMakesTheStorysOwnOrkGroupActiveAgain",
    },
    "Assets/Game/Tests/Editor/ST04BeastFightTests.cs": {
        "HuntingTheAdultsIsAnOrkFightThatWritesOnlyTheChosenHandling":
            "Rpg.Tests.Editor.ST04BeastFightTests.HuntingTheAdultsIsAnOrkFightThatWritesOnlyTheChosenHandling",
        "ALostDriveOffRetriesThenFallsBackWithoutWriting":
            "Rpg.Tests.Editor.ST04BeastFightTests.ALostDriveOffRetriesThenFallsBackWithoutWriting",
    },
    "Assets/Game/Tests/Editor/M02WarehouseFightTests.cs": {
        "ClearingTheThievesIsAnOrkFightThatGrantsNothing":
            "Rpg.Tests.Editor.M02WarehouseFightTests.ClearingTheThievesIsAnOrkFightThatGrantsNothing",
        "ALostFightRetriesThenLetsThemGo":
            "Rpg.Tests.Editor.M02WarehouseFightTests.ALostFightRetriesThenLetsThemGo",
    },
    "Assets/Game/Tests/Editor/M07CargoInspectionTests.cs": {
        "GettingTheCratesPastIsAnOrkFightThatWritesNothing":
            "Rpg.Tests.Editor.M07CargoInspectionTests.GettingTheCratesPastIsAnOrkFightThatWritesNothing",
        "ALostInspectionOffersAnotherTryOrTheHandover":
            "Rpg.Tests.Editor.M07CargoInspectionTests.ALostInspectionOffersAnotherTryOrTheHandover",
    },
    "Assets/Game/Tests/Editor/M07PierBattlePlayTests.cs": {
        "PierBattleDamageOnlyThroughOrk":
            "Rpg.Tests.Editor.M07PierBattlePlayTests.PierBattleDamageOnlyThroughOrk",
        "LossOffersRegroupAndHandoverOnly":
            "Rpg.Tests.Editor.M07PierBattlePlayTests.LossOffersRegroupAndHandoverOnly",
        "RegroupRestoresPreBattleOrkStateWritesNothing":
            "Rpg.Tests.Editor.M07PierBattlePlayTests.RegroupRestoresPreBattleOrkStateWritesNothing",
        "RegroupAcceptsATapBelowTheOldShortPortraitButton":
            "Rpg.Tests.Editor.M07PierBattlePlayTests.RegroupAcceptsATapBelowTheOldShortPortraitButton",
        "QuitMidBattleContinueResumesPreFight":
            "Rpg.Tests.Editor.M07PierBattlePlayTests.QuitMidBattleContinueResumesPreFight",
        "PierBattleHudClearsFightersMinersGangway":
            "Rpg.Tests.Editor.M07PierBattlePlayTests.PierBattleHudClearsFightersMinersGangway",
    },
    "Assets/Game/Tests/Editor/M14BellTowerFightTests.cs": {
        "WinningTheStairsInOrkLeadsToTheBell":
            "Rpg.Tests.Editor.M14BellTowerFightTests.WinningTheStairsInOrkLeadsToTheBell",
        "LosingTheStairsInOrkOffersAnotherTryOrTheOtherCrew":
            "Rpg.Tests.Editor.M14BellTowerFightTests.LosingTheStairsInOrkOffersAnotherTryOrTheOtherCrew",
    },
}
# Standalone editor [Test] methods must be included in the exact test
# manifest too. The UnityTest registry below only recognizes IEnumerator,
# so new NUnit void tests otherwise compile and pass but fail evidence.
ADDITIONAL_EDITOR_TESTS = {
    "Assets/Game/Tests/Editor/BeastPatrolCorridorTests.cs": {
        "BeastContactFollowsTrialOriginAndRearmsAfterExit":
            "Rpg.Tests.Editor.BeastPatrolCorridorTests.BeastContactFollowsTrialOriginAndRearmsAfterExit",
        "RestoredSearchingBellGetsAFullWindowWithoutPhantomExpiry":
            "Rpg.Tests.Editor.BeastPatrolCorridorTests.RestoredSearchingBellGetsAFullWindowWithoutPhantomExpiry",
        "RetiredBeastDoesNotCaptureOrWarnUntilItReturnsToTheScene":
            "Rpg.Tests.Editor.BeastPatrolCorridorTests.RetiredBeastDoesNotCaptureOrWarnUntilItReturnsToTheScene",
    },
    "Assets/Game/Tests/Editor/PartyMovement2DTests.cs": {
        "TriggerOnlyBoxActorBlocksTheFullBattleStepFootprint":
            "Rpg.Tests.Editor.PartyMovement2DTests.TriggerOnlyBoxActorBlocksTheFullBattleStepFootprint",
    },
    "Assets/Game/Tests/Editor/EchoWellTrialTests.cs": {
        "RescuedSurveyorCartTargetUsesTransformedVisibleMarker":
            "Rpg.Tests.Editor.EchoWellTrialTests.RescuedSurveyorCartTargetUsesTransformedVisibleMarker",
        "BattleChooserActorLookupIgnoresDestroyedOrMissingActors":
            "Rpg.Tests.Editor.EchoWellTrialTests.BattleChooserActorLookupIgnoresDestroyedOrMissingActors",
        "RetiredOrkGateActorCannotOpenPhysicalGate":
            "Rpg.Tests.Editor.EchoWellTrialTests.RetiredOrkGateActorCannotOpenPhysicalGate",
        "StaleGameplayInputBeforeTrialInitializationCannotMutateOrExitTheScene":
            "Rpg.Tests.Editor.EchoWellTrialTests.StaleGameplayInputBeforeTrialInitializationCannotMutateOrExitTheScene",
    },
    "Assets/Game/Tests/Editor/EchoWellLocalizedRescueCopyTests.cs": {
        "FormationToggleExplainsSteppingInBothLanguages":
            "Rpg.Tests.Editor.EchoWellLocalizedRescueCopyTests.FormationToggleExplainsSteppingInBothLanguages",
    },
    "Assets/Game/Tests/Editor/RpgUiLocalizationTests.cs": {
        "RetryHintShowsEffectiveControlsAfterSavedBindingRemap":
            "Rpg.Tests.Editor.RpgUiLocalizationTests.RetryHintShowsEffectiveControlsAfterSavedBindingRemap",
        "EveryPlayableEchoWellLabelAndRewardHasMatchingEnAndChineseCopy":
            "Rpg.Tests.Editor.RpgUiLocalizationTests.EveryPlayableEchoWellLabelAndRewardHasMatchingEnAndChineseCopy",
        "SavedLocalizationTablesAreCachedWhileLiveLocaleChanges":
            "Rpg.Tests.Editor.RpgUiLocalizationTests.SavedLocalizationTablesAreCachedWhileLiveLocaleChanges",
    },
    "Assets/Game/Tests/Editor/WhitewaterPreludeTests.cs": {
        "WhitewaterPreludeTitleMatchesSelectedSceneLanguage":
            "Rpg.Tests.Editor.WhitewaterPreludeTests.WhitewaterPreludeTitleMatchesSelectedSceneLanguage",
        "WhitewaterReplayLabelUsesOnlyEarnedProgressAndBothSavedLanguages":
            "Rpg.Tests.Editor.WhitewaterPreludeTests.WhitewaterReplayLabelUsesOnlyEarnedProgressAndBothSavedLanguages",
    },
    "Assets/Game/Tests/Editor/EchoWellCompanionActionTests.cs": {
        "OrkStepMustKeepWholeCombatantInsideSavedBattleBounds":
            "Rpg.Tests.Editor.EchoWellCompanionActionTests.OrkStepMustKeepWholeCombatantInsideSavedBattleBounds",
        "OrkBattleReadoutMustNotMislabelAnActiveNonAttackChooserAsPending":
            "Rpg.Tests.Editor.EchoWellCompanionActionTests.OrkBattleReadoutMustNotMislabelAnActiveNonAttackChooserAsPending",
        "LowerPlankExplorationKnockbackMustNotOverrideAnOrkStep":
            "Rpg.Tests.Editor.EchoWellCompanionActionTests.LowerPlankExplorationKnockbackMustNotOverrideAnOrkStep",
    },
    "Assets/Game/Tests/Editor/P0BootstrapTests.cs": {
        "InvalidSavedBindingOverridesRecoverDefaultInputWithoutLosingValidRemaps":
            "Rpg.Tests.Editor.P0BootstrapTests.InvalidSavedBindingOverridesRecoverDefaultInputWithoutLosingValidRemaps",
        "FailedAudioMixerMuteMustPreserveTheSavedPlayerChoice":
            "Rpg.Tests.Editor.P0BootstrapTests.FailedAudioMixerMuteMustPreserveTheSavedPlayerChoice",
        "MissingMixerFallbackKeepsMutedBellSilentAndPreservesPreference":
            "Rpg.Tests.Editor.P0BootstrapTests.MissingMixerFallbackKeepsMutedBellSilentAndPreservesPreference",
    },
}

TRIAL_MARKERS = (
    "RPG_SIGNAL_VALIDATED",
    "RPG_LOCALIZATION_PLAY_VALIDATED",
    "RPG_ORK_BATTLE_VALIDATED",
    "RPG_DIRECT_RESCUE_VALIDATED",
    "RPG_SPRITE_ATLAS_VALIDATED",
    "RPG_PIXEL_PERFECT_VALIDATED",
)
SOURCE_PATHS = ("Assets", "Packages", "ProjectSettings")
TRIAL_SCENE = "Assets/Game/Scenes/Sandbox/EchoWellTrial.unity"
TRIAL_FRAMES = ("01-ringing.png", "02-wrapped-searching.png",
                "03-retreat-reset.png", "14-localized-zh-Hans.png")
# Evidence that only the EchoWell trial scene can produce. In verify mode it
# is required while the scene exists; without the scene each item is reported
# as SKIPPED. The full EditMode/PlayMode suite and every general marker or
# artifact stay required either way, so deleting the scene never narrows CI.
TRIAL_ONLY_EVIDENCE = (
    "EchoWell trial tests: " + ", ".join(sorted(TRIAL_TESTS)),
    "EchoWell trial markers: " + ", ".join(TRIAL_MARKERS),
    "EchoWell route markers: RPG_ROUTE_START (BELL/COMBAT), RPG_ROUTE_COST",
    "EchoWell GameView frames: " + ", ".join("trial/" + f for f in TRIAL_FRAMES),
    "EchoWell Play Mode performance sample: performance/echo-well-playmode.json",
    "M10 EchoWell memory phases: performance/echo-well-memory-phases.json",
    "M11 Linux Player build over BUILD_SCENES: builds/echo-well-test-linux.json",
    "M11 role battle Player frames: builds/role-battle-*.png",
)


def evidence_scope(mode, has_trial_scene):
    """Return (full_suite, trial_suite, skipped_trial_evidence).

    Verify always runs and requires the whole Rpg.Tests.Editor suite.
    Prepare runs only P0BootstrapTests and never claims trial evidence.
    """
    full_suite = mode == "verify"
    trial_suite = full_suite and has_trial_scene
    skipped = TRIAL_ONLY_EVIDENCE if full_suite and not has_trial_scene else ()
    return full_suite, trial_suite, skipped


def discover_editor_nunit_tests(source_root, mode):
    """Derive new standalone NUnit cases from the exact checked-out game test sources.

    A genuine namespace, file-matching test fixture and [Test] method are
    required. Unexpected names not declared by this candidate still fail,
    as do missing, skipped, duplicate or failing Unity results.
    """
    root = source_root / "Assets/Game/Tests/Editor"
    if not root.is_dir():
        return set()
    test_pattern = re.compile(
        r"^[ \t]*\[Test(?:\s*,[^\]\n]+)?\]\s*"
        r"(?:\[[^\]\n]+\]\s*)*"
        r"public\s+void\s+([A-Za-z_]\w*)\s*\(",
        re.MULTILINE,
    )
    declared = set()
    for path in sorted(root.glob("*Tests.cs")):
        # Prepare runs only P0BootstrapTests in Unity. Verify always runs the
        # whole assembly, with or without the EchoWell trial scene.
        if mode != "verify" and path.stem != "P0BootstrapTests":
            continue
        source = path.read_text(encoding="utf-8")
        if not re.search(r"^\s*namespace\s+Rpg\.Tests\.Editor\b", source, re.MULTILINE):
            continue
        if not re.search(r"\bclass\s+" + re.escape(path.stem) + r"\b", source):
            continue
        for match in test_pattern.finditer(source):
            full_name = f"Rpg.Tests.Editor.{path.stem}.{match.group(1)}"
            if full_name in declared:
                raise ValueError(f"Duplicate NUnit test declaration: {full_name}")
            declared.add(full_name)
    return declared


def expected_tests_for(mode, has_trial_scene, source_root=Path(".")):
    """Match the candidate's declared tests and retain strict XML equality."""
    full_suite, trial_suite, _ = evidence_scope(mode, has_trial_scene)
    expected = set(EXPECTED_TESTS)
    expected.update(discover_editor_nunit_tests(source_root, mode))
    for relative_path, declared_tests in ADDITIONAL_EDITOR_TESTS.items():
        path = source_root / relative_path
        if (not full_suite and path.stem != "P0BootstrapTests") or not path.is_file():
            continue
        content = path.read_text(encoding="utf-8")
        for method_name, test_name in declared_tests.items():
            signature = (
                r"\[Test(?:,\s*[^\]]+)?\]\s*"
                r"(?:\[[^\]]+\]\s*)*"
                r"public\s+void\s+" + re.escape(method_name) + r"\s*\("
            )
            if re.search(signature, content):
                expected.add(test_name)
    if trial_suite:
        expected.update(TRIAL_TESTS)
    if full_suite:
        expected.update(INPUT_SYSTEM_TESTS)
        expected.update(ORK_UI_TESTS)
    for relative_path, declared_tests in ADDITIONAL_UNITY_TESTS.items():
        path = source_root / relative_path
        if (not full_suite and path.stem != "P0BootstrapTests") or not path.is_file():
            continue
        content = path.read_text(encoding="utf-8")
        for method_name, test_name in declared_tests.items():
            signature = (
                r"\[UnityTest(?:,\s*[^\]]+)?\]\s*"
                r"(?:\[[^\]]+\]\s*)*"
                r"public\s+IEnumerator\s+" + re.escape(method_name) + r"\s*\("
            )
            if re.search(signature, content):
                expected.add(test_name)
    return expected


def unregistered_unitytest_methods(source_root, mode, has_trial_scene):
    """Fail early for new UnityTest methods omitted from the strict manifest.

    Unlike NUnit [Test] discovery, UnityTest cases are explicitly admitted:
    a new action test must be intentionally registered, not silently added to
    the accepted XML result set. This guard runs in the cheap Python preflight
    before the full Unity import and never relaxes exact result equality.
    """
    root = source_root / "Assets/Game/Tests/Editor"
    if not root.is_dir():
        return set()
    pattern = re.compile(
        r"^[ \t]*\[UnityTest(?:\s*,[^\]\n]+)?\]\s*"
        r"(?:\[[^\]\n]+\]\s*)*"
        r"public\s+IEnumerator\s+([A-Za-z_]\w*)\s*\(",
        re.MULTILINE,
    )
    expected = expected_tests_for(mode, has_trial_scene, source_root)
    omitted = set()
    for path in sorted(root.glob("*Tests.cs")):
        if mode != "verify" and path.stem != "P0BootstrapTests":
            continue
        source = path.read_text(encoding="utf-8")
        if not re.search(r"^\s*namespace\s+Rpg\.Tests\.Editor\b", source, re.MULTILINE):
            continue
        if not re.search(r"\bclass\s+" + re.escape(path.stem) + r"\b", source):
            continue
        for match in pattern.finditer(source):
            qualified_name = f"Rpg.Tests.Editor.{path.stem}.{match.group(1)}"
            if qualified_name not in expected:
                omitted.add(qualified_name)
    return omitted


# Import/updater notices can include "Unable to update following assemblies"
# even when the pinned DLL is intentionally excluded from API updating,
# both Unity processes exit 0, and all expected real Play Mode tests pass.
# Require an actual compiler/assembly load diagnostic here; action outcomes,
# exit codes, exact tests, markers, artifacts, and clean SHA remain mandatory.
UNITY_COMPILER_ERROR = re.compile(
    r"error CS\d+|Scripts have compiler errors|Failed to resolve assembly|"
    r"Assembly .+ will not be loaded", re.IGNORECASE
)


def git(*args):
    return subprocess.check_output(["git", *args])



def format_performance_summary(performance):
    """Summarize only complete, plausible Editor Play Mode measurements."""
    if not isinstance(performance, dict):
        return ""

    samples = performance.get("frame_samples")
    if type(samples) is not int or samples < 30:
        return ""

    timings = {}
    for key in ("frame_time_ms_p50", "frame_time_ms_p95", "frame_time_ms_max"):
        value = performance.get(key)
        if type(value) not in (int, float) or not math.isfinite(value) or value <= 0:
            return ""
        timings[key] = value
    if not (timings["frame_time_ms_p50"] <= timings["frame_time_ms_p95"] <= timings["frame_time_ms_max"]):
        return ""

    collections = {}
    for key in ("gc_gen0_collections_delta", "gc_gen1_collections_delta", "gc_gen2_collections_delta"):
        value = performance.get(key)
        if type(value) is not int or value < 0:
            return ""
        collections[key] = value

    heap = {}
    for key in ("managed_heap_start_bytes", "managed_heap_peak_bytes", "managed_heap_end_bytes"):
        value = performance.get(key)
        if type(value) is not int or value < 0:
            return ""
        heap[key] = value
    if heap["managed_heap_peak_bytes"] < max(heap["managed_heap_start_bytes"], heap["managed_heap_end_bytes"]):
        return ""

    environment = performance.get("environment", "Unity Editor Play Mode")
    if not isinstance(environment, str):
        return ""
    environment = " ".join(environment.split())[:160] or "Unity Editor Play Mode"

    def mib(key):
        return heap[key] / (1024.0 * 1024.0)

    return (
        "\n### EchoWell Play Mode performance sample (trend only)\n"
        f"- Environment: {environment}\n"
        f"- Frames sampled: {samples}\n"
        f"- Frame time: P50 {timings['frame_time_ms_p50']:.2f} ms; "
        f"P95 {timings['frame_time_ms_p95']:.2f} ms; "
        f"max {timings['frame_time_ms_max']:.2f} ms\n"
        f"- GC collection deltas: Gen0 +{collections['gc_gen0_collections_delta']}; "
        f"Gen1 +{collections['gc_gen1_collections_delta']}; "
        f"Gen2 +{collections['gc_gen2_collections_delta']}\n"
        f"- Managed heap: start {mib('managed_heap_start_bytes'):.2f} MiB; "
        f"peak {mib('managed_heap_peak_bytes'):.2f} MiB; "
        f"end {mib('managed_heap_end_bytes'):.2f} MiB\n"
        "- Compare only like-for-like Unity/editor runner samples; this is not a "
        "player-hardware benchmark or a pass/fail performance target.\n"
    )


MEMORY_PHASES = (
    "bootstrap_before_entry", "echo_well_entered", "rescue_completed",
    "echo_well_reloaded", "bootstrap_after_return",
)
MEMORY_COUNTER_KEYS = (
    "managed_gc_heap_bytes", "unity_managed_used_bytes",
    "unity_managed_reserved_bytes", "unity_total_allocated_bytes",
    "unity_total_reserved_bytes", "unity_unused_reserved_bytes",
    "loaded_game_objects", "loaded_textures", "loaded_audio_clips",
)


def validate_memory_phases(report):
    """Reject synthetic/empty/incomplete memory evidence, not natural growth."""
    errors = []
    if not isinstance(report, dict):
        return ["M10 memory report must be a JSON object."]
    if report.get("schema_version") != 1:
        errors.append("M10 memory schema version must be 1.")
    if report.get("unity_version") != "6000.6.8f1":
        errors.append("M10 memory evidence must come from pinned Unity.")
    if report.get("scenario") != "echo-well-enter-rescue-reload-return" or (
        report.get("sample_source") != "UnityEngine.Profiling.Profiler + System.GC"
    ):
        errors.append("M10 memory evidence must use the real tested scenario and Profiler counters.")
    if "not player hardware" not in str(report.get("environment", "")):
        errors.append("M10 must identify the Linux Editor container, not player hardware.")
    samples = report.get("snapshots")
    if not isinstance(samples, list) or len(samples) != len(MEMORY_PHASES):
        return errors + ["M10 requires five real story-phase memory measurements."]
    expected_scenes = ("Bootstrap", "EchoWellTrial", "EchoWellTrial",
                       "EchoWellTrial", "Bootstrap")
    previous_frame = -1
    for index, (sample, phase, scene) in enumerate(zip(samples, MEMORY_PHASES, expected_scenes)):
        if not isinstance(sample, dict) or sample.get("phase") != phase or sample.get("scene") != scene:
            errors.append(f"M10 sample {index} must be the real {phase} scene.")
            continue
        frame = sample.get("unity_frame")
        if type(frame) is not int or frame < 0:
            errors.append(f"M10 sample {phase} lacks a valid Unity frame.")
        elif frame <= previous_frame:
            errors.append(f"M10 sample {phase} must advance the Unity frame since the previous scene phase.")
        else:
            previous_frame = frame
        for key in MEMORY_COUNTER_KEYS:
            value = sample.get(key)
            if type(value) is not int or value < 0 or (
                key in ("managed_gc_heap_bytes", "loaded_game_objects") and value == 0
            ):
                errors.append(f"M10 sample {phase} has invalid {key}.")
    for key in ("bootstrap_managed_gc_heap_delta_bytes",
                "bootstrap_unity_total_allocated_delta_bytes"):
        if type(report.get(key)) is not int:
            errors.append(f"M10 report missing signed delta: {key}.")
    if not errors:
        before, after = samples[0], samples[-1]
        if report["bootstrap_managed_gc_heap_delta_bytes"] != (
            after["managed_gc_heap_bytes"] - before["managed_gc_heap_bytes"]
        ) or report["bootstrap_unity_total_allocated_delta_bytes"] != (
            after["unity_total_allocated_bytes"] - before["unity_total_allocated_bytes"]
        ):
            errors.append("M10 bootstrap delta does not reconcile with collected samples.")
    return errors


BUILD_SCENES = ("Assets/Game/Scenes/Bootstrap.unity", TRIAL_SCENE)
ROLE_BATTLE_PLAYER_SIZES = ((960, 540), (320, 800))
ROLE_BATTLE_PLAYER_STAGES = ("threat", "wounded", "interrupted", "punish")


def validate_build_profile_player(report):
    """Only a real Linux Player build is evidence; an .asset alone is not."""
    if not isinstance(report, dict):
        return ["M11 Player build report must be a JSON object."]
    errors = []
    expected = {
        "schema_version": 1, "unity_version": "6000.6.8f1",
        "platform_guid": "cb423bfea44b4d658edb8bc5d91a3024",
        "target": "StandaloneLinux64",
        "test_profile": "Assets/Settings/Build Profiles/Rpg Test Linux.asset",
        "result": "Succeeded", "development_build": True,
        "total_errors": 0, "data_directory_present": True, "save_restart_passed": True,
        "portrait_hud_passed": True, "role_battle_passed": True,
    }
    for k, v in expected.items():
        if report.get(k) != v or type(report.get(k)) != type(v):
            errors.append(f"M11 invalid verified build field: {k}.")
    if report.get("scenes") != list(BUILD_SCENES):
        errors.append("M11 build used a scene list different from global ORK scenes.")
    if report.get("scripting_backend") not in ("Mono2x", "IL2CPP"):
        errors.append("M11 has no verified Standalone scripting backend.")
    for k in ("executable_bytes", "build_report_bytes"):
        if type(report.get(k)) is not int or report[k] <= 1024:
            errors.append("M11 requires a nonempty actual player artifact: " + k)
    if "not a user device" not in str(report.get("environment", "")):
        errors.append("M11 evidence must identify CI and not a user device.")
    return errors


def validate_release_player(report, scenes=BUILD_SCENES):
    """The Release profile build players get: no development switches, no
    test assemblies, and one launch that reached the title without exceptions."""
    if not isinstance(report, dict):
        return ["M11 Release Player report must be a JSON object."]
    errors = []
    expected = {
        "schema_version": 1, "unity_version": "6000.6.8f1",
        "platform_guid": "cb423bfea44b4d658edb8bc5d91a3024",
        "target": "StandaloneLinux64",
        "release_profile": "Assets/Settings/Build Profiles/Rpg Release Linux.asset",
        "result": "Succeeded", "development_build": False,
        "total_errors": 0, "data_directory_present": True,
        "test_hooks_absent": True, "booted_to_title": True, "boot_exceptions": 0,
    }
    for k, v in expected.items():
        if report.get(k) != v or type(report.get(k)) != type(v):
            errors.append(f"M11 invalid Release Player field: {k}.")
    if report.get("scenes") != list(scenes):
        errors.append("M11 Release build used a scene list different from global ORK scenes.")
    if report.get("scripting_backend") not in ("Mono2x", "IL2CPP"):
        errors.append("M11 Release build has no verified Standalone scripting backend.")
    for k in ("executable_bytes", "build_report_bytes"):
        if type(report.get(k)) is not int or report[k] <= 1024:
            errors.append("M11 Release requires a nonempty actual player artifact: " + k)
    if "not a user device" not in str(report.get("environment", "")):
        errors.append("M11 Release evidence must identify CI and not a user device.")
    return errors


def validate_role_battle_player_frames(builds: Path) -> list[str]:
    errors = []
    for width, height in ROLE_BATTLE_PLAYER_SIZES:
        for stage in ROLE_BATTLE_PLAYER_STAGES:
            filename = f"role-battle-{width}x{height}-{stage}.png"
            frame = builds / filename
            try:
                with frame.open("rb") as stream:
                    header = stream.read(24)
                valid = (
                    frame.stat().st_size >= 1024 and len(header) == 24
                    and header[:8] == PNG_SIGNATURE and header[12:16] == b"IHDR"
                    and struct.unpack(">II", header[16:24]) == (width, height)
                )
            except OSError:
                valid = False
            if not valid:
                errors.append(f"Missing or invalid {width}x{height} role battle Player frame: {filename}")
    return errors


def validate_trial_route_starts(log):
    snapshots = {}
    for route in ("BELL", "COMBAT"):
        matches = re.findall(rf"^RPG_ROUTE_START:{route}:(.+)$", log, re.MULTILINE)
        if len(matches) != 1:
            return ["Expected one fresh EchoWell route snapshot for " + route]
        snapshots[route] = matches[0].strip()
    if snapshots["BELL"] != snapshots["COMBAT"]:
        return ["EchoWell routes must start from the same positions, HP, and rescue flags."]
    return []


def unity_result_errors(xml_path, expected_tests):
    """Require exactly the expected Unity test cases, each passed once."""
    errors = []
    try:
        result = ET.parse(xml_path).getroot()
        cases = list(result.iter("test-case"))
        names = Counter(case.get("fullname") or "<unnamed test>" for case in cases)
        missing = sorted(expected_tests.difference(names))
        unexpected = sorted(names.keys() - expected_tests)
        duplicates = sorted(name for name, count in names.items() if count > 1)
        for label, differences in (
            ("Missing", missing), ("Unexpected", unexpected), ("Duplicate", duplicates)
        ):
            if differences:
                errors.append(f"{label} Unity tests: " + ", ".join(differences))
        if result.get("result") != "Passed" or any(case.get("result") != "Passed" for case in cases):
            errors.append("All configured Unity tests must pass; skipped/inconclusive tests are invalid.")
    except (OSError, ET.ParseError) as error:
        errors.append(f"Missing or invalid test XML: {error}")
    return errors


def editmode_markers_for(mode, has_trial_scene, expected_tests):
    full_suite, trial_suite, _ = evidence_scope(mode, has_trial_scene)
    markers = ("RPG_BOOTSTRAP_PLAY_VALIDATED:first", "RPG_BOOTSTRAP_PLAY_VALIDATED:second",
               URP2D_MARKER, "RPG_TILEMAP_VALIDATED",
               "RPG_AUDIO_MIXER_VALIDATED",
               "RPG_LOCALIZATION_VALIDATED")
    if full_suite:
        markers += (ORK_UI_MARKER, RELEASE_PLAYER_MARKER)
    if trial_suite:
        markers += TRIAL_MARKERS
    if "Rpg.Tests.Editor.EchoWellTrialTests.BellOnlyRescueWorksWithoutOptionalCluesOrEscortRope" in expected_tests:
        markers += ("RPG_BELL_ONLY_RESCUE_VALIDATED",)
    return markers


def format_skipped_trial_evidence(skipped):
    if not skipped:
        return ""
    return (
        f"\n### SKIPPED trial evidence ({TRIAL_SCENE} absent)\n"
        "The full Rpg.Tests.Editor suite and all general evidence were still required.\n"
        + "".join(f"- SKIPPED: {item}\n" for item in skipped)
    )


def collect(mode):
    root = Path(__file__).resolve().parents[1]
    os.chdir(root)
    evidence = root / "artifacts/p0"
    evidence.mkdir(parents=True, exist_ok=True)
    errors = []
    action_outcome = os.environ.get("P0_UNITY_ACTION_OUTCOME")
    if action_outcome and action_outcome != "success":
        errors.append(f"Unity action did not succeed: {action_outcome}.")
    sha = git("rev-parse", "HEAD").decode().strip()
    if os.environ.get("P0_EXPECTED_SHA", os.environ.get("GITHUB_SHA", sha)) != sha:
        errors.append("Checkout HEAD does not match the requested candidate SHA.")

    changed = git("diff", "--name-only", "-z", "HEAD", "--", *SOURCE_PATHS)
    untracked = git("ls-files", "--others", "--exclude-standard", "-z", "--", *SOURCE_PATHS)
    paths = sorted(set(p.decode() for p in (changed + untracked).split(b"\0") if p))
    (evidence / "source-status.txt").write_bytes(git("status", "--short", "--", *SOURCE_PATHS))
    (evidence / "candidate.patch").write_bytes(git("diff", "--binary", "HEAD", "--", *SOURCE_PATHS))
    hashes = {}
    with zipfile.ZipFile(evidence / "candidate-files.zip", "w", zipfile.ZIP_DEFLATED) as archive:
        for name in paths:
            path = root / name
            if path.is_file():
                archive.write(path, name)
                hashes[name] = hashlib.sha256(path.read_bytes()).hexdigest()
            else:
                hashes[name] = None  # A reviewed deletion is represented in candidate.patch.
    if mode == "verify" and paths:
        errors.append("Verification changed source files: " + ", ".join(paths))
        # Do not hide or normalize Unity's source changes. Print a bounded,
        # read-only diff for the two common auto-reserialized graphics assets,
        # so the actual generated values can be reviewed and committed before
        # a new exact-SHA clean verification.
        graphics_paths = (
            "ProjectSettings/GraphicsSettings.asset",
            "ProjectSettings/QualitySettings.asset",
        )
        if any(path in paths for path in graphics_paths):
            patch = git("diff", "--", *graphics_paths).decode("utf-8", "replace")
            print("P0_PROJECT_SETTINGS_DIFF_BEGIN")
            print(patch[:24000])
            print("P0_PROJECT_SETTINGS_DIFF_END")

    has_trial_scene = (root / TRIAL_SCENE).is_file()
    full_suite, trial_suite, skipped = evidence_scope(mode, has_trial_scene)
    expected_tests = expected_tests_for(mode, has_trial_scene)
    performance = None
    memory_phases = None
    test_player = None
    if full_suite:
        try:
            release_path = evidence / "builds" / "rpg-release-linux.json"
            errors.extend(validate_release_player(
                json.loads(release_path.read_text()),
                BUILD_SCENES if has_trial_scene else BUILD_SCENES[:1]))
        except (OSError, ValueError, TypeError, AttributeError) as error:
            errors.append(f"Missing or invalid M11 Linux Release Player evidence: {error}")
    if trial_suite:
        try:
            report_path = evidence / "builds" / "echo-well-test-linux.json"
            test_player = json.loads(report_path.read_text())
            errors.extend(validate_build_profile_player(test_player))
        except (OSError, ValueError, TypeError, AttributeError) as error:
            errors.append(f"Missing or invalid M11 Linux Player build evidence: {error}")
        errors.extend(validate_role_battle_player_frames(evidence / "builds"))
        for filename in TRIAL_FRAMES:
            frame = evidence / "trial" / filename
            if not frame.is_file() or frame.stat().st_size < 1024:
                errors.append(f"Missing EchoWell frame: {filename}")

        # Independently validate the end-to-end Play Mode performance artifact.
        # Reject absent, zero, non-finite, or internally inconsistent measurements.
        path = evidence / "performance" / "echo-well-playmode.json"
        try:
            performance = json.loads(path.read_text())
            if performance.get("schema_version") != 1:
                errors.append("EchoWell performance schema is not version 1.")
            if performance.get("unity_version") != "6000.6.8f1":
                errors.append("EchoWell performance Unity version does not match the pinned editor.")
            if performance.get("sample_source") != "UnityEngine.Time.unscaledDeltaTime":
                errors.append("EchoWell performance source is not a Play Mode frame interval.")
            if performance.get("scenario") != "echo-well-ring-wrap-retreat-reload-reenter":
                errors.append("EchoWell performance scenario does not match the tested path.")

            samples = performance.get("frame_samples")
            if type(samples) is not int or samples < 30:
                errors.append("EchoWell performance must contain at least 30 real frame samples.")

            timings = []
            for key in ("frame_time_ms_p50", "frame_time_ms_p95", "frame_time_ms_max"):
                value = performance.get(key)
                if type(value) not in (int, float) or not math.isfinite(value) or value <= 0:
                    errors.append(f"EchoWell {key} must be positive and finite.")
                else:
                    timings.append(value)
            if len(timings) == 3 and not (timings[0] <= timings[1] <= timings[2]):
                errors.append("EchoWell frame time percentiles are inconsistent.")

            for key in ("gc_gen0_collections_delta", "gc_gen1_collections_delta", "gc_gen2_collections_delta",
                        "managed_heap_start_bytes", "managed_heap_end_bytes", "managed_heap_peak_bytes"):
                value = performance.get(key)
                if type(value) is not int or value < 0:
                    errors.append(f"EchoWell {key} is missing or negative.")
            heap = [performance.get(k) for k in
                    ("managed_heap_start_bytes", "managed_heap_end_bytes", "managed_heap_peak_bytes")]
            if all(type(v) is int and v >= 0 for v in heap) and heap[2] < max(heap[0], heap[1]):
                errors.append("EchoWell peak heap is below its starting or ending sample.")
        except (OSError, ValueError, TypeError, AttributeError) as error:
            errors.append(f"Missing or invalid EchoWell performance artifact: {error}")

        # M10 always derives actual before/after samples from the same CI
        # EchoWell story, with Unity native/managed metrics and asset counts.
        try:
            memory_path = evidence / "performance" / "echo-well-memory-phases.json"
            memory_phases = json.loads(memory_path.read_text())
            errors.extend(validate_memory_phases(memory_phases))
        except (OSError, ValueError, TypeError, AttributeError) as error:
            errors.append(f"Missing or invalid M10 memory evidence: {error}")

    if full_suite:
        # M04PreflightCastOffHandoffTests captures these; not trial-specific.
        errors.extend(validate_m06_story_frames(evidence))
        errors.extend(validate_m07_portrait_frames(evidence))
        # RpgTitleContinueTests, RpgTitleAutosaveTests and ReturnStoryResumeTests capture these.
        errors.extend(validate_title_continue_frames(evidence))
        # M08LinchaoNightTownLoopTests captures these.
        errors.extend(validate_m08_night_town_frames(evidence))
        errors.extend(validate_sized_story_frames(evidence, CAMPAIGN_MAP_FRAMES, "Campaign map"))
        # M00MemorialSquareTests captures these.
        errors.extend(validate_sized_story_frames(evidence, M00_PAUSE_FRAMES, "M00 pause"))

    errors.extend(unity_result_errors(evidence / "editmode-results.xml", expected_tests))

    for filename in ("test-editor-exit-code.txt", "batch-editor-exit-code.txt"):
        try:
            if (evidence / filename).read_text().strip() != "0":
                errors.append(f"{filename} is not zero.")
        except OSError:
            errors.append(f"Missing {filename}.")
    editmode_markers = editmode_markers_for(mode, has_trial_scene, expected_tests)
    for filename, markers in {
        "editmode.log": editmode_markers,
        "batch.log": ("RPG_BOOTSTRAP_VALIDATED",),
    }.items():
        try:
            log = (evidence / filename).read_text(errors="replace")
            errors.extend(f"Missing {marker} in {filename}." for marker in markers if marker not in log)
            if filename == "editmode.log" and trial_suite:
                errors.extend(validate_trial_route_starts(log))
                for cost in ("BELL:world=4:turn=0:escort=3", "COMBAT:world=1:turn=3:escort=3"):
                    if "RPG_ROUTE_COST:" + cost not in log:
                        errors.append("Missing verified EchoWell route cost: " + cost)
            import_error = UNITY_COMPILER_ERROR.search(log)
            if import_error:
                errors.append(f"Unity import or compile error in {filename}: {import_error.group(0)}")
        except OSError:
            errors.append(f"Missing {filename}.")

    lock = root / "Packages/packages-lock.json"
    ugui_version = None
    if lock.is_file():
        (evidence / "packages-lock.json").write_bytes(lock.read_bytes())
        try:
            ugui = json.loads(lock.read_text())["dependencies"]["com.unity.ugui"]
            ugui_version = ugui["version"]
            if not ugui_version.startswith("2."):
                errors.append(f"Expected the editor's UGUI 2.x, got {ugui_version}.")
            print(f"Resolved UGUI: {ugui_version}")
        except (KeyError, ValueError) as error:
            errors.append(f"Invalid UGUI package lock entry: {error}")
    else:
        errors.append("Unity did not generate Packages/packages-lock.json.")
    vendor = subprocess.run([sys.executable, "tools/verify_ork.py"], capture_output=True, text=True)
    (evidence / "vendor-verification.txt").write_text(vendor.stdout + vendor.stderr)
    if vendor.returncode:
        errors.append("ORK vendor package verification failed.")

    status = "failed" if errors else ("prepared-candidate" if mode == "prepare" else "passed-clean-candidate")
    report = {
        "source_sha": os.environ.get("GITHUB_SHA", sha),
        "candidate_sha": sha if mode == "verify" else None,
        "mode": mode,
        "status": status,
        "unity": "6000.6.8f1",
        "ugui": ugui_version,
        "unity_action_outcome": action_outcome,
        "run_url": f"{os.environ.get('GITHUB_SERVER_URL', 'https://github.com')}/{os.environ.get('GITHUB_REPOSITORY', '')}/actions/runs/{os.environ.get('GITHUB_RUN_ID', '')}",
        "changed_files_sha256": hashes,
        "performance": performance if trial_suite else None,
        "memory_phases": memory_phases if trial_suite else None,
        "test_player": test_player if trial_suite else None,
        "trial_scene_present": has_trial_scene,
        "skipped_trial_evidence": list(skipped),
        "errors": errors,
        "note": "Preparation verifies SHA plus generated files; commit reviewed files and rerun verify for clean-SHA evidence.",
    }
    (evidence / "validation.json").write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n")
    summary = f"P0 evidence: {status} ({sha})\n" + "".join(f"- {error}\n" for error in errors)
    summary += format_skipped_trial_evidence(skipped)
    if skipped:
        print(f"::warning title=EchoWell trial evidence SKIPPED::{TRIAL_SCENE} is absent; "
              f"{len(skipped)} trial-only evidence items were not required. "
              "The full Unity test suite remained required.")
    if performance is not None:
        summary += format_performance_summary(performance)
    print(summary, end="")
    if os.environ.get("GITHUB_STEP_SUMMARY"):
        with open(os.environ["GITHUB_STEP_SUMMARY"], "a") as stream:
            stream.write(summary)
    return bool(errors)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("mode", choices=("prepare", "verify"))
    sys.exit(collect(parser.parse_args().mode))
