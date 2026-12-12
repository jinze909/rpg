using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class M11ReverseRescueHostLifecycleTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedThroughM10(Dictionary<string, int> values)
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
            values[M02OfficialDockFacts.LivingRegistrationStampedKey] = 1;
            Assert.That(M09BerthTableFacts.TryRecord(new M09BerthTableRecord(
                totalBerths: 20,
                pendingNames: 23,
                M09BerthExchangeFlags.HanQiaoCivilianVoyage,
                qiDebtDisclosedHere: false,
                shenReconciled: false), read, write), Is.True);
            Assert.That(M10AssemblyFacts.TryRecord(new M10AssemblyRecord(
                worldNoticeThreeObserved: true,
                M10RosterAccuracy.VerifiedFirstPass,
                M10BattleReportSource.CarriedFromM02,
                M10HanLedgerUse.PublishDraft,
                M10SupplyContractStatus.SignedFullCoverage,
                leverageWeakenedByRC02: false,
                coversRC05MountainFamilies: false,
                bellTowerSeizureHeard: true), read, write), Is.True);
        }


        [Test]
        public void NestedPartyOpeningKeepsOriginalRescueAndCommitsOnce()
        {
            var root = new GameObject("M11 nested party opening");
            var values = new Dictionary<string, int>();
            SeedThroughM10(values);
            M11ReverseRescueHost host = null;
            bool attempted = false, nestedOpened = true;
            int confirms = 0;
            try
            {
                host = new M11ReverseRescueHost(root.transform, () => true,
                    () =>
                    {
                        if (!attempted)
                        {
                            attempted = true;
                            nestedOpened = host.TryOpen();
                        }
                        return false;
                    }, () => false, Reader(values), (k, v) =>
                    {
                        values[k] = v;
                        if (k == M11ReverseRescueFacts.ConfirmedKey && v == 1)
                            confirms++;
                    });
                Assert.That(host.TryOpen(), Is.True);
                Assert.That(attempted, Is.True);
                Assert.That(nestedOpened, Is.False);
                var view = host.ActiveView;
                Assert.That(view, Is.Not.Null);
                view.ReliefPassButton.onClick.Invoke();
                view.CoverReturneesButton.onClick.Invoke();
                view.FallbackArtisansButton.onClick.Invoke();
                view.ConfirmRescueButton.onClick.Invoke();
                Assert.That(host.IsCompleted, Is.True);
                Assert.That(confirms, Is.EqualTo(1));
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void OpeningExceptionReleasesRescueReservation()
        {
            var root = new GameObject("M11 opening retry");
            var values = new Dictionary<string, int>();
            SeedThroughM10(values);
            M11ReverseRescueHost host = null;
            bool fail = true;
            try
            {
                host = new M11ReverseRescueHost(root.transform, () => true,
                    () =>
                    {
                        if (fail) throw new InvalidOperationException("Party read interrupted");
                        return false;
                    }, () => false, Reader(values), (k, v) => values[k] = v);
                Assert.Throws<InvalidOperationException>(() => host.TryOpen());
                Assert.That(host.ActiveView, Is.Null);
                fail = false;
                Assert.That(host.TryOpen(), Is.True);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RetirementDuringPartyReadCannotPublishRescue()
        {
            var root = new GameObject("M11 retired opening");
            var values = new Dictionary<string, int>();
            SeedThroughM10(values);
            M11ReverseRescueHost host = null;
            try
            {
                host = new M11ReverseRescueHost(root.transform, () => true,
                    () => { host.Dispose(); return false; }, () => false,
                    Reader(values), (k, v) => values[k] = v);
                Assert.That(host.TryOpen(), Is.False);
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.Session, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RetirementDuringFinalPartyProofCannotWriteRescueFacts()
        {
            var root = new GameObject("M11 retired during final proof");
            var values = new Dictionary<string, int>();
            SeedThroughM10(values);
            M11ReverseRescueHost host = null;
            bool retire = false;
            int writes = 0;
            try
            {
                host = new M11ReverseRescueHost(root.transform, () => true,
                    () => false, () =>
                    {
                        if (retire) host.Dispose();
                        return false;
                    }, Reader(values), (k, v) => { writes++; values[k] = v; });
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                view.ReliefPassButton.onClick.Invoke();
                view.CoverReturneesButton.onClick.Invoke();
                view.FallbackArtisansButton.onClick.Invoke();
                retire = true;
                Assert.DoesNotThrow(() => view.ConfirmRescueButton.onClick.Invoke());
                Assert.That(host.IsDisposed, Is.True);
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
        public void RetirementDuringRescueFactValidationCannotWrite()
        {
            var root = new GameObject("M11 retired during fact validation");
            var values = new Dictionary<string, int>();
            SeedThroughM10(values);
            var read = Reader(values);
            M11ReverseRescueHost host = null;
            bool armed = false, retired = false;
            int writes = 0;
            try
            {
                host = new M11ReverseRescueHost(root.transform, () => true,
                    () => false, () => false, key =>
                    {
                        if (armed && !retired && key == M11ReverseRescueFacts.ConfirmedKey)
                        {
                            retired = true;
                            host.Dispose();
                        }
                        return read(key);
                    }, (k, v) => { writes++; values[k] = v; });
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                var original = host.Session;
                view.ReliefPassButton.onClick.Invoke();
                view.CoverReturneesButton.onClick.Invoke();
                view.FallbackArtisansButton.onClick.Invoke();
                armed = true;
                Assert.DoesNotThrow(() => view.ConfirmRescueButton.onClick.Invoke());
                Assert.That(retired, Is.True);
                Assert.That(writes, Is.Zero);
                Assert.That(original.IsCompleted, Is.False);
                Assert.That(M11ReverseRescueFacts.HasAnyPersistedFacts(read), Is.False);
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void VoyageReplayDuringFirstRescueWriteCannotPublishOldOutcome()
        {
            VoyageReplayDuringRescueWriteCannotPublishOldOutcome(false);
        }

        [Test]
        public void VoyageReplayDuringConfirmationWriteCannotPublishOldOutcome()
        {
            VoyageReplayDuringRescueWriteCannotPublishOldOutcome(true);
        }

        private void VoyageReplayDuringRescueWriteCannotPublishOldOutcome(bool duringConfirmation)
        {
            var root = new GameObject("M11 replay during rescue write");
            var values = new Dictionary<string, int>();
            SeedThroughM10(values);
            var read = Reader(values);
            int originalArrival = read(M05LandingFacts.ArrivalSequenceKey);
            M11ReverseRescueHost host = null;
            bool replayed = false;
            int writes = 0;
            try
            {
                host = new M11ReverseRescueHost(root.transform, () => true,
                    () => false, () => false, read, (k, v) =>
                    {
                        writes++;
                        values[k] = v;
                        if (!replayed && k == (duringConfirmation
                            ? M11ReverseRescueFacts.ConfirmedKey
                            : M11ReverseRescueFacts.RescueProviderKey))
                        {
                            replayed = true;
                            Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(
                                (key, value) => values[key] = value), Is.True);
                            SeedThroughM10(values);
                        }
                    });
                Assert.That(host.TryOpen(), Is.True);
                var oldView = host.ActiveView;
                var oldSession = host.Session;
                oldView.ReliefPassButton.onClick.Invoke();
                oldView.CoverReturneesButton.onClick.Invoke();
                oldView.FallbackArtisansButton.onClick.Invoke();
                Assert.DoesNotThrow(() => oldView.ConfirmRescueButton.onClick.Invoke());
                Assert.That(replayed, Is.True);
                Assert.That(read(M05LandingFacts.ArrivalSequenceKey), Is.GreaterThan(originalArrival));
                Assert.That(writes, Is.EqualTo(duringConfirmation ? 9 : 1));
                Assert.That(oldSession.IsCompleted, Is.False);
                Assert.That(M11ReverseRescueFacts.HasAnyPersistedFacts(read), Is.False);
                oldView.Dispose();
                Assert.That(host.TryOpen(), Is.True);
                var freshView = host.ActiveView;
                freshView.ReliefPassButton.onClick.Invoke();
                freshView.CoverReturneesButton.onClick.Invoke();
                freshView.FallbackArtisansButton.onClick.Invoke();
                freshView.ConfirmRescueButton.onClick.Invoke();
                Assert.That(host.IsCompleted, Is.True);
                Assert.That(oldSession.IsCompleted, Is.False);
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ExternalViewDisposalClearsActiveViewAndAllowsCleanReopen()
        {
            var root = new GameObject("M11 lifecycle external dispose");
            var values = new Dictionary<string, int>();
            SeedThroughM10(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M11ReverseRescueHost host = null;
            try
            {
                host = new M11ReverseRescueHost(root.transform, () => true, () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var firstView = host.ActiveView;
                Assert.That(firstView, Is.Not.Null);
                Assert.That(firstView.IsDisposed, Is.False);

                firstView.Dispose();
                Assert.That(firstView.IsDisposed, Is.True);
                Assert.That(host.ActiveView, Is.Null);

                Assert.That(host.TryOpen(), Is.True);
                Assert.That(host.ActiveView, Is.Not.Null);
                Assert.That(host.ActiveView, Is.Not.SameAs(firstView));
                Assert.That(host.ActiveView.IsDisposed, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DestroyedCanvasMarksViewDisposedAndAllowsHostReopen()
        {
            var root = new GameObject("M11 lifecycle destroyed canvas");
            var values = new Dictionary<string, int>();
            SeedThroughM10(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M11ReverseRescueHost host = null;
            try
            {
                host = new M11ReverseRescueHost(root.transform, () => true, () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var firstView = host.ActiveView;
                Assert.That(firstView, Is.Not.Null);

                UnityEngine.Object.DestroyImmediate(firstView.Panel.parent.gameObject);
                Assert.That(firstView.IsDisposed, Is.True);
                Assert.That(host.ActiveView, Is.Null);

                Assert.That(host.TryOpen(), Is.True);
                Assert.That(host.ActiveView, Is.Not.Null);
                Assert.That(host.ActiveView, Is.Not.SameAs(firstView));
                Assert.That(host.ActiveView.IsDisposed, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DestroyedParentFailsClosedWithoutThrowingOnTryOpen()
        {
            var root = new GameObject("M11 lifecycle destroyed parent");
            var values = new Dictionary<string, int>();
            SeedThroughM10(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M11ReverseRescueHost host = null;
            try
            {
                host = new M11ReverseRescueHost(root.transform, () => true, () => true, () => true, read, write);
                UnityEngine.Object.DestroyImmediate(root);
                root = null;

                bool opened = false;
                Assert.DoesNotThrow(() => opened = host.TryOpen());
                Assert.That(opened, Is.False);
                Assert.That(host.ActiveView, Is.Null);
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
