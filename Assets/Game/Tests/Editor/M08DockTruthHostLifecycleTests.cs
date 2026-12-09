using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class M08DockTruthHostLifecycleTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedConfirmedWorkshop(Dictionary<string, int> values)
        {
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;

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
                new M06ReunionRecord(M06RescuePlan.OfficialHandover, true,
                    M06LetterDeliveryOutcome.NotCarried, true), read, write), Is.True);
            Assert.That(M07ExtractionFacts.TryRecord(
                new M07ExtractionRecord(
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
        }

        [Test]
        public void ExternalViewDisposalAllowsCleanReopenAndResponsePersistence()
        {
            var root = new GameObject("M08 dock host external dispose");
            var values = new Dictionary<string, int>();
            SeedConfirmedWorkshop(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M08DockTruthHost host = null;
            try
            {
                host = new M08DockTruthHost(root.transform, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var firstView = host.ActiveView;
                Assert.That(firstView, Is.Not.Null);

                firstView.Dispose();
                Assert.That(firstView.IsDisposed, Is.True);
                Assert.That(host.ActiveView, Is.Null);

                Assert.That(host.TryOpen(), Is.True);
                var reopenedView = host.ActiveView;
                Assert.That(reopenedView, Is.Not.Null);
                Assert.That(reopenedView, Is.Not.SameAs(firstView));

                reopenedView.HearButton.onClick.Invoke();
                reopenedView.FirstResponseButton.onClick.Invoke();
                reopenedView.FinishButton.onClick.Invoke();
                Assert.That(host.HasRecordedResponse, Is.True);
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DestroyedViewCanvasTreatsViewAsDisposedAndAllowsCleanReopen()
        {
            var root = new GameObject("M08 dock host canvas destroy");
            var values = new Dictionary<string, int>();
            SeedConfirmedWorkshop(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M08DockTruthHost host = null;
            try
            {
                host = new M08DockTruthHost(root.transform, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var firstView = host.ActiveView;
                Assert.That(firstView, Is.Not.Null);

                UnityEngine.Object.DestroyImmediate(firstView.Panel.parent.gameObject);
                Assert.That(firstView.IsDisposed, Is.True);
                Assert.That(host.ActiveView, Is.Null);

                Assert.That(host.TryOpen(), Is.True);
                var reopenedView = host.ActiveView;
                Assert.That(reopenedView, Is.Not.Null);

                reopenedView.HearButton.onClick.Invoke();
                reopenedView.SecondResponseButton.onClick.Invoke();
                reopenedView.FinishButton.onClick.Invoke();
                Assert.That(host.HasRecordedResponse, Is.True);
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void VoyageReplacementDuringPresenceCannotOpenStaleDockDialogue()
        {
            AssertVoyageReplacementDuringEligibilityCannotOpenStaleDockDialogue(fromFactReader: false);
        }

        [Test]
        public void VoyageReplacementDuringFactReadCannotOpenStaleDockDialogue()
        {
            AssertVoyageReplacementDuringEligibilityCannotOpenStaleDockDialogue(fromFactReader: true);
        }

        private static void AssertVoyageReplacementDuringEligibilityCannotOpenStaleDockDialogue(bool fromFactReader)
        {
            var root = new GameObject("M08 stale dock dialogue opening");
            var values = new Dictionary<string, int>();
            SeedConfirmedWorkshop(values);
            var read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            int oldArrival = read(M05LandingFacts.ArrivalSequenceKey);
            M08DockTruthHost host = null;
            bool replaced = false;
            Action replay = () =>
            {
                if (replaced) return;
                replaced = true;
                Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(write), Is.True);
                SeedConfirmedWorkshop(values);
            };
            try
            {
                host = new M08DockTruthHost(root.transform, () =>
                {
                    if (!fromFactReader) replay();
                    return true;
                }, key =>
                {
                    if (fromFactReader && key == M08DockTruthFacts.ConfirmedKey)
                        replay();
                    return read(key);
                }, write);
                Assert.That(host.TryOpen(), Is.False);
                Assert.That(replaced, Is.True);
                Assert.That(read(M05LandingFacts.ArrivalSequenceKey), Is.GreaterThan(oldArrival));
                Assert.That(root.transform.childCount, Is.Zero);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.HasRecordedResponse, Is.False);

                // A fresh interaction on the replacement voyage is permitted.
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                Assert.That(view, Is.Not.Null);
                view.HearButton.onClick.Invoke();
                view.SecondResponseButton.onClick.Invoke();
                view.FinishButton.onClick.Invoke();
                Assert.That(host.HasRecordedResponse, Is.True);
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DestroyedParentFailsClosedOnTryOpenWithoutThrowing()
        {
            var root = new GameObject("M08 dock host parent destroy");
            var values = new Dictionary<string, int>();
            SeedConfirmedWorkshop(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M08DockTruthHost host = null;
            try
            {
                host = new M08DockTruthHost(root.transform, () => true, read, write);
                UnityEngine.Object.DestroyImmediate(root);
                root = null;

                Assert.That(host.TryOpen(), Is.False);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.HasRecordedResponse, Is.False);
            }
            finally
            {
                host?.Dispose();
                if (root != null) UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
