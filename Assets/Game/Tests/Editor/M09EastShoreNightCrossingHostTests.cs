using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M09EastShoreNightCrossingHostTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void ReachJetty(M09EastShoreNightCrossingView view)
        {
            view.ListenOrProceedButton.onClick.Invoke();
            view.ListenOrProceedButton.onClick.Invoke();
            view.ListenOrProceedButton.onClick.Invoke();
        }

        // The crossing settles Ruiya only beside a confirmed berth table on
        // an actual landing; each call mints a new arrival with its own table.
        private static void SeedActualLanding(Dictionary<string, int> values)
        {
            M09SplitCommitTestFacts.SeedConfirmedTable(values);
        }

        private static void AssertJettyQuestionForPresence(bool shenLiPresentAtOpening)
        {
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[]
                {
                    RpgUiLocalization.Chinese,
                    RpgUiLocalization.English
                })
                {
                    RpgUiLocalization.SetLanguage(language);
                    bool chinese = language == RpgUiLocalization.Chinese;
                    var root = new GameObject("M09 Ruiya roll call speaker locale regression");
                    var values = new Dictionary<string, int>();
                    SeedActualLanding(values);
                    Func<string, int> read = Reader(values);
                    bool shenLiPresent = shenLiPresentAtOpening;
                    int presenceReads = 0;
                    M09EastShoreNightCrossingHost host = null;
                    try
                    {
                        host = new M09EastShoreNightCrossingHost(
                            root.transform, () => true, () => 4, () => 2,
                            _ => true, _ => true, read, (key, value) => values[key] = value,
                            () => { presenceReads++; return shenLiPresent; });
                        Assert.That(host.TryOpen(), Is.True);

                        // Presence is a scene fact captured at opening, not a
                        // live label that can change halfway through roll call.
                        if (shenLiPresentAtOpening)
                            shenLiPresent = false;
                        ReachJetty(host.ActiveView);

                        string expectedQuestion = shenLiPresentAtOpening
                            ? (chinese ? "沈砾：“蕊亚，这班船，你们走不走？”"
                                       : "Shen Li: \"Ruiya, are you taking this boat?\"")
                            : (chinese ? "你：“蕊亚，这班船，你们走不走？”"
                                       : "You: \"Ruiya, are you taking this boat?\"");
                        string otherQuestion = shenLiPresentAtOpening
                            ? (chinese ? "你：“蕊亚，这班船，你们走不走？”"
                                       : "You: \"Ruiya, are you taking this boat?\"")
                            : (chinese ? "沈砾：“蕊亚，这班船，你们走不走？”"
                                       : "Shen Li: \"Ruiya, are you taking this boat?\"");
                        string expectedSpeaker = shenLiPresentAtOpening
                            ? (chinese ? "沈砾" : "Shen Li")
                            : (chinese ? "你" : "You");

                        Assert.That(host.ActiveView.Pager.FullText, Does.Contain(expectedQuestion));
                        Assert.That(host.ActiveView.Pager.FullText, Does.Not.Contain(otherQuestion));
                        Assert.That(RpgDialoguePager.SpeakerOf(
                            expectedQuestion, host.ActiveView.Pager.Speakers),
                            Is.EqualTo(expectedSpeaker));
                        Assert.That(presenceReads, Is.EqualTo(1));
                    }
                    finally
                    {
                        host?.Dispose();
                        UnityEngine.Object.DestroyImmediate(root);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }

        [Test]
        public void JettyQuestionUsesShenLiWhenSheIsPresentAtOpening()
        {
            AssertJettyQuestionForPresence(shenLiPresentAtOpening: true);
        }

        [Test]
        public void JettyQuestionUsesPlayerWhenShenLiIsNotPresent()
        {
            AssertJettyQuestionForPresence(shenLiPresentAtOpening: false);
        }

        [Test]
        public void PreviousVoyageCannotVerifyBoardingOrCommitIntoIdenticalNewLanding()
        {
            var root = new GameObject("M09 stale night ferry replay");
            var values = new Dictionary<string, int>();
            SeedActualLanding(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            int boardChecks = 0, committed = 0;
            M09EastShoreNightCrossingHost oldHost = null;
            M09EastShoreNightCrossingHost newHost = null;
            try
            {
                int oldArrival = read(M05LandingFacts.ArrivalSequenceKey);
                oldHost = new M09EastShoreNightCrossingHost(
                    root.transform, () => true, () => 4, () => 2,
                    _ => { boardChecks++; return true; },
                    _ => { committed++; return true; }, read, (key, value) => values[key] = value);
                Assert.That(oldHost.TryOpen(), Is.True);
                var oldView = oldHost.ActiveView;
                ReachJetty(oldView);
                oldView.ListenOrProceedButton.onClick.Invoke();
                Assert.That(oldHost.Session.Stage,
                    Is.EqualTo(M09NightCrossingStage.AwaitingActualBoarding));

                Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(write),
                    Is.True);
                oldView.ListenOrProceedButton.onClick.Invoke();
                Assert.That(boardChecks, Is.Zero);

                SeedActualLanding(values);
                Assert.That(read(M05LandingFacts.ArrivalSequenceKey),
                    Is.GreaterThan(oldArrival));
                oldView.ListenOrProceedButton.onClick.Invoke();
                Assert.That(boardChecks, Is.Zero);
                Assert.That(oldHost.Session.Stage,
                    Is.EqualTo(M09NightCrossingStage.AwaitingActualBoarding));

                oldView.RiskOrRefuseButton.onClick.Invoke();
                Assert.That(oldHost.Session.IsComplete, Is.True);
                Assert.Throws<InvalidOperationException>(() =>
                    oldView.FinishButton.onClick.Invoke());
                Assert.That(committed, Is.Zero);
                Assert.That(oldHost.IsCommitted, Is.False);
                Assert.That(oldView.FinishButton.interactable, Is.True);

                oldHost.Dispose();
                oldHost = null;
                newHost = new M09EastShoreNightCrossingHost(
                    root.transform, () => true, () => 4, () => 2,
                    _ => { boardChecks++; return true; },
                    _ => { committed++; return true; }, read, (key, value) => values[key] = value);
                Assert.That(newHost.TryOpen(), Is.True);
                ReachJetty(newHost.ActiveView);
                newHost.ActiveView.ListenOrProceedButton.onClick.Invoke();
                newHost.ActiveView.ListenOrProceedButton.onClick.Invoke();
                Assert.That(boardChecks, Is.EqualTo(1));
                newHost.ActiveView.FinishButton.onClick.Invoke();
                Assert.That(committed, Is.EqualTo(1));
                Assert.That(newHost.CommittedOutcome, Is.EqualTo(M09RuiyaOutcome.Rescued));
                Assert.That(newHost.CommittedBoardedCount, Is.EqualTo(2));
            }
            finally
            {
                oldHost?.Dispose();
                newHost?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RetirementDuringTransferCountCannotAuthorizeBoarding()
        {
            AssertTransferCountCallbackCannotAuthorizeRetiredOrReplayedCrossing(false, false);
        }

        [Test]
        public void VoyageReplayDuringTransferCountCannotAuthorizeBoarding()
        {
            AssertTransferCountCallbackCannotAuthorizeRetiredOrReplayedCrossing(false, true);
        }

        [Test]
        public void RetirementDuringTransferCountCannotAuthorizeSettlement()
        {
            AssertTransferCountCallbackCannotAuthorizeRetiredOrReplayedCrossing(true, false);
        }

        [Test]
        public void VoyageReplayDuringTransferCountCannotAuthorizeSettlement()
        {
            AssertTransferCountCallbackCannotAuthorizeRetiredOrReplayedCrossing(true, true);
        }

        private static void AssertTransferCountCallbackCannotAuthorizeRetiredOrReplayedCrossing(
            bool finishing, bool replay)
        {
            var root = new GameObject("M09 stale transfer count callback");
            var values = new Dictionary<string, int>();
            SeedActualLanding(values);
            var read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            int originalArrival = read(M05LandingFacts.ArrivalSequenceKey);
            M09EastShoreNightCrossingHost host = null;
            bool armed = false, interrupted = false;
            int boardingChecks = 0, commits = 0;
            try
            {
                host = new M09EastShoreNightCrossingHost(
                    root.transform, () => true,
                    () =>
                    {
                        if (armed && !interrupted)
                        {
                            interrupted = true;
                            if (replay)
                            {
                                Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(write), Is.True);
                                SeedActualLanding(values);
                            }
                            else host.Dispose();
                        }
                        return 4;
                    }, () => 2,
                    _ => { boardingChecks++; return true; },
                    _ => { commits++; return true; }, read, (key, value) => values[key] = value);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                ReachJetty(view);
                if (finishing)
                {
                    view.RiskOrRefuseButton.onClick.Invoke();
                    Assert.That(host.Session.IsComplete, Is.True);
                    armed = true;
                    Assert.Throws<InvalidOperationException>(() => view.FinishButton.onClick.Invoke());
                }
                else
                {
                    view.ListenOrProceedButton.onClick.Invoke();
                    Assert.That(host.Session.Stage, Is.EqualTo(M09NightCrossingStage.AwaitingActualBoarding));
                    armed = true;
                    Assert.DoesNotThrow(() => view.ListenOrProceedButton.onClick.Invoke());
                    Assert.That(host.Session.Stage, Is.EqualTo(M09NightCrossingStage.AwaitingActualBoarding));
                }
                Assert.That(interrupted, Is.True);
                Assert.That(boardingChecks, Is.Zero);
                Assert.That(commits, Is.Zero);
                Assert.That(host.IsCommitted, Is.False);
                if (replay)
                {
                    Assert.That(read(M05LandingFacts.ArrivalSequenceKey), Is.GreaterThan(originalArrival));
                    view.Dispose();
                    Assert.That(host.TryOpen(), Is.True);
                    ReachJetty(host.ActiveView);
                    host.ActiveView.ListenOrProceedButton.onClick.Invoke();
                    host.ActiveView.ListenOrProceedButton.onClick.Invoke();
                    host.ActiveView.FinishButton.onClick.Invoke();
                    Assert.That(boardingChecks, Is.EqualTo(1));
                    Assert.That(commits, Is.EqualTo(1));
                    Assert.That(host.IsCommitted, Is.True);
                }
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void HostCannotOpenBeforeReadyWithInvalidCountsOrAlreadySettledRuiya()
        {
            var root = new GameObject("M09 night host prerequisites");
            var values = new Dictionary<string, int>();
            SeedActualLanding(values);
            Func<string, int> read = Reader(values);
            bool ready = false;
            int berths = 4;
            int household = 2;
            M09EastShoreNightCrossingHost host = null;
            try
            {
                host = new M09EastShoreNightCrossingHost(
                    root.transform, () => ready, () => berths, () => household,
                    _ => true, _ => true, read, (key, value) => values[key] = value);
                Assert.That(host.TryOpen(), Is.False);

                ready = true;
                berths = -1;
                Assert.That(host.TryOpen(), Is.False);

                berths = 4;
                household = 0;
                Assert.That(host.TryOpen(), Is.False);

                household = 2;
                // Ruiya already settled for this table: the crossing is over.
                values[M09BerthTableFacts.RuiyaOutcomeKey] = (int)M09RuiyaOutcome.Deferred;
                Assert.That(host.TryOpen(), Is.False);

                // Without a readable confirmed table there is nothing to settle beside.
                values[M09BerthTableFacts.RuiyaOutcomeKey] = 0;
                values[M09BerthTableFacts.ConfirmedKey] = 0;
                Assert.That(host.TryOpen(), Is.False);

                values[M09BerthTableFacts.ConfirmedKey] = 1;
                Assert.That(host.TryOpen(), Is.True);
                Assert.That(host.TryOpen(), Is.False);
                Assert.That(host.ActiveView, Is.Not.Null);
                Assert.That(host.IsCommitted, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PreviouslyOpenedNightFerryCannotBoardOrCommitAfterRuiyaIsSettledElsewhere()
        {
            var root = new GameObject("M09 competing Ruiya settlement");
            var values = new Dictionary<string, int>();
            SeedActualLanding(values);
            Func<string, int> read = Reader(values);
            int boardChecks = 0, commits = 0;
            M09EastShoreNightCrossingHost host = null;
            try
            {
                host = new M09EastShoreNightCrossingHost(
                    root.transform, () => true, () => 4, () => 2,
                    count => { boardChecks++; return count == 2; },
                    _ => { commits++; return true; }, read, (key, value) => values[key] = value);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                ReachJetty(view);
                view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(host.Session.Stage,
                    Is.EqualTo(M09NightCrossingStage.AwaitingActualBoarding));

                // A different session settles Ruiya after this ferry panel
                // has already opened.
                values[M09BerthTableFacts.RuiyaOutcomeKey] = (int)M09RuiyaOutcome.Deferred;
                view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(boardChecks, Is.Zero,
                    "No irreversible boarding callback may run after settlement.");
                Assert.That(host.Session.IsComplete, Is.False);

                // When Ruiya is actually unsettled again, the same valid
                // panel may proceed.
                values[M09BerthTableFacts.RuiyaOutcomeKey] = 0;
                view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(boardChecks, Is.EqualTo(1));
                Assert.That(host.Session.Outcome,
                    Is.EqualTo(M09RuiyaOutcome.Rescued));

                // A competing outcome or a malformed table marker arriving
                // after boarding also blocks stale final outcome callbacks.
                values[M09BerthTableFacts.ConfirmedKey] = 2;
                Assert.Throws<InvalidOperationException>(() =>
                    view.FinishButton.onClick.Invoke());
                values[M09BerthTableFacts.ConfirmedKey] = 1;
                values[M09BerthTableFacts.RuiyaOutcomeKey] = (int)M09RuiyaOutcome.NotRescued;
                Assert.Throws<InvalidOperationException>(() =>
                    view.FinishButton.onClick.Invoke());
                Assert.That(commits, Is.Zero);
                Assert.That(host.IsCommitted, Is.False);
                Assert.That(view.FinishButton.interactable, Is.True);

                values[M09BerthTableFacts.RuiyaOutcomeKey] = 0;
                view.FinishButton.onClick.Invoke();
                Assert.That(commits, Is.EqualTo(1));
                Assert.That(host.CommittedBoardedCount, Is.EqualTo(2));
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(read(M09BerthTableFacts.RuiyaOutcomeKey),
                    Is.EqualTo((int)M09RuiyaOutcome.Rescued));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertAndCaptureNightFerryFooter(M09EastShoreNightCrossingView view, string capture)
        {
            var pager = view.Pager;
            Assert.That(pager.ReserveNextControlFooter, Is.True);
            pager.RevealPage();
            Assert.That(pager.HasMorePages, Is.True);
            Assert.That(pager.NextButton.gameObject.activeInHierarchy, Is.True);
            Canvas.ForceUpdateCanvases();

            var page = new Vector3[4];
            var next = new Vector3[4];
            var panel = new Vector3[4];
            var button = new Vector3[4];
            Assert.That(pager.PageText.rectTransform.rect.height, Is.EqualTo(106f).Within(0.5f));
            pager.PageText.rectTransform.GetWorldCorners(page);
            ((RectTransform)pager.NextButton.transform).GetWorldCorners(next);
            view.Panel.GetWorldCorners(panel);
            Assert.That(page[0].y, Is.GreaterThan(next[1].y));
            foreach (var control in new[] { view.ListenOrProceedButton, view.RiskOrRefuseButton,
                view.DeferButton, view.FinishButton })
            {
                ((RectTransform)control.transform).GetWorldCorners(button);
                Assert.That(next[0].y, Is.GreaterThan(button[1].y));
                Assert.That(button[0].y, Is.GreaterThan(panel[0].y));
            }
            Assert.That(view.ListenOrProceedButton.gameObject.activeSelf, Is.False);
            Assert.That(view.RiskOrRefuseButton.gameObject.activeSelf, Is.False);
            Assert.That(view.DeferButton.gameObject.activeSelf, Is.False);
            RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture);
        }

        [Test]
        public void VerifiedBoardingCommitsRescuedOutcomeOnceAndClosesView()
        {
            var root = new GameObject("M09 night host rescued");
            var values = new Dictionary<string, int>();
            SeedActualLanding(values);
            Func<string, int> read = Reader(values);
            int commits = 0;
            M09EastShoreNightCrossingHost host = null;
            try
            {
                host = new M09EastShoreNightCrossingHost(
                    root.transform, () => true, () => 3, () => 2,
                    count => count == 2,
                    completed =>
                    {
                        commits++;
                        return completed.Outcome == M09RuiyaOutcome.Rescued;
                    },
                    read, (key, value) => values[key] = value);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                ReachJetty(view);
                view.ListenOrProceedButton.onClick.Invoke();
                view.ListenOrProceedButton.onClick.Invoke();
                string language = RpgUiLocalization.Language;
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    AssertAndCaptureNightFerryFooter(view, "m09-night-ferry-footer-en");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    AssertAndCaptureNightFerryFooter(view, "m09-night-ferry-footer-zh");
                }
                finally { RpgUiLocalization.SetLanguage(language); }
                view.Pager.FinishAll();
                view.FinishButton.onClick.Invoke();

                Assert.That(commits, Is.EqualTo(1));
                Assert.That(host.IsCommitted, Is.True);
                Assert.That(host.CommittedOutcome, Is.EqualTo(M09RuiyaOutcome.Rescued));
                Assert.That(host.CommittedBoardedCount, Is.EqualTo(2));
                Assert.That(read(M09BerthTableFacts.RuiyaOutcomeKey),
                    Is.EqualTo((int)M09RuiyaOutcome.Rescued));
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.TryOpen(), Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ChangedLiveBerthsOrHouseholdCannotBoardOrCommitFromStaleDialog()
        {
            var root = new GameObject("M09 live roll call and berth drift");
            var values = new Dictionary<string, int>();
            SeedActualLanding(values);
            Func<string, int> read = Reader(values);
            int berths = 4, household = 2;
            int boardChecks = 0, commits = 0;
            M09EastShoreNightCrossingHost host = null;
            try
            {
                host = new M09EastShoreNightCrossingHost(
                    root.transform, () => true, () => berths, () => household,
                    count => { boardChecks++; return count == 2; },
                    _ => { commits++; return true; }, read, (key, value) => values[key] = value);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                ReachJetty(view);
                view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(host.Session.Stage,
                    Is.EqualTo(M09NightCrossingStage.AwaitingActualBoarding));

                // A changed ferry capacity or observed household invalidates
                // the original roll call before any real boarding callback.
                berths = 1;
                view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(boardChecks, Is.Zero);
                Assert.That(host.Session.IsComplete, Is.False);
                berths = 4;
                household = 3;
                view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(boardChecks, Is.Zero);
                Assert.That(host.Session.IsComplete, Is.False);

                household = 2;
                view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(boardChecks, Is.EqualTo(1));
                Assert.That(host.Session.IsComplete, Is.True);

                // Even after an actual boarding was verified, an intervening
                // capacity or roll-call change cannot publish a stale result.
                berths = 0;
                Assert.Throws<InvalidOperationException>(() =>
                    view.FinishButton.onClick.Invoke());
                Assert.That(commits, Is.Zero);
                Assert.That(host.IsCommitted, Is.False);
                berths = 4;
                household = 3;
                Assert.Throws<InvalidOperationException>(() =>
                    view.FinishButton.onClick.Invoke());
                Assert.That(commits, Is.Zero);
                Assert.That(view.FinishButton.interactable, Is.True);

                household = 2;
                view.FinishButton.onClick.Invoke();
                Assert.That(commits, Is.EqualTo(1));
                Assert.That(host.CommittedOutcome, Is.EqualTo(M09RuiyaOutcome.Rescued));
                Assert.That(host.CommittedBoardedCount, Is.EqualTo(2));
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReentrantBoardingVerificationCannotConsumeCapacityTwice()
        {
            var root = new GameObject("M09 reentrant boarding verification");
            var values = new Dictionary<string, int>();
            SeedActualLanding(values);
            Func<string, int> read = Reader(values);
            int freeBerths = 4, boardChecks = 0, commits = 0;
            M09EastShoreNightCrossingHost host = null;
            try
            {
                host = new M09EastShoreNightCrossingHost(
                    root.transform, () => true, () => freeBerths, () => 2,
                    count =>
                    {
                        boardChecks++;
                        // Reenter before the first callback consumes capacity.
                        if (boardChecks == 1)
                            host.ActiveView.ListenOrProceedButton.onClick.Invoke();
                        freeBerths -= count;
                        return true;
                    },
                    _ => { commits++; return true; }, read, (key, value) => values[key] = value);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                ReachJetty(view);
                view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(host.Session.Stage,
                    Is.EqualTo(M09NightCrossingStage.AwaitingActualBoarding));

                view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(boardChecks, Is.EqualTo(1));
                Assert.That(freeBerths, Is.EqualTo(2));
                Assert.That(host.Session.ActuallyBoardedCount, Is.EqualTo(2));
                view.FinishButton.onClick.Invoke();
                Assert.That(commits, Is.EqualTo(1));
                Assert.That(host.CommittedBoardedCount, Is.EqualTo(2));
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void VerifiedBoardingMayDeductExactlyItsOccupiedBerthsBeforeFinalCommit()
        {
            var root = new GameObject("M09 consumed ferry berth evidence");
            var values = new Dictionary<string, int>();
            SeedActualLanding(values);
            Func<string, int> read = Reader(values);
            int freeBerths = 4, boardingChecks = 0, commits = 0;
            M09EastShoreNightCrossingHost host = null;
            try
            {
                host = new M09EastShoreNightCrossingHost(
                    root.transform, () => true, () => freeBerths, () => 2,
                    count =>
                    {
                        boardingChecks++;
                        // An actual manifest update can consume capacity as
                        // part of the independent boarding verification.
                        freeBerths -= count;
                        return true;
                    },
                    completed =>
                    {
                        commits++;
                        return completed.Outcome == M09RuiyaOutcome.Rescued;
                    }, read, (key, value) => values[key] = value);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                ReachJetty(view);
                view.ListenOrProceedButton.onClick.Invoke(); // Household consents.
                view.ListenOrProceedButton.onClick.Invoke(); // Actually boarded.
                Assert.That(boardingChecks, Is.EqualTo(1));
                Assert.That(freeBerths, Is.EqualTo(2));
                Assert.That(host.Session.ActuallyBoardedCount, Is.EqualTo(2));

                // A second unexplained loss of a berth is not the same as
                // the two witnessed boardings and must not be committed.
                freeBerths = 1;
                Assert.Throws<InvalidOperationException>(() =>
                    view.FinishButton.onClick.Invoke());
                Assert.That(commits, Is.Zero);
                Assert.That(host.IsCommitted, Is.False);
                freeBerths = 2;
                view.FinishButton.onClick.Invoke();
                Assert.That(commits, Is.EqualTo(1));
                Assert.That(host.CommittedBoardedCount, Is.EqualTo(2));
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(boardingChecks, Is.EqualTo(1),
                    "Retrying final save must not record the household twice.");
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DeclinedOrInterruptedCommitLeavesFinishRetryable()
        {
            var root = new GameObject("M09 night host retry");
            var values = new Dictionary<string, int>();
            SeedActualLanding(values);
            Func<string, int> read = Reader(values);
            bool ready = true;
            int attempts = 0;
            M09EastShoreNightCrossingHost host = null;
            try
            {
                host = new M09EastShoreNightCrossingHost(
                    root.transform, () => ready, () => 2, () => 2,
                    _ => true,
                    _ =>
                    {
                        attempts++;
                        if (attempts == 1) return false;
                        if (attempts == 2) throw new InvalidOperationException("Interrupted write");
                        return true;
                    },
                    read, (key, value) => values[key] = value);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                ReachJetty(view);
                view.ListenOrProceedButton.onClick.Invoke();
                view.ListenOrProceedButton.onClick.Invoke();

                ready = false;
                Assert.Throws<InvalidOperationException>(() => view.FinishButton.onClick.Invoke());
                Assert.That(attempts, Is.Zero);
                Assert.That(host.IsCommitted, Is.False);

                ready = true;
                Assert.Throws<InvalidOperationException>(() => view.FinishButton.onClick.Invoke());
                Assert.Throws<InvalidOperationException>(() => view.FinishButton.onClick.Invoke());
                Assert.That(host.IsCommitted, Is.False);
                Assert.That(view.FinishButton.interactable, Is.True);

                view.FinishButton.onClick.Invoke();
                Assert.That(attempts, Is.EqualTo(3));
                Assert.That(host.IsCommitted, Is.True);
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RefusedConsentCommitsNotRescuedWithZeroBoarded()
        {
            var root = new GameObject("M09 night host refused");
            var values = new Dictionary<string, int>();
            SeedActualLanding(values);
            Func<string, int> read = Reader(values);
            M09EastShoreNightCrossingHost host = null;
            try
            {
                host = new M09EastShoreNightCrossingHost(
                    root.transform, () => true, () => 4, () => 2,
                    _ => false, _ => true, read, (key, value) => values[key] = value);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                ReachJetty(view);
                view.RiskOrRefuseButton.onClick.Invoke();
                view.FinishButton.onClick.Invoke();

                Assert.That(host.IsCommitted, Is.True);
                Assert.That(host.CommittedOutcome, Is.EqualTo(M09RuiyaOutcome.NotRescued));
                Assert.That(host.CommittedBoardedCount, Is.Zero);
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DisposalCleansUpViewAndIgnoresStaleFinishClicks()
        {
            var root = new GameObject("M09 night host dispose");
            var values = new Dictionary<string, int>();
            SeedActualLanding(values);
            Func<string, int> read = Reader(values);
            int commits = 0;
            M09EastShoreNightCrossingHost host = null;
            try
            {
                host = new M09EastShoreNightCrossingHost(
                    root.transform, () => true, () => 3, () => 2,
                    _ => true, _ => { commits++; return true; }, read, (key, value) => values[key] = value);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                ReachJetty(view);
                view.DeferButton.onClick.Invoke();
                var finishBtn = view.FinishButton;

                host.Dispose();
                finishBtn.onClick.Invoke();
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.IsCommitted, Is.False);
                Assert.That(commits, Is.Zero);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FinishedNightCrossingChoicesStayVisibleAcrossLanguageAndAspectChanges()
        {
            var root = new GameObject("M09 night choice persistence");
            var values = new Dictionary<string, int>();
            SeedActualLanding(values);
            Func<string, int> read = Reader(values);
            string prevLang = RpgUiLocalization.Language;
            M09EastShoreNightCrossingHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                host = new M09EastShoreNightCrossingHost(
                    root.transform, () => true, () => 3, () => 2,
                    _ => true, _ => true, read, (key, value) => values[key] = value);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                Assert.That(view.Pager, Is.Not.Null);

                view.Pager.FinishAll();
                AssertControlVisible(view.ListenOrProceedButton);
                AssertControlVisible(view.RiskOrRefuseButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.ListenOrProceedButton);
                AssertControlVisible(view.RiskOrRefuseButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.ListenOrProceedButton);
                AssertControlVisible(view.RiskOrRefuseButton);

                // Advancing to a new stage resets the pager cleanly to page 0.
                view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(view.Session.Stage, Is.EqualTo(M09NightCrossingStage.PatrolPassing));
                Assert.That(view.Pager.PageIndex, Is.Zero);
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
