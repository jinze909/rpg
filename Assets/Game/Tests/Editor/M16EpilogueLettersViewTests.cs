using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M16EpilogueLettersViewTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        internal static void SeedM15WithCompletedRC01AndST02(Dictionary<string, int> values,
            ST02BidMode lanternBidMode = ST02BidMode.JointBidWithWrittenTerms,
            RC02Resolution? borrowedName = null,
            M15SteleInscription inscription = M15SteleInscription.KeepOriginal)
        {
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            var manifest = new M04DepartureManifest(
                M03VoyageChoice.QiQueMerchant,
                "Confirmed hull", "A Yuan", 4, "Shallow tender",
                true, 16, 8, "Named receiver", false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);

            var fog = new FogListeningSession(
                new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                maxListenFocus: 1, maxHullIntegrity: 2);
            fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);
            Assert.That(M05LandingFacts.TryRecord(
                new M05LandingReport(3, 10, true, true), read, write), Is.True);
            Assert.That(M06RescuePlanFacts.TryRecord(
                new M06ReunionRecord(
                    M06RescuePlan.OfficialHandover, true,
                    M06LetterDeliveryOutcome.NotCarried, true), read, write), Is.True);
            Assert.That(M07ExtractionFacts.TryRecord(new M07ExtractionRecord(
                M07ExecutedRoute.OfficialHandover,
                M07PumpShutdownState.KeptRunning,
                M07RouteCostFlags.HarborSupplyDebt,
                boardedFirstBatchCount: 10,
                lowerLevelEvacuatedCount: 0,
                M07RusFate.Arrested, M07LedgerState.Preserved,
                M07LiangChoice.StayOnIsland,
                M07YidaChoice.HandToInspector,
                taoJiRescued: true), read, write), Is.True);

            var winch = new M08FirstWinchOrderSession();
            Assert.That(winch.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
            Assert.That(winch.TryAcquirePart(M08WinchPart.DockCable), Is.True);
            Assert.That(winch.TryAssemble(), Is.True);
            Assert.That(winch.TryTightenCable(), Is.True);
            Assert.That(winch.TryTestLift(), Is.True);
            Assert.That(M08WorkshopDepositFacts.TryConfirm(winch, read, write), Is.True);
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);

            Assert.That(RC01ChenYanFacts.TryRecord(new RC01ChenYanRecord(
                RC01FerryClues.All, RC01TalkOrder.LinSuFirst,
                RC01ChenYanOutcome.KeepMarkedDead, true), read, write), Is.True);
            if (borrowedName.HasValue)
            {
                bool adoption = borrowedName.Value == RC02Resolution.AdoptAsShiLeng;
                Assert.That(RC02ZhengYuanFacts.TryRecord(new RC02ZhengYuanRecord(
                    RC02IntakeChecks.All, true, borrowedName.Value,
                    motherCalledShiLeng: adoption, shiLengConsented: adoption,
                    realZhengYuanFound: false), read, write), Is.True);
            }
            Assert.That(ST02RiverLanternsFacts.TryRecord(new ST02RiverLanternsRecord(
                ST02InspectionFlags.All, true, true,
                ST02TrialDisclosure.PublishToBoth,
                lanternBidMode,
                ST02LockRescueMethod.BraceHullStressPoint), read, write), Is.True);

            Assert.That(M15FinalRollCallFacts.TryRecord(new M15FinalRollCallRecord(
                M15RollCallReader.Protagonist,
                M15FinalIdentityResponse.PublicTrueName,
                M15PensionClosure.StoppedAndReconciled,
                inscription,
                consentedVerifiedNamesCount: 0,
                xiaoqiCalledByNumberSeventyTwo: false), read, write), Is.True);
        }

        [Test]
        public void DeskBorrowedNameLetterUsesShiLengAfterAdoption()
        {
            AssertBorrowedNameLetter(RC02Resolution.AdoptAsShiLeng, "石棱来信", "Shi Leng",
                "一滴雨也没漏", "Not one drop");
        }

        [Test]
        public void DeskBorrowedNameLetterUsesYiLeiAfterExposure()
        {
            AssertBorrowedNameLetter(RC02Resolution.ExposeImpostor, "伊蕾来信", "Yi Lei",
                "回矿区抵债", "returned to the mines");
        }

        [Test]
        public void DeskBorrowedNameLetterDistinguishesTemporaryPermissionFromRegistration()
        {
            AssertBorrowedNameLetter(RC02Resolution.AllowByException, "临时通行回执", "temporary permit",
                "不算正式户籍", "not a permanent household registration");
        }

        private static void AssertBorrowedNameLetter(RC02Resolution resolution, string senderZh,
            string senderEn, string textZh, string textEn)
        {
            var root = new GameObject("M16 borrowed name letter variants");
            string originalLanguage = SoundwellUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                SeedM15WithCompletedRC01AndST02(values, borrowedName: resolution);
                using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                    () => M16RespectAgencyTone.RespectedOthersChoices, Reader(values),
                    (key, value) => values[key] = value))
                {
                    SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
                    Assert.IsTrue(host.TryOpen());
                    var view = host.ActiveView;
                    view.ProceedToDeskButton.onClick.Invoke();
                    view.ReadNextLetterButton.onClick.Invoke();
                    var caption = view.ReadNextLetterButton.GetComponentInChildren<UnityEngine.UI.Text>();
                    StringAssert.Contains(senderZh, caption.text);
                    SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.English);
                    StringAssert.Contains(senderEn, caption.text);
                    view.ReadNextLetterButton.onClick.Invoke();
                    Assert.AreEqual(M16DeliveredLettersFlags.RC02ZhengYuan, view.LastReadLetter);
                    StringAssert.Contains(textEn, view.Body.text);
                    var canvas = view.Body.GetComponentInParent<Canvas>();
                    SoundwellSmokeHost.CaptureStoryCanvas(canvas, "m16-borrowed-name-" + resolution + "-en");
                    SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
                    StringAssert.Contains(textZh, view.Body.text);
                    Assert.That(view.Body.text, Does.Not.Contain("郑远来信"));
                    SoundwellSmokeHost.CaptureStoryCanvas(canvas, "m16-borrowed-name-" + resolution + "-zh");
                }
            }
            finally
            {
                SoundwellUiLocalization.SetLanguage(originalLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DeskRiverLanternsLetterReflectsTheIndependentBid()
        {
            AssertDeskRiverLanternsLetterReflectsTheSavedBid(ST02BidMode.IndependentWithSubcontract,
                "各自署名", "sign separately", "联标", "joint bid");
        }

        [Test]
        public void DeskRiverLanternsLetterReflectsTheJointBid()
        {
            AssertDeskRiverLanternsLetterReflectsTheSavedBid(ST02BidMode.JointBidWithWrittenTerms,
                "一起拒绝", "refused together", "各自署名", "sign separately");
        }

        private static void AssertDeskRiverLanternsLetterReflectsTheSavedBid(
            ST02BidMode bidMode, string zhText, string enText, string forbiddenZh, string forbiddenEn)
        {
            var root = new GameObject("M16 River Lanterns letter variants");
            string originalLanguage = SoundwellUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                SeedM15WithCompletedRC01AndST02(values, bidMode);
                Func<string, int> read = Reader(values);
                using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                    () => M16RespectAgencyTone.RespectedOthersChoices, read, (key, value) => values[key] = value))
                {
                    SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
                    Assert.IsTrue(host.TryOpen());
                    var view = host.ActiveView;
                    view.ProceedToDeskButton.onClick.Invoke();
                    view.ReadNextLetterButton.onClick.Invoke();
                    view.ReadNextLetterButton.onClick.Invoke();
                    Assert.AreEqual(M16DeliveredLettersFlags.ST02RiverLanterns, view.LastReadLetter);
                    StringAssert.Contains(zhText, view.Body.text);
                    Assert.That(view.Body.text, Does.Not.Contain(forbiddenZh));
                    var canvas = view.Body.GetComponentInParent<Canvas>();
                    SoundwellSmokeHost.CaptureStoryCanvas(canvas, "m16-river-lanterns-" + bidMode + "-zh");

                    SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.English);
                    StringAssert.Contains(enText, view.Body.text);
                    Assert.That(view.Body.text, Does.Not.Contain(forbiddenEn));
                    SoundwellSmokeHost.CaptureStoryCanvas(canvas, "m16-river-lanterns-" + bidMode + "-en");
                    Assert.AreEqual(M16DeliveredLettersFlags.RC01ChenYan | M16DeliveredLettersFlags.ST02RiverLanterns,
                        host.Session.LettersRead);
                }
            }
            finally
            {
                SoundwellUiLocalization.SetLanguage(originalLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DeskDisplaysEachDeliveredLetterSenderAndContentInChineseAndEnglishWithoutFabricatingUnstartedTales()
        {
            var root = new GameObject("M16EpilogueLettersViewRoot");
            string previousLanguage = SoundwellUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                SeedM15WithCompletedRC01AndST02(values);
                Func<string, int> read = Reader(values);
                Action<string, int> write = (k, v) => values[k] = v;

                using (var host = new M16EpilogueHost(
                    root.transform, () => true, () => true,
                    () => M16RespectAgencyTone.RespectedOthersChoices, read, write))
                {
                    SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
                    Assert.That(host.TryOpen(), Is.True);
                    var view = host.ActiveView;
                    view.ProceedToDeskButton.onClick.Invoke();

                    var readLabel = view.ReadNextLetterButton.GetComponentInChildren<Text>();
                    Assert.That(view.LastReadLetter, Is.EqualTo(M16DeliveredLettersFlags.None));
                    Assert.That(readLabel.text, Does.Contain("砚叔"));
                    Text outside = view.StepOutsideButton.GetComponentInChildren<Text>();
                    Assert.That(outside.text, Is.EqualTo("出门（2 封未读）"));
                    view.Pager.FinishAll();
                    Assert.That(view.StepOutsideButton.interactable, Is.True,
                        "A count informs leaving; it must not make optional mail mandatory.");
                    SoundwellSmokeHost.CaptureStoryCanvas(outside.GetComponentInParent<Canvas>(), "m16-desk-two-unread-zh");

                    // Read RC-01 Chen Yan's letter and verify ZH/EN content + next button advances to ST-02.
                    view.ReadNextLetterButton.onClick.Invoke();
                    Assert.That(view.LastReadLetter, Is.EqualTo(M16DeliveredLettersFlags.RC01ChenYan));
                    Assert.That(view.Body.text, Does.Contain("砚叔来信"));
                    Assert.That(readLabel.text, Does.Contain("两盏河灯"));

                    SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.English);
                    Assert.That(view.Body.text, Does.Contain("letter from Chen Yan"));
                    Assert.That(readLabel.text, Does.Contain("River Lanterns"));
                    Assert.That(outside.text, Is.EqualTo("Step outside (1 unread)"));
                    view.Pager.FinishAll();
                    SoundwellSmokeHost.CaptureStoryCanvas(outside.GetComponentInParent<Canvas>(), "m16-desk-one-unread-en");

                    // Read ST-02 River Lanterns letter; RC-02 and RC-05 must remain unfabricated.
                    view.ReadNextLetterButton.onClick.Invoke();
                    Assert.That(view.LastReadLetter, Is.EqualTo(M16DeliveredLettersFlags.ST02RiverLanterns));
                    Assert.That(view.Body.text, Does.Contain("from the River Lanterns"));
                    Assert.That(view.ReadNextLetterButton.interactable, Is.False);
                    Assert.That(outside.text, Is.EqualTo("Step outside"));
                    Assert.That(host.Session.LettersRead,
                        Is.EqualTo(M16DeliveredLettersFlags.RC01ChenYan | M16DeliveredLettersFlags.ST02RiverLanterns));
                }
            }
            finally
            {
                SoundwellUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
