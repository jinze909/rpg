using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RC03BaijiMineViewHostTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedM08RosterCasesAvailable(
            Dictionary<string, int> values,
            M06RescuePlan plan = M06RescuePlan.OfficialHandover)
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
                    plan, true, M06LetterDeliveryOutcome.NotCarried, true), read, write), Is.True);

            bool shutdown = plan == M06RescuePlan.MinerShutdown;
            Assert.That(M07ExtractionFacts.TryRecord(new M07ExtractionRecord(
                shutdown ? M07ExecutedRoute.MinerShutdown : M07ExecutedRoute.OfficialHandover,
                shutdown ? M07PumpShutdownState.SafelyStoppedThreeHours : M07PumpShutdownState.KeptRunning,
                M07ExtractionFacts.RequiredCostForPlan(plan),
                boardedFirstBatchCount: 10,
                lowerLevelEvacuatedCount: shutdown ? M07ExtractionFacts.LowerLevelMinerCount : 0,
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
        }

        private static void CompleteIslandVisits(RC03BaijiMineView view)
        {
            view.CanteenVisitButton.onClick.Invoke();
            view.PumpRoomVisitButton.onClick.Invoke();
            view.CharterTalksButton.onClick.Invoke();
        }

        [Test]
        public void HostCannotOpenWithoutM08NoticePresenceOrCleanConfirmedKey()
        {
            var root = new GameObject("RC03 host prerequisites");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            bool onIsland = false;
            RC03BaijiMineHost host = null;
            try
            {
                host = new RC03BaijiMineHost(
                    root.transform, () => onIsland, () => true, () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.False);

                SeedM08RosterCasesAvailable(values);
                Assert.That(host.TryOpen(), Is.False);

                onIsland = true;
                values[RC03BaijiMineFacts.ConfirmedKey] = 2;
                Assert.That(host.TryOpen(), Is.False);

                values[RC03BaijiMineFacts.ConfirmedKey] = 0;
                Assert.That(host.TryOpen(), Is.True);
                Assert.That(host.TryOpen(), Is.False);
                Assert.That(host.ActiveView, Is.Not.Null);
                Assert.That(host.IsResolved, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void IncompleteCharterIntentBlocksFreshIslandEncounter()
        {
            var root = new GameObject("RC03 torn charter intent");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            RC03BaijiMineHost host = null;
            try
            {
                host = new RC03BaijiMineHost(root.transform,
                    () => true, () => true, () => true, () => true, read, write);
                values[RC03BaijiMineFacts.PendingSignatureKey] = 13000;
                Assert.That(host.TryOpen(), Is.False);
                Assert.That(host.ActiveView, Is.Null);
                values[RC03BaijiMineFacts.PendingSignatureKey] = 0;
                Assert.That(host.TryOpen(), Is.True);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AmendCharterUnlocksOnlyAfterDiagramAndTrainingAndPersistsOnce()
        {
            var root = new GameObject("RC03 host amend");
            string previousLanguage = RpgUiLocalization.Language;
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values, M06RescuePlan.MinerShutdown);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            RC03BaijiMineHost host = null;
            RC03BaijiMineHost duplicate = null;
            ChoiceConsequencesSetting choiceOutcomes = null;
            try
            {
                host = new RC03BaijiMineHost(
                    root.transform, () => true, () => true, () => true, () => false, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                CompleteIslandVisits(view);

                Assert.That(view.AmendCharterButton.interactable, Is.False);
                Assert.That(view.SecureTrainingButton.interactable, Is.False);
                Assert.That(view.StayOneYearButton.interactable, Is.False);

                view.VerifyDiagramButton.onClick.Invoke();
                Assert.That(view.SecureTrainingButton.interactable, Is.True);
                Assert.That(view.AmendCharterButton.interactable, Is.False);

                view.SecureTrainingButton.onClick.Invoke();
                Assert.That(view.AmendCharterButton.interactable, Is.True);

                var amendLabel = view.AmendCharterButton.GetComponentInChildren<UnityEngine.UI.Text>();
                var canvas = view.Body.GetComponentInParent<Canvas>();
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                // Choice outcomes are off by default: the button names the act only.
                choiceOutcomes = new ChoiceConsequencesSetting(false);
                Assert.That(amendLabel.text, Is.EqualTo("改会章"));
                RpgChoiceConsequences.Set(true);
                Assert.That(amendLabel.text, Does.Contain("候船").And.Not.Contain("登船"));
                Assert.That(view.Body.text, Does.Contain("舱位另核"));
                Canvas.ForceUpdateCanvases();
                Assert.That(amendLabel.preferredHeight, Is.LessThanOrEqualTo(amendLabel.rectTransform.rect.height + 1f));
                // The training week reads over pages; the last one (the
                // berth line) fits its box.
                view.Pager.FinishAll();
                Canvas.ForceUpdateCanvases();
                Assert.That(view.Pager.PageText.preferredHeight,
                    Is.LessThanOrEqualTo(view.Pager.PageText.rectTransform.rect.height + 1f));
                RpgFrameCapture.CaptureStoryCanvas(canvas, "rc03-amend-charter-berth-zh");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(amendLabel.text, Does.Contain("join queue").And.Not.Contain("boards"));
                Assert.That(view.Body.text, Does.Contain("a berth is confirmed separately"));
                Canvas.ForceUpdateCanvases();
                Assert.That(amendLabel.preferredHeight, Is.LessThanOrEqualTo(amendLabel.rectTransform.rect.height + 1f));
                // The training week reads over pages; the last one (the
                // berth line) fits its box.
                view.Pager.FinishAll();
                Canvas.ForceUpdateCanvases();
                Assert.That(view.Pager.PageText.preferredHeight,
                    Is.LessThanOrEqualTo(view.Pager.PageText.rectTransform.rect.height + 1f));
                RpgFrameCapture.CaptureStoryCanvas(canvas, "rc03-amend-charter-berth-en");

                view.AmendCharterButton.onClick.Invoke();
                Assert.That(host.IsResolved, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(RC03BaijiMineFacts.TryRead(read, out RC03BaijiMineRecord? saved), Is.True);
                Assert.That(saved.Value.Resolution, Is.EqualTo(RC03Resolution.AmendCharterWithSuccessors));
                Assert.That(saved.Value.LanRuoQueuedForNextBatch, Is.True);

                duplicate = new RC03BaijiMineHost(
                    root.transform, () => true, () => true, () => true, () => true, read, write);
                Assert.That(duplicate.TryOpen(), Is.False);
            }
            finally
            {
                choiceOutcomes?.Dispose();
                duplicate?.Dispose();
                host?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void StayOneYearRequiresExplicitLanRuoConsentInView()
        {
            var root = new GameObject("RC03 host stay");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            bool lanRuoAgrees = false;
            RC03BaijiMineHost host = null;
            try
            {
                host = new RC03BaijiMineHost(
                    root.transform, () => true, () => false, () => false, () => lanRuoAgrees, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                CompleteIslandVisits(view);

                view.AskLanRuoStayButton.onClick.Invoke();
                Assert.That(view.StayOneYearButton.interactable, Is.False);

                lanRuoAgrees = true;
                view.AskLanRuoStayButton.onClick.Invoke();
                Assert.That(view.StayOneYearButton.interactable, Is.True);

                view.StayOneYearButton.onClick.Invoke();
                Assert.That(host.IsResolved, Is.True);
                Assert.That(RC03BaijiMineFacts.TryRead(read, out RC03BaijiMineRecord? saved), Is.True);
                Assert.That(saved.Value.Resolution, Is.EqualTo(RC03Resolution.StayOneYearByConsent));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InterruptedSaveAndCommitThenThrowRecoverWithoutDuplicateWrites()
        {
            var root = new GameObject("RC03 host retry");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            int preCommitFails = 0;
            int confirmCommits = 0;
            Action<string, int> unstable = (k, v) =>
            {
                if (k == RC03BaijiMineFacts.ResolutionKey && preCommitFails++ == 0)
                    throw new InvalidOperationException("Interrupted before confirm");
                values[k] = v;
                if (k == RC03BaijiMineFacts.ConfirmedKey && v == 1 && ++confirmCommits == 1)
                    throw new InvalidOperationException("Lost ack after confirm");
            };
            RC03BaijiMineHost host = null;
            try
            {
                host = new RC03BaijiMineHost(
                    root.transform, () => true, () => false, () => false, () => false, read, unstable);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                CompleteIslandVisits(view);

                Assert.Throws<InvalidOperationException>(() =>
                    view.SecretEvacuateButton.onClick.Invoke());
                Assert.That(host.IsResolved, Is.False);
                Assert.That(host.ActiveView, Is.Not.Null);

                Assert.Throws<InvalidOperationException>(() =>
                    view.SecretEvacuateButton.onClick.Invoke());
                Assert.That(host.IsResolved, Is.True);
                Assert.That(confirmCommits, Is.EqualTo(1));

                view.SecretEvacuateButton.onClick.Invoke();
                Assert.That(confirmCommits, Is.EqualTo(1));
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LiveIslandProofMustSurviveFactCallbacks_Departure()
        {
            LiveIslandProofMustSurviveFactCallbacks("departure");
        }

        [Test]
        public void LiveIslandProofMustSurviveFactCallbacks_Arrival()
        {
            LiveIslandProofMustSurviveFactCallbacks("arrival");
        }

        [Test]
        public void LiveIslandProofMustSurviveFactCallbacks_Diagram()
        {
            LiveIslandProofMustSurviveFactCallbacks("diagram");
        }

        [Test]
        public void LiveIslandProofMustSurviveFactCallbacks_Training()
        {
            LiveIslandProofMustSurviveFactCallbacks("training");
        }

        [Test]
        public void LiveIslandProofMustSurviveFactCallbacks_Consent()
        {
            LiveIslandProofMustSurviveFactCallbacks("consent");
        }

        private void LiveIslandProofMustSurviveFactCallbacks(string loss)
        {
            var root = new GameObject("RC03 live settlement proof");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            var originalRead = Reader(values);
            bool onIsland = true;
            bool diagram = true;
            bool training = true;
            bool consent = true;
            bool armed = false;
            bool lost = false;
            int writes = 0;
            Func<string, int> read = key =>
            {
                int value = originalRead(key);
                if (armed && !lost && key == RC03BaijiMineFacts.ConfirmedKey)
                {
                    if (loss == "departure")
                    {
                        onIsland = false;
                        lost = true;
                    }
                    else if (loss == "arrival")
                    {
                        values[M05LandingFacts.ArrivalSequenceKey] =
                            originalRead(M05LandingFacts.ArrivalSequenceKey) + 1;
                        lost = true;
                    }
                }
                return value;
            };
            Action<string, int> write = (key, value) =>
            {
                writes++;
                values[key] = value;
                if (armed && !lost && key == RC03BaijiMineFacts.PendingSignatureKey)
                {
                    if (loss == "diagram") { diagram = false; lost = true; }
                    if (loss == "training") { training = false; lost = true; }
                    if (loss == "consent") { consent = false; lost = true; }
                }
            };
            RC03BaijiMineHost host = null;
            try
            {
                host = new RC03BaijiMineHost(root.transform,
                    () => onIsland, () => diagram, () => training, () => consent, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                CompleteIslandVisits(view);
                var choice = view.SecretEvacuateButton;
                if (loss == "diagram" || loss == "training")
                {
                    view.VerifyDiagramButton.onClick.Invoke();
                    view.SecureTrainingButton.onClick.Invoke();
                    choice = view.AmendCharterButton;
                }
                else if (loss == "consent")
                {
                    view.AskLanRuoStayButton.onClick.Invoke();
                    choice = view.StayOneYearButton;
                }

                Assert.That(choice.interactable, Is.True);
                armed = true;
                choice.onClick.Invoke();
                Assert.That(lost, Is.True);
                Assert.That(originalRead(RC03BaijiMineFacts.ConfirmedKey), Is.Zero);
                Assert.That(host.ActiveView, Is.SameAs(view));
                bool interruptedRead = loss == "departure" || loss == "arrival";
                Assert.That(writes, Is.EqualTo(interruptedRead ? 0 : 1));

                if (loss == "arrival")
                {
                    choice.onClick.Invoke();
                    Assert.That(writes, Is.Zero);
                    Assert.That(host.IsResolved, Is.False);
                    return;
                }

                if (!interruptedRead)
                {
                    int signature = originalRead(RC03BaijiMineFacts.PendingSignatureKey);
                    Assert.That(signature, Is.Not.Zero);
                    view.SecretEvacuateButton.onClick.Invoke();
                    Assert.That(originalRead(RC03BaijiMineFacts.PendingSignatureKey), Is.EqualTo(signature));
                    Assert.That(originalRead(RC03BaijiMineFacts.ConfirmedKey), Is.Zero);
                    Assert.That(writes, Is.EqualTo(1));
                }

                onIsland = diagram = training = consent = true;
                choice.onClick.Invoke();
                Assert.That(host.IsResolved, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(RC03BaijiMineFacts.TryRead(originalRead, out RC03BaijiMineRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.Resolution, Is.EqualTo(
                    loss == "consent" ? RC03Resolution.StayOneYearByConsent :
                    interruptedRead ? RC03Resolution.SecretlyEvacuateLanRuo :
                    RC03Resolution.AmendCharterWithSuccessors));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LocaleAspectPresenceWithdrawalAndDisposalGuardsWorkCleanly()
        {
            var root = new GameObject("RC03 host guards");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string prevLang = RpgUiLocalization.Language;
            bool onIsland = true;
            RC03BaijiMineHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                host = new RC03BaijiMineHost(
                    root.transform, () => onIsland, () => false, () => false, () => false, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                Assert.That(view.Heading.text, Does.Contain("BAIJI ISLAND"));
                Assert.That(view.Panel.anchorMin.y, Is.EqualTo(0f));
                foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 32f / 9f })
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));

                CompleteIslandVisits(view);
                var evacBtn = view.SecretEvacuateButton;

                onIsland = false;
                evacBtn.onClick.Invoke();
                Assert.That(host.IsResolved, Is.False);

                onIsland = true;
                host.Dispose();
                evacBtn.onClick.Invoke();
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(host.IsResolved, Is.False);
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(prevLang);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FinishedBaijiMineChoiceControlsStayVisibleAcrossLanguageAndAspectChanges()
        {
            var root = new GameObject("RC03 choice persistence");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string prevLang = RpgUiLocalization.Language;
            RC03BaijiMineHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                host = new RC03BaijiMineHost(
                    root.transform, () => true, () => true, () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                Assert.That(view.Pager, Is.Not.Null);

                // Stage 1: IslandInvestigation (3 visit buttons).
                view.Pager.FinishAll();
                AssertControlVisible(view.CanteenVisitButton);
                AssertControlVisible(view.PumpRoomVisitButton);
                AssertControlVisible(view.CharterTalksButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.CanteenVisitButton);
                AssertControlVisible(view.PumpRoomVisitButton);
                AssertControlVisible(view.CharterTalksButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.CanteenVisitButton);

                // Completing the 3 visits resets paging per visit and advances to ResolutionDecision.
                view.CanteenVisitButton.onClick.Invoke();
                Assert.That(view.Pager.PageIndex, Is.Zero);
                view.Pager.FinishAll();
                view.PumpRoomVisitButton.onClick.Invoke();
                Assert.That(view.Pager.PageIndex, Is.Zero);
                view.Pager.FinishAll();
                view.CharterTalksButton.onClick.Invoke();
                Assert.That(view.Session.Stage, Is.EqualTo(RC03Stage.ResolutionDecision));
                Assert.That(view.Pager.PageIndex, Is.Zero);

                // Stage 2: ResolutionDecision choices persist across locale & aspect changes.
                view.Pager.FinishAll();
                AssertControlVisible(view.VerifyDiagramButton);
                AssertControlVisible(view.AskLanRuoStayButton);
                AssertControlVisible(view.SecretEvacuateButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.VerifyDiagramButton);
                AssertControlVisible(view.AskLanRuoStayButton);
                AssertControlVisible(view.SecretEvacuateButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.VerifyDiagramButton);
                AssertControlVisible(view.AskLanRuoStayButton);
                AssertControlVisible(view.SecretEvacuateButton);
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(prevLang);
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
