using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class M07ExtractionNightHostTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedVerifiedM06(
            Dictionary<string, int> values,
            M06RescuePlan plan)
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
            Assert.That(M05LettersFacts.TryRecord(
                M05LetterDecision.TakePacket, read, write), Is.True);
            foreach (M06FamilyLetterRecipient recipient in new[]
            {
                M06FamilyLetterRecipient.TaoJi,
                M06FamilyLetterRecipient.LedgerMiner,
                M06FamilyLetterRecipient.PendingMiner
            })
                Assert.That(M06FamilyLetterDeliveryFacts.TryRecord(
                    recipient, read, write), Is.True);
            Assert.That(M06RescuePlanFacts.TryRecord(
                new M06ReunionRecord(
                    plan, true, M06LetterDeliveryOutcome.DeliveredWithPending, true),
                read, write), Is.True);
        }

        private static void AdvanceToDockRollCall(M07ExtractionNightView view)
        {
            view.ExecutePlanButton.onClick.Invoke();
            view.AdvanceButton.onClick.Invoke();
            view.ArrestRusButton.onClick.Invoke();
            view.AdvanceButton.onClick.Invoke();
        }

        private static void ReadCurrentDialogue(M07ExtractionNightView view)
        {
            int attempts = 0;
            while (view.Pager.IsReading && attempts++ < 32)
                view.Pager.NextButton.onClick.Invoke();
            Assert.That(view.Pager.IsReading, Is.False, "The current M07 dialogue should finish within 32 pages.");
        }
        // The roll call commits M07 but keeps the view open for the voyage
        // home; closing its roster (the fourth page) releases the view.
        private static void CompleteReturnVoyage(M07ExtractionNightView view)
        {
            Assert.That(view, Is.Not.Null);
            Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
            for (int page = 0; page < 4; page++)
                view.AdvanceButton.onClick.Invoke();
            Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.Completed));
        }

        [Test]
        public void HostCannotOpenWithoutVerifiedM06ReadinessOrCleanConfirmedKey()
        {
            var root = new GameObject("M07 host prerequisites");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            bool ready = false;
            M07ExtractionNightHost host = null;
            try
            {
                host = new M07ExtractionNightHost(
                    root.transform, () => ready, () => true, read, write);
                Assert.That(host.TryOpen(), Is.False);

                SeedVerifiedM06(values, M06RescuePlan.MinerShutdown);
                Assert.That(host.TryOpen(), Is.False);

                ready = true;
                values[M07ExtractionFacts.ConfirmedKey] = 2;
                Assert.That(host.TryOpen(), Is.False);

                values[M07ExtractionFacts.ConfirmedKey] = 0;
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

        [Test]
        public void OrphanedM08FactsBlockAnotherM07RollCallUntilExplicitReset()
        {
            var root = new GameObject("M07 orphaned M08 successor facts");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.OfficialHandover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            M07ExtractionNightHost host = null;
            try
            {
                // M08 can be only partly reset: even a nonstandard or
                // unconfirmed successor value is evidence of the old voyage.
                string[] orphanedKeys =
                {
                    M08WorkshopDepositFacts.CompletedKey,
                    M08DockTruthFacts.ConfirmedKey,
                    M08DockTruthFacts.ShenRelationResponseKey,
                    M08FirstWorldNoticeFacts.ConfirmedKey
                };
                foreach (string key in orphanedKeys)
                {
                    values[key] = 99;
                    host = new M07ExtractionNightHost(
                        root.transform, () => true, () => true, read, write);
                    Assert.That(host.TryOpen(), Is.False,
                        $"Stale downstream '{key}' must not reopen the old rescue.");
                    Assert.That(host.ActiveView, Is.Null);
                    Assert.That(read(M07ExtractionFacts.ConfirmedKey), Is.Zero);
                    host.Dispose();
                    host = null;
                    values[key] = 0;
                }

                // A genuinely clean new voyage is not permanently locked.
                host = new M07ExtractionNightHost(
                    root.transform, () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                AdvanceToDockRollCall(host.ActiveView);
                host.ActiveView.LiangStayButton.onClick.Invoke();
                Assert.That(host.IsCompleted, Is.True);
                CompleteReturnVoyage(host.ActiveView);
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void M08SuccessorAppearingDuringM07DialogueCannotBeOverwritten()
        {
            var root = new GameObject("M07 late orphaned M08 fact");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.CargoCover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            M07ExtractionNightHost host = null;
            try
            {
                host = new M07ExtractionNightHost(
                    root.transform, () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                AdvanceToDockRollCall(view);

                // The UI was clean when opened, but another scene wrote a
                // downstream fact before the authoritative M07 settlement.
                values[M08DockTruthFacts.ShenRelationResponseKey] = 2;
                view.LiangStayButton.onClick.Invoke();
                Assert.That(host.ActiveView, Is.SameAs(view));
                Assert.That(host.IsCompleted, Is.False);
                Assert.That(read(M07ExtractionFacts.ConfirmedKey), Is.Zero);

                values[M08DockTruthFacts.ShenRelationResponseKey] = 0;
                view.LiangStayButton.onClick.Invoke();
                Assert.That(host.IsCompleted, Is.True);
                CompleteReturnVoyage(host.ActiveView);
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void OldExtractionViewCannotCommitAfterIdenticalNewLanding()
        {
            var root = new GameObject("M07 stale roll-call view");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.CargoCover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M07ExtractionNightHost host = null;
            try
            {
                host = new M07ExtractionNightHost(
                    root.transform, () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var oldView = host.ActiveView;
                AdvanceToDockRollCall(oldView);
                int originalSequence = read(M05LandingFacts.ArrivalSequenceKey);

                Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(write),
                    Is.True);
                SeedVerifiedM06(values, M06RescuePlan.CargoCover);
                Assert.That(read(M05LandingFacts.ArrivalSequenceKey),
                    Is.GreaterThan(originalSequence));

                oldView.LiangStayButton.onClick.Invoke();
                Assert.That(read(M07ExtractionFacts.ConfirmedKey), Is.Zero);
                Assert.That(host.ActiveView, Is.SameAs(oldView));

                host.Dispose();
                host = new M07ExtractionNightHost(
                    root.transform, () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                AdvanceToDockRollCall(host.ActiveView);
                host.ActiveView.LiangStayButton.onClick.Invoke();
                Assert.That(host.IsCompleted, Is.True);
                CompleteReturnVoyage(host.ActiveView);
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void MinerShutdownEndToEndPersistsRollCallOnceAndBlocksReopen()
        {
            var root = new GameObject("M07 host miner shutdown");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.MinerShutdown);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M07ExtractionNightHost host = null;
            M07ExtractionNightHost duplicate = null;
            try
            {
                host = new M07ExtractionNightHost(
                    root.transform, () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                var routeCanvas = view.Panel.GetComponentInParent<Canvas>();
                RpgFrameCapture.CaptureStoryCanvas(routeCanvas, "m07-extraction-night-route");
                AdvanceToDockRollCall(view);
                RpgFrameCapture.CaptureStoryCanvas(routeCanvas, "m07-extraction-night-roll-call");
                view.LiangStayButton.onClick.Invoke();

                Assert.That(host.IsCompleted, Is.True);
                Assert.That(host.ActiveView, Is.SameAs(view));
                Assert.That(host.IsReturnVoyageCompleted, Is.False);
                CompleteReturnVoyage(view);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.IsReturnVoyageCompleted, Is.True);
                Assert.That(read(M07ExtractionFacts.ReturnVoyageKey), Is.EqualTo(2));
                Assert.That(M07ExtractionFacts.TryRead(
                    read, out M07ExtractionRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.ExecutedRoute, Is.EqualTo(M07ExecutedRoute.MinerShutdown));
                Assert.That(saved.Value.LowerLevelEvacuatedCount, Is.EqualTo(500));
                Assert.That(saved.Value.BoardedFirstBatchCount, Is.EqualTo(300));
                Assert.That(saved.Value.TaoJiRescued, Is.True);

                duplicate = new M07ExtractionNightHost(
                    root.transform, () => true, () => true, read, write);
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
        public void RollCallReplacementDuringFirstRouteWriteRejectsOldPayload()
        {
            AssertRollCallReplacementRejectsOldPayload(replaceDuringRead: false);
        }

        [Test]
        public void RollCallReplacementDuringConfirmationReadRejectsOldPayload()
        {
            AssertRollCallReplacementRejectsOldPayload(replaceDuringRead: true);
        }

        private static void AssertRollCallReplacementRejectsOldPayload(bool replaceDuringRead)
        {
            var root = new GameObject("M07 roll-call callback replaces the arrival");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.CargoCover);
            Func<string, int> rawRead = Reader(values);
            Action<string, int> rawWrite = (key, value) => values[key] = value;
            M07ExtractionNightHost host = null;
            M07ExtractionNightView oldView = null, replacementView = null;
            Dictionary<string, int> replacementFacts = null;
            bool armed = false, observeOldWrites = true;
            int staleWrites = 0;
            int originalArrival = rawRead(M05LandingFacts.ArrivalSequenceKey);
            // Identical facts on the read path could otherwise pass the old
            // session's consistency checks even though this is a new arrival.
            var replacementPlan = replaceDuringRead ? M06RescuePlan.CargoCover : M06RescuePlan.MinerShutdown;

            void OpenReplacement()
            {
                armed = false;
                Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(rawWrite), Is.True);
                SeedVerifiedM06(values, replacementPlan);
                Assert.That(rawRead(M05LandingFacts.ArrivalSequenceKey), Is.GreaterThan(originalArrival));
                oldView.Dispose();
                Assert.That(host.TryOpen(), Is.True);
                replacementView = host.ActiveView;
                Assert.That(replacementView, Is.Not.Null.And.Not.SameAs(oldView));
                replacementFacts = new Dictionary<string, int>(values);
            }

            int Read(string key)
            {
                int value = rawRead(key);
                if (armed && replaceDuringRead && key == M07ExtractionFacts.ConfirmedKey)
                    OpenReplacement();
                // The retired reader returns its old snapshot to the caller.
                return value;
            }

            void Write(string key, int value)
            {
                if (observeOldWrites && replacementView != null)
                    staleWrites++;
                rawWrite(key, value);
                if (armed && !replaceDuringRead && key == M07ExtractionFacts.ExecutedRouteKey)
                    OpenReplacement();
            }

            try
            {
                host = new M07ExtractionNightHost(root.transform, () => true, () => true, Read, Write);
                Assert.That(host.TryOpen(), Is.True);
                oldView = host.ActiveView;
                AdvanceToDockRollCall(oldView);
                Assert.That(oldView.LiangStayButton.interactable, Is.True);

                armed = true;
                oldView.LiangStayButton.onClick.Invoke();

                Assert.That(replacementView, Is.Not.Null);
                Assert.That(staleWrites, Is.Zero, "The old choice must not write into the replacement arrival.");
                Assert.That(values, Is.EquivalentTo(replacementFacts));
                Assert.That(rawRead(M07ExtractionFacts.ConfirmedKey), Is.Zero);
                Assert.That(oldView.Session.Stage, Is.EqualTo(M07ExtractionStage.DockRollCall));
                Assert.That(host.ActiveView, Is.SameAs(replacementView));
                Assert.That(replacementView.IsDisposed, Is.False);

                observeOldWrites = false;
                AdvanceToDockRollCall(replacementView);
                replacementView.LiangStayButton.onClick.Invoke();
                CompleteReturnVoyage(replacementView);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(M07ExtractionFacts.TryRead(rawRead, out M07ExtractionRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.ExecutedRoute, Is.EqualTo(replaceDuringRead
                    ? M07ExecutedRoute.CargoCover : M07ExecutedRoute.MinerShutdown));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InterruptedWriteAndCommitThenThrowRecoverWithoutDuplicateWrites()
        {
            var root = new GameObject("M07 host retry");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.OfficialHandover);
            Func<string, int> read = Reader(values);
            int preCommitFails = 0;
            int confirmCommits = 0;
            Action<string, int> unstable = (k, v) =>
            {
                if (k == M07ExtractionFacts.LiangChoiceKey && preCommitFails++ == 0)
                    throw new InvalidOperationException("Interrupted before confirm");
                values[k] = v;
                if (k == M07ExtractionFacts.ConfirmedKey && v == 1 && ++confirmCommits == 1)
                    throw new InvalidOperationException("Lost ack after confirm");
            };
            M07ExtractionNightHost host = null;
            try
            {
                host = new M07ExtractionNightHost(
                    root.transform, () => true, () => false, read, unstable);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                AdvanceToDockRollCall(view);

                Assert.Throws<InvalidOperationException>(() =>
                    view.LiangPersuadeButton.onClick.Invoke());
                Assert.That(host.IsCompleted, Is.False);
                Assert.That(host.ActiveView, Is.Not.Null);

                Assert.Throws<InvalidOperationException>(() =>
                    view.LiangPersuadeButton.onClick.Invoke());
                Assert.That(host.IsCompleted, Is.True);
                Assert.That(confirmCommits, Is.EqualTo(1));

                view.LiangPersuadeButton.onClick.Invoke();
                Assert.That(confirmCommits, Is.EqualTo(1));
                CompleteReturnVoyage(view);
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CompetingValidRollCallWithSameChoicesButDifferentBoardingCannotCloseScene()
        {
            var root = new GameObject("M07 competing roll call");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.OfficialHandover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M07ExtractionNightHost host = null;
            try
            {
                host = new M07ExtractionNightHost(
                    root.transform, () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                AdvanceToDockRollCall(view);
                Assert.That(host.Session.BoardedFirstBatchCount, Is.EqualTo(300));

                // A separate scene has already committed a *valid* M07
                // record with the same Liang/Yida answers but only 200
                // people boarded. The old host checked only those answers
                // and silently retired this 300-person roll call.
                Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(
                    read, out M07ExtractionNightSession other), Is.True);
                other.ExecuteRoute(blockedInField: false, boardedFirstBatchCount: 200);
                other.AdvanceTunnelOpening();
                other.ResolveRusConfrontation(
                    M07RusFate.Arrested, M07LedgerState.Preserved);
                other.AdvanceReturnLettersCheck();
                Assert.That(other.TryCompleteDockRollCall(
                    M07LiangChoice.StayOnIsland,
                    M07YidaChoice.HandToInspector,
                    taoJiRescued: true, read, write), Is.True);
                Assert.That(host.IsCompleted, Is.True);

                view.LiangStayButton.onClick.Invoke();
                Assert.That(host.ActiveView, Is.SameAs(view),
                    "Different verified boarding counts must not be acknowledged as one event.");
                Assert.That(host.Session.Stage, Is.EqualTo(M07ExtractionStage.DockRollCall));
                Assert.That(host.Session.CompletedRecord.HasValue, Is.False);
                Assert.That(M07ExtractionFacts.TryRead(
                    read, out M07ExtractionRecord? persisted), Is.True);
                Assert.That(persisted.HasValue, Is.True);
                Assert.That(persisted.Value.BoardedFirstBatchCount, Is.EqualTo(200));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReadinessWithdrawalAtRollCallBlocksWriteUntilReadyAgain()
        {
            var root = new GameObject("M07 host readiness");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.CargoCover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            bool ready = true;
            M07ExtractionNightHost host = null;
            try
            {
                host = new M07ExtractionNightHost(
                    root.transform, () => ready, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                AdvanceToDockRollCall(view);

                ready = false;
                ReadCurrentDialogue(view);
                view.LiangForceButton.onClick.Invoke();
                ReadCurrentDialogue(view);
                view.LiangForcePersistButton.onClick.Invoke();
                ReadCurrentDialogue(view);
                view.AdvanceButton.onClick.Invoke();
                Assert.That(host.IsCompleted, Is.False);
                Assert.That(host.ActiveView, Is.Not.Null);
                Assert.That(view.IsLiangForceResultVisible, Is.True, "A failed readiness check must leave the force consequence available for retry.");

                ready = true;
                view.AdvanceButton.onClick.Invoke();
                Assert.That(host.IsCompleted, Is.True);
                CompleteReturnVoyage(host.ActiveView);
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReadinessCallbackClosingHostCannotOpenExtraction()
        {
            var root = new GameObject("M07 readiness closes opening");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.OfficialHandover);
            M07ExtractionNightHost host = null;
            try
            {
                host = new M07ExtractionNightHost(root.transform, () =>
                {
                    host.Dispose();
                    return true;
                }, () => true, Reader(values), (k, v) => values[k] = v);
                Assert.That(host.TryOpen(), Is.False);
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.IsCompleted, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReadinessCallbackClosingHostCannotSettleRollCall()
        {
            AssertSceneCallbackClosingHostCannotSettleRollCall(false);
        }

        [Test]
        public void TaoJiCallbackClosingHostCannotSettleRollCall()
        {
            AssertSceneCallbackClosingHostCannotSettleRollCall(true);
        }

        private static void AssertSceneCallbackClosingHostCannotSettleRollCall(bool closeOnTaoJi)
        {
            var root = new GameObject("M07 scene callback closes settlement");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.OfficialHandover);
            M07ExtractionNightHost host = null;
            bool closeOnRead = false;
            int writes = 0;
            try
            {
                host = new M07ExtractionNightHost(root.transform, () =>
                {
                    if (closeOnRead && !closeOnTaoJi) host.Dispose();
                    return true;
                }, () =>
                {
                    if (closeOnRead && closeOnTaoJi) host.Dispose();
                    return true;
                }, Reader(values), (k, v) =>
                {
                    writes++;
                    values[k] = v;
                });
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                AdvanceToDockRollCall(view);
                var stayButton = view.LiangStayButton;
                closeOnRead = true;
                Assert.DoesNotThrow(() => stayButton.onClick.Invoke());
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.IsCompleted, Is.False);
                Assert.That(writes, Is.Zero);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DisposalCleansUpViewAndIgnoresStaleDockRollCallClicks()
        {
            var root = new GameObject("M07 host dispose");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.OfficialHandover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M07ExtractionNightHost host = null;
            try
            {
                host = new M07ExtractionNightHost(
                    root.transform, () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                AdvanceToDockRollCall(view);
                var stayBtn = view.LiangStayButton;

                host.Dispose();
                stayBtn.onClick.Invoke();
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.IsCompleted, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DestroyedCanvasReleasesHostAndAllowsFreshExtraction()
        {
            var root = new GameObject("M07 host destroyed canvas");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.OfficialHandover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            M07ExtractionNightHost host = null;
            try
            {
                host = new M07ExtractionNightHost(
                    root.transform, () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                M07ExtractionNightView oldView = host.ActiveView;
                Canvas canvas = oldView.Panel.GetComponentInParent<Canvas>();
                Assert.That(canvas, Is.Not.Null);
                UnityEngine.Object.DestroyImmediate(canvas.gameObject);

                Assert.That(oldView.IsDisposed, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.TryOpen(), Is.True);
                Assert.That(host.ActiveView, Is.Not.Null);
                Assert.That(host.ActiveView, Is.Not.SameAs(oldView));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DestroyedParentDisposesActiveViewAndFailsClosedOnReopen()
        {
            var root = new GameObject("M07 host destroyed parent");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.CargoCover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            M07ExtractionNightHost host = null;
            try
            {
                host = new M07ExtractionNightHost(
                    root.transform, () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                M07ExtractionNightView oldView = host.ActiveView;
                UnityEngine.Object.DestroyImmediate(root);

                Assert.That(oldView.IsDisposed, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.TryOpen(), Is.False);
            }
            finally
            {
                host?.Dispose();
                if (root != null)
                    UnityEngine.Object.DestroyImmediate(root);
            }
        }

    }
}
