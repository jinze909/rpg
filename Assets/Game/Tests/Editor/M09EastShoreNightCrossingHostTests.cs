using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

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

        private static void SeedActualLanding(Dictionary<string, int> values)
        {
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            var manifest = new M04DepartureManifest(
                M03VoyageChoice.QiQueMerchant, "Confirmed ferry hull", "A Yuan",
                4, "Shallow tender", true, 16, 8, "Named receiver", false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);
            var fog = new FogListeningSession(
                new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                maxListenFocus: 1, maxHullIntegrity: 2);
            fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);
            Assert.That(M05LandingFacts.TryRecord(
                new M05LandingReport(3, 8, true, true), read, write), Is.True);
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
                    _ => { committed++; return true; }, read);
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
                    _ => { committed++; return true; }, read);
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
                    _ => { commits++; return true; }, read);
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
        public void HostCannotOpenBeforeReadyWithInvalidCountsOrAlreadyConfirmedBerthTable()
        {
            var root = new GameObject("M09 night host prerequisites");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            bool ready = false;
            int berths = 4;
            int household = 2;
            M09EastShoreNightCrossingHost host = null;
            try
            {
                host = new M09EastShoreNightCrossingHost(
                    root.transform, () => ready, () => berths, () => household,
                    _ => true, _ => true, read);
                Assert.That(host.TryOpen(), Is.False);

                ready = true;
                berths = -1;
                Assert.That(host.TryOpen(), Is.False);

                berths = 4;
                household = 0;
                Assert.That(host.TryOpen(), Is.False);

                household = 2;
                values[M09BerthTableFacts.ConfirmedKey] = 1;
                Assert.That(host.TryOpen(), Is.False);

                values[M09BerthTableFacts.ConfirmedKey] = 0;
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
        public void PreviouslyOpenedNightFerryCannotBoardOrCommitAfterBerthTableIsConfirmedElsewhere()
        {
            var root = new GameObject("M09 competing berth-table confirmation");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            int boardChecks = 0, commits = 0;
            M09EastShoreNightCrossingHost host = null;
            try
            {
                host = new M09EastShoreNightCrossingHost(
                    root.transform, () => true, () => 4, () => 2,
                    count => { boardChecks++; return count == 2; },
                    _ => { commits++; return true; }, read);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                ReachJetty(view);
                view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(host.Session.Stage,
                    Is.EqualTo(M09NightCrossingStage.AwaitingActualBoarding));

                // A different session wins the authoritative berth-table
                // settlement after this ferry panel has already opened.
                values[M09BerthTableFacts.ConfirmedKey] = 1;
                view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(boardChecks, Is.Zero,
                    "No irreversible boarding callback may run after settlement.");
                Assert.That(host.Session.IsComplete, Is.False);

                // When the authoritative marker is cleared for an actually
                // unsettled voyage, the same valid panel may proceed.
                values[M09BerthTableFacts.ConfirmedKey] = 0;
                view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(boardChecks, Is.EqualTo(1));
                Assert.That(host.Session.Outcome,
                    Is.EqualTo(M09RuiyaOutcome.Rescued));

                // A confirmed or malformed commit flag arriving after
                // boarding also blocks stale final outcome callbacks.
                values[M09BerthTableFacts.ConfirmedKey] = 2;
                Assert.Throws<InvalidOperationException>(() =>
                    view.FinishButton.onClick.Invoke());
                values[M09BerthTableFacts.ConfirmedKey] = 1;
                Assert.Throws<InvalidOperationException>(() =>
                    view.FinishButton.onClick.Invoke());
                Assert.That(commits, Is.Zero);
                Assert.That(host.IsCommitted, Is.False);
                Assert.That(view.FinishButton.interactable, Is.True);

                values[M09BerthTableFacts.ConfirmedKey] = 0;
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
            EchoWellSmokeHost.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture);
        }

        [Test]
        public void VerifiedBoardingCommitsRescuedOutcomeOnceAndClosesView()
        {
            var root = new GameObject("M09 night host rescued");
            var values = new Dictionary<string, int>();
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
                    read);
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
            Func<string, int> read = Reader(values);
            int berths = 4, household = 2;
            int boardChecks = 0, commits = 0;
            M09EastShoreNightCrossingHost host = null;
            try
            {
                host = new M09EastShoreNightCrossingHost(
                    root.transform, () => true, () => berths, () => household,
                    count => { boardChecks++; return count == 2; },
                    _ => { commits++; return true; }, read);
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
                    _ => { commits++; return true; }, read);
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
                    }, read);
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
                    read);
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
            Func<string, int> read = Reader(values);
            M09EastShoreNightCrossingHost host = null;
            try
            {
                host = new M09EastShoreNightCrossingHost(
                    root.transform, () => true, () => 4, () => 2,
                    _ => false, _ => true, read);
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
            Func<string, int> read = Reader(values);
            int commits = 0;
            M09EastShoreNightCrossingHost host = null;
            try
            {
                host = new M09EastShoreNightCrossingHost(
                    root.transform, () => true, () => 3, () => 2,
                    _ => true, _ => { commits++; return true; }, read);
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
    }
}
