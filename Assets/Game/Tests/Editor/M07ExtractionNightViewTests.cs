using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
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

            EchoWellSmokeHost.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture);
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
                Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.Completed));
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
                Assert.That(M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? saved), Is.True);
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
                Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.Completed));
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
                Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.Completed));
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
    }
}
