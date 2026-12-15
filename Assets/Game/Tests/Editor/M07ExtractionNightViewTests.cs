using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M07ExtractionNightViewTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedVerifiedM06(
            Dictionary<string, int> values,
            M06RescuePlan plan,
            M05LetterDecision? letterDecision = M05LetterDecision.TakePacket)
        {
            Action<string, int> write = (key, value) => values[key] = value;
            Func<string, int> read = Reader(values);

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

            var letterOutcome = M06LetterDeliveryOutcome.NotCarried;
            if (letterDecision.HasValue)
            {
                Assert.That(M05LettersFacts.TryRecord(letterDecision.Value, read, write), Is.True);
                if (letterDecision.Value == M05LetterDecision.TakePacket)
                {
                    letterOutcome = M06LetterDeliveryOutcome.DeliveredWithPending;
            foreach (M06FamilyLetterRecipient recipient in new[]
            {
                M06FamilyLetterRecipient.TaoJi,
                M06FamilyLetterRecipient.LedgerMiner,
                M06FamilyLetterRecipient.PendingMiner
            })
                Assert.That(M06FamilyLetterDeliveryFacts.TryRecord(
                    recipient, read, write), Is.True);
                }
            }

            Assert.That(M06RescuePlanFacts.TryRecord(
                new M06ReunionRecord(plan, true, letterOutcome, true), read, write), Is.True);
        }

        private static void AssertStageArt(M07ExtractionNightView view, string primary, string detail)
        {
            AssertIcon("M07 route art", primary);
            AssertIcon("M07 route detail art", detail);

            void AssertIcon(string name, string expectedSpriteName)
            {
                Image image = view.Panel.Find(name).GetComponent<Image>();
                Assert.That(image.raycastTarget, Is.False, name);
                Assert.That(image.isActiveAndEnabled, Is.EqualTo(expectedSpriteName != null), name);
                RectTransform rect = image.rectTransform;
                float left = rect.anchoredPosition.x - rect.rect.width / 2f;
                float right = rect.anchoredPosition.x + rect.rect.width / 2f;
                float top = rect.anchoredPosition.y + rect.rect.height / 2f;
                float textRight = view.Body.rectTransform.anchoredPosition.x +
                    view.Body.rectTransform.rect.width / 2f;
                Assert.That(left, Is.GreaterThan(textRight), name);
                Assert.That(right, Is.LessThan(view.Panel.rect.width / 2f), name);
                Assert.That(top, Is.LessThan(view.Panel.rect.height / 2f), name);
                if (expectedSpriteName == null)
                {
                    Assert.That(image.sprite, Is.Null, name);
                    return;
                }
                Assert.That(image.sprite, Is.Not.Null, name);
                Assert.That(image.sprite.name, Is.EqualTo(expectedSpriteName), name);
                Assert.That(UnityEditor.AssetDatabase.GetAssetPath(image.sprite),
                    Does.StartWith("Assets/Game/Art/RedSalt/"), name);
            }
        }

        private static void AssertAndCaptureFooter(M07ExtractionNightView view, string capture)
        {
            var pager = view.Pager;
            Assert.That(pager.ReserveNextControlFooter, Is.True);
            pager.RevealPage();
            Assert.That(pager.HasMorePages, Is.True);
            Assert.That(pager.NextButton.gameObject.activeInHierarchy, Is.True);
            Canvas.ForceUpdateCanvases();

            var page = new Vector3[4];
            var next = new Vector3[4];
            var choice = new Vector3[4];
            var panel = new Vector3[4];
            Assert.That(pager.PageText.rectTransform.rect.height, Is.EqualTo(88f).Within(0.5f));
            pager.PageText.rectTransform.GetWorldCorners(page);
            ((RectTransform)pager.NextButton.transform).GetWorldCorners(next);
            view.Panel.GetWorldCorners(panel);
            Assert.That(page[0].y, Is.GreaterThan(next[1].y),
                "The page control must clear the reading area.");
            foreach (var button in new[] { view.ArrestRusButton, view.RusFledButton,
                view.RusLostContractButton, view.RusShelteredButton })
            {
                ((RectTransform)button.transform).GetWorldCorners(choice);
                Assert.That(next[0].y, Is.GreaterThan(choice[1].y),
                    "The page control must clear every choice.");
                Assert.That(choice[0].y, Is.GreaterThan(panel[0].y),
                    "Every choice must stay inside the panel.");
            }

            RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture);
        }

        private static void AssertBilingualFooter(M07ExtractionNightView view, string capture)
        {
            string language = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                AssertAndCaptureFooter(view, capture + "-en");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                AssertAndCaptureFooter(view, capture + "-zh");
            }
            finally { RpgUiLocalization.SetLanguage(language); }
        }

        [Test]
        public void MinerShutdownFlowShowsOldZhangFarewellReturnLettersAndPersistsRollCall()
        {
            var root = new GameObject("M07 view miner shutdown");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.MinerShutdown, M05LetterDecision.TakePacket);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string previousLanguage = RpgUiLocalization.Language;
            M07ExtractionNightView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                int saves = 0;
                view = new M07ExtractionNightView(root.transform, session, (liang, yida) =>
                {
                    saves++;
                    Assert.That(session.TryCompleteDockRollCall(liang, yida, true, read, write), Is.True);
                });

                AssertStageArt(view, "m07_backup_hand_pump_idle", "m07_oulin_hidden_lock_closed");
                AssertBilingualFooter(view, "m07-route-footer");

                view.ExecutePlanButton.onClick.Invoke();
                Assert.That(view.Body.text, Does.Contain("对不住了，老张"));
                AssertStageArt(view, "m07_sluice_released_open", "m07_backup_hand_pump_working");
                view.AdvanceButton.onClick.Invoke();
                AssertStageArt(view, null, null);
                AssertBilingualFooter(view, "m07-ledger-footer");

                view.RusFledButton.onClick.Invoke();
                Assert.That(view.Body.text, Does.Contain("写了一整页"));
                view.AdvanceButton.onClick.Invoke();

                Assert.That(view.Body.text, Does.Contain("伊蕾监察副本"));
                Assert.That(view.Body.text, Does.Contain("七十二"));
                AssertStageArt(view, "m07_boarding_gangway_lowered", "m07_berth_tag_available");
                view.LiangStayButton.onClick.Invoke();
                view.LiangStayButton.onClick.Invoke();

                Assert.That(saves, Is.EqualTo(1));
                AssertStageArt(view, "m07_boarding_gangway_raised", "m07_berth_tag_boarded");
                Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
                Assert.That(M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.LowerLevelEvacuatedCount, Is.EqualTo(500));
                Assert.That(saved.Value.BoardedFirstBatchCount, Is.EqualTo(300));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void BlockedRouteFallbackShowsNoPumpStopAndNoFabricatedReturnLetters()
        {
            var root = new GameObject("M07 view fallback");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.ForceBreakout, letterDecision: null);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string previousLanguage = RpgUiLocalization.Language;
            M07ExtractionNightView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                view = new M07ExtractionNightView(root.transform, session, (liang, yida) =>
                {
                    Assert.That(session.TryCompleteDockRollCall(liang, yida, true, read, write), Is.True);
                });

                AssertStageArt(view, "m07_inspection_barrier_closed", "m07_oulin_hidden_lock_closed");
                Assert.That(view.Body.text, Does.Contain("首批按 300 人筹备"));
                Assert.That(view.Body.text, Does.Contain("首批缩为 180 人"));
                Assert.That(view.Body.preferredHeight, Is.LessThanOrEqualTo(view.Body.rectTransform.rect.height));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(view.Body.text, Does.Contain("prepare for 300 in the first group"));
                Assert.That(view.Body.text, Does.Contain("continue with 180 in the first group"));
                Assert.That(view.Body.preferredHeight, Is.LessThanOrEqualTo(view.Body.rectTransform.rect.height));
                Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.RouteExecution));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                view.PivotFallbackButton.onClick.Invoke();
                AssertStageArt(view, "m07_sluice_released_open", "m07_oulin_hidden_lock_open");
                Assert.That(view.Body.text, Does.Not.Contain("对不住了，老张"));
                Assert.That(view.Body.text, Does.Contain("主泵由留守工匠维持运转"));
                view.AdvanceButton.onClick.Invoke();

                view.ArrestRusButton.onClick.Invoke();
                Assert.That(view.Body.text, Does.Contain("没有替谁带信"));
                Assert.That(view.Body.text, Does.Not.Contain("一整页"));
                view.AdvanceButton.onClick.Invoke();

                view.LiangForceButton.onClick.Invoke();
                Assert.That(view.IsLiangForceConfrontationVisible, Is.True);
                Assert.That(M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? beforeCommit), Is.True);
                Assert.That(beforeCommit.HasValue, Is.False,
                    "The first click opens the confrontation; it must not commit the forced boarding.");
                view.LiangForcePersistButton.onClick.Invoke();
                Assert.That(view.IsLiangForceResultVisible, Is.True);
                view.AdvanceButton.onClick.Invoke();

                Assert.That(M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.ExecutedRoute, Is.EqualTo(M07ExecutedRoute.FallbackOfficialHandover));
                Assert.That(saved.Value.StrainsShenRelation, Is.True);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InputLockPreventsRouteWitnessAndRollCallUntilUnlocked()
        {
            var root = new GameObject("M07 extraction input lock");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.MinerShutdown);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            M07ExtractionNightView view = null;
            try
            {
                Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                int saves = 0;
                view = new M07ExtractionNightView(root.transform, session, (liang, yida) =>
                {
                    saves++;
                    Assert.That(session.TryCompleteDockRollCall(liang, yida, true, read, write), Is.True);
                });
                var group = view.Panel.gameObject.AddComponent<CanvasGroup>();
                group.interactable = false;
                Assert.That(view.ExecutePlanButton.IsInteractable(), Is.False);
                view.ExecutePlanButton.onClick.Invoke();
                view.PivotFallbackButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.RouteExecution));
                group.interactable = true;
                view.ExecutePlanButton.onClick.Invoke();

                group.interactable = false;
                view.AdvanceButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.OulinLockAndYidaGate));
                group.interactable = true;
                view.AdvanceButton.onClick.Invoke();
                group.interactable = false;
                view.RusFledButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.RusLedgerConfrontation));
                group.interactable = true;
                view.RusFledButton.onClick.Invoke();
                group.interactable = false;
                view.AdvanceButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.ReturnLettersCheck));
                group.interactable = true;
                view.AdvanceButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.DockRollCall));

                group.interactable = false;
                view.LiangStayButton.onClick.Invoke();
                Assert.That(saves, Is.Zero);
                group.interactable = true;
                view.Panel.gameObject.SetActive(false);
                view.LiangStayButton.onClick.Invoke();
                Assert.That(saves, Is.Zero);
                view.Panel.gameObject.SetActive(true);
                view.LiangStayButton.onClick.Invoke();
                view.LiangStayButton.onClick.Invoke();
                Assert.That(saves, Is.EqualTo(1));
                Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
                Assert.That(M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? saved), Is.True);
                Assert.That(saved.Value.LowerLevelEvacuatedCount, Is.EqualTo(500));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InterruptedRollCallSaveRetainsLiangButtonsForCleanRetry()
        {
            var root = new GameObject("M07 view retry");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.OfficialHandover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M07ExtractionNightView view = null;
            try
            {
                Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                int attempts = 0;
                view = new M07ExtractionNightView(root.transform, session, (liang, yida) =>
                {
                    attempts++;
                    if (attempts == 1)
                        throw new InvalidOperationException("Interrupted roll call save");
                    Assert.That(session.TryCompleteDockRollCall(liang, yida, true, read, write), Is.True);
                });

                view.ExecutePlanButton.onClick.Invoke();
                view.AdvanceButton.onClick.Invoke();
                view.ArrestRusButton.onClick.Invoke();
                view.AdvanceButton.onClick.Invoke();

                Assert.Throws<InvalidOperationException>(() => view.LiangPersuadeButton.onClick.Invoke());
                Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.DockRollCall));
                Assert.That(view.LiangPersuadeButton.interactable, Is.True);

                view.LiangPersuadeButton.onClick.Invoke();
                Assert.That(attempts, Is.EqualTo(2));
                Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LocaleSwitchAspectScalingAndDisposalGuardsWorkCleanly()
        {
            var root = new GameObject("M07 view locale");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.CargoCover);
            Func<string, int> read = Reader(values);
            string previousLanguage = RpgUiLocalization.Language;
            M07ExtractionNightView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                view = new M07ExtractionNightView(root.transform, session, (_, __) => { });
                Assert.That(view.Heading.text, Does.Contain("RED SALT EXTRACTION NIGHT"));
                Assert.That(view.Panel.anchorMin.y, Is.EqualTo(0f));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Heading.text, Does.Contain("赤盐营救之夜"));
                foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 32f / 9f })
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));

                var btn = view.ExecutePlanButton;
                view.Dispose();
                btn.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.RouteExecution));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void NarrowExtractionNightStacksFourChoicesAndAdvanceCleanlyInBothLanguages()
        {
            var root = new GameObject("M07 portrait extraction regression");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(language);
                    string suffix = language == RpgUiLocalization.Chinese ? "-zh" : "-en";
                    var values = new Dictionary<string, int>();
                    SeedVerifiedM06(values, M06RescuePlan.MinerShutdown);
                    Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(
                        Reader(values), out var session), Is.True);
                    int rollCalls = 0;
                    using (var view = new M07ExtractionNightView(
                        root.transform, session, (_, __) => rollCalls++))
                    {
                        Canvas canvas = view.Panel.GetComponentInParent<Canvas>();
                        view.LayoutForViewportAspect(320f / 800f);
                        Canvas.ForceUpdateCanvases();

                        // Advance to OulinLockAndYidaGate and verify the portrait Advance button.
                        view.Pager.FinishAll();
                        view.ExecutePlanButton.onClick.Invoke();
                        Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.OulinLockAndYidaGate));
                        view.Pager.FinishAll();
                        var advanceRect = (RectTransform)view.AdvanceButton.transform;
                        Assert.That(view.AdvanceButton.IsInteractable(), Is.True);
                        Assert.That(advanceRect.rect.height / 3f, Is.EqualTo(24f).Within(0.1f));
                        Assert.That(view.AdvanceButton.GetComponentInChildren<Text>().fontSize, Is.EqualTo(28));
                        AssertPortraitOverlayEdges(canvas, new[] { view.AdvanceButton },
                            new[] { view.Pager.NextButton });

                        // Advance to RusLedgerConfrontation (4 simultaneous choices).
                        view.AdvanceButton.onClick.Invoke();
                        Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.RusLedgerConfrontation));
                        var choices = new[]
                        {
                            view.ArrestRusButton,
                            view.RusFledButton,
                            view.RusLostContractButton,
                            view.RusShelteredButton
                        };

                        view.Pager.RevealPage();
                        Assert.That(view.Pager.HasMorePages, Is.True);
                        string fullText = view.Pager.FullText;
                        Assert.That(view.Heading.fontSize, Is.EqualTo(32));
                        Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(29));
                        var printed = view.Pager.PageText.rectTransform;
                        var next = (RectTransform)view.Pager.NextButton.transform;
                        var nextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(next.sizeDelta, Is.EqualTo(new Vector2(144f, 76f)));
                        Assert.That(next.pivot, Is.EqualTo(new Vector2(0.75f, 0.78f)));
                        Assert.That(nextLabel.fontSize, Is.EqualTo(30));
                        Assert.That(nextLabel.resizeTextMaxSize, Is.EqualTo(30));
                        Assert.That(nextLabel.resizeTextForBestFit, Is.False);
                        Assert.That(nextLabel.preferredWidth,
                            Is.LessThanOrEqualTo(nextLabel.rectTransform.rect.width));
                        Assert.That(next.anchoredPosition.y + next.rect.yMax,
                            Is.LessThan(printed.anchoredPosition.y + printed.rect.yMin));
                        Assert.That(next.anchoredPosition.x + next.rect.xMax,
                            Is.LessThanOrEqualTo(view.Panel.rect.width / 2f));
                        foreach (Button button in choices)
                        {
                            var group = button.GetComponent<CanvasGroup>();
                            Assert.That(group.alpha, Is.EqualTo(0f));
                            Assert.That(group.blocksRaycasts, Is.False);
                        }
                        AssertPortraitOverlayEdges(canvas, new[] { view.Pager.NextButton }, choices);
                        RpgFrameCapture.CaptureOverlayCanvasAt(
                            canvas, "m07-rus-portrait-reading" + suffix, 320, 800);

                        view.Pager.FinishAll();
                        Canvas.ForceUpdateCanvases();
                        float edge = next.anchoredPosition.y + next.rect.yMin;
                        float panelBottom = -view.Panel.rect.height / 2f;
                        foreach (Button button in choices)
                        {
                            var rect = (RectTransform)button.transform;
                            Assert.That(button.IsInteractable(), Is.True);
                            Assert.That(rect.rect.height / 3f, Is.EqualTo(24f).Within(0.1f));
                            Assert.That(button.GetComponentInChildren<Text>().fontSize, Is.EqualTo(28));
                            Assert.That(rect.anchoredPosition.y + rect.rect.yMax, Is.LessThan(edge));
                            edge = rect.anchoredPosition.y + rect.rect.yMin;
                            Assert.That(edge, Is.GreaterThan(panelBottom));
                        }
                        Assert.That(choices[0].FindSelectableOnDown(), Is.SameAs(choices[1]));
                        Assert.That(choices[1].FindSelectableOnDown(), Is.SameAs(choices[2]));
                        Assert.That(choices[2].FindSelectableOnDown(), Is.SameAs(choices[3]));
                        AssertPortraitOverlayEdges(canvas, choices, new[] { view.Pager.NextButton });
                        RpgFrameCapture.CaptureOverlayCanvasAt(
                            canvas, "m07-rus-portrait-choices" + suffix, 320, 800);

                        // Switching back to 16:9 restores legacy layout and preserves full text.
                        view.LayoutForViewportAspect(16f / 9f);
                        view.Pager.FinishAll();
                        Assert.That(view.Pager.FullText, Is.EqualTo(fullText));
                        Assert.That(view.Heading.fontSize, Is.EqualTo(19));
                        Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(15));
                        var landscapeNext = (RectTransform)view.Pager.NextButton.transform;
                        var landscapeNextLabel = view.Pager.NextButton.GetComponentInChildren<Text>(true);
                        Assert.That(landscapeNext.sizeDelta, Is.EqualTo(new Vector2(64f, 26f)));
                        Assert.That(landscapeNext.pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)));
                        Assert.That(landscapeNextLabel.fontSize, Is.EqualTo(14));
                        Assert.That(landscapeNextLabel.resizeTextForBestFit, Is.True);
                        Assert.That(((RectTransform)choices[0].transform).sizeDelta,
                            Is.EqualTo(new Vector2(414f, 36f)));
                        Assert.That(((RectTransform)view.AdvanceButton.transform).sizeDelta,
                            Is.EqualTo(new Vector2(222f, 36f)));
                        RpgFrameCapture.CaptureOverlayCanvasAt(
                            canvas, "m07-rus-legacy-layout" + suffix, 320, 800);

                        // Confirming a portrait choice advances cleanly without committing roll call.
                        view.LayoutForViewportAspect(320f / 800f);
                        view.Pager.FinishAll();
                        view.ArrestRusButton.onClick.Invoke();
                        Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.ReturnLettersCheck));
                        Assert.That(rollCalls, Is.Zero);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void MissingPortraitLayoutChildRetiresViewOnResize()
        {
            foreach (string child in new[] { "border", "backing", "next", "next-label" })
            {
                var root = new GameObject("M07 missing portrait child");
                var values = new Dictionary<string, int>();
                SeedVerifiedM06(values, M06RescuePlan.MinerShutdown);
                Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(
                    Reader(values), out var session), Is.True);
                try
                {
                    using (var view = new M07ExtractionNightView(root.transform, session, (_, __) => { }))
                    {
                        view.LayoutForViewportAspect(16f / 9f);
                        GameObject missing = child == "border" ? view.Panel.Find("M07 extraction border").gameObject :
                            child == "backing" ? view.Panel.Find("M07 extraction backing").gameObject :
                            child == "next" ? view.Pager.NextButton.gameObject :
                            view.Pager.NextButton.GetComponentInChildren<Text>(true).gameObject;
                        UnityEngine.Object.DestroyImmediate(missing);
                        Assert.DoesNotThrow(() => view.LayoutForViewportAspect(320f / 800f), child);
                        Assert.That(view.IsDisposed, Is.True, child);
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        private static void AssertPortraitOverlayEdges(Canvas canvas, Button[] hits, Button[] hidden)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var priorMode = canvas.renderMode;
            var priorCamera = canvas.worldCamera;
            float priorDistance = canvas.planeDistance;
            float priorScale = canvas.scaleFactor;
            bool priorScaler = scaler.enabled;
            var priorTarget = RenderTexture.active;
            var probe = new GameObject("M07 viewport edge raycast", typeof(Camera));
            var camera = probe.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(320, 800, 24);
                camera.enabled = false;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                camera.cullingMask = 1 << canvas.gameObject.layer;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(
                    320f / scaler.referenceResolution.x,
                    800f / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                camera.Render();

                var results = new List<RaycastResult>();
                var data = new PointerEventData(EventSystem.current)
                {
                    button = PointerEventData.InputButton.Left
                };
                GameObject Receiver(Vector2 at)
                {
                    data.position = at;
                    results.Clear();
                    raycaster.Raycast(data, results);
                    return results.Count == 0 ? null :
                        ExecuteEvents.GetEventHandler<IPointerClickHandler>(results[0].gameObject);
                }
                var points = new Vector3[4];
                foreach (Button button in hits)
                {
                    ((RectTransform)button.transform).GetWorldCorners(points);
                    Vector2 lt = RectTransformUtility.WorldToScreenPoint(camera, points[1]);
                    Vector2 rb = RectTransformUtility.WorldToScreenPoint(camera, points[3]);
                    Assert.That(lt.x >= 0f && rb.x <= 320f && rb.y >= 0f && lt.y <= 800f,
                        Is.True, button.name);
                    float mid = (lt.x + rb.x) / 2f;
                    Assert.That(Receiver(new Vector2(mid, lt.y - 1f)), Is.SameAs(button.gameObject));
                    Assert.That(Receiver(new Vector2(mid, rb.y + 1f)), Is.SameAs(button.gameObject));
                }
                foreach (Button button in hidden)
                    Assert.That(
                        Receiver(RectTransformUtility.WorldToScreenPoint(camera, button.transform.position)),
                        Is.Not.SameAs(button.gameObject));
            }
            finally
            {
                RenderTexture.active = priorTarget;
                canvas.renderMode = priorMode;
                canvas.worldCamera = priorCamera;
                canvas.planeDistance = priorDistance;
                scaler.enabled = priorScaler;
                canvas.scaleFactor = priorScale;
                camera.targetTexture = null;
                if (target != null) RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(probe);
                Canvas.ForceUpdateCanvases();
            }
        }

        [Test]
        public void ChoiceConsequencesToggleControlsRusAndLiangParentheticals()
        {
            var root = new GameObject("M07 choice consequences toggle");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.MinerShutdown, M05LetterDecision.TakePacket);
            Func<string, int> read = Reader(values);
            string previousLanguage = RpgUiLocalization.Language;
            M07ExtractionNightView view = null;
            using (new ChoiceConsequencesSetting(false))
            {
                try
                {
                    Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                    view = new M07ExtractionNightView(root.transform, session, (_, __) => { });

                    view.Pager.FinishAll();
                    view.ExecutePlanButton.onClick.Invoke();
                    view.Pager.FinishAll();
                    view.AdvanceButton.onClick.Invoke();
                    view.Pager.FinishAll();
                    Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.RusLedgerConfrontation));

                    Text rusFled = view.RusFledButton.GetComponentInChildren<Text>(true);
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(rusFled.text, Is.EqualTo("放走鲁斯，先护船"));
                    RpgChoiceConsequences.Set(true);
                    Assert.That(rusFled.text, Is.EqualTo("放走鲁斯，先护船（账本烧掉一半）"));
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.That(rusFled.text, Is.EqualTo("Let Rus go; guard the boats (ledger burns)"));
                    RpgChoiceConsequences.Set(false);
                    Assert.That(rusFled.text, Is.EqualTo("Let Rus go; guard the boats"));

                    view.Pager.FinishAll();
                    view.RusFledButton.onClick.Invoke();
                    view.Pager.FinishAll();
                    view.AdvanceButton.onClick.Invoke();
                    view.Pager.FinishAll();
                    Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.DockRollCall));

                    Text liangForce = view.LiangForceButton.GetComponentInChildren<Text>(true);
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(liangForce.text, Is.EqualTo("强行带他上船"));
                    RpgChoiceConsequences.Set(true);
                    Assert.That(liangForce.text, Is.EqualTo("强行带他上船（沈砾会拦）"));
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.That(liangForce.text, Is.EqualTo("Force him aboard (Shen Li objects)"));
                    RpgChoiceConsequences.Set(false);
                    Assert.That(liangForce.text, Is.EqualTo("Force him aboard"));
                }
                finally
                {
                    view?.Dispose();
                    RpgUiLocalization.SetLanguage(previousLanguage);
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void FinishedExtractionNightControlsStayVisibleAcrossLanguageAndAspectChanges()
        {
            var root = new GameObject("M07 extraction choice persistence");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.MinerShutdown, M05LetterDecision.TakePacket);
            Func<string, int> read = Reader(values);
            string previousLanguage = RpgUiLocalization.Language;
            M07ExtractionNightView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                view = new M07ExtractionNightView(root.transform, session, (_, __) => { });
                Assert.That(view.Pager, Is.Not.Null);

                // Stage 1: RouteExecution.
                view.Pager.FinishAll();
                AssertControlVisible(view.ExecutePlanButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.ExecutePlanButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.ExecutePlanButton);

                // Advance to OulinLockAndYidaGate -> resets paging.
                view.ExecutePlanButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.OulinLockAndYidaGate));
                Assert.That(view.Pager.PageIndex, Is.Zero);
                view.Pager.FinishAll();
                AssertControlVisible(view.AdvanceButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.AdvanceButton);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FinishedNightControlsViaContinuePersistAcrossPortraitSwitch()
        {
            var root = new GameObject("M07 extraction continue portrait persistence");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.MinerShutdown, M05LetterDecision.TakePacket);
            Func<string, int> read = Reader(values);
            string previousLanguage = RpgUiLocalization.Language;
            float previousTyping = RpgDialoguePager.CharactersPerSecond;
            M07ExtractionNightView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                RpgDialoguePager.CharactersPerSecond = 40f;
                Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                view = new M07ExtractionNightView(root.transform, session, (_, __) => { });
                Assert.That(view.Pager, Is.Not.Null);

                view.LayoutForViewportAspect(16f / 9f);
                int guard = 0;
                while (view.Pager.IsReading && guard++ < 64)
                    view.Pager.Continue();
                Assert.That(view.Pager.IsReading, Is.False);
                view.Pager.RevealPage();
                AssertControlVisible(view.ExecutePlanButton);

                // Switching from landscape to narrow portrait reflows into more pages;
                // the unlocked execute control must stay visible and interactive.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.ExecutePlanButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.ExecutePlanButton);

                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.ExecutePlanButton);
            }
            finally
            {
                view?.Dispose();
                RpgDialoguePager.CharactersPerSecond = previousTyping;
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertControlVisible(Button button)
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
