using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M06PumpRoomReunionViewTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedVerifiedM05Arrival(
            Dictionary<string, int> values,
            int readyBerths = 10,
            bool tenderArrived = true,
            bool receiverMet = true,
            M05LetterDecision? letterDecision = null)
        {
            Action<string, int> write = (key, value) => values[key] = value;
            Func<string, int> read = Reader(values);
            var manifest = new M04DepartureManifest(M03VoyageChoice.QiQueMerchant,
                "Verified civilian hull", "A Yuan", 4, "Shallow tender",
                true, 16, 8, "Named receiver", false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);

            var fog = new FogListeningSession(
                new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                maxListenFocus: 1, maxHullIntegrity: 2);
            fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(fog.IsComplete && fog.Succeeded, Is.True);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);

            Assert.That(M05LandingFacts.TryRecord(
                new M05LandingReport(3, readyBerths, tenderArrived, receiverMet), read, write), Is.True);
            if (letterDecision.HasValue)
                Assert.That(M05LettersFacts.TryRecord(letterDecision.Value, read, write), Is.True);
        }

        [Test]
        public void FullReunionWithCarriedLettersReachesLetterStageAndRecordsChosenPlanOnce()
        {
            var root = new GameObject("M06 reunion view carried letters");
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values, letterDecision: M05LetterDecision.TakePacket);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            string previousLanguage = RpgUiLocalization.Language;
            M06PumpRoomReunionView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(
                    read, write, out var session), Is.True);
                int saves = 0;
                view = new M06PumpRoomReunionView(root.transform, session, plan =>
                {
                    saves++;
                    Assert.That(session.TryConfirmRescuePlan(plan, read, write), Is.True);
                });

                Assert.That(view.Body.text, Does.Contain("10"));
                view.GreetingWrenchButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.PumpRoomWitnesses));
                Assert.That(view.Body.text, Does.Contain("小七"));

                view.AdvanceButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.LetterHandoff));
                Assert.That(view.Body.text, Does.Contain("三位收信人"));
                Assert.That(view.TaoJiLetterButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                    Does.Contain("陶霁"));
                Assert.That(view.AdvanceButton.gameObject.activeSelf, Is.False);

                view.TaoJiLetterButton.onClick.Invoke();
                Assert.That(view.TaoJiLetterButton.interactable, Is.False);
                Assert.That(view.Body.text, Does.Contain("读了两遍"));
                Assert.That(view.AdvanceButton.gameObject.activeSelf, Is.False);
                view.LedgerLetterButton.onClick.Invoke();
                Assert.That(view.LedgerLetterButton.interactable, Is.False);
                view.ReturnedLetterButton.onClick.Invoke();
                Assert.That(view.ReturnedLetterButton.interactable, Is.False);
                Assert.That(view.AdvanceButton.gameObject.activeSelf, Is.True);
                view.AdvanceButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.OulinRetaliationTruth));
                Assert.That(view.Body.text, Does.Contain("老张"));

                view.AdvanceButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.ShenResponse));
                Assert.That(view.ShenHelpButton.gameObject.activeSelf, Is.True);
                view.ShenHelpButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.RescuePlanDecision));
                Assert.That(view.Body.text, Does.Contain("老张走的那天"));
                Assert.That(view.MinerShutdownButton.gameObject.activeSelf, Is.True);

                view.MinerShutdownButton.onClick.Invoke();
                view.MinerShutdownButton.onClick.Invoke();
                Assert.That(saves, Is.EqualTo(1));
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.Completed));
                Assert.That(view.MinerShutdownButton.gameObject.activeSelf, Is.False);
                Assert.That(M06RescuePlanFacts.TryRead(read, out M06ReunionRecord? saved), Is.True);
                Assert.That(saved.Value.Plan, Is.EqualTo(M06RescuePlan.MinerShutdown));
                Assert.That(saved.Value.LetterDelivery, Is.EqualTo(M06LetterDeliveryOutcome.DeliveredWithPending));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ParentInputLockBlocksReunionChoicesWitnessesLettersAndPlan()
        {
            var root = new GameObject("M06 reunion input lock");
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values, letterDecision: M05LetterDecision.TakePacket);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            M06PumpRoomReunionView view = null;
            try
            {
                Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(
                    read, write, out var session), Is.True);
                int saves = 0;
                view = new M06PumpRoomReunionView(root.transform, session, plan =>
                {
                    saves++;
                    Assert.That(session.TryConfirmRescuePlan(plan, read, write), Is.True);
                });
                var group = view.Panel.gameObject.AddComponent<CanvasGroup>();
                group.interactable = false;
                view.GreetingBringBackButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.VesselBriefing));
                group.interactable = true;
                view.GreetingBringBackButton.onClick.Invoke();
                group.interactable = false;
                view.AdvanceButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.PumpRoomWitnesses));
                group.interactable = true;
                view.AdvanceButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.LetterHandoff));

                group.interactable = false;
                view.TaoJiLetterButton.onClick.Invoke();
                Assert.That(session.LettersHandledCount, Is.Zero);
                group.interactable = true;
                view.TaoJiLetterButton.onClick.Invoke();
                Assert.DoesNotThrow(() => view.TaoJiLetterButton.onClick.Invoke());
                Assert.That(session.LettersHandledCount, Is.EqualTo(1));
                view.LedgerLetterButton.onClick.Invoke();
                view.ReturnedLetterButton.onClick.Invoke();
                view.AdvanceButton.onClick.Invoke();
                view.AdvanceButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.ShenResponse));

                group.interactable = false;
                view.ShenHelpButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.ShenResponse));
                group.interactable = true;
                view.ShenHelpButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.RescuePlanDecision));
                group.interactable = false;
                view.CargoCoverButton.onClick.Invoke();
                Assert.That(saves, Is.Zero);
                group.interactable = true;
                view.Panel.gameObject.SetActive(false);
                view.CargoCoverButton.onClick.Invoke();
                Assert.That(saves, Is.Zero);
                view.Panel.gameObject.SetActive(true);
                view.CargoCoverButton.onClick.Invoke();
                view.CargoCoverButton.onClick.Invoke();
                Assert.That(saves, Is.EqualTo(1));
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.Completed));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ZeroUsableBerthsAndUnopenedLettersSkipsDeliveryAndShowsChannelChoice()
        {
            var root = new GameObject("M06 reunion view zero berths");
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values, readyBerths: 0, tenderArrived: false, receiverMet: false, letterDecision: null);
            Func<string, int> read = Reader(values);
            string previousLanguage = RpgUiLocalization.Language;
            M06PumpRoomReunionView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                view = new M06PumpRoomReunionView(root.transform, session, _ => { });

                Assert.That(view.Body.text, Does.Contain("领航船到了"));
                Assert.That(view.GreetingWithdrawalOrChannelButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                    Does.Contain("先把能走的水道核一下"));
                view.GreetingWithdrawalOrChannelButton.onClick.Invoke();
                view.AdvanceButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.OulinRetaliationTruth),
                    "Validation N76: unopened M05 letters must skip the letter handoff stage.");
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InterruptedPlanSaveKeepsAllFourPlanButtonsInteractableForRetry()
        {
            var root = new GameObject("M06 reunion view retry");
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            M06PumpRoomReunionView view = null;
            try
            {
                Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                int attempts = 0;
                view = new M06PumpRoomReunionView(root.transform, session, plan =>
                {
                    attempts++;
                    if (attempts == 1)
                        throw new InvalidOperationException("Interrupted Makinom write");
                    Assert.That(session.TryConfirmRescuePlan(plan, read, write), Is.True);
                });

                view.GreetingBringBackButton.onClick.Invoke();
                view.AdvanceButton.onClick.Invoke();
                view.AdvanceButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.ShenResponse));
                view.ShenAskButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.RescuePlanDecision));

                Assert.Throws<InvalidOperationException>(() => view.CargoCoverButton.onClick.Invoke());
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.RescuePlanDecision));
                Assert.That(view.CargoCoverButton.interactable, Is.True);

                view.CargoCoverButton.onClick.Invoke();
                Assert.That(attempts, Is.EqualTo(2));
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.Completed));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LocaleSwitchAndViewportAspectUpdatesStayInsideSafeRegion()
        {
            var root = new GameObject("M06 reunion view locale");
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values);
            Func<string, int> read = Reader(values);
            string previousLanguage = RpgUiLocalization.Language;
            M06PumpRoomReunionView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                view = new M06PumpRoomReunionView(root.transform, session, _ => { });
                Assert.That(view.Panel.anchorMin.y, Is.EqualTo(0f));
                Assert.That(view.Panel.anchorMax.y, Is.EqualTo(0f));
                Assert.That(view.Panel.sizeDelta.x, Is.LessThan(RpgUiTheme.ReferenceWidth));
                Assert.That(view.Heading.text, Does.Contain("UNDERGROUND PUMP HALL"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Heading.text, Does.Contain("地下主泵房"));
                foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 32f / 9f })
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void NullArgumentsRejectedAndDisposalBlocksLateClicks()
        {
            var root = new GameObject("M06 reunion view dispose");
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values);
            Func<string, int> read = Reader(values);
            M06PumpRoomReunionView view = null;
            try
            {
                Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                Assert.Throws<ArgumentNullException>(() => new M06PumpRoomReunionView(null, session, _ => { }));
                Assert.Throws<ArgumentNullException>(() => new M06PumpRoomReunionView(root.transform, null, _ => { }));
                Assert.Throws<ArgumentNullException>(() => new M06PumpRoomReunionView(root.transform, session, null));

                view = new M06PumpRoomReunionView(root.transform, session, _ => { });
                var btn = view.GreetingBringBackButton;
                view.Dispose();
                btn.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.VesselBriefing));
                Assert.DoesNotThrow(() => view.Refresh());
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(1f));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PumpRoomNameplateFollowsTheCrewAndNarrationRestoresTheHallInEnglish() =>
            PumpRoomNameplateFollowsTheCrewAndNarrationRestoresTheHall("en", "Shen Li", "Xiaoqi", "Oulin", "UNDERGROUND PUMP HALL", "THE PUMP CREW");
        [Test]
        public void PumpRoomNameplateFollowsTheCrewAndNarrationRestoresTheHallInChinese() =>
            PumpRoomNameplateFollowsTheCrewAndNarrationRestoresTheHall("zh", "沈砾", "小七", "欧林", "地下主泵房", "泵房里的人");

        private void PumpRoomNameplateFollowsTheCrewAndNarrationRestoresTheHall(string language,
            string shenLi, string xiaoqi, string oulin, string hall, string crew)
        {
            var root = new GameObject("M06 reunion nameplate " + language);
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values);
            Func<string, int> read = Reader(values);
            string previousLanguage = RpgUiLocalization.Language;
            M06PumpRoomReunionView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(language == "zh"
                    ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                view = new M06PumpRoomReunionView(root.transform, session, _ => { });
                RpgDialoguePager pager = view.Pager;
                Assert.That(pager.SpeakerPages, Is.True);
                Assert.That(pager.CurrentSpeaker, Is.Null, "The reunion opens on narration.");
                Assert.That(view.Heading.text, Does.Contain(hall));

                // Shen Li's first question is hers alone; your report of the
                // boats after it is narration under the hall's title again.
                M04QiQueCupTests.TurnToSpeaker(pager, shenLi);
                Assert.That(view.Heading.text, Is.EqualTo(shenLi));
                Assert.That(view.Heading.color, Is.EqualTo(RpgDialoguePager.SpeakerColor(shenLi).Value));
                M04QiQueCupTests.TurnPastSpeech(pager);
                Assert.That(view.Heading.text, Does.Contain(hall), "Narration restores the place title.");

                // The pump crew: Xiaoqi and Oulin each speak under their own
                // nameplate colour; Uncle Liang's corner is narration again.
                pager.FinishAll();
                view.GreetingWrenchButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.PumpRoomWitnesses));
                M04QiQueCupTests.TurnToSpeaker(pager, xiaoqi);
                pager.RevealPage();
                Assert.That(view.Heading.text, Is.EqualTo(xiaoqi));
                Assert.That(view.Heading.color, Is.EqualTo(RpgDialoguePager.SpeakerColor(xiaoqi).Value));
                Assert.That(pager.PageText.text, Does.Not.StartWith(xiaoqi));
                Canvas canvas = view.Panel.GetComponentInParent<Canvas>();
                RpgFrameCapture.CaptureStoryCanvas(canvas, "m06-pump-room-nameplate-" + language);
                M04QiQueCupTests.TurnToSpeaker(pager, oulin);
                Assert.That(view.Heading.text, Is.EqualTo(oulin));
                M04QiQueCupTests.TurnPastSpeech(pager);
                Assert.That(view.Heading.text, Does.Contain(crew), "Narration restores the beat's title.");
                pager.FinishAll();
                Assert.That(view.AdvanceButton.gameObject.activeSelf, Is.True);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FinishedReunionControlsStayVisibleAcrossLanguageAndAspectChanges()
        {
            var root = new GameObject("M06 reunion choice persistence");
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values, letterDecision: M05LetterDecision.TakePacket);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            string previousLanguage = RpgUiLocalization.Language;
            M06PumpRoomReunionView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(
                    read, write, out var session), Is.True);
                view = new M06PumpRoomReunionView(root.transform, session, plan =>
                    session.TryConfirmRescuePlan(plan, read, write));
                Assert.That(view.Pager, Is.Not.Null);

                // Stage 1: VesselBriefing.
                view.Pager.FinishAll();
                AssertControlVisible(view.GreetingBringBackButton);
                AssertControlVisible(view.GreetingWrenchButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.GreetingBringBackButton);
                AssertControlVisible(view.GreetingWrenchButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.GreetingBringBackButton);

                // Advance to PumpRoomWitnesses -> resets paging.
                view.GreetingWrenchButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.PumpRoomWitnesses));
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
        public void FinishedReunionControlsViaContinuePersistAcrossPortraitSwitch()
        {
            var root = new GameObject("M06 reunion continue portrait persistence");
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values, letterDecision: M05LetterDecision.TakePacket);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            string previousLanguage = RpgUiLocalization.Language;
            float previousTyping = RpgDialoguePager.CharactersPerSecond;
            M06PumpRoomReunionView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                RpgDialoguePager.CharactersPerSecond = 40f;
                Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(
                    read, write, out var session), Is.True);
                view = new M06PumpRoomReunionView(root.transform, session, plan =>
                    session.TryConfirmRescuePlan(plan, read, write));
                Assert.That(view.Pager, Is.Not.Null);

                view.LayoutForViewportAspect(16f / 9f);
                int guard = 0;
                while (view.Pager.IsReading && guard++ < 64)
                    view.Pager.Continue();
                Assert.That(view.Pager.IsReading, Is.False);
                view.Pager.RevealPage();
                AssertControlVisible(view.GreetingBringBackButton);
                AssertControlVisible(view.GreetingWrenchButton);

                // Switching from landscape to narrow portrait reflows into more pages;
                // the unlocked greeting choices must stay visible and interactive.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.GreetingBringBackButton);
                AssertControlVisible(view.GreetingWrenchButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.GreetingBringBackButton);
                AssertControlVisible(view.GreetingWrenchButton);

                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.GreetingBringBackButton);
                AssertControlVisible(view.GreetingWrenchButton);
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
