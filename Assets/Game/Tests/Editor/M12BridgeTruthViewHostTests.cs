using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class M12BridgeTruthViewHostTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedThroughM11(
            Dictionary<string, int> values,
            M10HanLedgerUse m10HanUse = M10HanLedgerUse.KeepConfidential,
            bool seedRC01Completed = false)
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
                taoJiRescued: false), read, write), Is.True);

            if (seedRC01Completed)
            {
                var winch = new M08FirstWinchOrderSession();
                Assert.That(winch.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
                Assert.That(winch.TryAcquirePart(M08WinchPart.DockCable), Is.True);
                Assert.That(winch.TryAssemble(), Is.True);
                Assert.That(winch.TryTightenCable(), Is.True);
                Assert.That(winch.TryTestLift(), Is.True);
                Assert.That(M08WorkshopDepositFacts.TryConfirm(winch, read, write), Is.True);
                Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);
                RC01TestFacts.SeedCompleted(read, write, RC01ChenYanOutcome.KeepMarkedDead);
            }

            M09SplitCommitTestFacts.SeedStampedHanQiaoTable(read, write);

            Assert.That(M10AssemblyFacts.TryRecord(new M10AssemblyRecord(
                worldNoticeThreeObserved: true,
                M10RosterAccuracy.VerifiedFirstPass,
                M10BattleReportSource.CarriedFromM02,
                m10HanUse,
                M10SupplyContractStatus.SignedFullCoverage,
                leverageWeakenedByRC02: false,
                coversRC05MountainFamilies: false,
                bellTowerSeizureHeard: true), read, write), Is.True);

            Assert.That(M11ReverseRescueFacts.TryRecord(new M11ReverseRescueRecord(
                threeBellsObserved: true,
                M11PassEntryMethod.LandGateNegotiation,
                conscriptionObserved: true,
                M11ThirdSquadConscriptionStance.NotInPass,
                M11RescueProvider.ShenLiShallowBoat,
                echoCallsHeard: 3,
                oulinJoinedExtraction: true,
                M11ShenDivisionPact.MutualConsultAndDivision), read, write), Is.True);
        }

        [Test]
        public void CampUsesOnlyTheBridgeCluesThePlayerActuallyInspected()
        {
            var root = new GameObject("M12 recovered clue evidence");
            string language = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                SeedThroughM11(values);
                Func<string, int> read = Reader(values);
                Action<string, int> write = (k, v) => values[k] = v;
                string key = M02BridgeEvidenceFacts.EvidenceKey;
                var witnessed = M02BridgeEvidence.CleanCableCut | M02BridgeEvidence.FerrymanLog;
                // Set the exact serialized fixtures for missing, corrupt and observed clues.
                foreach (int raw in new[] { 0, -1, M02BridgeEvidenceFacts.Encode(witnessed) })
                {
                    values[key] = raw;
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    using (var host = new M12BridgeTruthHost(root.transform, () => true,
                        () => false, () => false, () => true, () => false, read, write))
                    {
                        Assert.That(host.TryOpen(), Is.True);
                        var view = host.ActiveView;
                        view.SomeWantNoMoreWarButton.onClick.Invoke();
                        Assert.That(host.Session.Phase, Is.EqualTo(M12Phase.StakeholderStatements));
                        bool hasClues = raw == M02BridgeEvidenceFacts.Encode(witnessed);
                        StringAssert.Contains("You have written down what Lu Jun said", view.Pager.FullText);
                        Assert.That(view.Pager.FullText.Contains("clean cut in the cable"), Is.EqualTo(hasClues));
                        Assert.That(view.Pager.FullText.Contains("ferryman's old log"), Is.EqualTo(hasClues));
                        StringAssert.DoesNotContain("draft report goes on the table", view.Pager.FullText);
                        StringAssert.DoesNotContain("You remember the third bell", view.Pager.FullText);
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        Assert.That(view.Pager.FullText.Contains("缆口切得齐整"), Is.EqualTo(hasClues));
                        Assert.That(view.Pager.FullText.Contains("桥夫的旧记录也在"), Is.EqualTo(hasClues));
                        Assert.That(values[key], Is.EqualTo(raw), "Presenting evidence must not change saved facts.");
                        if (hasClues)
                        {
                            for (int i = 0; i < view.Pager.PageCount && !view.Pager.CurrentPage.Contains("缆口"); i++)
                            {
                                view.Pager.RevealPage();
                                view.Pager.Continue();
                            }
                            StringAssert.Contains("缆口", view.Pager.CurrentPage);
                            view.Pager.RevealPage();
                            RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(),
                                "m12-shed-observed-bridge-clues-zh");
                        }

                        // Her argument remains available, but an uncollected or
                        // corrupt optional clue cannot become eyewitness testimony.
                        view.Pager.FinishAll();
                        view.HearShenLiButton.onClick.Invoke();
                        Assert.That(host.Session.StatementsHeard & M12StatementFlags.ShenLiHeard,
                            Is.EqualTo(M12StatementFlags.ShenLiHeard));
                        Assert.That(view.Pager.FullText.Contains("我看过缆口"), Is.EqualTo(hasClues));
                        Assert.That(view.Pager.FullText.Contains("你刚才记下了陆钧的话"), Is.EqualTo(!hasClues));
                        StringAssert.Contains("我不想让一千一百个人替一个谎言站岗", view.Pager.FullText);
                        if (raw != -1)
                        {
                            AssertAndCaptureShenTestimony(view,
                                hasClues ? "我看过缆口" : "你刚才记下了陆钧的话",
                                "m12-shen-testimony-" + (hasClues ? "observed" : "missing") + "-zh");
                        }

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Assert.That(view.Pager.FullText.Contains("I've seen the cut on that cable"), Is.EqualTo(hasClues));
                        Assert.That(view.Pager.FullText.Contains("You wrote down what Lu Jun said just now"), Is.EqualTo(!hasClues));
                        StringAssert.Contains("I don't want eleven hundred men standing guard over a lie", view.Pager.FullText);
                        if (raw != -1)
                        {
                            using (var enHost = new M12BridgeTruthHost(root.transform, () => true,
                                () => false, () => false, () => true, () => false, read, write))
                            {
                                Assert.That(enHost.TryOpen(), Is.True);
                                var enView = enHost.ActiveView;
                                enView.SomeWantNoMoreWarButton.onClick.Invoke();
                                enView.Pager.FinishAll();
                                enView.HearShenLiButton.onClick.Invoke();
                                AssertAndCaptureShenTestimony(enView,
                                    hasClues ? "I've seen the cut" : "You wrote down",
                                    "m12-shen-testimony-" + (hasClues ? "observed" : "missing") + "-en");
                            }
                        }
                        Assert.That(values[key], Is.EqualTo(raw));
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertAndCaptureShenTestimony(
            M12BridgeTruthView view, string expectedVisibleText, string capture)
        {
            // The introductory narration is identical for both evidence paths.
            // Advance to the actual testimony before claiming visual evidence.
            view.Pager.RevealPage();
            for (int i = 0; i < view.Pager.PageCount &&
                !view.Pager.CurrentPage.Contains(expectedVisibleText) && view.Pager.HasMorePages; i++)
            {
                view.Pager.Continue();
                view.Pager.RevealPage();
            }
            StringAssert.Contains(expectedVisibleText, view.Pager.CurrentPage);
            StringAssert.Contains(expectedVisibleText, view.Pager.PageText.text);
            RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture);
        }

        [Test]
        public void FamilyCostReviewWithoutPriorChoiceDoesNotInventAttendanceOrApproval()
            => AssertFamilyCostReview(0, 0, false);

        [Test]
        public void FamilyCostReviewWithRequestOnlyDoesNotInventAttendanceOrApproval()
            => AssertFamilyCostReview(3, 0, false);

        [Test]
        public void FamilyCostReviewWithApprovedRegistrationHonorsStamp()
            => AssertFamilyCostReview(3, 1, true);

        [Test]
        public void FamilyCostReviewWithInconsistentStampDoesNotInventApproval()
            => AssertFamilyCostReview(2, 1, false);

        private void AssertFamilyCostReview(
            int priorChoice, int approval, bool approved)
        {
            var root = new GameObject("M12 family cost review");
            string language = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                SeedThroughM11(values);
                values[M01HomecomingResponse.PensionChoiceKey] = priorChoice;
                values[M02MissingReturnFacts.ApprovalKey] = approval;
                Func<string, int> read = Reader(values);
                Action<string, int> write = (k, value) => values[k] = value;
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                using (var host = new M12BridgeTruthHost(root.transform, () => true,
                    () => false, () => false, () => false, () => false, read, write))
                {
                    Assert.That(host.TryOpen(), Is.True);
                    var view = host.ActiveView;
                    view.SomeWantNoMoreWarButton.onClick.Invoke();
                    view.Pager.FinishAll();
                    Assert.That(view.HearJiangShenButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                        Is.EqualTo("Review Aunt Jiang's pension account"));
                    view.HearJiangShenButton.onClick.Invoke();
                    Assert.That(host.Session.MissingReturnRegistrationApproved, Is.EqualTo(approved));
                    StringAssert.DoesNotContain("came by boat", view.Pager.FullText);
                    StringAssert.DoesNotContain("\\n", view.Pager.FullText);
                    StringAssert.DoesNotContain("Aunt Jiang:", view.Pager.FullText);
                    StringAssert.Contains("cannot answer for her", view.Pager.FullText);
                    Assert.That(view.Pager.FullText.Contains("registration was stamped"), Is.EqualTo(approved));
                    if (priorChoice == 0 || approved)
                        AssertAndCaptureShenTestimony(view,
                            approved ? "registration was stamped" : "cannot answer for her",
                            "m12-family-cost-" + (approved ? "approved" : "unknown") + "-en");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    StringAssert.DoesNotContain("坐着船来的", view.Pager.FullText);
                    StringAssert.DoesNotContain("\\n", view.Pager.FullText);
                    StringAssert.DoesNotContain("姜婶：“", view.Pager.FullText);
                    StringAssert.Contains("不能替她作答", view.Pager.FullText);
                    Assert.That(view.Pager.FullText.Contains("登记已经盖过印"), Is.EqualTo(approved));
                    if (priorChoice == 0 || approved)
                    {
                        using (var zhHost = new M12BridgeTruthHost(root.transform, () => true,
                            () => false, () => false, () => false, () => false, read, write))
                        {
                            Assert.That(zhHost.TryOpen(), Is.True);
                            var zhView = zhHost.ActiveView;
                            zhView.SomeWantNoMoreWarButton.onClick.Invoke();
                            zhView.Pager.FinishAll();
                            zhView.HearJiangShenButton.onClick.Invoke();
                            AssertAndCaptureShenTestimony(zhView,
                                approved ? "登记已经盖过印" : "不能替她作答",
                                "m12-family-cost-" + (approved ? "approved" : "unknown") + "-zh");
                        }
                    }
                    Assert.That(values[M01HomecomingResponse.PensionChoiceKey], Is.EqualTo(priorChoice));
                    Assert.That(values[M02MissingReturnFacts.ApprovalKey], Is.EqualTo(approval));
                    view.Pager.FinishAll();
                    view.HearHanAndYiLeiButton.onClick.Invoke();
                    Assert.That(host.Session.Phase, Is.EqualTo(M12Phase.TruthDisclosureChoice));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void HostCannotOpenWithoutM11RescuePresenceOrCleanConfirmedKey()
        {
            var root = new GameObject("M12 host prerequisites");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            bool atCamp = false;
            M12BridgeTruthHost host = null;
            try
            {
                host = new M12BridgeTruthHost(
                    root.transform, () => atCamp, () => false, () => false,
                    () => false, () => false, read, write);
                Assert.That(host.TryOpen(), Is.False);

                SeedThroughM11(values);
                Assert.That(host.TryOpen(), Is.False);

                atCamp = true;
                values[M12BridgeTruthFacts.ConfirmedKey] = 2;
                Assert.That(host.TryOpen(), Is.False);

                values[M12BridgeTruthFacts.ConfirmedKey] = 0;
                Assert.That(host.TryOpen(), Is.True);
                Assert.That(host.TryOpen(), Is.False);
                Assert.That(host.ActiveView, Is.Not.Null);
                Assert.That(host.IsCompleted, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertAndCaptureDisclosureFooter(M12BridgeTruthView view, string capture)
        {
            Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
            view.Pager.RevealPage();
            Assert.That(view.Pager.HasMorePages, Is.True,
                "The actual disclosure text must have a following page.");
            Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.True);
            Canvas.ForceUpdateCanvases();
            var body = new Vector3[4];
            var next = new Vector3[4];
            view.Pager.PageText.rectTransform.GetWorldCorners(body);
            ((RectTransform)view.Pager.NextButton.transform).GetWorldCorners(next);
            Assert.That(body[0].y, Is.GreaterThan(next[1].y),
                "The visible next control must sit below the usable dialogue area.");
            RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture);
        }

        private static void AssertAndCapturePortraitDisclosure(M12BridgeTruthView view, string language,
            bool expectLinSu, int height)
        {
            bool shortSheet = height == 568;
            string size = shortSheet ? "-short" : "";
            var caption = language == RpgUiLocalization.Chinese ? "-zh" : "-en";
            var canvas = view.Panel.GetComponentInParent<Canvas>();
            var buttons = new[] { view.PublishTruthButton, view.WillingKnowersButton, view.SealTruthButton };
            var fullText = view.Pager.FullText;
            view.LayoutForViewportAspect(320f / height);
            view.Pager.RevealPage();
            Assert.That(view.Pager.HasMorePages, Is.True);
            Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(30));
            Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.True);
            var body = view.Pager.PageText.rectTransform;
            var next = (RectTransform)view.Pager.NextButton.transform;
            var nextLabel = view.Pager.NextButton.GetComponentInChildren<UnityEngine.UI.Text>(true);
            Canvas.ForceUpdateCanvases();
            Assert.That(next.sizeDelta, Is.EqualTo(new Vector2(144f, shortSheet ? 132f : 76f)));
            Assert.That(nextLabel.fontSize, Is.EqualTo(30));
            Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(30));
            Assert.That(nextLabel.resizeTextForBestFit, Is.False);
            Assert.That(nextLabel.preferredWidth, Is.LessThanOrEqualTo(nextLabel.rectTransform.rect.width));
            Assert.That(next.anchoredPosition.x + next.rect.xMax,
                Is.LessThan(view.Panel.rect.width / 2f));
            Assert.That(next.anchoredPosition.y + next.rect.yMax,
                Is.LessThan(body.anchoredPosition.y + body.rect.yMin));
            foreach (var choice in buttons)
            {
                var group = choice.GetComponent<CanvasGroup>();
                Assert.That(group.alpha, Is.Zero);
                Assert.That(group.blocksRaycasts, Is.False);
            }
            RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m12-disclosure-portrait-reading" + size + caption, 320, height);

            view.Pager.FinishAll();
            float bottom = next.anchoredPosition.y + next.rect.yMin;
            foreach (var choice in buttons)
            {
                var rect = (RectTransform)choice.transform;
                Assert.That(choice.IsInteractable(), Is.True);
                Assert.That(rect.rect.height, Is.EqualTo(shortSheet ? 132f : 80f));
                AssertReadableActionCaption(choice.GetComponentInChildren<UnityEngine.UI.Text>(), 36);
                Assert.That(rect.anchoredPosition.y + rect.rect.height / 2f, Is.LessThan(bottom));
                bottom = rect.anchoredPosition.y - rect.rect.height / 2f;
            }
            Assert.That(buttons[0].FindSelectableOnDown(), Is.SameAs(buttons[1]));
            Assert.That(buttons[1].FindSelectableOnDown(), Is.SameAs(buttons[2]));
            Assert.That(view.LinSuEchoButton.IsActive(), Is.EqualTo(expectLinSu));
            if (expectLinSu)
            {
                var echo = (RectTransform)view.LinSuEchoButton.transform;
                Assert.That(echo.anchoredPosition.y + echo.rect.height / 2f, Is.LessThan(bottom));
                Assert.That(view.LinSuEchoButton.IsInteractable(), Is.True);
                Assert.That(echo.rect.height, Is.EqualTo(shortSheet ? 132f : 74f));
                Assert.That(echo.anchoredPosition.y + echo.rect.yMin, Is.GreaterThan(view.Panel.rect.yMin));
                AssertReadableActionCaption(view.LinSuEchoButton.GetComponentInChildren<UnityEngine.UI.Text>(), 34);
            }
            RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m12-disclosure-portrait-choices" + size + caption, 320, height);

            view.LayoutForViewportAspect(16f / 9f);
            view.Pager.FinishAll();
            Assert.That(next.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
            Assert.That(nextLabel.fontSize, Is.EqualTo(14));
            Assert.That(nextLabel.resizeTextForBestFit, Is.True);
            Assert.That(view.Pager.FullText, Is.EqualTo(fullText));
            Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(18));
            Assert.That(((RectTransform)buttons[0].transform).sizeDelta, Is.EqualTo(new Vector2(272f, 38f)));
            Assert.That(buttons[0].GetComponentInChildren<UnityEngine.UI.Text>().fontSize, Is.EqualTo(15));
            if (expectLinSu)
            {
                Assert.That(((RectTransform)view.LinSuEchoButton.transform).sizeDelta, Is.EqualTo(new Vector2(218f, 28f)));
                Assert.That(view.LinSuEchoButton.GetComponentInChildren<UnityEngine.UI.Text>().fontSize, Is.EqualTo(14));
            }
        }

        private static void AssertReadableActionCaption(UnityEngine.UI.Text label, int size)
        {
            Assert.That(label.fontSize, Is.EqualTo(size));
            Assert.That(label.resizeTextMaxSize, Is.EqualTo(size));
            var constrained = label.GetGenerationSettings(label.rectTransform.rect.size);
            constrained.resizeTextForBestFit = false;
            var unclipped = constrained;
            unclipped.verticalOverflow = VerticalWrapMode.Overflow;
            using (var clipped = new TextGenerator())
            using (var whole = new TextGenerator())
            {
                Assert.That(clipped.Populate(RpgCjkText.DrawnTextOf(label), constrained), Is.True, label.text);
                Assert.That(whole.Populate(RpgCjkText.DrawnTextOf(label), unclipped), Is.True, label.text);
                Assert.That(clipped.lineCount, Is.EqualTo(whole.lineCount), label.text);
                Assert.That(clipped.characterCountVisible, Is.EqualTo(whole.characterCountVisible), label.text);
            }
        }

        [Test]
        public void PortraitDisclosureKeepsTheChoicesAndOptionalRecallSeparate()
        {
            var root = new GameObject("M12 portrait disclosure regression");
            string previousLanguage = RpgUiLocalization.Language;
            var values = new Dictionary<string, int>();
            SeedThroughM11(values, M10HanLedgerUse.TradeForConcessions, seedRC01Completed: true);
            int writes = 0;
            var read = Reader(values);
            try
            {
                using (var host = new M12BridgeTruthHost(
                    root.transform, () => true, () => true, () => true,
                    () => true, () => true, read,
                    (key, value) => { values[key] = value; writes++; }))
                {
                    Assert.That(host.TryOpen(), Is.True);
                    var view = host.ActiveView;
                    view.LayoutForViewportAspect(320f / 800f);
                    Assert.That(host.Session.Phase, Is.EqualTo(M12Phase.BellTowerConfrontation));
                    Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(30));
                    Assert.That(view.YouSaidThatLastTimeButton.GetComponentInChildren<UnityEngine.UI.Text>().fontSize, Is.EqualTo(30));
                    Assert.That(((RectTransform)view.YouSaidThatLastTimeButton.transform).rect.height, Is.EqualTo(80f));
                    view.YouSaidThatLastTimeButton.onClick.Invoke();
                    Assert.That(host.Session.Phase, Is.EqualTo(M12Phase.StakeholderStatements));
                    Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(30));
                    Assert.That(view.HearHanAndYiLeiButton.GetComponentInChildren<UnityEngine.UI.Text>().fontSize, Is.EqualTo(30));
                    Assert.That(view.LinSuEchoButton.GetComponentInChildren<UnityEngine.UI.Text>().fontSize, Is.EqualTo(30));
                    view.HearHanAndYiLeiButton.onClick.Invoke();
                    view.HearJiangShenButton.onClick.Invoke();
                    view.HearShenLiButton.onClick.Invoke();
                    Assert.That(host.Session.Phase, Is.EqualTo(M12Phase.TruthDisclosureChoice));
                    Assert.That(host.Session.LinSuEchoHeard, Is.False);
                    int before = writes;
                    GameObject mainCanvas = view.Panel.GetComponentInParent<Canvas>().gameObject;
                    mainCanvas.SetActive(false);
                    try
                    {
                        foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                        {
                            RpgUiLocalization.SetLanguage(language);
                            foreach (int height in new[] { 800, 568 })
                            using (var langHost = new M12BridgeTruthHost(
                                root.transform, () => true, () => true, () => true,
                                () => true, () => true, read,
                                (key, value) => { values[key] = value; writes++; }))
                            {
                                Assert.That(langHost.TryOpen(), Is.True);
                                var langView = langHost.ActiveView;
                                langView.YouSaidThatLastTimeButton.onClick.Invoke();
                                langView.HearHanAndYiLeiButton.onClick.Invoke();
                                langView.HearJiangShenButton.onClick.Invoke();
                                langView.HearShenLiButton.onClick.Invoke();
                                AssertAndCapturePortraitDisclosure(langView, language, expectLinSu: true, height: height);
                            }
                        }
                    }
                    finally
                    {
                        mainCanvas.SetActive(true);
                    }
                    Assert.That(writes, Is.EqualTo(before));
                    view.LayoutForViewportAspect(320f / 800f);
                    view.Pager.FinishAll();
                    view.LinSuEchoButton.onClick.Invoke();
                    Assert.That(host.Session.LinSuEchoHeard, Is.True);
                    Assert.That(host.Session.Phase, Is.EqualTo(M12Phase.TruthDisclosureChoice));
                    Assert.That(writes, Is.EqualTo(before), "Hearing Lin Su must not settle the choice.");
                    view.Pager.FinishAll();
                    view.SealTruthButton.onClick.Invoke();
                    Assert.That(host.IsCompleted, Is.True);
                    Assert.That(M12BridgeTruthFacts.TryRead(read, out M12BridgeTruthRecord? saved), Is.True);
                    Assert.That(saved.Value.LinSuEchoHeard, Is.True);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FullFlowHandlesAbsentShenLiPublishTruthAndIrrevocableM10DraftOnce()
        {
            var root = new GameObject("M12 host absent shen li");
            var values = new Dictionary<string, int>();
            SeedThroughM11(values, M10HanLedgerUse.PublishDraft);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M12BridgeTruthHost host = null;
            M12BridgeTruthHost duplicate = null;
            try
            {
                host = new M12BridgeTruthHost(
                    root.transform, () => true, () => false, () => false,
                    () => false, () => false, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                Assert.That(view.YouSaidThatLastTimeButton.gameObject.activeSelf, Is.False);

                view.SomeWantNoMoreWarButton.onClick.Invoke();
                Assert.That(host.Session.Phase, Is.EqualTo(M12Phase.StakeholderStatements));
                Assert.That(view.HearShenLiButton.gameObject.activeSelf, Is.False);

                view.HearJiangShenButton.onClick.Invoke();
                view.HearHanAndYiLeiButton.onClick.Invoke();
                Assert.That(host.Session.Phase, Is.EqualTo(M12Phase.TruthDisclosureChoice));
                Assert.That(view.PublishTruthButton.gameObject.activeSelf, Is.True);
                string language = RpgUiLocalization.Language;
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.That(view.Body.text, Does.Contain("families who ask can consult"));
                    StringAssert.Contains("Yi Lei's presence and authority to hold the records are not established", view.Pager.FullText);
                    StringAssert.Contains("Once the transfer is complete", view.Pager.FullText);
                    StringAssert.DoesNotContain("Yi Lei:", view.Pager.FullText);
                    StringAssert.DoesNotContain("come to me for safekeeping", view.Pager.FullText);
                    Assert.That(view.Body.text, Does.Contain("existing relief reviews continue"));
                    Assert.That(view.Body.text, Does.Contain("cannot be revoked"));
                    StringAssert.DoesNotContain("would break that promise", view.Pager.FullText,
                        "Do not invent a secrecy promise on the unasked M03 path.");
                    Assert.That(view.PublishTruthButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                        Is.EqualTo("Publish verified evidence"));
                    Assert.That(view.SealTruthButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                        Is.EqualTo("Seal undisclosed material"));
                    AssertAndCaptureDisclosureFooter(view, "m12-disclosure-footer-en");
                    AssertAndCaptureShenTestimony(view, "custodian with authority", "m12-custody-pending-en");
                    view.Pager.FinishAll();
                    RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), "m12-bridge-disclosure-choice-context-en");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    GameObject mainCanvas = view.Panel.GetComponentInParent<Canvas>().gameObject;
                    mainCanvas.SetActive(false);
                    try
                    {
                        using (var zhHost = new M12BridgeTruthHost(
                            root.transform, () => true, () => false, () => false,
                            () => false, () => false, read, write))
                        {
                            Assert.That(zhHost.TryOpen(), Is.True);
                            var zhView = zhHost.ActiveView;
                            zhView.SomeWantNoMoreWarButton.onClick.Invoke();
                            zhView.HearJiangShenButton.onClick.Invoke();
                            zhView.HearHanAndYiLeiButton.onClick.Invoke();
                            Assert.That(zhView.Body.text, Does.Contain("只收存未披露的材料"));
                            StringAssert.Contains("伊蕾是否在场、是否仍有保管权限，眼下没有核实", zhView.Pager.FullText);
                            StringAssert.Contains("移交办妥后", zhView.Pager.FullText);
                            StringAssert.DoesNotContain("伊蕾：“", zhView.Pager.FullText);
                            StringAssert.DoesNotContain("交给我保管", zhView.Pager.FullText);
                            StringAssert.DoesNotContain("改变当初的承诺", zhView.Pager.FullText);
                            Assert.That(zhView.PublishTruthButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                                Is.EqualTo("公开已核实的材料"));
                            Assert.That(zhView.SealTruthButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                                Is.EqualTo("封存未公开的材料"));
                            AssertAndCaptureDisclosureFooter(zhView, "m12-disclosure-footer-zh");
                            AssertAndCaptureShenTestimony(zhView, "有权保管的监察方", "m12-custody-pending-zh");
                            zhView.Pager.FinishAll();
                            RpgFrameCapture.CaptureStoryCanvas(zhView.Panel.GetComponentInParent<Canvas>(), "m12-bridge-disclosure-choice-context");
                        }
                    }
                    finally
                    {
                        mainCanvas.SetActive(true);
                    }
                }
                finally { RpgUiLocalization.SetLanguage(language); }

                view.PublishTruthButton.onClick.Invoke();
                Assert.That(host.IsCompleted, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(M12BridgeTruthFacts.TryRead(read, out M12BridgeTruthRecord? saved), Is.True);
                Assert.That(saved.Value.FirstConfessionHeardHere, Is.True);
                Assert.That(saved.Value.HanQiaoAlreadyOutOfOffice, Is.True);
                Assert.That(saved.Value.Disclosure, Is.EqualTo(M12TruthDisclosure.PublishTruth));

                duplicate = new M12BridgeTruthHost(
                    root.transform, () => true, () => false, () => false,
                    () => false, () => false, read, write);
                Assert.That(duplicate.TryOpen(), Is.False);
            }
            finally
            {
                duplicate?.Dispose();
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PriorM03ConfessionWithShenLiLinSuEchoAndInterruptedSaveRecoverCleanly()
        {
            var root = new GameObject("M12 host retry");
            var values = new Dictionary<string, int>();
            SeedThroughM11(values, M10HanLedgerUse.TradeForConcessions, seedRC01Completed: true);
            Func<string, int> read = Reader(values);
            int preCommitFails = 0;
            int confirmCommits = 0;
            Action<string, int> unstable = (k, v) =>
            {
                if (k == M12BridgeTruthFacts.DisclosureKey && preCommitFails++ == 0)
                    throw new InvalidOperationException("Interrupted before confirm");
                values[k] = v;
                if (k == M12BridgeTruthFacts.ConfirmedKey && v == 1 && ++confirmCommits == 1)
                    throw new InvalidOperationException("Lost ack after confirm");
            };
            M12BridgeTruthHost host = null;
            try
            {
                host = new M12BridgeTruthHost(
                    root.transform, () => true, () => true, () => true,
                    () => true, () => true, read, unstable);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                Assert.That(view.YouSaidThatLastTimeButton.gameObject.activeSelf, Is.True);

                view.YouSaidThatLastTimeButton.onClick.Invoke();
                Assert.That(view.LinSuEchoButton.gameObject.activeSelf, Is.True);
                view.LinSuEchoButton.onClick.Invoke();
                Assert.That(host.Session.LinSuEchoHeard, Is.True);

                view.HearHanAndYiLeiButton.onClick.Invoke();
                view.HearJiangShenButton.onClick.Invoke();
                view.HearShenLiButton.onClick.Invoke();
                Assert.That(host.Session.Phase, Is.EqualTo(M12Phase.TruthDisclosureChoice));

                string language = RpgUiLocalization.Language;
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    StringAssert.Contains("Publishing or opening a ledger for those who ask would break that promise", view.Pager.FullText);
                    StringAssert.Contains("Sealing keeps it for now", view.Pager.FullText);
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    StringAssert.Contains("公开或设愿知者名册，都是改变当初的承诺", view.Pager.FullText);
                    StringAssert.Contains("封存暂时守住承诺", view.Pager.FullText);
                }
                finally { RpgUiLocalization.SetLanguage(language); }

                Assert.Throws<InvalidOperationException>(() =>
                    view.WillingKnowersButton.onClick.Invoke());
                Assert.That(host.IsCompleted, Is.False);

                Assert.Throws<InvalidOperationException>(() =>
                    view.WillingKnowersButton.onClick.Invoke());
                Assert.That(host.IsCompleted, Is.True);
                Assert.That(confirmCommits, Is.EqualTo(1));

                view.WillingKnowersButton.onClick.Invoke();
                Assert.That(confirmCommits, Is.EqualTo(1));
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(M12BridgeTruthFacts.TryRead(read, out M12BridgeTruthRecord? saved), Is.True);
                Assert.That(saved.Value.LinSuEchoHeard, Is.True);
                Assert.That(saved.Value.BreaksLuSecrecyPromise, Is.True);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EffectiveInputLockBlocksConfrontationStatementsEchoAndTruthSave()
        {
            var root = new GameObject("M12 truth input lock");
            var values = new Dictionary<string, int>();
            SeedThroughM11(values, M10HanLedgerUse.TradeForConcessions, seedRC01Completed: true);
            Func<string, int> read = Reader(values);
            int confirmWrites = 0;
            Action<string, int> write = (key, value) =>
            {
                values[key] = value;
                if (key == M12BridgeTruthFacts.ConfirmedKey && value == 1)
                    confirmWrites++;
            };
            M12BridgeTruthHost host = null;
            try
            {
                host = new M12BridgeTruthHost(
                    root.transform, () => true, () => true, () => true,
                    () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                var group = view.Panel.gameObject.AddComponent<CanvasGroup>();

                group.interactable = false;
                Assert.That(view.YouSaidThatLastTimeButton.IsInteractable(), Is.False);
                view.SomeWantNoMoreWarButton.onClick.Invoke();
                view.YouTookTheirRoadButton.onClick.Invoke();
                view.YouSaidThatLastTimeButton.onClick.Invoke();
                Assert.That(host.Session.LuReply.HasValue, Is.False);
                group.interactable = true;
                view.YouSaidThatLastTimeButton.onClick.Invoke();
                Assert.That(host.Session.Phase, Is.EqualTo(M12Phase.StakeholderStatements));
                Assert.That(view.LinSuEchoButton.gameObject.activeSelf, Is.True);

                group.interactable = false;
                view.LinSuEchoButton.onClick.Invoke();
                view.HearJiangShenButton.onClick.Invoke();
                view.HearHanAndYiLeiButton.onClick.Invoke();
                view.HearShenLiButton.onClick.Invoke();
                Assert.That(host.Session.LinSuEchoHeard, Is.False);
                Assert.That(host.Session.StatementsHeard, Is.EqualTo(M12StatementFlags.None));
                group.interactable = true;

                view.Panel.gameObject.SetActive(false);
                view.LinSuEchoButton.onClick.Invoke();
                view.HearShenLiButton.onClick.Invoke();
                Assert.That(host.Session.LinSuEchoHeard, Is.False);
                Assert.That(host.Session.StatementsHeard, Is.EqualTo(M12StatementFlags.None));
                view.Panel.gameObject.SetActive(true);

                view.LinSuEchoButton.onClick.Invoke();
                view.HearHanAndYiLeiButton.onClick.Invoke();
                view.HearJiangShenButton.onClick.Invoke();
                view.HearShenLiButton.onClick.Invoke();
                Assert.That(host.Session.LinSuEchoHeard, Is.True);
                Assert.That(host.Session.Phase, Is.EqualTo(M12Phase.TruthDisclosureChoice));

                group.interactable = false;
                view.PublishTruthButton.onClick.Invoke();
                view.WillingKnowersButton.onClick.Invoke();
                view.SealTruthButton.onClick.Invoke();
                group.interactable = true;
                view.Panel.gameObject.SetActive(false);
                view.WillingKnowersButton.onClick.Invoke();
                Assert.That(confirmWrites, Is.Zero);
                Assert.That(host.IsCompleted, Is.False);
                Assert.That(host.Session.Disclosure.HasValue, Is.False);

                view.Panel.gameObject.SetActive(true);
                view.WillingKnowersButton.onClick.Invoke();
                Assert.That(host.IsCompleted, Is.True);
                Assert.That(confirmWrites, Is.EqualTo(1));
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(M12BridgeTruthFacts.TryRead(
                    read, out M12BridgeTruthRecord? saved), Is.True);
                Assert.That(saved.Value.LinSuEchoHeard, Is.True);
                Assert.That(saved.Value.BreaksLuSecrecyPromise, Is.True);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void OptionalLinSuEchoCanBeSkippedAndLocksOnSaveAttempt()
        {
            AssertOptionalLinSuEchoRemainsAvailableAfterRequiredStatementsButLocksOnSaveAttempt(false);
        }

        [Test]
        public void OptionalLinSuEchoCanBeHeardLateAndLocksOnSaveAttempt()
        {
            AssertOptionalLinSuEchoRemainsAvailableAfterRequiredStatementsButLocksOnSaveAttempt(true);
        }

        private void AssertOptionalLinSuEchoRemainsAvailableAfterRequiredStatementsButLocksOnSaveAttempt(bool hearEcho)
        {
            var root = new GameObject("M12 late optional testimony");
            var values = new Dictionary<string, int>();
            SeedThroughM11(values, M10HanLedgerUse.TradeForConcessions, seedRC01Completed: true);
            Func<string, int> read = Reader(values);
            bool interrupt = true;
            int confirmations = 0;
            Action<string, int> write = (key, value) =>
            {
                values[key] = value;
                if (key == M12BridgeTruthFacts.LuReplyKey && interrupt)
                {
                    interrupt = false;
                    throw new InvalidOperationException("Interrupted after writing the reply");
                }
                if (key == M12BridgeTruthFacts.ConfirmedKey && value == 1)
                    confirmations++;
            };
            M12BridgeTruthHost host = null;
            string originalLanguage = RpgUiLocalization.Language;
            try
            {
                host = new M12BridgeTruthHost(root.transform, () => true,
                    () => false, () => false, () => false, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.SomeWantNoMoreWarButton.onClick.Invoke();
                view.HearJiangShenButton.onClick.Invoke();
                view.HearHanAndYiLeiButton.onClick.Invoke();
                Assert.That(host.Session.Phase, Is.EqualTo(M12Phase.TruthDisclosureChoice));
                Assert.That(view.LinSuEchoButton.gameObject.activeSelf, Is.True);
                Assert.That(host.Session.CanHearLinSuEcho, Is.True);

                if (hearEcho)
                {
                    view.LinSuEchoButton.onClick.Invoke();
                    Assert.That(host.Session.LinSuEchoHeard, Is.True);
                    Assert.That(view.LinSuEchoButton.gameObject.activeSelf, Is.False);
                    StringAssert.Contains("Whether you let them know", view.Pager.FullText);
                    StringAssert.Contains("families who ask can consult", view.Pager.FullText);
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    StringAssert.Contains("我是过来人", view.Pager.FullText);
                    StringAssert.Contains("只收存未披露的材料", view.Pager.FullText);
                }

                Assert.Throws<InvalidOperationException>(() => view.SealTruthButton.onClick.Invoke());
                Assert.That(confirmations, Is.Zero);
                Assert.That(host.IsCompleted, Is.False);
                Assert.That(host.Session.CanHearLinSuEcho, Is.False);
                Assert.That(view.LinSuEchoButton.gameObject.activeSelf, Is.False);
                Assert.That(host.Session.TryHearLinSuEcho(), Is.False);
                Assert.That(host.Session.LinSuEchoHeard, Is.EqualTo(hearEcho));

                view.SealTruthButton.onClick.Invoke();
                Assert.That(confirmations, Is.EqualTo(1));
                Assert.That(host.IsCompleted, Is.True);
                Assert.That(M12BridgeTruthFacts.TryRead(read, out M12BridgeTruthRecord? saved), Is.True);
                Assert.That(saved.Value.LinSuEchoHeard, Is.EqualTo(hearEcho));
                Assert.That(saved.Value.Disclosure, Is.EqualTo(M12TruthDisclosure.SealTruth));
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(originalLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DisclosureUsesReadableTextAndKeepsChoicesAwayFromTheParagraph()
        {
            var root = new GameObject("M12 readable disclosure");
            string original = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                SeedThroughM11(values);
                using (var host = new M12BridgeTruthHost(root.transform, () => true,
                    () => false, () => false, () => false, () => false, Reader(values), (k, v) => values[k] = v))
                {
                    Assert.That(host.TryOpen(), Is.True);
                    var view = host.ActiveView;
                    view.SomeWantNoMoreWarButton.onClick.Invoke();
                    view.HearJiangShenButton.onClick.Invoke();
                    view.HearHanAndYiLeiButton.onClick.Invoke();
                    Assert.That(host.Session.Phase, Is.EqualTo(M12Phase.TruthDisclosureChoice));
                    foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                    {
                        RpgUiLocalization.SetLanguage(language);
                        foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 21f / 9f })
                        {
                            view.LayoutForViewportAspect(aspect);
                            view.Pager.RevealPage();
                            Canvas.ForceUpdateCanvases();
                            var page = view.Pager.PageText;
                            Assert.That(page.fontSize, Is.GreaterThanOrEqualTo(18));
                            Assert.That(page.text, Is.Not.Empty);
                            Assert.That(page.preferredHeight, Is.LessThanOrEqualTo(page.rectTransform.rect.height + 1f));
                            view.Pager.FinishAll();
                            Canvas.ForceUpdateCanvases();
                            foreach (var option in new[] { view.PublishTruthButton, view.WillingKnowersButton, view.SealTruthButton })
                            {
                                var text = option.GetComponentInChildren<UnityEngine.UI.Text>();
                                Assert.That(text.fontSize, Is.GreaterThanOrEqualTo(15));
                                Assert.That(text.preferredHeight, Is.LessThanOrEqualTo(text.rectTransform.rect.height + 1f),
                                    text.text);
                                var choice = (RectTransform)option.transform;
                                Assert.That(choice.anchoredPosition.y + choice.rect.yMax,
                                    Is.LessThan(view.Body.rectTransform.anchoredPosition.y + view.Body.rectTransform.rect.yMin));
                            }
                        }
                        RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(),
                            language == RpgUiLocalization.Chinese
                                ? "m12-disclosure-readable-zh" : "m12-disclosure-readable-en");
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(original);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LocaleAspectPresenceWithdrawalAndDisposalGuardsWorkCleanly()
        {
            var root = new GameObject("M12 host guards");
            var values = new Dictionary<string, int>();
            SeedThroughM11(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string prevLang = RpgUiLocalization.Language;
            bool atCamp = true;
            M12BridgeTruthHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                host = new M12BridgeTruthHost(
                    root.transform, () => atCamp, () => false, () => false,
                    () => false, () => false, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                Assert.That(view.Heading.text, Does.Contain("BELL TOWER CONFRONTATION"));
                Assert.That(view.Panel.anchorMin.y, Is.EqualTo(0f));
                foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 32f / 9f })
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));

                view.YouTookTheirRoadButton.onClick.Invoke();
                view.HearJiangShenButton.onClick.Invoke();
                view.HearHanAndYiLeiButton.onClick.Invoke();
                var sealBtn = view.SealTruthButton;

                atCamp = false;
                sealBtn.onClick.Invoke();
                Assert.That(host.IsCompleted, Is.False);

                atCamp = true;
                host.Dispose();
                sealBtn.onClick.Invoke();
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(host.IsCompleted, Is.False);
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(prevLang);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FinishedBridgeTruthChoicesStayVisibleAcrossLanguageAndAspectChanges()
        {
            var root = new GameObject("M12 bridge truth choice persistence");
            var values = new Dictionary<string, int>();
            SeedThroughM11(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string prevLang = RpgUiLocalization.Language;
            M12BridgeTruthHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                host = new M12BridgeTruthHost(
                    root.transform, () => true, () => false, () => false,
                    () => false, () => false, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                Assert.That(view.Pager, Is.Not.Null);

                view.Pager.FinishAll();
                AssertControlVisible(view.SomeWantNoMoreWarButton);
                AssertControlVisible(view.YouTookTheirRoadButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.SomeWantNoMoreWarButton);
                AssertControlVisible(view.YouTookTheirRoadButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.SomeWantNoMoreWarButton);

                // Advancing to StakeholderStatements resets paging to page 0.
                view.YouTookTheirRoadButton.onClick.Invoke();
                Assert.That(view.Session.Phase, Is.EqualTo(M12Phase.StakeholderStatements));
                Assert.That(view.Pager.PageIndex, Is.Zero);
                view.Pager.FinishAll();
                AssertControlVisible(view.HearJiangShenButton);
                AssertControlVisible(view.HearHanAndYiLeiButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.HearJiangShenButton);
                AssertControlVisible(view.HearHanAndYiLeiButton);
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(prevLang);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertControlVisible(UnityEngine.UI.Button button)
        {
            Assert.That(button.gameObject.activeSelf, Is.True);
            Assert.That(button.IsInteractable(), Is.True);
            var group = button.GetComponent<CanvasGroup>();
            if (group != null)
            {
                Assert.That(group.alpha, Is.EqualTo(1f));
                Assert.That(group.interactable, Is.True);
                Assert.That(group.blocksRaycasts, Is.True);
            }
        }
    }
}
