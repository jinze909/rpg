using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M16 来信: settled RC-03 (Baiji), RC-04 (Ding Yue),
    /// ST-03 (Zhongling bathhouse) and ST-04 (Zhongling road) cases each leave
    /// one letter on the desk, worded by
    /// the outcome actually saved; unsettled ones leave none.
    /// </summary>
    public sealed class M16RegionalLettersTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void RecordBaiji(RC03Resolution resolution, Func<string, int> read, Action<string, int> write)
        {
            bool stay = resolution == RC03Resolution.StayOneYearByConsent;
            Assert.That(RC03BaijiMineFacts.TryRecord(new RC03BaijiMineRecord(
                RC03IslandVisits.All, resolution, true, true, stay, true), read, write), Is.True);
        }

        private static void RecordReef(RC04Resolution resolution, Func<string, int> read, Action<string, int> write)
        {
            bool song = resolution == RC04Resolution.KillMimicBeastWithAyuanSong;
            bool decoy = resolution == RC04Resolution.KillMimicBeastWithPreparedDecoy;
            Assert.That(RC04DingYueReefFacts.TryRecord(new RC04ReefRecord(
                RC04DingYueReefFacts.RequiredListeningRounds, song, resolution, decoy), read, write), Is.True);
        }

        private static void RecordBathhouse(ST03BathhouseChoice choice, Func<string, int> read, Action<string, int> write)
        {
            Assert.That(ST03BathhouseFacts.TryRecord(new ST03BathhouseRecord(
                choice, true, true, true, true), read, write), Is.True);
        }

        private static Action<Func<string, int>, Action<string, int>> Valley(
            ST04RoadResolution resolution, bool otherQuarry = false, bool stoneDelivered = false) =>
            (read, write) =>
            {
                ST04BeastHandling handling =
                    resolution == ST04RoadResolution.KillAdultsAndCloseWell ? ST04BeastHandling.Slain
                    : resolution == ST04RoadResolution.ReturnBeastsAndUseCostlyLongRoad
                        ? ST04BeastHandling.LedBackToOldHabitat
                        : ST04BeastHandling.ContainedAwayFromClosedRoad;
                Assert.That(ST04EchoValleyFacts.TryRecord(new ST04EchoValleyRecord(
                    ST04ValleyEntry.EnterQuietly, ST04ChamberEntry.ClearGuardBeast, handling, resolution,
                    rescuedSurveyors: 2, echoRulesVerified: true, companionsMarked: true, drainOpened: true,
                    longRoadFunded: resolution == ST04RoadResolution.ReturnBeastsAndUseCostlyLongRoad,
                    alternativeWorksiteReady: resolution == ST04RoadResolution.PreserveRainWallAndCloseRoad),
                    read, write), Is.True);
                if (otherQuarry)
                    Assert.That(ST04EchoValleyFacts.TryVerifyAdditionalStoneTransport(read, write), Is.True);
                if (stoneDelivered)
                {
                    Assert.That(ST04EchoValleyFacts.TryMarkStoneOrderAccepted(read, write), Is.True);
                    Assert.That(ST04EchoValleyFacts.TryMarkStoneDelivered(read, write), Is.True);
                }
            };

        [Test]
        public void OnlySettledCasesPutALetterOnTheDesk()
        {
            var none = new Dictionary<string, int>();
            M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(none);
            M16DeliveredLettersFlags plain = M16EpilogueFacts.EvaluateEligibleLetters(Reader(none));
            Assert.That(plain & (M16DeliveredLettersFlags.RC03Baiji | M16DeliveredLettersFlags.RC04DingYue |
                M16DeliveredLettersFlags.ST03Bathhouse | M16DeliveredLettersFlags.ST04EchoValley),
                Is.EqualTo(M16DeliveredLettersFlags.None));

            var all = new Dictionary<string, int>();
            M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(all, moreCases: (read, write) =>
            {
                RecordBaiji(RC03Resolution.AmendCharterWithSuccessors, read, write);
                RecordReef(RC04Resolution.BringDingYueBack, read, write);
                RecordBathhouse(ST03BathhouseChoice.ReopenWithSubsidizedHours, read, write);
                Valley(ST04RoadResolution.ReturnBeastsAndUseCostlyLongRoad)(read, write);
            });
            M16DeliveredLettersFlags eligible = M16EpilogueFacts.EvaluateEligibleLetters(Reader(all));
            Assert.That(eligible & M16DeliveredLettersFlags.RC03Baiji, Is.Not.EqualTo(M16DeliveredLettersFlags.None));
            Assert.That(eligible & M16DeliveredLettersFlags.RC04DingYue, Is.Not.EqualTo(M16DeliveredLettersFlags.None));
            Assert.That(eligible & M16DeliveredLettersFlags.ST03Bathhouse, Is.Not.EqualTo(M16DeliveredLettersFlags.None));
            Assert.That(eligible & M16DeliveredLettersFlags.ST04EchoValley, Is.Not.EqualTo(M16DeliveredLettersFlags.None));
            Assert.That(eligible & ~M16DeliveredLettersFlags.AllTracked, Is.EqualTo(M16DeliveredLettersFlags.None));
        }

        [Test]
        public void BaijiLettersFollowTheSavedResolution()
        {
            AssertLetter(M16DeliveredLettersFlags.RC03Baiji,
                (r, w) => RecordBaiji(RC03Resolution.AmendCharterWithSuccessors, r, w),
                "白矶岛来信", "罗会长和蓝箬一起署的名", "signed by Chairman Luo and Lan Ruo together", "m16-letter-baiji");
            AssertLetter(M16DeliveredLettersFlags.RC03Baiji,
                (r, w) => RecordBaiji(RC03Resolution.SecretlyEvacuateLanRuo, r, w),
                "回执", "没有一个字提蓝箬", "not one word about Lan Ruo", null);
            AssertLetter(M16DeliveredLettersFlags.RC03Baiji,
                (r, w) => RecordBaiji(RC03Resolution.StayOneYearByConsent, r, w),
                "白矶岛来信", "约好的一年已经满了", "The year you agreed on is up", null);
        }

        [Test]
        public void DingYueLettersFollowTheSavedResolution()
        {
            AssertLetter(M16DeliveredLettersFlags.RC04DingYue,
                (r, w) => RecordReef(RC04Resolution.BringDingYueBack, r, w),
                "丁岳来信", "赔偿还在谈", "compensation is still being talked over", "m16-letter-ding-yue");
            AssertLetter(M16DeliveredLettersFlags.RC04DingYue,
                (r, w) => RecordReef(RC04Resolution.LeaveWithSignalBeacon, r, w),
                "丁岳礁的消息", "礁上没人值守", "no one is out on the reef", null);
            AssertLetter(M16DeliveredLettersFlags.RC04DingYue,
                (r, w) => RecordReef(RC04Resolution.KillMimicBeastWithPreparedDecoy, r, w),
                "丁岳来信", "再没有借声兽应答", "Nothing answers in the night", null);
        }

        [Test]
        public void ZhonglingLettersFollowTheSavedChoice()
        {
            AssertLetter(M16DeliveredLettersFlags.ST03Bathhouse,
                (r, w) => RecordBathhouse(ST03BathhouseChoice.ReopenWithSubsidizedHours, r, w),
                "钟岭来信", "伍肃守着柜台", "Wu Su keeps the counter", "m16-letter-zhongling");
            AssertLetter(M16DeliveredLettersFlags.ST03Bathhouse,
                (r, w) => RecordBathhouse(ST03BathhouseChoice.ElderRunLaundryBackroom, r, w),
                "钟岭来信", "洗衣铺后间", "laundry's back room", null);
            AssertLetter(M16DeliveredLettersFlags.ST03Bathhouse,
                (r, w) => RecordBathhouse(ST03BathhouseChoice.SellAndRelocateToCareHome, r, w),
                "钟岭来信", "原址没有再挂新牌", "no new sign went up", null);
        }

        // ST-04: the corrected board in every ending; the road by the saved
        // resolution; stone only once it actually reached Linchao.
        [Test]
        public void EchoValleyLettersFollowTheSavedRoad()
        {
            AssertLetter(M16DeliveredLettersFlags.ST04EchoValley,
                Valley(ST04RoadResolution.ReturnBeastsAndUseCostlyLongRoad),
                "孟茴和桑荆来信", "山背的长路修好了", "The long road over the ridge is finished", "m16-letter-echo-valley");
            AssertLetter(M16DeliveredLettersFlags.ST04EchoValley,
                Valley(ST04RoadResolution.KillAdultsAndCloseWell),
                "孟茴和桑荆来信", "驿摊又开了", "The short road is open again", null);
            AssertLetter(M16DeliveredLettersFlags.ST04EchoValley,
                Valley(ST04RoadResolution.PreserveRainWallAndCloseRoad),
                "孟茴和桑荆来信", "山下没有石料运出来", "No stone comes down the mountain now", null);
            AssertLetter(M16DeliveredLettersFlags.ST04EchoValley,
                Valley(ST04RoadResolution.PreserveRainWallAndCloseRoad, otherQuarry: true),
                "孟茴和桑荆来信", "那边的运路已经落实", "its haul route is settled", null);
            AssertLetter(M16DeliveredLettersFlags.ST04EchoValley,
                Valley(ST04RoadResolution.ReturnBeastsAndUseCostlyLongRoad, stoneDelivered: true),
                "孟茴和桑荆来信", "石料已经运到临潮", "the stone has reached Linchao", null);
            AssertLetterLacks(Valley(ST04RoadResolution.KillAdultsAndCloseWell), "石料已经运到临潮",
                "Stone is not mentioned before it reaches Linchao.");
            AssertLetterLacks(Valley(ST04RoadResolution.PreserveRainWallAndCloseRoad), "石料已经运到临潮",
                "A closed road with no other quarry sends no stone.");
        }

        private static void AssertLetterLacks(Action<Func<string, int>, Action<string, int>> record,
            string absentZh, string why)
        {
            var root = new GameObject("M16 echo valley letter");
            string language = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values, moreCases: record);
                using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                    () => M16RespectAgencyTone.RespectedOthersChoices, Reader(values),
                    (key, value) => values[key] = value))
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(host.TryOpen(), Is.True);
                    var view = host.ActiveView;
                    view.ProceedToDeskButton.onClick.Invoke();
                    for (int i = 0; i < 12 && view.LastReadLetter != M16DeliveredLettersFlags.ST04EchoValley; i++)
                        view.ReadNextLetterButton.onClick.Invoke();
                    Assert.That(view.LastReadLetter, Is.EqualTo(M16DeliveredLettersFlags.ST04EchoValley));
                    Assert.That(view.Pager.FullText.Replace("\n", ""), Does.Not.Contain(absentZh), why);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static Action<Func<string, int>, Action<string, int>> LiuLing(ST01TheaterChoice choice) =>
            (read, write) => Assert.That(ST01RegionalStoryFacts.TryRecordTheater(choice, read, write), Is.True);

        private static Action<Func<string, int>, Action<string, int>> TwoDoors(
            ST05HomeArrangement arrangement, ST05ChengAssignment? assignment) =>
            (read, write) =>
            {
                bool shared = arrangement == ST05HomeArrangement.MutuallyAgreedTrialSharedHomeAndStudio;
                Assert.That(ST05TwoDoorsFacts.TryRecordHome(new ST05HouseholdRecord(
                    ST05BedResolution.ConvertBedToCourtyardBenches, arrangement, shared), read, write), Is.True);
                if (assignment.HasValue)
                    Assert.That(ST05TwoDoorsFacts.TryRecordAssignment(assignment.Value, read, write), Is.True);
            };

        [Test]
        public void LiuLingWritesUnlessTheBoycottEndedIt()
        {
            AssertLetter(M16DeliveredLettersFlags.ST01LiuLing, LiuLing(ST01TheaterChoice.RewritePlayWithFundingRisk),
                "柳翎来信", "小剧场的新本子", "the new script from her small theater", "m16-letter-liu-ling");
            AssertLetter(M16DeliveredLettersFlags.ST01LiuLing, LiuLing(ST01TheaterChoice.KeepContractAndHearResidents),
                "柳翎来信", "大剧院驻演的戏单", "her run at the grand theater", null);

            var boycott = new Dictionary<string, int>();
            M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(boycott,
                moreCases: LiuLing(ST01TheaterChoice.PublicBoycott));
            Assert.That(M16EpilogueFacts.EvaluateEligibleLetters(Reader(boycott)) &
                M16DeliveredLettersFlags.ST01LiuLing, Is.EqualTo(M16DeliveredLettersFlags.None),
                "After the public boycott she sends nothing.");
        }

        [Test]
        public void YuHeAndChengWuWriteOnceHisCallIsMade()
        {
            AssertLetter(M16DeliveredLettersFlags.ST05TwoDoors,
                TwoDoors(ST05HomeArrangement.KeepTwoDoorsAndCourtyardTable, ST05ChengAssignment.StayLocal),
                "郁禾和程午来信", "两扇门还是各开各的", "Each still has a door of their own", "m16-letter-two-doors");
            AssertLetter(M16DeliveredLettersFlags.ST05TwoDoors,
                TwoDoors(ST05HomeArrangement.MutuallyAgreedTrialSharedHomeAndStudio, ST05ChengAssignment.AcceptOutsideSurvey),
                "郁禾和程午来信", "程午还在外地测绘", "Cheng Wu is still away on his survey", null);

            var undecided = new Dictionary<string, int>();
            M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(undecided,
                moreCases: TwoDoors(ST05HomeArrangement.KeepTwoDoorsAndCourtyardTable, null));
            Assert.That(M16EpilogueFacts.EvaluateEligibleLetters(Reader(undecided)) &
                M16DeliveredLettersFlags.ST05TwoDoors, Is.EqualTo(M16DeliveredLettersFlags.None),
                "Before Cheng Wu's own call their story is not done.");
        }

        private static Action<Func<string, int>, Action<string, int>> TaoJi(
            ST06Livelihood livelihood, bool marketDay = false,
            ST06ChairResolution chair = ST06ChairResolution.TaoJiExplainsHerself) =>
            (read, write) =>
            {
                Assert.That(M07ExtractionFacts.TryRecordReturnVoyage(read, write), Is.True);
                Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                session.ResolveBrokenChair(chair);
                if (marketDay)
                    Assert.That(session.TryRepairPavilion(ST06PavilionRepair.KeepOldOpenPassage), Is.True);
                Assert.That(session.TryChooseLivelihood(livelihood), Is.True);
                Assert.That(session.TrySettle(read, write), Is.True);
            };

        // SCENE_SCRIPT_ST06 六·来信: only the traveling mender writes; the
        // ticket only when she enclosed one; a covered-up chair stays unsettled.
        [Test]
        public void TaoJiWritesOnlyOnceSheHasGoneFar()
        {
            AssertLetter(M16DeliveredLettersFlags.ST06TaoJi,
                TaoJi(ST06Livelihood.TravelingMender, marketDay: true),
                "陶霁来信", "新地方的木头难伺候", "the wood out there", "m16-letter-tao-ji");
            AssertLetter(M16DeliveredLettersFlags.ST06TaoJi,
                TaoJi(ST06Livelihood.TravelingMender, marketDay: true),
                "陶霁来信", "回桥西镇赶乡集", "a ticket back to Qiaoxi for the market", null);
            AssertLetter(M16DeliveredLettersFlags.ST06TaoJi,
                TaoJi(ST06Livelihood.TravelingMender, chair: ST06ChairResolution.CoverUp),
                "陶霁来信", "那两把椅子的事还没有了", "The matter of the two chairs is not over yet", null);
            AssertTaoJiLetterLacks(TaoJi(ST06Livelihood.TravelingMender), "车票",
                "No ticket back for a market you never went to.");
            AssertTaoJiLetterLacks(TaoJi(ST06Livelihood.TravelingMender, marketDay: true), "椅子",
                "A chair put right does not come up again.");

            foreach (ST06Livelihood stays in new[]
                { ST06Livelihood.PartnerWithXiaoman, ST06Livelihood.RepairStallAcrossTheStreet })
            {
                var values = new Dictionary<string, int>();
                M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values,
                    moreCases: TaoJi(stays, marketDay: true));
                Assert.That(M16EpilogueFacts.EvaluateEligibleLetters(Reader(values)) &
                    M16DeliveredLettersFlags.ST06TaoJi, Is.EqualTo(M16DeliveredLettersFlags.None),
                    "She stays in Qiaoxi and has nothing to write home about.");
            }
        }

        private static void AssertTaoJiLetterLacks(Action<Func<string, int>, Action<string, int>> record,
            string absentZh, string why)
        {
            var root = new GameObject("M16 Tao Ji letter");
            string language = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values, moreCases: record);
                using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                    () => M16RespectAgencyTone.RespectedOthersChoices, Reader(values),
                    (key, value) => values[key] = value))
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(host.TryOpen(), Is.True);
                    var view = host.ActiveView;
                    view.ProceedToDeskButton.onClick.Invoke();
                    for (int i = 0; i < 12 && view.LastReadLetter != M16DeliveredLettersFlags.ST06TaoJi; i++)
                        view.ReadNextLetterButton.onClick.Invoke();
                    Assert.That(view.LastReadLetter, Is.EqualTo(M16DeliveredLettersFlags.ST06TaoJi));
                    Assert.That(view.Pager.FullText.Replace("\n", ""), Does.Not.Contain(absentZh), why);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void TheRegisterShowsTheHandsOfSettledCasesOnly()
        {
            AssertRegister(null, false, false, null);
            AssertRegister((r, w) =>
            {
                RecordBaiji(RC03Resolution.AmendCharterWithSuccessors, r, w);
                RecordReef(RC04Resolution.BringDingYueBack, r, w);
            }, true, true, "m16-register-hands");
        }

        private static void AssertRegister(Action<Func<string, int>, Action<string, int>> record,
            bool luo, bool fisherwoman, string capture)
        {
            var root = new GameObject("M16 register hands");
            string language = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values, moreCases: record);
                using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                    () => M16RespectAgencyTone.RespectedOthersChoices, Reader(values),
                    (key, value) => values[key] = value))
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(host.TryOpen(), Is.True);
                    var view = host.ActiveView;
                    view.ProceedToDeskButton.onClick.Invoke();
                    view.ReviewRegisterButton.onClick.Invoke();
                    string zh = view.Pager.FullText.Replace("\n", "");
                    StringAssert.Contains("林素的字", zh, "RC-01 is settled in every seed.");
                    Assert.That(zh.Contains("罗会长的笔迹"), Is.EqualTo(luo));
                    Assert.That(zh.Contains("渔婆的笔迹"), Is.EqualTo(fisherwoman));
                    view.Pager.FinishAll();
                    if (capture != null)
                        RpgFrameCapture.CaptureStoryCanvas(view.Body.GetComponentInParent<Canvas>(), capture + "-zh");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    string en = view.Pager.FullText.Replace("\n", " ");
                    Assert.That(en.Contains("Chairman Luo's hand"), Is.EqualTo(luo));
                    Assert.That(en.Contains("the fisherwoman's hand"), Is.EqualTo(fisherwoman));
                    view.Pager.FinishAll();
                    if (capture != null)
                        RpgFrameCapture.CaptureStoryCanvas(view.Body.GetComponentInParent<Canvas>(), capture + "-en");
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // Reads the desk in order until the wanted letter opens, checking its
        // button label first and its text in both languages.
        private static void AssertLetter(M16DeliveredLettersFlags letter,
            Action<Func<string, int>, Action<string, int>> record,
            string buttonZh, string bodyZh, string bodyEn, string capture)
        {
            var root = new GameObject("M16 regional letter");
            string language = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values, moreCases: record);
                using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                    () => M16RespectAgencyTone.RespectedOthersChoices, Reader(values),
                    (key, value) => values[key] = value))
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(host.TryOpen(), Is.True);
                    Assert.That(host.Session.EligibleLetters & letter, Is.EqualTo(letter));
                    var view = host.ActiveView;
                    view.ProceedToDeskButton.onClick.Invoke();
                    bool opened = false;
                    for (int i = 0; i < 12 && !opened; i++)
                    {
                        string label = view.ReadNextLetterButton.GetComponentInChildren<Text>().text;
                        view.ReadNextLetterButton.onClick.Invoke();
                        if (view.LastReadLetter == letter)
                        {
                            opened = true;
                            StringAssert.Contains(buttonZh, label);
                        }
                    }
                    Assert.That(opened, Is.True, "the letter is on the desk");
                    StringAssert.Contains(bodyZh, view.Pager.FullText.Replace("\n", ""));
                    view.Pager.FinishAll();
                    if (capture != null)
                        RpgFrameCapture.CaptureStoryCanvas(view.Body.GetComponentInParent<Canvas>(), capture + "-zh");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    StringAssert.Contains(bodyEn, view.Pager.FullText.Replace("\n", " "));
                    view.Pager.FinishAll();
                    if (capture != null)
                        RpgFrameCapture.CaptureStoryCanvas(view.Body.GetComponentInParent<Canvas>(), capture + "-en");
                    Assert.That(host.Session.LettersRead & letter, Is.EqualTo(letter));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
