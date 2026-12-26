"""tools/localization/inline_copy_inventory.py counts inline Chinese UI literals in game code only."""
import json
import re
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import inline_copy_inventory as inv  # noqa: E402


class InventoryTest(unittest.TestCase):
    def test_counts_runtime_literals_only(self):
        with tempfile.TemporaryDirectory() as d:
            root = Path(d)
            files = {
                "Assets/Game/Runtime/A.cs": 'var a = zh ? "开始" : "Start";\n// "注释"\nvar b = "plain";\nvar c = "，";\n',
                "Assets/Game/Runtime/B.cs": 'var d = "说：\\"好\\"";\n',
                "Assets/Game/Tests/Editor/T.cs": 'Assert("开始");\n',
                "Assets/Game/Editor/E.cs": 'Log("开始");\n',
            }
            for rel, text in files.items():
                (root / rel).parent.mkdir(parents=True, exist_ok=True)
                (root / rel).write_text(text, encoding="utf-8")
            self.assertEqual(inv.inventory(root), [(2, "Assets/Game/Runtime/A.cs"), (1, "Assets/Game/Runtime/B.cs")])

    def test_migrated_screens_stay_free_of_inline_copy(self):
        # Screens whose copy moved to the saved tables; a new inline literal here
        # would bypass the tables again.
        migrated = {
            "Assets/Game/Runtime/Story/Main/M00/M00MemorialSquare.cs",
            "Assets/Game/Runtime/Story/Main/M00/M00HanQiaoMeetingView.cs",
            "Assets/Game/Runtime/Presentation/Directors/RpgBattleActionBannerDirector.cs",
            "Assets/Game/Runtime/Presentation/Directors/RpgBattleCinematicsOverlayDirector.cs",
            "Assets/Game/Runtime/Presentation/Directors/RpgBattleTurnIndicatorDirector.cs",
            "Assets/Game/Runtime/Presentation/Directors/RpgCombatStatusIconsDirector.cs",
            "Assets/Game/Runtime/Presentation/Directors/RpgInteractPromptBubbleDirector.cs",
            "Assets/Game/Runtime/Presentation/Directors/RpgItemPickupToastDirector.cs",
            "Assets/Game/Runtime/Presentation/Directors/RpgObjectiveUpdateBannerDirector.cs",
            "Assets/Game/Runtime/Presentation/Directors/RpgSaveSealToastDirector.cs",
            "Assets/Game/Runtime/Story/Campaign/ReturnStoryLedgerView.cs",
            "Assets/Game/Runtime/Story/Main/M09/M09BerthTableView.cs",
            "Assets/Game/Runtime/UI/Hud/RpgCampaignMapHud.cs",
            "Assets/Game/Runtime/UI/Hud/RpgLargeMapMinimapAndBeaconHud.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapBestiaryHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapBountyBoardHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapCacheAndShortcutHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapCampMerchantHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapCartographyReputationHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapDangerTacticalBriefHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapExpeditionDigestHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapExpeditionMilestonesHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapExpeditionReadinessHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapFastTravelBeaconHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapFieldRumorAndLoreHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapFieldSupplyHotbarHud.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapMinimapHud.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapQuestJournalPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapQuickMenuDockHud.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapReconPulseHudBar.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapSaveSlotHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapTravelItineraryHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapWeatherAdvisoryHudBadge.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapWorldAtlasHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapWorldGazetteerHudPanel.cs",
            "Assets/Game/Runtime/UI/Menus/RpgStoryPauseView.cs",
            "Assets/Game/Runtime/World/Locations/RedSaltHarborExplorationHost.cs",
            "Assets/Game/Runtime/World/Map/RpgMapCampHavenService.cs",
            "Assets/Game/Runtime/World/Map/RpgMapCampProvisioningService.cs",
            "Assets/Game/Runtime/World/Map/RpgMapCampfireJournalDigestService.cs",
            "Assets/Game/Runtime/World/Map/RpgMapDangerVictoryRewardService.cs",
            "Assets/Game/Runtime/World/Map/RpgMapDangerZoneTacticalBriefService.cs",
            "Assets/Game/Runtime/World/Map/RpgMapFastTravelItineraryService.cs",
            "Assets/Game/Runtime/World/Map/RpgMapFastTravelRoutePlanner.cs",
            "Assets/Game/Runtime/World/Map/RpgMapFieldReconScannerService.cs",
            "Assets/Game/Runtime/World/Map/RpgMapFieldSupplyUseService.cs",
            "Assets/Game/Runtime/World/Map/RpgMapGrandRuntimeFacade.cs",
            "Assets/Game/Runtime/World/Map/RpgMapRuntimeDriver.cs",
            "Assets/Game/Runtime/World/Map/RpgMapWaypointNavigator.cs",
            "Assets/Game/Runtime/World/Map/RpgMapWeatherAndTimeOfDay.cs",
            "Assets/Game/Runtime/World/Map/RpgMapWeatherTravelAdvisoryService.cs",
            "Assets/Game/Runtime/World/Map/RpgMapWorldGazetteerService.cs",
            "Assets/Game/Runtime/World/Stage/RpgStageWalk.cs",
        }
        for rel in migrated:
            self.assertTrue((inv.ROOT / rel).is_file(), rel)
        left = {rel for _, rel in inv.inventory()} & migrated
        self.assertEqual(left, set())


    def test_m01_west_lane_keeps_only_speaker_tokens_inline(self):
        # The West Lane copy lives in tools/localization/strings/m01_west_lane.json; the one
        # inline Chinese line left is the pager's speaker-name tokens, which match the text.
        rel = "Assets/Game/Runtime/Story/Main/M01/M01WestLaneView.cs"
        lines = [line for line in (inv.ROOT / rel).read_text(encoding="utf-8").splitlines()
                 if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(len(lines), 1, lines)
        self.assertIn("RpgDialoguePager.AttachScene(", lines[0])

    def test_m01_homecoming_keeps_only_saved_pension_path_values_inline(self):
        # Xiaodou's greeting lives in tools/localization/strings/m01_xiaodou_greeting.json.
        # The three literals left are PensionPathFor's saved story values, not display copy.
        rel = "Assets/Game/Runtime/Story/Main/M01/M01HomecomingResponse.cs"
        lines = [line.strip() for line in (inv.ROOT / rel).read_text(encoding="utf-8").splitlines()
                 if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(lines, ['return "公开";', 'return "隐瞒";', 'return "未处理";'])
    def test_m01_dock_briefing_keeps_only_speaker_tokens_inline(self):
        # The warehouse copy lives in tools/localization/strings/m01_dock_briefing.json.
        # M01DockBriefing.cs carries none; the view keeps the pager's speaker-name tokens.
        found = {}
        for name in ("M01DockBriefing.cs", "M01DockBriefingView.cs"):
            path = inv.ROOT / "Assets/Game/Runtime/Story/Main/M01" / name
            found[name] = [line for line in path.read_text(encoding="utf-8").splitlines()
                           if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found["M01DockBriefing.cs"], [])
        self.assertEqual(len(found["M01DockBriefingView.cs"]), 1, found)
        self.assertIn("RpgDialoguePager.AttachScene(", found["M01DockBriefingView.cs"][0])

    def test_m02_harbor_desk_keeps_only_speaker_tokens_inline(self):
        # The harbor office copy lives in tools/localization/strings/m02_harbor_desk.json.
        found = {}
        for name in ("M02HarborDesk.cs", "M02HarborDeskView.cs"):
            path = inv.ROOT / "Assets/Game/Runtime/Story/Main/M02" / name
            found[name] = [line for line in path.read_text(encoding="utf-8").splitlines()
                           if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found["M02HarborDesk.cs"], [])
        self.assertEqual(len(found["M02HarborDeskView.cs"]), 1, found)
        self.assertIn('"Han Qiao", "韩峤"', found["M02HarborDeskView.cs"][0])

    def test_m02_missing_return_keeps_only_saved_value_and_speaker_tokens_inline(self):
        # The lit-window review copy lives in tools/localization/strings/m02_missing_return.json.
        # The pension path value is saved story state, not display copy.
        found = {}
        for name in ("M02MissingReturnReview.cs", "M02MissingReturnView.cs"):
            path = inv.ROOT / "Assets/Game/Runtime/Story/Main/M02" / name
            found[name] = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                           if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found["M02MissingReturnReview.cs"], ['return "改登记为失踪归还";'])
        self.assertEqual(len(found["M02MissingReturnView.cs"]), 1, found)
        self.assertIn('"Han Qiao", "韩峤"', found["M02MissingReturnView.cs"][0])

    def test_m02_bridge_inquiry_keeps_only_speaker_tokens_inline(self):
        # The broken-bridge inquiry copy lives in tools/localization/strings/m02_bridge_inquiry.json.
        found = {}
        for name in ("M02BridgeInquiry.cs", "M02BridgeInquiryView.cs"):
            path = inv.ROOT / "Assets/Game/Runtime/Story/Main/M02" / name
            found[name] = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                           if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found["M02BridgeInquiry.cs"], [])
        self.assertEqual(len(found["M02BridgeInquiryView.cs"]), 1, found)
        self.assertIn('"Old keeper", "老守桥人", "守桥老人"', found["M02BridgeInquiryView.cs"][0])

    def test_m02_qi_que_night_keeps_only_speaker_tokens_inline(self):
        # The dock warehouse night copy lives in tools/localization/strings/m02_qi_que_night.json.
        found = {}
        for name in ("M02QiQueNight.cs", "M02QiQueNightView.cs"):
            path = inv.ROOT / "Assets/Game/Runtime/Story/Main/M02" / name
            found[name] = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                           if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found["M02QiQueNight.cs"], [])
        self.assertEqual(len(found["M02QiQueNightView.cs"]), 1, found)
        self.assertIn('"Qi Que", "祁雀"', found["M02QiQueNightView.cs"][0])

    def test_m02_harbor_visit_has_no_inline_copy(self):
        # The evidence toast labels live in tools/localization/strings/m02_harbor_visit.json.
        path = inv.ROOT / "Assets/Game/Runtime/Story/Main/M02/M02HarborVisit.cs"
        found = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                 if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found, [])

    def test_m03_lu_jun_keeps_only_saved_values_and_speaker_tokens_inline(self):
        # The Lu Jun camp copy lives in tools/localization/strings/m03_lu_jun.json.
        # The voyage path values are saved story state, not display copy.
        found = {}
        for name in ("M03LuJunEncounter.cs", "M03LuJunView.cs"):
            path = inv.ROOT / "Assets/Game/Runtime/Story/Main/M03" / name
            found[name] = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                           if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found["M03LuJunEncounter.cs"], [
            'case M03VoyageChoice.LuJunEscort: return "陆钧护航";',
            'case M03VoyageChoice.QiQueMerchant: return "祁雀商路";',
            'case M03VoyageChoice.HanQiaoOfficial: return "韩峤船坞";',
            'case M03VoyageChoice.MixedWithCivilian: return "混合";',
        ])
        # The view also keeps two punctuation tables for Chinese line breaking.
        self.assertEqual(len(found["M03LuJunView.cs"]), 4, found)
        self.assertIn('"Lu Jun", "陆钧"', found["M03LuJunView.cs"][0])
        self.assertIn('"Veteran", "老兵"', found["M03LuJunView.cs"][1])
        self.assertTrue(found["M03LuJunView.cs"][2].startswith("private const string ConfessionNoLineStart = "))
        self.assertTrue(found["M03LuJunView.cs"][3].startswith("private const string ConfessionNoLineEnd = "))

    def test_m04_xiaodou_farewell_keeps_only_speaker_tokens_inline(self):
        # The sugar-figure farewell copy lives in tools/localization/strings/m04_xiaodou_farewell.json.
        found = {}
        for name in ("M04XiaodouFarewell.cs", "M04XiaodouFarewellView.cs"):
            path = inv.ROOT / "Assets/Game/Runtime/Story/Main/M04" / name
            found[name] = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                           if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found["M04XiaodouFarewell.cs"], [])
        self.assertEqual(found["M04XiaodouFarewellView.cs"], ['}, "Xiaodou", "小豆", "A Yuan", "阿鸢", "Boatman", "船工");'])

    def test_m04_qi_que_cup_keeps_only_speaker_tokens_inline(self):
        # The jetty cup farewell copy lives in tools/localization/strings/m04_qi_que_cup.json.
        found = {}
        for name in ("M04QiQueCupEncounter.cs", "M04QiQueCupView.cs"):
            path = inv.ROOT / "Assets/Game/Runtime/Story/Main/M04" / name
            found[name] = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                           if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found["M04QiQueCupEncounter.cs"], [])
        self.assertEqual(found["M04QiQueCupView.cs"], ['}, "Qi Que", "祁雀");'])

    def test_m04_dock_keeps_only_station_ids_and_speaker_tokens_inline(self):
        # The wharf walk HUD and dock preflight copy live in tools/localization/strings/m04_dock.json.
        found = {}
        for name in ("M04DockVerification.cs", "M04DockPreflightView.cs"):
            path = inv.ROOT / "Assets/Game/Runtime/Story/Main/M04" / name
            found[name] = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                           if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        # The six manifest labels are stored bilingual evidence that M04DepartureReadinessView splits.
        self.assertEqual(len(found["M04DockVerification.cs"]), 6)
        self.assertTrue(all(line.startswith("internal const string ") and "ManifestLabel" in line
                            for line in found["M04DockVerification.cs"]))
        self.assertEqual(found["M04DockPreflightView.cs"],
                         ['}, "Courier", "随从", "Lu Jun\'s contact", "陆钧的联络人", "Qi Que", "祁雀");'])

    def test_m04_roster_keeps_no_copy_inline(self):
        # The roster reconciliation copy lives in tools/localization/strings/m04_roster.json.
        path = inv.ROOT / "Assets/Game/Runtime/Story/Main/M04/M04RosterReconciliationView.cs"
        found = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                 if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found, [])

    def test_m04_departure_readiness_keeps_no_copy_inline(self):
        # The departure readiness copy lives in tools/localization/strings/m04_departure_readiness.json.
        path = inv.ROOT / "Assets/Game/Runtime/Story/Main/M04/M04DepartureReadinessView.cs"
        found = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                 if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found, [])

    def test_m04_cast_off_keeps_no_copy_inline(self):
        # The cast-off copy lives in tools/localization/strings/m04_cast_off.json.
        path = inv.ROOT / "Assets/Game/Runtime/Story/Main/M04/M04CastOffView.cs"
        found = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                 if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found, [])

    def test_m05_landing_observation_keeps_no_copy_inline(self):
        # The landing observation copy lives in tools/localization/strings/m05_landing_observation.json.
        path = inv.ROOT / "Assets/Game/Runtime/Story/Main/M05/M05LandingObservationView.cs"
        found = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                 if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found, [])

    def test_m05_harbor_walk_and_survey_keep_only_speaker_tokens_inline(self):
        # Harbor copy lives in tools/localization/strings/m05_harbor.json. The pager's
        # speaker tokens stay inline because they match names inside the stored beats.
        expected = {
            "M05HarborSurvey.cs": [],
            "M05HarborWalkView.cs": [
                '}, "Miner A", "矿工甲", "Miner B", "矿工乙", "Fisherman", "渔民",',
                '"Miner\'s daughter", "矿工家属");',
            ],
        }
        for name, lines in expected.items():
            path = inv.ROOT / "Assets/Game/Runtime/Story/Main/M05" / name
            found = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                     if inv.LITERAL.search(line) and not line.strip().startswith("//")]
            self.assertEqual(found, lines, name)

    def test_m05_seran_letters_keep_only_speaker_tokens_inline(self):
        # Letter copy lives in tools/localization/strings/m05_seran_letters.json. The pager's
        # speaker tokens stay inline because they match the name inside the stored beats.
        path = inv.ROOT / "Assets/Game/Runtime/Story/Main/M05/M05SeranLettersView.cs"
        found = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                 if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found, ['}, "Old Seran man", "瑟兰老头");'])

    def test_m05_last_ferry_keeps_no_copy_inline(self):
        # The last-ferry prompts live in tools/localization/strings/m05_last_ferry.json.
        path = inv.ROOT / "Assets/Game/Runtime/Story/Main/M05/M05LastFerry.cs"
        found = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                 if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found, [])

    def test_st01_white_reed_backstage_keeps_only_speaker_tokens_inline(self):
        # The backstage copy lives in tools/localization/strings/st01_white_reed_backstage.json;
        # the one inline Chinese line left is the pager's speaker-name tokens.
        path = inv.ROOT / "Assets/Game/Runtime/Story/Regional/ST01/ST01WhiteReedBackstageView.cs"
        found = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                 if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(len(found), 1, found)
        self.assertIn('"Liu Man", "柳蔓", "Liu Ling", "柳翎", "A Shao", "阿芍"', found[0])

    def test_m06_recon_keeps_only_speaker_tokens_inline(self):
        # Recon copy lives in tools/localization/strings/m06_recon.json. The pager's
        # speaker tokens stay inline because they match names inside the stored findings.
        expected = {
            "M06MineCampReconSession.cs": [],
            "M06MineCampExplorationHost.cs": [],
            "M06MineCampReconView.cs": [
                '}, "Old guard", "押运处的老兵", "Old man", "煎鱼的老头",',
                '"Skinny boy", "一个瘦小的少年", "Pump hand", "一个泵工");',
            ],
        }
        for name, lines in expected.items():
            path = inv.ROOT / "Assets/Game/Runtime/Story/Main/M06" / name
            found = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                     if inv.LITERAL.search(line) and not line.strip().startswith("//")]
            self.assertEqual(found, lines, name)

    def test_m06_pump_reunion_keeps_only_speaker_tokens_inline(self):
        # Pump-room reunion copy lives in tools/localization/strings/m06_pump_reunion.json.
        # The pager's speaker tokens stay inline because they match names inside the beats.
        expected = {
            "M06PumpRoomReunionSession.cs": [],
            "M06PumpRoomReunionView.cs": [
                '}, "Shen Li", "沈砾", "Xiaoqi", "小七", "Oulin", "欧林", "Uncle Liang", "梁伯",',
                '"Yida", "易达", "Miner", "矿工");',
            ],
        }
        for name, lines in expected.items():
            path = inv.ROOT / "Assets/Game/Runtime/Story/Main/M06" / name
            found = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                     if inv.LITERAL.search(line) and not line.strip().startswith("//")]
            self.assertEqual(found, lines, name)

    def test_m10_assembly_keeps_only_speaker_tokens_inline(self):
        # Jingwan assembly copy lives in tools/localization/strings/m10_assembly.json. The
        # pager's speaker tokens stay inline because they match names inside the stored beats.
        path = inv.ROOT / "Assets/Game/Runtime/Story/Main/M10/M10AssemblyView.cs"
        found = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                 if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found, ['}, "Yi Lei", "伊蕾", "Han Qiao", "韩峤", "Sailor", "跑船的人");'])

    def test_m11_reverse_rescue_keeps_only_speaker_tokens_inline(self):
        # Huilan Pass rescue copy lives in tools/localization/strings/m11_reverse_rescue.json.
        # The pager's speaker tokens stay inline because they match names inside the beats.
        path = inv.ROOT / "Assets/Game/Runtime/Story/Main/M11/M11ReverseRescueView.cs"
        found = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                 if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found, ['}, "Shen Li", "沈砾", "Oulin", "欧林", "Young man", "年轻人", "Guard", "守军");'])

    def test_m12_bridge_truth_keeps_only_speaker_tokens_inline(self):
        # Bell-tower truth copy lives in tools/localization/strings/m12_bridge_truth.json.
        # The pager's speaker tokens stay inline because they match names inside the beats.
        path = inv.ROOT / "Assets/Game/Runtime/Story/Main/M12/M12BridgeTruthView.cs"
        found = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                 if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found, [
            '}, "Lu Jun", "陆钧", "Shen Li", "沈砾", "Aunt Jiang", "姜婶",',
            '"Han Qiao", "韩峤", "Yi Lei", "伊蕾", "Lin Su", "林素");',
        ])

    def test_m14_final_passage_keeps_only_speaker_tokens_inline(self):
        # Final-passage copy lives in tools/localization/strings/m14_final_passage.json.
        # The pager's speaker tokens stay inline because they match names inside the beats.
        path = inv.ROOT / "Assets/Game/Runtime/Story/Main/M14/M14FinalPassageView.cs"
        found = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                 if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found, [
            '}, "Deputy", "副手", "Supervisor", "监察人", "Yi Lei", "伊蕾", "A Yuan", "阿鸢", "Lu Jun", "陆钧");',
        ])

    def test_m15_final_roll_call_keeps_only_speaker_tokens_inline(self):
        # Final roll-call copy lives in tools/localization/strings/m15_final_roll_call.json.
        # The pager's speaker tokens stay inline because they match names inside the beats.
        path = inv.ROOT / "Assets/Game/Runtime/Story/Main/M15/M15FinalRollCallView.cs"
        found = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                 if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found, [
            '}, "Aunt Jiang", "姜婶", "Han Qiao", "韩峤", "Xiaoqi", "小七", "Tao Ji", "陶霁", "Stonemason", "石匠", "Xiaodou", "小豆", "Shen Li", "沈砾", "Hao Lie", "郝烈", "Qi Que", "祁雀", "Oulin", "欧林", "A Yuan", "阿鸢", "Old woman", "老妇人", "Ruiya", "蕊亚", "Yida", "易达", "Uncle Liang", "梁伯", "Chen Yan", "陈砚", "Ding Yue", "丁岳", "Shi Leng", "石棱");',
        ])

    def test_m16_epilogue_keeps_only_speaker_tokens_inline(self):
        # Epilogue copy lives in tools/localization/strings/m16_epilogue.json.
        # The pager's speaker tokens stay inline because they match names inside the beats.
        path = inv.ROOT / "Assets/Game/Runtime/Story/Main/M16/M16EpilogueView.cs"
        found = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                 if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found, ['}, "Shen Li", "沈砾");'])

    def test_st04_echo_valley_keeps_only_speaker_tokens_inline(self):
        # Echo Valley copy lives in tools/localization/strings/st04_echo_valley.json.
        # The pager's speaker tokens stay inline because they match names inside the beats.
        path = inv.ROOT / "Assets/Game/Runtime/Story/Regional/ST04/ST04EchoValleyView.cs"
        found = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                 if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found, ['}, "Sang Jing", "桑荆", "Meng Hui", "孟茴", "Surveyor", "测路人");'])

    def test_st05_two_doors_keeps_only_speaker_tokens_inline(self):
        # ST-05 copy lives in tools/localization/strings/st05_two_doors.json.
        # The pager's speaker tokens stay inline because they match names inside the beats.
        path = inv.ROOT / "Assets/Game/Runtime/Story/Regional/ST05/ST05TwoDoorsView.cs"
        found = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                 if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found, ['}, "Yu He", "郁禾", "Cheng Wu", "程午");'])

    def test_st03_bathhouse_keeps_only_speaker_tokens_inline(self):
        # ST-03 copy lives in tools/localization/strings/st03_bathhouse.json.
        # The pager's speaker tokens stay inline because they match names inside the beats.
        path = inv.ROOT / "Assets/Game/Runtime/Story/Regional/ST03/ST03BathhouseView.cs"
        found = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                 if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found, ['}, "He Di", "贺荻", "Wu Su", "伍肃", "Stoker", "炉工");'])

    def test_st02_river_lanterns_keeps_only_speaker_tokens_inline(self):
        # ST-02 copy lives in tools/localization/strings/st02_river_lanterns.json.
        # The pager's speaker tokens stay inline because they match names inside the beats.
        path = inv.ROOT / "Assets/Game/Runtime/Story/Regional/ST02/ST02RiverLanternsView.cs"
        found = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                 if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found, ['}, "Xie Zhi", "谢枝", "Wen Sheng", "闻笙", "Town clerk", "承办人");'])

    def test_rc05_third_squad_keeps_only_speaker_tokens_inline(self):
        # RC-05 copy lives in tools/localization/strings/rc05_third_squad.json.
        # The pager's speaker tokens stay inline because they match names inside the beats.
        path = inv.ROOT / "Assets/Game/Runtime/Story/Regional/RC05/RC05ThirdSquadView.cs"
        found = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                 if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found, [
            '}, "Hao Lie", "郝烈", "Zheng Yuan", "郑沅", "Tax officer", "税吏",',
            '"Recruiter", "招募人", "Market-goer", "赶集的人", "A voice", "声音",',
            '"Boatman", "船工");',
        ])

    def test_rc02_zheng_yuan_keeps_only_speaker_tokens_inline(self):
        # RC-02 copy lives in tools/localization/strings/rc02_zheng_yuan.json.
        # The pager's speaker tokens stay inline because they match names inside the beats.
        path = inv.ROOT / "Assets/Game/Runtime/Story/Regional/RC02/RC02ZhengYuanView.cs"
        found = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                 if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found, [
            '}, "Yi Lei", "伊蕾", "Shi Leng", "石棱", "The man", "男人",',
            '"The old woman", "老妇人");',
        ])

    def test_rc03_baiji_mine_keeps_only_speaker_tokens_inline(self):
        # RC-03 copy lives in tools/localization/strings/rc03_baiji_mine.json.
        # The pager's speaker tokens stay inline because they match names inside the beats.
        path = inv.ROOT / "Assets/Game/Runtime/Story/Regional/RC03/RC03BaijiMineView.cs"
        found = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                 if inv.LITERAL.search(line) and not line.strip().startswith("//")]
        self.assertEqual(found, ['}, "Chairman Luo", "罗会长", "Lan Ruo", "蓝箬", "Old miner", "老矿工");'])

    def test_rc04_reef_views_keep_only_speaker_tokens_inline(self):
        # RC-04 copy lives in tools/localization/strings/rc04_reef.json.
        # The pagers' speaker tokens stay inline because they match names inside the beats.
        expected = {
            "RC04ReefListeningView.cs": ['}, "The fisherwoman", "渔婆");'],
            "RC04ReefResolutionView.cs": ['}, "Ding Yue", "丁岳", "The fisherwoman", "渔婆", "A Yuan", "阿鸢", "Qi Que", "祁雀");'],
        }
        for name, lines in expected.items():
            path = inv.ROOT / "Assets/Game/Runtime/Story/Regional/RC04" / name
            found = [line.strip() for line in path.read_text(encoding="utf-8").splitlines()
                     if inv.LITERAL.search(line) and not line.strip().startswith("//")]
            self.assertEqual(found, lines, name)

    def test_rc04_copy_wrappers_use_exact_saved_keys(self):
        # The general inventory checks inline CJK, and repo_rules checks direct
        # RpgUiLocalization calls. The two RC04 views forward through Copy().
        expected = set(json.loads(
            (inv.ROOT / "tools/localization/strings/rc04_reef.json").read_text(encoding="utf-8")))
        calls = re.compile(
            r'//[^\n]*|/\*[\s\S]*?\*/|'
            r'\b(Copy|RpgUiLocalization\.Get)\s*\(\s*"([^"]+)"')
        # The views may still use a shared direct label outside the chapter.
        chapter_prefix = ("rc04.reef_listening.", "rc04.reef_resolution.")
        view_root = inv.ROOT / "Assets/Game/Runtime/Story/Regional/RC04"
        used = set()
        for name in ("RC04ReefListeningView.cs", "RC04ReefResolutionView.cs"):
            source = (view_root / name).read_text(encoding="utf-8")
            used.update(key for function, key in calls.findall(source)
                        if function == "Copy" or (key and key.startswith(chapter_prefix)))
        self.assertSetEqual(used, expected)

if __name__ == "__main__":
    unittest.main()
