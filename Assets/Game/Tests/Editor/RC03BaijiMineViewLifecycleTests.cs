using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RC03BaijiMineViewLifecycleTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static RC03BaijiMineSession CreateSession(Dictionary<string, int> values)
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

            var winch = new M08FirstWinchOrderSession();
            Assert.That(winch.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
            Assert.That(winch.TryAcquirePart(M08WinchPart.DockCable), Is.True);
            Assert.That(winch.TryAssemble(), Is.True);
            Assert.That(winch.TryTightenCable(), Is.True);
            Assert.That(winch.TryTestLift(), Is.True);
            Assert.That(M08WorkshopDepositFacts.TryConfirm(winch, read, write), Is.True);
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);

            Assert.That(RC03BaijiMineSession.TryCreateFromSavedFacts(
                read, out RC03BaijiMineSession session), Is.True);
            return session;
        }

        private static void CompleteIslandVisits(RC03BaijiMineView view)
        {
            view.CanteenVisitButton.onClick.Invoke();
            view.PumpRoomVisitButton.onClick.Invoke();
            view.CharterTalksButton.onClick.Invoke();
        }

        [Test]
        public void EffectiveInputLockProtectsIslandEvidenceConsentAndExplicitResolution()
        {
            var root = new GameObject("RC03 effective input lock");
            var group = root.AddComponent<CanvasGroup>();
            var values = new Dictionary<string, int>();
            RC03BaijiMineView view = null;
            try
            {
                RC03BaijiMineSession session = CreateSession(values);
                int diagramCalls = 0, trainingCalls = 0, consentCalls = 0, submits = 0;
                bool matched = false, trained = false, agreed = false;
                view = new RC03BaijiMineView(root.transform, session,
                    () => { diagramCalls++; return matched; },
                    () => { trainingCalls++; return trained; },
                    () => { consentCalls++; return agreed; },
                    resolution =>
                    {
                        submits++;
                        Assert.That(session.TrySettleResolution(
                            resolution, Reader(values), (key, value) => values[key] = value), Is.True);
                    });

                void AssertBlockedClicks()
                {
                    var stage = session.Stage;
                    var visits = session.VisitsCompleted;
                    bool diagram = session.PumpDiagramVerified;
                    bool training = session.SuccessorTrainingSecured;
                    bool consent = session.LanRuoConsentedToStay;
                    int[] counts = { diagramCalls, trainingCalls, consentCalls, submits };
                    var before = new Dictionary<string, int>(values);
                    Button[] buttons = { view.CanteenVisitButton, view.PumpRoomVisitButton,
                        view.CharterTalksButton, view.AmendCharterButton,
                        view.SecretEvacuateButton, view.StayOneYearButton };

                    group.interactable = false;
                    foreach (Button button in buttons) button.onClick.Invoke();
                    group.interactable = true;
                    view.Panel.gameObject.SetActive(false);
                    foreach (Button button in buttons) button.onClick.Invoke();
                    view.Panel.gameObject.SetActive(true);

                    Assert.That(session.Stage, Is.EqualTo(stage));
                    Assert.That(session.VisitsCompleted, Is.EqualTo(visits));
                    Assert.That(session.PumpDiagramVerified, Is.EqualTo(diagram));
                    Assert.That(session.SuccessorTrainingSecured, Is.EqualTo(training));
                    Assert.That(session.LanRuoConsentedToStay, Is.EqualTo(consent));
                    Assert.That(new[] { diagramCalls, trainingCalls, consentCalls, submits },
                        Is.EqualTo(counts));
                    CollectionAssert.AreEquivalent(before, values);
                }

                AssertBlockedClicks();
                view.CanteenVisitButton.onClick.Invoke();
                AssertBlockedClicks();
                view.PumpRoomVisitButton.onClick.Invoke();
                view.CharterTalksButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(RC03Stage.ResolutionDecision));

                AssertBlockedClicks();
                view.SecureTrainingButton.onClick.Invoke();
                Assert.That(trainingCalls, Is.Zero);
                view.VerifyDiagramButton.onClick.Invoke();
                Assert.That(session.PumpDiagramVerified, Is.False);
                matched = true;
                AssertBlockedClicks();
                view.VerifyDiagramButton.onClick.Invoke();
                Assert.That(session.PumpDiagramVerified, Is.True);
                view.SecureTrainingButton.onClick.Invoke();
                Assert.That(session.SuccessorTrainingSecured, Is.False);
                trained = true;
                AssertBlockedClicks();
                view.SecureTrainingButton.onClick.Invoke();
                Assert.That(session.SuccessorTrainingSecured, Is.True);
                Assert.That(view.AmendCharterButton.IsInteractable(), Is.True);

                view.AskLanRuoStayButton.onClick.Invoke();
                Assert.That(session.LanRuoConsentedToStay, Is.False);
                view.StayOneYearButton.onClick.Invoke();
                Assert.That(submits, Is.Zero);
                agreed = true;
                AssertBlockedClicks();
                view.AskLanRuoStayButton.onClick.Invoke();
                Assert.That(session.LanRuoConsentedToStay, Is.True);
                Assert.That(view.StayOneYearButton.IsInteractable(), Is.True);
                AssertBlockedClicks();
                Assert.That(values.ContainsKey(RC03BaijiMineFacts.ConfirmedKey), Is.False);

                view.StayOneYearButton.onClick.Invoke();
                Assert.That(submits, Is.EqualTo(1));
                Assert.That(session.IsResolved, Is.True);
                Assert.That(RC03BaijiMineFacts.TryRead(Reader(values), out RC03BaijiMineRecord? record), Is.True);
                Assert.That(record.HasValue, Is.True);
                Assert.That(record.Value.Resolution, Is.EqualTo(RC03Resolution.StayOneYearByConsent));
                Assert.That(record.Value.LanRuoConsentedToStay, Is.True);
                Assert.That(record.Value.PumpDiagramVerified, Is.True);
                Assert.That(record.Value.SuccessorTrainingSecured, Is.True);
                Assert.That(record.Value.ChairmanLuoRegisterNoteRecorded, Is.True);
                Assert.That(record.Value.IslandWaterDisrupted, Is.False);
                Assert.That(record.Value.LanRuoQueuedForNextBatch, Is.False);
                AssertBlockedClicks();
                view.StayOneYearButton.onClick.Invoke();
                Assert.That(submits, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PartialChildTeardownDisposesViewAndBlocksTopClickLayoutAndLocaleRefresh()
        {
            var root = new GameObject("RC03 view partial teardown top");
            var values = new Dictionary<string, int>();
            string previousLanguage = RpgUiLocalization.Language;
            RC03BaijiMineView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                RC03BaijiMineSession session = CreateSession(values);
                int calls = 0;
                view = new RC03BaijiMineView(
                    root.transform, session, () => true, () => true, () => true, _ => calls++);

                var canteenBtn = view.CanteenVisitButton;
                UnityEngine.Object.DestroyImmediate(view.Heading.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => canteenBtn.onClick.Invoke());
                Assert.That(calls, Is.EqualTo(0));
                Assert.That(session.VisitsCompleted, Is.EqualTo(RC03IslandVisits.None));
                Assert.That(view.Panel == null, Is.True);

                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(16f / 9f));
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PartialChildTeardownOnBottomClickDisposesViewCleanly()
        {
            var root = new GameObject("RC03 view partial teardown bottom");
            var values = new Dictionary<string, int>();
            RC03BaijiMineView view = null;
            try
            {
                RC03BaijiMineSession session = CreateSession(values);
                int calls = 0;
                view = new RC03BaijiMineView(
                    root.transform, session, () => true, () => true, () => true, _ => calls++);
                CompleteIslandVisits(view);

                var evacBtn = view.SecretEvacuateButton;
                UnityEngine.Object.DestroyImmediate(view.Body.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => evacBtn.onClick.Invoke());
                Assert.That(calls, Is.EqualTo(0));
                Assert.That(view.Panel == null, Is.True);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InvalidViewportAspectsAreIgnoredWithoutDistortingPanelScale()
        {
            var root = new GameObject("RC03 view invalid aspects");
            var values = new Dictionary<string, int>();
            RC03BaijiMineView view = null;
            try
            {
                RC03BaijiMineSession session = CreateSession(values);
                view = new RC03BaijiMineView(
                    root.transform, session, () => true, () => true, () => true, _ => { });
                view.LayoutForViewportAspect(16f / 9f);
                Vector3 baselineScale = view.Panel.localScale;

                foreach (float invalidAspect in new[]
                    { 0f, -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
                {
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(invalidAspect));
                    Assert.That(view.Panel.localScale, Is.EqualTo(baselineScale));
                }
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReentrantResolutionSubmitAndDisposeInsideThrowingCallbackAreGuarded()
        {
            var root = new GameObject("RC03 view reentrant and dispose");
            var values1 = new Dictionary<string, int>();
            var values2 = new Dictionary<string, int>();
            RC03BaijiMineView view1 = null;
            RC03BaijiMineView view2 = null;
            try
            {
                RC03BaijiMineSession session1 = CreateSession(values1);
                Func<string, int> read1 = Reader(values1);
                Action<string, int> write1 = (k, v) => values1[k] = v;
                int invocations = 0;
                view1 = new RC03BaijiMineView(
                    root.transform, session1, () => true, () => true, () => true, resolution =>
                    {
                        invocations++;
                        Assert.That(view1.SecretEvacuateButton.interactable, Is.False);
                        view1.SecretEvacuateButton.onClick.Invoke();
                        Assert.That(session1.TrySettleResolution(resolution, read1, write1), Is.True);
                    });

                CompleteIslandVisits(view1);
                view1.SecretEvacuateButton.onClick.Invoke();
                Assert.That(invocations, Is.EqualTo(1));
                Assert.That(session1.IsResolved, Is.True);

                RC03BaijiMineSession session2 = CreateSession(values2);
                view2 = new RC03BaijiMineView(
                    root.transform, session2, () => true, () => true, () => true, _ =>
                    {
                        view2.Dispose();
                        throw new InvalidOperationException("Simulated RC03 teardown during submit");
                    });

                CompleteIslandVisits(view2);
                Assert.Throws<InvalidOperationException>(() => view2.SecretEvacuateButton.onClick.Invoke());
                Assert.That(view2.IsDisposed, Is.True);
                Assert.DoesNotThrow(() => view2.Refresh());
                Assert.DoesNotThrow(() => view2.LayoutForViewportAspect(16f / 9f));
            }
            finally
            {
                view1?.Dispose();
                view2?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PortraitBaijiMineScalesReadableTypeAndTouchTargetsInEnglish()
        {
            AssertPortraitBaijiMineLayout(chinese: false);
        }

        [Test]
        public void PortraitBaijiMineScalesReadableTypeAndTouchTargetsInChinese()
        {
            AssertPortraitBaijiMineLayout(chinese: true);
        }

        [Test]
        public void ShortPortraitBaijiMineChoicesReach44PxTargetsInEnglish()
        {
            AssertShortPortraitBaijiMineChoices(chinese: false);
        }

        [Test]
        public void ShortPortraitBaijiMineChoicesReach44PxTargetsInChinese()
        {
            AssertShortPortraitBaijiMineChoices(chinese: true);
        }

        [Test]
        public void MissingPortraitLayoutChildRetiresViewOnResize()
        {
            var root = new GameObject("RC03 missing border on resize");
            var values = new Dictionary<string, int>();
            RC03BaijiMineView view = null;
            try
            {
                RC03BaijiMineSession session = CreateSession(values);
                view = new RC03BaijiMineView(
                    root.transform, session, () => true, () => true, () => true, _ => { });
                Transform border = view.Panel.Find("RC03 baiji border");
                Assert.That(border, Is.Not.Null);
                UnityEngine.Object.DestroyImmediate(border.gameObject);

                Assert.That(view.IsDisposed, Is.True);
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(320f / 800f));
                Assert.That(view.Panel == null, Is.True);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertPortraitBaijiMineLayout(bool chinese)
        {
            var root = new GameObject("RC03 portrait regression");
            var values = new Dictionary<string, int>();
            string savedLanguage = RpgUiLocalization.Language;
            RC03BaijiMineView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                RC03BaijiMineSession session = CreateSession(values);
                view = new RC03BaijiMineView(
                    root.transform, session, () => true, () => true, () => true, _ => { });
                view.LayoutForViewportAspect(320f / 800f);

                Canvas canvas = view.Heading.GetComponentInParent<Canvas>();
                string suffix = chinese ? "-zh" : "-en";
                var nextRect = (RectTransform)view.Pager.NextButton.transform;
                var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
                var topChoices = new[]
                {
                    view.CanteenVisitButton,
                    view.PumpRoomVisitButton,
                    view.CharterTalksButton
                };
                var topLabels = new[]
                {
                    topChoices[0].GetComponentInChildren<Text>(true),
                    topChoices[1].GetComponentInChildren<Text>(true),
                    topChoices[2].GetComponentInChildren<Text>(true)
                };
                var bottomChoices = new[]
                {
                    view.AmendCharterButton,
                    view.SecretEvacuateButton,
                    view.StayOneYearButton
                };
                var bottomLabels = new[]
                {
                    bottomChoices[0].GetComponentInChildren<Text>(true),
                    bottomChoices[1].GetComponentInChildren<Text>(true),
                    bottomChoices[2].GetComponentInChildren<Text>(true)
                };

                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 1020f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(32));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(32));
                Assert.That(view.Body.rectTransform.sizeDelta, Is.EqualTo(new Vector2(842f, 300f)));
                Assert.That(view.Body.fontSize, Is.EqualTo(29));
                Assert.That(view.Body.resizeTextMaxSize, Is.EqualTo(29));
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(29));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, 72f)));
                Assert.That(nextLabel.fontSize, Is.EqualTo(30));
                Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(30));
                Assert.That(nextLabel.resizeTextForBestFit, Is.False);
                Assert.That(view.Pager.IsReading, Is.True);
                Assert.That(view.Pager.PageIndex, Is.EqualTo(0));

                AssertNativePortraitRender(canvas,
                    new[] { view.Pager.NextButton },
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (nextLabel, 9, "NextLabel")
                    });
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "rc03-baiji-mine-portrait-reading" + suffix, 320, 800);

                view.Pager.NextButton.onClick.Invoke();
                Assert.That(view.Pager.PageIndex, Is.EqualTo(1));
                view.Pager.FinishAll();
                Assert.That(view.Pager.IsReading, Is.False);

                float previousBottom = view.Body.rectTransform.anchoredPosition.y -
                    view.Body.rectTransform.rect.height / 2f;
                for (int i = 0; i < topChoices.Length; i++)
                {
                    var rect = (RectTransform)topChoices[i].transform;
                    Assert.That(topChoices[i].gameObject.activeSelf, Is.True);
                    Assert.That(rect.rect.height / 3f, Is.GreaterThanOrEqualTo(24f));
                    Assert.That(topLabels[i].fontSize, Is.EqualTo(28));
                    Assert.That(topLabels[i].resizeTextMaxSize, Is.EqualTo(28));
                    float top = rect.anchoredPosition.y + rect.rect.height / 2f;
                    float bottom = rect.anchoredPosition.y - rect.rect.height / 2f;
                    Assert.That(top, Is.LessThan(previousBottom));
                    previousBottom = bottom;
                }
                Assert.That(previousBottom, Is.GreaterThan(-view.Panel.rect.height / 2f));

                AssertNativePortraitRender(canvas,
                    topChoices,
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (topLabels[0], 8, "CanteenVisit"),
                        (topLabels[1], 8, "PumpRoomVisit"),
                        (topLabels[2], 8, "CharterTalks")
                    });
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "rc03-baiji-mine-portrait-choices" + suffix, 320, 800);

                // Advance to ResolutionDecision where all 6 buttons (top + bottom) are shown together.
                view.CanteenVisitButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.PumpRoomVisitButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.CharterTalksButton.onClick.Invoke();
                view.Pager.FinishAll();
                Assert.That(session.Stage, Is.EqualTo(RC03Stage.ResolutionDecision));

                var allSix = new[]
                {
                    topChoices[0], topChoices[1], topChoices[2],
                    bottomChoices[0], bottomChoices[1], bottomChoices[2]
                };
                var allSixLabels = new[]
                {
                    topLabels[0], topLabels[1], topLabels[2],
                    bottomLabels[0], bottomLabels[1], bottomLabels[2]
                };
                previousBottom = view.Body.rectTransform.anchoredPosition.y -
                    view.Body.rectTransform.rect.height / 2f;
                for (int i = 0; i < allSix.Length; i++)
                {
                    var rect = (RectTransform)allSix[i].transform;
                    Assert.That(allSix[i].gameObject.activeSelf, Is.True);
                    Assert.That(rect.rect.height / 3f, Is.GreaterThanOrEqualTo(24f));
                    Assert.That(allSixLabels[i].fontSize, Is.EqualTo(28));
                    Assert.That(allSixLabels[i].resizeTextMaxSize, Is.EqualTo(28));
                    float top = rect.anchoredPosition.y + rect.rect.height / 2f;
                    float bottom = rect.anchoredPosition.y - rect.rect.height / 2f;
                    Assert.That(top, Is.LessThan(previousBottom));
                    previousBottom = bottom;
                }
                Assert.That(previousBottom, Is.GreaterThan(-view.Panel.rect.height / 2f));

                AssertNativePortraitRender(canvas,
                    allSix,
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (allSixLabels[0], 8, "VerifyDiagram"),
                        (allSixLabels[1], 8, "SecureTraining"),
                        (allSixLabels[2], 8, "AskLanRuoStay"),
                        (allSixLabels[3], 8, "AmendCharter"),
                        (allSixLabels[4], 8, "SecretEvacuate"),
                        (allSixLabels[5], 8, "StayOneYear")
                    });
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "rc03-baiji-mine-portrait-resolution" + suffix, 320, 800);

                // Restore 16:9 legacy layout and verify exact legacy metrics.
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 256f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(19));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(19));
                Assert.That(view.Body.rectTransform.sizeDelta, Is.EqualTo(new Vector2(842f, 78f)));
                Assert.That(view.Body.fontSize, Is.EqualTo(15));
                Assert.That(view.Body.resizeTextMaxSize, Is.EqualTo(15));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
                Assert.That(nextLabel.fontSize, Is.EqualTo(14));
                Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(14));
                Assert.That(nextLabel.resizeTextForBestFit, Is.True);
                for (int i = 0; i < 3; i++)
                {
                    Assert.That(((RectTransform)topChoices[i].transform).sizeDelta,
                        Is.EqualTo(new Vector2(272f, 34f)));
                    Assert.That(topLabels[i].fontSize, Is.EqualTo(13));
                    Assert.That(topLabels[i].resizeTextMaxSize, Is.EqualTo(13));
                    Assert.That(((RectTransform)bottomChoices[i].transform).sizeDelta,
                        Is.EqualTo(new Vector2(272f, 36f)));
                    Assert.That(bottomLabels[i].fontSize, Is.EqualTo(13));
                    Assert.That(bottomLabels[i].resizeTextMaxSize, Is.EqualTo(13));
                }
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "rc03-baiji-mine-legacy-layout" + suffix, 960, 540);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertShortPortraitBaijiMineChoices(bool chinese)
        {
            var root = new GameObject("RC03 short portrait regression");
            var values = new Dictionary<string, int>();
            string savedLanguage = RpgUiLocalization.Language;
            RC03BaijiMineView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                RC03BaijiMineSession session = CreateSession(values);
                view = new RC03BaijiMineView(
                    root.transform, session, () => true, () => true, () => true, _ => { });
                view.LayoutForViewportAspect(320f / 568f);

                Canvas canvas = view.Heading.GetComponentInParent<Canvas>();
                string suffix = chinese ? "-zh" : "-en";
                var topChoices = new[]
                {
                    view.CanteenVisitButton,
                    view.PumpRoomVisitButton,
                    view.CharterTalksButton
                };
                var topLabels = new[]
                {
                    topChoices[0].GetComponentInChildren<Text>(true),
                    topChoices[1].GetComponentInChildren<Text>(true),
                    topChoices[2].GetComponentInChildren<Text>(true)
                };
                var bottomChoices = new[]
                {
                    view.AmendCharterButton,
                    view.SecretEvacuateButton,
                    view.StayOneYearButton
                };
                var bottomLabels = new[]
                {
                    bottomChoices[0].GetComponentInChildren<Text>(true),
                    bottomChoices[1].GetComponentInChildren<Text>(true),
                    bottomChoices[2].GetComponentInChildren<Text>(true)
                };

                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 1380f)));
                Assert.That(view.Body.rectTransform.sizeDelta, Is.EqualTo(new Vector2(842f, 300f)));

                var nextRect = (RectTransform)view.Pager.NextButton.transform;
                var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
                Assert.That(view.Pager.IsReading, Is.True);
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, 132f)));
                AssertNativePortraitRender(canvas,
                    new[] { view.Pager.NextButton },
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (nextLabel, 9, "NextLabel")
                    },
                    viewportHeight: 568,
                    minButtonHeightPx: 43.5f);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "rc03-baiji-mine-short-reading" + suffix, 320, 568);

                view.Pager.FinishAll();
                Assert.That(view.Pager.IsReading, Is.False);

                float previousBottom = view.Body.rectTransform.anchoredPosition.y -
                    view.Body.rectTransform.rect.height / 2f;
                for (int i = 0; i < topChoices.Length; i++)
                {
                    var rect = (RectTransform)topChoices[i].transform;
                    Assert.That(topChoices[i].gameObject.activeSelf, Is.True);
                    Assert.That(rect.rect.height / 3f, Is.GreaterThanOrEqualTo(44f));
                    float top = rect.anchoredPosition.y + rect.rect.height / 2f;
                    float bottom = rect.anchoredPosition.y - rect.rect.height / 2f;
                    Assert.That(top, Is.LessThan(previousBottom));
                    previousBottom = bottom;
                }
                Assert.That(previousBottom, Is.GreaterThan(-view.Panel.rect.height / 2f));

                AssertNativePortraitRender(canvas,
                    topChoices,
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (topLabels[0], 8, "CanteenVisit"),
                        (topLabels[1], 8, "PumpRoomVisit"),
                        (topLabels[2], 8, "CharterTalks")
                    },
                    viewportHeight: 568,
                    minButtonHeightPx: 43.5f);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "rc03-baiji-mine-short-choices" + suffix, 320, 568);

                view.CanteenVisitButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.PumpRoomVisitButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.CharterTalksButton.onClick.Invoke();
                view.Pager.FinishAll();
                Assert.That(session.Stage, Is.EqualTo(RC03Stage.ResolutionDecision));

                var allSix = new[]
                {
                    topChoices[0], topChoices[1], topChoices[2],
                    bottomChoices[0], bottomChoices[1], bottomChoices[2]
                };
                var allSixLabels = new[]
                {
                    topLabels[0], topLabels[1], topLabels[2],
                    bottomLabels[0], bottomLabels[1], bottomLabels[2]
                };
                previousBottom = view.Body.rectTransform.anchoredPosition.y -
                    view.Body.rectTransform.rect.height / 2f;
                for (int i = 0; i < allSix.Length; i++)
                {
                    var rect = (RectTransform)allSix[i].transform;
                    Assert.That(allSix[i].gameObject.activeSelf, Is.True);
                    Assert.That(rect.rect.height / 3f, Is.GreaterThanOrEqualTo(44f));
                    float top = rect.anchoredPosition.y + rect.rect.height / 2f;
                    float bottom = rect.anchoredPosition.y - rect.rect.height / 2f;
                    Assert.That(top, Is.LessThan(previousBottom));
                    previousBottom = bottom;
                }
                Assert.That(previousBottom, Is.GreaterThan(-view.Panel.rect.height / 2f));

                AssertNativePortraitRender(canvas,
                    allSix,
                    new[]
                    {
                        (view.Heading, 8, "Heading"),
                        (allSixLabels[0], 8, "VerifyDiagram"),
                        (allSixLabels[1], 8, "SecureTraining"),
                        (allSixLabels[2], 8, "AskLanRuoStay"),
                        (allSixLabels[3], 8, "AmendCharter"),
                        (allSixLabels[4], 8, "SecretEvacuate"),
                        (allSixLabels[5], 8, "StayOneYear")
                    },
                    viewportHeight: 568,
                    minButtonHeightPx: 43.5f);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "rc03-baiji-mine-short-resolution" + suffix, 320, 568);

                // Switching from short portrait to tall portrait restores the tall portrait layout.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 1020f)));
                Assert.That(nextRect.sizeDelta, Is.EqualTo(new Vector2(180f, 72f)));
                Assert.That(((RectTransform)topChoices[0].transform).sizeDelta, Is.EqualTo(new Vector2(842f, 72f)));
                Assert.That(((RectTransform)bottomChoices[0].transform).sizeDelta, Is.EqualTo(new Vector2(842f, 72f)));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(savedLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertNativePortraitRender(
            Canvas canvas,
            Button[] controls,
            (Text label, int minRenderedPx, string fieldName)[] labels,
            int viewportHeight = 800,
            float minButtonHeightPx = 23.5f)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var oldActive = RenderTexture.active;
            var oldMode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            float oldDistance = canvas.planeDistance;
            float oldScale = canvas.scaleFactor;
            bool oldScaler = scaler.enabled;
            var probeObject = new GameObject($"RC03 320x{viewportHeight} canvas raycast", typeof(Camera));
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
                        high.y - low.y >= minButtonHeightPx, Is.True, button.name + " must fit the evidence viewport.");
                    foreach (float y in new[] { low.y + 1f, high.y - 1f })
                    {
                        data.position = new Vector2((low.x + high.x) * 0.5f, y);
                        hits.Clear();
                        raycaster.Raycast(data, hits);
                        Assert.That(hits, Is.Not.Empty, button.name + " at y=" + y);
                        GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
                        Assert.That(handler, Is.SameAs(button.gameObject), button.name + " at y=" + y);
                    }
                }

                foreach (var (label, minRenderedPx, fieldName) in labels)
                {
                    var actual = label.cachedTextGenerator;
                    int renderedFontPx = label.resizeTextForBestFit
                        ? actual.fontSizeUsedForBestFit
                        : Mathf.RoundToInt(label.fontSize * canvas.scaleFactor);
                    Assert.That(renderedFontPx, Is.GreaterThanOrEqualTo(minRenderedPx),
                        fieldName + " rendered font size must reach portrait readability floor.");
                    var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
                    settings.resizeTextForBestFit = false;
                    settings.fontSize = label.resizeTextForBestFit
                        ? Mathf.RoundToInt(renderedFontPx / settings.scaleFactor)
                        : label.fontSize;
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    var unclipped = new TextGenerator();
                    Assert.That(unclipped.Populate(RpgCjkText.DrawnTextOf(label), settings), Is.True, fieldName);
                    Assert.That(actual.characterCountVisible, Is.GreaterThan(0), fieldName);
                    Assert.That(actual.characterCountVisible, Is.EqualTo(unclipped.characterCountVisible),
                        fieldName + " must render unclipped at portrait size.");
                }
            }
            finally
            {
                RenderTexture.active = oldActive;
                canvas.renderMode = oldMode;
                canvas.worldCamera = oldCamera;
                canvas.planeDistance = oldDistance;
                canvas.scaleFactor = oldScale;
                scaler.enabled = oldScaler;
                Canvas.ForceUpdateCanvases();
                if (target != null) RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(probeObject);
            }
        }
    }
}
