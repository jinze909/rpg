using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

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
            M15SteleInscription inscription = M15SteleInscription.KeepOriginal,
            RC05Resolution? thirdSquad = null,
            RC01ChenYanOutcome chenYanOutcome = RC01ChenYanOutcome.KeepMarkedDead,
            Action<Func<string, int>, Action<string, int>> moreCases = null,
            M15FinalIdentityResponse identity = M15FinalIdentityResponse.PublicTrueName,
            M15PensionClosure pension = M15PensionClosure.StoppedAndReconciled,
            M07RusFate rusFate = M07RusFate.Arrested,
            M07YidaChoice yida = M07YidaChoice.HandToInspector,
            bool xiaoqiByNumber = false,
            bool zhengYuanVerified = false,
            bool recordM15 = true,
            M15RollCallReader reader = M15RollCallReader.Protagonist)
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
                rusFate, M07LedgerState.Preserved,
                M07LiangChoice.StayOnIsland,
                yida,
                taoJiRescued: true), read, write), Is.True);

            var winch = new M08FirstWinchOrderSession();
            Assert.That(winch.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
            Assert.That(winch.TryAcquirePart(M08WinchPart.DockCable), Is.True);
            Assert.That(winch.TryAssemble(), Is.True);
            Assert.That(winch.TryTightenCable(), Is.True);
            Assert.That(winch.TryTestLift(), Is.True);
            Assert.That(M08WorkshopDepositFacts.TryConfirm(winch, read, write), Is.True);
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);

            RC01TestFacts.SeedCompleted(read, write, chenYanOutcome);
            moreCases?.Invoke(read, write);
            if (borrowedName.HasValue)
            {
                bool adoption = borrowedName.Value == RC02Resolution.AdoptAsShiLeng;
                Assert.That(RC02ZhengYuanFacts.TryRecord(new RC02ZhengYuanRecord(
                    RC02IntakeChecks.All, true, borrowedName.Value,
                    motherCalledShiLeng: adoption, shiLengConsented: adoption,
                    realZhengYuanFound: false), read, write), Is.True);
            }
            if (thirdSquad.HasValue)
                Assert.That(RC05ThirdSquadFacts.TryRecord(new RC05ThirdSquadRecord(
                    true, thirdSquad.Value, false, zhengYuanVerified, false), read, write), Is.True);
            Assert.That(ST02RiverLanternsFacts.TryRecord(new ST02RiverLanternsRecord(
                ST02InspectionFlags.All, true, true,
                ST02TrialDisclosure.PublishToBoth,
                lanternBidMode,
                ST02LockRescueMethod.BraceHullStressPoint), read, write), Is.True);

            if (!recordM15)
                return;
            Assert.That(M15FinalRollCallFacts.TryRecord(new M15FinalRollCallRecord(
                reader,
                identity,
                pension,
                inscription,
                consentedVerifiedNamesCount: 0,
                xiaoqiCalledByNumberSeventyTwo: xiaoqiByNumber), read, write), Is.True);
        }

        [Test]
        public void DeskChenYanRestoredLivingNameShowsSignedLetter()
        {
            AssertDeskChenYanMessage(RC01ChenYanOutcome.RestoreLivingName,
                "恢复在世", "restore my living name");
        }

        [Test]
        public void DeskChenYanMarkedDeadShowsUnsignedParcel()
        {
            AssertDeskChenYanMessage(RC01ChenYanOutcome.KeepMarkedDead,
                "没有署名", "unsigned parcel");
        }

        [Test]
        public void DeskChenYanNewReturneeNameDoesNotPromiseApproval()
        {
            AssertDeskChenYanMessage(RC01ChenYanOutcome.IssueNewReturneeName,
                "新登记是否获批", "registration was approved");
        }

        private static void AssertDeskChenYanMessage(RC01ChenYanOutcome outcome, string zh, string en)
        {
            var root = new GameObject("M16 Chen Yan correspondence variants");
            string language = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                SeedM15WithCompletedRC01AndST02(values, chenYanOutcome: outcome);
                using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                    () => M16RespectAgencyTone.RespectedOthersChoices, Reader(values),
                    (key, value) => values[key] = value))
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.That(host.TryOpen(), Is.True);
                    Assert.That(host.Session.ChenYanLetterOutcome, Is.EqualTo(outcome));
                    var view = host.ActiveView;
                    view.ProceedToDeskButton.onClick.Invoke();
                    var label = view.ReadNextLetterButton.GetComponentInChildren<Text>();
                    if (outcome != RC01ChenYanOutcome.RestoreLivingName)
                        StringAssert.DoesNotContain("Chen Yan's letter", label.text);
                    view.ReadNextLetterButton.onClick.Invoke();
                    Assert.That(view.LastReadLetter, Is.EqualTo(M16DeliveredLettersFlags.RC01ChenYan));
                    StringAssert.Contains(en, view.Pager.FullText);
                    if (outcome != RC01ChenYanOutcome.RestoreLivingName)
                        StringAssert.DoesNotContain("letter from Chen Yan", view.Pager.FullText);
                    view.Pager.FinishAll();
                    RpgFrameCapture.CaptureStoryCanvas(view.Body.GetComponentInParent<Canvas>(),
                        "m16-chen-yan-" + outcome + "-en");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    StringAssert.Contains(zh, view.Pager.FullText);
                    if (outcome != RC01ChenYanOutcome.RestoreLivingName)
                        StringAssert.DoesNotContain("砚叔来信", view.Pager.FullText);
                    view.Pager.FinishAll();
                    RpgFrameCapture.CaptureStoryCanvas(view.Body.GetComponentInParent<Canvas>(),
                        "m16-chen-yan-" + outcome + "-zh");
                    Assert.That(host.Session.LettersRead, Is.EqualTo(M16DeliveredLettersFlags.RC01ChenYan));
                    Assert.That(view.ReadNextLetterButton.GetComponentInChildren<Text>().text, Does.Contain("两盏河灯"));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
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
            string originalLanguage = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                SeedM15WithCompletedRC01AndST02(values, borrowedName: resolution);
                using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                    () => M16RespectAgencyTone.RespectedOthersChoices, Reader(values),
                    (key, value) => values[key] = value))
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.IsTrue(host.TryOpen());
                    var view = host.ActiveView;
                    view.ProceedToDeskButton.onClick.Invoke();
                    view.ReadNextLetterButton.onClick.Invoke();
                    var caption = view.ReadNextLetterButton.GetComponentInChildren<UnityEngine.UI.Text>();
                    StringAssert.Contains(senderZh, caption.text);
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    StringAssert.Contains(senderEn, caption.text);
                    view.ReadNextLetterButton.onClick.Invoke();
                    Assert.AreEqual(M16DeliveredLettersFlags.RC02ZhengYuan, view.LastReadLetter);
                    StringAssert.Contains(textEn, view.Body.text);
                    var canvas = view.Body.GetComponentInParent<Canvas>();
                    RpgFrameCapture.CaptureStoryCanvas(canvas, "m16-borrowed-name-" + resolution + "-en");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    StringAssert.Contains(textZh, view.Body.text);
                    Assert.That(view.Body.text, Does.Not.Contain("郑远来信"));
                    RpgFrameCapture.CaptureStoryCanvas(canvas, "m16-borrowed-name-" + resolution + "-zh");
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DeskThirdSquadLetterReflectsCivilianPardonWithoutInventingDelivery()
        {
            AssertDeskThirdSquadLetterReflectsSavedResolution(
                RC05Resolution.CivilianPardon, "赦免的事说定了", "The pardon was agreed");
        }

        [Test]
        public void DeskThirdSquadLetterReflectsEnlistmentWithoutInventingDelivery()
        {
            AssertDeskThirdSquadLetterReflectsSavedResolution(
                RC05Resolution.EnlistUnderLuJun, "入陆钧麾下", "enlist under Lu Jun");
        }

        [Test]
        public void DeskThirdSquadLetterReflectsContinuedSmugglingWithoutInventingDelivery()
        {
            AssertDeskThirdSquadLetterReflectsSavedResolution(
                RC05Resolution.ContinueSmuggling, "山道上的私运", "keep smuggling");
        }

        private static void AssertDeskThirdSquadLetterReflectsSavedResolution(
            RC05Resolution resolution, string zhText, string enText)
        {
            var root = new GameObject("M16 Third Squad letter variants");
            string language = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                SeedM15WithCompletedRC01AndST02(values, thirdSquad: resolution);
                using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                    () => M16RespectAgencyTone.RespectedOthersChoices, Reader(values),
                    (key, value) => values[key] = value))
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.That(host.TryOpen(), Is.True);
                    Assert.That(host.Session.ThirdSquadLetterResolution, Is.EqualTo(resolution));
                    var view = host.ActiveView;
                    view.ProceedToDeskButton.onClick.Invoke();
                    view.ReadNextLetterButton.onClick.Invoke();
                    view.ReadNextLetterButton.onClick.Invoke();
                    Assert.That(view.LastReadLetter, Is.EqualTo(M16DeliveredLettersFlags.RC05ThirdSquad));
                    StringAssert.Contains(enText, view.Pager.FullText);
                    StringAssert.DoesNotContain("Salt and grain are moving the way we said", view.Pager.FullText);
                    StringAssert.DoesNotContain("all twelve", view.Pager.FullText);
                    view.Pager.FinishAll();
                    RpgFrameCapture.CaptureStoryCanvas(view.Body.GetComponentInParent<Canvas>(),
                        "m16-third-squad-" + resolution + "-en");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    StringAssert.Contains(zhText, view.Pager.FullText);
                    StringAssert.DoesNotContain("盐和粮，也照约定走着", view.Pager.FullText);
                    StringAssert.DoesNotContain("十二个人都", view.Pager.FullText);
                    view.Pager.FinishAll();
                    RpgFrameCapture.CaptureStoryCanvas(view.Body.GetComponentInParent<Canvas>(),
                        "m16-third-squad-" + resolution + "-zh");
                    Assert.That(host.Session.LettersRead, Is.EqualTo(
                        M16DeliveredLettersFlags.RC01ChenYan | M16DeliveredLettersFlags.RC05ThirdSquad));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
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
            string originalLanguage = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                SeedM15WithCompletedRC01AndST02(values, bidMode);
                Func<string, int> read = Reader(values);
                using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                    () => M16RespectAgencyTone.RespectedOthersChoices, read, (key, value) => values[key] = value))
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.IsTrue(host.TryOpen());
                    var view = host.ActiveView;
                    view.ProceedToDeskButton.onClick.Invoke();
                    view.ReadNextLetterButton.onClick.Invoke();
                    view.ReadNextLetterButton.onClick.Invoke();
                    Assert.AreEqual(M16DeliveredLettersFlags.ST02RiverLanterns, view.LastReadLetter);
                    StringAssert.Contains(zhText, view.Body.text);
                    Assert.That(view.Body.text, Does.Not.Contain(forbiddenZh));
                    var canvas = view.Body.GetComponentInParent<Canvas>();
                    RpgFrameCapture.CaptureStoryCanvas(canvas, "m16-river-lanterns-" + bidMode + "-zh");

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    StringAssert.Contains(enText, view.Body.text);
                    Assert.That(view.Body.text, Does.Not.Contain(forbiddenEn));
                    RpgFrameCapture.CaptureStoryCanvas(canvas, "m16-river-lanterns-" + bidMode + "-en");
                    Assert.AreEqual(M16DeliveredLettersFlags.RC01ChenYan | M16DeliveredLettersFlags.ST02RiverLanterns,
                        host.Session.LettersRead);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void NarrowDeskRendersTheLetterAndSeparatesPageTurnsFromLeavingUnread()
        {
            var root = new GameObject("M16 portrait desk regression");
            string originalLanguage = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                SeedM15WithCompletedRC01AndST02(values);
                using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                    () => M16RespectAgencyTone.RespectedOthersChoices, Reader(values),
                    (key, value) => values[key] = value))
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.That(host.TryOpen(), Is.True);
                    var view = host.ActiveView;
                    view.LayoutForViewportAspect(320f / 800f);
                    Assert.That(view.Heading.fontSize, Is.EqualTo(32));
                    Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(29), "Afternoon walk stays readable in portrait.");
                    Assert.That(((RectTransform)view.VisitWorkshopButton.transform).sizeDelta, Is.EqualTo(new Vector2(842f, 72f)));
                    Assert.That(view.VisitWorkshopButton.GetComponentInChildren<Text>().fontSize, Is.EqualTo(30));
                    Assert.That(((RectTransform)view.ProceedToDeskButton.transform).sizeDelta, Is.EqualTo(new Vector2(842f, 80f)));
                    Assert.That(view.ProceedToDeskButton.GetComponentInChildren<Text>().fontSize, Is.EqualTo(30));
                    var canvas = view.Body.GetComponentInParent<Canvas>();
                    view.Pager.FinishAll();
                    AssertNativeDeskEdges(canvas, new[]
                    {
                        view.VisitWorkshopButton,
                        view.VisitQiQueButton,
                        view.VisitOulinAndWestLaneButton,
                        view.ProceedToDeskButton
                    });
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m16-afternoon-narrow-en", 320, 800);
                    view.ProceedToDeskButton.onClick.Invoke();
                    Assert.That(host.Session.Phase, Is.EqualTo(M16Phase.DeskLettersAndRegister));
                    foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                    {
                        RpgUiLocalization.SetLanguage(language);
                        view.Pager.FinishAll();
                        Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(29));
                        var leave = (RectTransform)view.StepOutsideButton.transform;
                        var read = (RectTransform)view.ReadNextLetterButton.transform;
                        var register = (RectTransform)view.ReviewRegisterButton.transform;
                        Assert.That(leave.rect.height / 3f, Is.GreaterThanOrEqualTo(26f));
                        Assert.That(read.anchoredPosition.x + read.rect.width / 2f,
                            Is.LessThan(register.anchoredPosition.x - register.rect.width / 2f));
                        Assert.That(leave.anchoredPosition.y + leave.rect.height / 2f,
                            Is.LessThan(read.anchoredPosition.y - read.rect.height / 2f));
                        Assert.That(view.StepOutsideButton.IsInteractable(), Is.True);
                        Assert.That(view.StepOutsideButton.GetComponentInChildren<Text>().text, Does.Contain("2"));
                        AssertNativeDeskEdges(canvas, new[]
                        {
                            view.StepOutsideButton,
                            view.ReadNextLetterButton,
                            view.ReviewRegisterButton
                        });
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                            language == RpgUiLocalization.Chinese ? "m16-desk-narrow-zh" : "m16-desk-narrow-en", 320, 800);
                    }

                    // This is the actual clicked callback, not a hardware pointer test.
                    view.ReadNextLetterButton.onClick.Invoke();
                    var pager = view.Pager;
                    pager.RevealPage();
                    string officialLetter = pager.FullText;
                    Assert.That(officialLetter, Does.Contain("油纸包"));
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m16-desk-narrow-letter-body-zh", 320, 800);
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    pager.RevealPage();
                    Assert.That(pager.FullText, Does.Contain("scallion pancakes"));
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m16-desk-narrow-letter-body-en", 320, 800);
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    pager.RevealPage();

                    // Separately stress pagination by repeating the complete official
                    // letter through a test-only seam so M16EpilogueView.Refresh()
                    // preserves the stress text across PageTurned. Never present this
                    // as the authored letter or as a second delivered letter.
                    string stressLetter = string.Join("\n", System.Linq.Enumerable.Repeat(officialLetter, 32));
                    var bodyOverrideField = typeof(M16EpilogueView).GetField("deskBodyOverrideForTests",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    Assert.That(bodyOverrideField, Is.Not.Null);
                    try
                    {
                        bodyOverrideField.SetValue(view, (Func<string>)(() => stressLetter));
                        view.Refresh();
                        pager.RevealPage();
                        Assert.That(pager.HasMorePages, Is.True, "The stress case must actually exercise its footer.");
                        var next = (RectTransform)pager.NextButton.transform;
                        AssertPortraitPageTurnLabel(pager.NextButton.GetComponentInChildren<Text>(true));
                        var printed = pager.PageText.rectTransform;
                        Assert.That(next.anchoredPosition.y + next.rect.height / 2f,
                            Is.LessThan(printed.anchoredPosition.y - printed.rect.height / 2f));
                        var heldDeskButtons = new[]
                        {
                            view.StepOutsideButton,
                            view.ReadNextLetterButton,
                            view.ReviewRegisterButton
                        };
                        foreach (var held in heldDeskButtons)
                        {
                            var group = held.GetComponent<CanvasGroup>();
                            Assert.That(group, Is.Not.Null, held.name + " must be held by the pager CanvasGroup.");
                            Assert.That(group.alpha, Is.EqualTo(0f), held.name + " must be hidden while pages remain.");
                            Assert.That(group.blocksRaycasts, Is.False, held.name + " must not receive raycasts while pages remain.");
                        }
                        AssertNativeDeskEdges(canvas, new[] { pager.NextButton }, heldDeskButtons);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m16-desk-narrow-footer-stress-zh", 320, 800);
                        int pageCount = pager.PageCount;
                        Assert.That(pageCount, Is.InRange(13, 99),
                            "The stress letter must expose a real two-digit counter through page twelve.");
                        int captured = 0;
                        while (pager.HasMorePages)
                        {
                            pager.RevealPage();
                            int page = pager.PageIndex;
                            if (page >= 9 && page <= 11)
                            {
                                int printedPage = page + 1;
                                Text counter = pager.NextButton.GetComponentInChildren<Text>(true);
                                Assert.That(counter.text, Is.EqualTo($"▼ {printedPage}/{pageCount}"));
                                AssertPortraitPageTurnLabel(counter);
                                AssertNativeDeskEdges(canvas, new[] { pager.NextButton }, heldDeskButtons);
                                RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                                    $"m16-desk-narrow-two-digit-page-{printedPage}-zh", 320, 800);
                                captured++;
                            }
                            pager.NextButton.onClick.Invoke();
                            Assert.That(pager.PageIndex, Is.EqualTo(page + 1));
                            Assert.That(pager.PageCount, Is.EqualTo(pageCount));
                            Assert.That(pager.FullText, Is.EqualTo(stressLetter));
                            Assert.That(host.Session.Phase, Is.EqualTo(M16Phase.DeskLettersAndRegister));
                            Assert.That(host.Session.LettersRead, Is.EqualTo(M16DeliveredLettersFlags.RC01ChenYan));
                            Assert.That(host.Session.DeskRegisterReviewed, Is.False);
                        }
                        Assert.That(captured, Is.EqualTo(3));
                        pager.RevealPage();
                        Assert.That(pager.NextButton.gameObject.activeInHierarchy, Is.False);
                        foreach (var held in heldDeskButtons)
                        {
                            var group = held.GetComponent<CanvasGroup>();
                            Assert.That(group.alpha, Is.EqualTo(1f), held.name);
                            Assert.That(group.blocksRaycasts, Is.True, held.name);
                        }
                        AssertNativeDeskEdges(canvas, heldDeskButtons);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m16-desk-narrow-two-digit-finished-zh", 320, 800);
                    }
                    finally
                    {
                        bodyOverrideField.SetValue(view, null);
                        view.Refresh();
                    }
                    view.LayoutForViewportAspect(16f / 9f);
                    pager.FinishAll();
                    Assert.That(pager.PageText.fontSize, Is.EqualTo(15));
                    Assert.That(((RectTransform)view.StepOutsideButton.transform).sizeDelta, Is.EqualTo(new Vector2(218f, 28f)));
                    view.StepOutsideButton.onClick.Invoke();
                    Assert.That(host.Session.Phase, Is.EqualTo(M16Phase.FinalStandingAndFadeOut));
                    Assert.That(host.Session.LettersRead, Is.EqualTo(M16DeliveredLettersFlags.RC01ChenYan),
                        "Leaving is still allowed without reading the second letter.");
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void NarrowEveningKeepsAllThreeStandingSpotsReadableInEnglish()
        {
            AssertNarrowEveningStandingChoices(false);
        }

        [Test]
        public void NarrowEveningKeepsAllThreeStandingSpotsReadableInChinese()
        {
            AssertNarrowEveningStandingChoices(true);
        }

        private static void AssertPortraitPageTurnLabel(Text label)
        {
            // The 960 logical canvas is rendered at 320 pixels: 30 units
            // give a nominal ten-pixel label without shrinking the glyphs.
            Assert.That(label.fontSize, Is.GreaterThanOrEqualTo(30));
            Assert.That(label.text, Does.StartWith("▼ "));
            Assert.That(label.verticalOverflow, Is.EqualTo(VerticalWrapMode.Overflow));
            var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
            Assert.That(settings.textAnchor, Is.EqualTo(TextAnchor.MiddleCenter));
            var rendered = new TextGenerator();
            Assert.That(rendered.Populate(RpgCjkText.DrawnTextOf(label), settings), Is.True);
            Assert.That(settings.scaleFactor, Is.GreaterThan(0f));
            Assert.That(rendered.characterCountVisible, Is.GreaterThan(0));
            Assert.That(rendered.lineCount, Is.EqualTo(1), "The page counter must stay on one row.");
            CheckPageTurnInkBounds(rendered, settings.scaleFactor, label.rectTransform.rect.size);
            var target = (RectTransform)label.transform.parent;
            Assert.That(target.rect.size, Is.EqualTo(new Vector2(124f, 38f)));
            Assert.That(label.rectTransform.rect.width, Is.EqualTo(122f).Within(0.01f));
            foreach (string sample in new[] { "▼ 12/12", "▼ 88/88", "▼ 99/99" })
            {
                var twoDigitCounter = new TextGenerator();
                Assert.That(twoDigitCounter.Populate(sample, settings), Is.True, sample);
                Assert.That(twoDigitCounter.lineCount, Is.EqualTo(1), sample);
                CheckPageTurnInkBounds(twoDigitCounter, settings.scaleFactor, label.rectTransform.rect.size);
            }
        }

        private static void CheckPageTurnInkBounds(TextGenerator generated, float scale, Vector2 labelBox)
        {
            Vector2 minimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 maximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            // Legacy UGUI appends a terminal degenerate quad, not printed ink.
            var vertices = generated.verts;
            Assert.That(vertices.Count, Is.GreaterThan(4));
            for (int i = 0; i < vertices.Count - 4; i++)
            {
                Vector2 vertex = vertices[i].position / scale;
                minimum = Vector2.Min(minimum, vertex);
                maximum = Vector2.Max(maximum, vertex);
            }
            Vector2 ink = maximum - minimum;
            Assert.That(ink.x, Is.LessThanOrEqualTo(labelBox.x + 0.5f));
            Assert.That(ink.y, Is.LessThanOrEqualTo(labelBox.y + 0.5f),
                "The legible counter must not spill outside the button's label.");
        }

        private static void AssertNarrowEveningStandingChoices(bool chinese)
        {
            var root = new GameObject("M16 portrait evening regression");
            string originalLanguage = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                SeedM15WithCompletedRC01AndST02(values, inscription: M15SteleInscription.KeepOriginal);
                var read = Reader(values);
                int confirmations = 0;
                using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                    () => M16RespectAgencyTone.RespectedOthersChoices, read, (key, value) =>
                    {
                        values[key] = value;
                        if (key == M16EpilogueFacts.ConfirmedKey && value == 1) confirmations++;
                    }))
                {
                    RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                    Assert.That(host.TryOpen(), Is.True);
                    var view = host.ActiveView;
                    view.LayoutForViewportAspect(320f / 800f);
                    view.Pager.FinishAll();
                    view.ProceedToDeskButton.onClick.Invoke();
                    view.Pager.FinishAll();
                    Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(29), "Desk is unchanged.");
                    view.StepOutsideButton.onClick.Invoke();
                    Assert.That(host.Session.Phase, Is.EqualTo(M16Phase.FinalStandingAndFadeOut));
                    var buttons = new[] { view.PierButton, view.SteleButton, view.WorkshopDoorButton };
                    Canvas canvas = view.Body.GetComponentInParent<Canvas>();
                    string suffix = chinese ? "-zh" : "-en";
                    view.Pager.RevealPage();
                    Assert.That(view.Pager.HasMorePages, Is.True,
                        "The full authored evening must exercise the reading control.");
                    string fullText = view.Pager.FullText;
                    Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(29));
                    var pagerRow = (RectTransform)view.Pager.NextButton.transform;
                    var nextText = view.Pager.NextButton.GetComponentInChildren<Text>(true);
                    var printed = view.Pager.PageText.rectTransform;
                    AssertPortraitPageTurnLabel(nextText);
                    Assert.That(nextText.resizeTextMaxSize, Is.EqualTo(30));
                    Assert.That(nextText.resizeTextForBestFit, Is.False);
                    Assert.That(pagerRow.anchoredPosition.y + pagerRow.rect.height / 2f,
                        Is.LessThan(printed.anchoredPosition.y - printed.rect.height / 2f));
                    AssertNativeDeskEdges(canvas, new[] { view.Pager.NextButton }, buttons);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                        "m16-evening-narrow-reading" + suffix, 320, 800);
                    view.Pager.FinishAll();

                    float lowerEdge = pagerRow.anchoredPosition.y - pagerRow.rect.height / 2f;
                    foreach (Button button in buttons)
                    {
                        var rect = (RectTransform)button.transform;
                        var label = button.GetComponentInChildren<Text>();
                        Assert.That(button.IsInteractable(), Is.True);
                        Assert.That(rect.rect.height / 3f, Is.GreaterThanOrEqualTo(24f));
                        Assert.That(rect.anchoredPosition.x, Is.Zero);
                        Assert.That(label.fontSize, Is.EqualTo(30));
                        Assert.That(rect.anchoredPosition.y + rect.rect.height / 2f,
                            Is.LessThan(lowerEdge), button.name);
                        lowerEdge = rect.anchoredPosition.y - rect.rect.height / 2f;
                    }
                    Assert.That(buttons[0].FindSelectableOnDown(), Is.SameAs(buttons[1]));
                    Assert.That(buttons[1].FindSelectableOnDown(), Is.SameAs(buttons[2]));
                    AssertNativeDeskEdges(canvas, buttons);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                        "m16-evening-narrow-choices" + suffix, 320, 800);

                    // Replay the original geometry at the same pixel scale and in the same scene.
                    view.LayoutForViewportAspect(16f / 9f);
                    view.Pager.FinishAll();
                    Assert.That(view.Pager.FullText, Is.EqualTo(fullText));
                    Assert.That(((RectTransform)buttons[0].transform).sizeDelta, Is.EqualTo(new Vector2(272f, 38f)));
                    Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(15));
                    Assert.That(nextText.fontSize, Is.EqualTo(14));
                    Assert.That(nextText.resizeTextMaxSize, Is.EqualTo(14));
                    Assert.That(nextText.resizeTextForBestFit, Is.True);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                        "m16-evening-legacy-layout" + suffix, 320, 800);
                    view.LayoutForViewportAspect(320f / 800f);
                    view.Pager.FinishAll();

                    Assert.That(confirmations, Is.Zero);
                    view.SteleButton.onClick.Invoke();
                    Assert.That(host.Session.IsCompleted, Is.True);
                    Assert.That(host.Session.StandingSpot, Is.EqualTo(M16StandingSpot.MemorialSteleSunset));
                    Assert.That(confirmations, Is.EqualTo(1));
                    Assert.That(M16EpilogueFacts.TryRead(read, out var stored), Is.True);
                    Assert.That(stored.Value.StandingSpot, Is.EqualTo(M16StandingSpot.MemorialSteleSunset));
                    Assert.That(host.ActiveView, Is.SameAs(view), "Do not dismiss the last line.");
                    Assert.That(view.Heading.fontSize, Is.EqualTo(32));
                    Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(29), "Completed epilogue stays readable in portrait.");
                    Assert.That(((RectTransform)view.CloseEndingButton.transform).sizeDelta, Is.EqualTo(new Vector2(842f, 80f)));
                    var closeText = view.CloseEndingButton.GetComponentInChildren<Text>();
                    Assert.That(closeText.fontSize, Is.EqualTo(36));
                    Assert.That(closeText.resizeTextMaxSize, Is.EqualTo(36));
                    var closeLayout = closeText.GetGenerationSettings(closeText.rectTransform.rect.size);
                    closeLayout.resizeTextForBestFit = false;
                    using (var rendered = new TextGenerator())
                    {
                        Assert.That(rendered.Populate(closeText.text, closeLayout), Is.True);
                        Assert.That(rendered.lineCount, Is.EqualTo(1), closeText.text);
                    }
                    view.Pager.FinishAll();
                    AssertNativeDeskEdges(canvas, new[] { view.CloseEndingButton });
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m16-completed-narrow" + suffix, 320, 800);
                    string ending = view.Pager.FullText;
                    view.LayoutForViewportAspect(320f / 568f);
                    view.Pager.FinishAll();
                    Assert.That(view.Pager.FullText, Is.EqualTo(ending));
                    Assert.That(host.ActiveView, Is.SameAs(view), "Viewport reflow must not dismiss the ending.");
                    AssertNativeDeskEdges(canvas, new[] { view.CloseEndingButton }, viewportHeight: 568);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m16-completed-short-narrow" + suffix, 320, 568);
                    Assert.That(confirmations, Is.EqualTo(1), "Resize must not submit the epilogue again.");
                    AssertNativeDeskEdges(canvas, new[] { view.CloseEndingButton },
                        viewportHeight: 568, clickAtLowerEdge: view.CloseEndingButton);
                    Assert.That(host.ActiveView, Is.Null, "The real lower-edge hit must close the ending.");
                    Assert.That(confirmations, Is.EqualTo(1));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertNativeDeskEdges(Canvas canvas, Button[] controls, Button[] hidden = null,
            int viewportHeight = 800, Button clickAtLowerEdge = null)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                // Only state semantics are covered without a real render device.
                clickAtLowerEdge?.onClick.Invoke();
                return;
            }
            GameObject verifiedClickTarget = null;
            PointerEventData verifiedClickData = null;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var oldActive = RenderTexture.active;
            var oldMode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            float oldDistance = canvas.planeDistance;
            float oldScale = canvas.scaleFactor;
            bool oldScaler = scaler.enabled;
            var probeObject = new GameObject("M16 320-wide canvas raycast", typeof(Camera));
            var camera = probeObject.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(320, viewportHeight, 24);
                camera.enabled = false;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.cullingMask = 1 << canvas.gameObject.layer;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(320f / scaler.referenceResolution.x,
                    viewportHeight / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                // Populate CanvasRenderer absoluteDepth in batchmode EditMode before raycasting.
                camera.Render();

                var corners = new Vector3[4];
                var hits = new List<RaycastResult>();
                var data = new PointerEventData(EventSystem.current)
                    { button = PointerEventData.InputButton.Left };
                foreach (var button in controls)
                {
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= viewportHeight &&
                        high.y - low.y > 2f, Is.True, button.name + " must fit the evidence viewport.");
                    foreach (float y in new[] { low.y + 1f, high.y - 1f })
                    {
                        data.position = new Vector2((low.x + high.x) * 0.5f, y);
                        hits.Clear();
                        raycaster.Raycast(data, hits);
                        Assert.That(hits, Is.Not.Empty, button.name + " at y=" + y);
                        GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
                        Assert.That(handler, Is.SameAs(button.gameObject), button.name + " at y=" + y);
                        if (button == clickAtLowerEdge && y == low.y + 1f)
                        {
                            verifiedClickTarget = handler;
                            verifiedClickData = new PointerEventData(EventSystem.current)
                            {
                                position = data.position,
                                button = PointerEventData.InputButton.Left,
                                pointerCurrentRaycast = hits[0]
                            };
                        }
                    }
                }
                if (hidden != null)
                {
                    foreach (var button in hidden)
                    {
                        data.position = RectTransformUtility.WorldToScreenPoint(camera, button.transform.position);
                        hits.Clear();
                        raycaster.Raycast(data, hits);
                        GameObject handler = hits.Count > 0
                            ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject)
                            : null;
                        Assert.That(handler, Is.Not.SameAs(button.gameObject),
                            button.name + " must not resolve a click while held by the pager.");
                    }
                }
            }
            finally
            {
                RenderTexture.active = oldActive;
                canvas.renderMode = oldMode;
                canvas.worldCamera = oldCamera;
                canvas.planeDistance = oldDistance;
                scaler.enabled = oldScaler;
                canvas.scaleFactor = oldScale;
                camera.targetTexture = null;
                if (target != null) RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(probeObject);
                Canvas.ForceUpdateCanvases();
            }
            // The pointer can destroy this view. Restore the real camera configuration first.
            if (clickAtLowerEdge != null)
            {
                Assert.That(verifiedClickTarget, Is.SameAs(clickAtLowerEdge.gameObject));
                Assert.That(verifiedClickData, Is.Not.Null);
                Assert.That(ExecuteEvents.Execute(verifiedClickTarget, verifiedClickData,
                    ExecuteEvents.pointerClickHandler), Is.True);
            }
        }

        [Test]
        public void DeskDisplaysEachDeliveredLetterSenderAndContentInChineseAndEnglishWithoutFabricatingUnstartedTales()
        {
            var root = new GameObject("M16EpilogueLettersViewRoot");
            string previousLanguage = RpgUiLocalization.Language;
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
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(host.TryOpen(), Is.True);
                    var view = host.ActiveView;
                    view.ProceedToDeskButton.onClick.Invoke();

                    var readLabel = view.ReadNextLetterButton.GetComponentInChildren<Text>();
                    Assert.That(view.LastReadLetter, Is.EqualTo(M16DeliveredLettersFlags.None));
                    Assert.That(readLabel.text, Does.Contain("白苇油纸包"));
                    Text outside = view.StepOutsideButton.GetComponentInChildren<Text>();
                    Assert.That(outside.text, Is.EqualTo("出门（2 封未读）"));
                    view.Pager.FinishAll();
                    Assert.That(view.StepOutsideButton.interactable, Is.True,
                        "A count informs leaving; it must not make optional mail mandatory.");
                    RpgFrameCapture.CaptureStoryCanvas(outside.GetComponentInParent<Canvas>(), "m16-desk-two-unread-zh");

                    // Read RC-01 Chen Yan's letter and verify ZH/EN content + next button advances to ST-02.
                    view.ReadNextLetterButton.onClick.Invoke();
                    Assert.That(view.LastReadLetter, Is.EqualTo(M16DeliveredLettersFlags.RC01ChenYan));
                    Assert.That(view.Body.text, Does.Contain("油纸包"));
                    Assert.That(readLabel.text, Does.Contain("两盏河灯"));

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.That(view.Body.text, Does.Contain("unsigned parcel"));
                    Assert.That(readLabel.text, Does.Contain("River Lanterns"));
                    Assert.That(outside.text, Is.EqualTo("Step outside (1 unread)"));
                    view.Pager.FinishAll();
                    RpgFrameCapture.CaptureStoryCanvas(outside.GetComponentInParent<Canvas>(), "m16-desk-one-unread-en");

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
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
