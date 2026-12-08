using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class M08FirstWorldNoticeOpeningTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int v) ? v : 0;
        }

        private static void SeedVerifiedM08Winch(Dictionary<string, int> values)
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
        }

        [Test]
        public void NestedDawnReaderCannotPublishAnotherDawnNotice()
        {
            AssertNestedReaderCannotPublishAnotherDawnNotice(fromFactReader: false);
        }

        [Test]
        public void NestedFactReaderCannotPublishAnotherDawnNotice()
        {
            AssertNestedReaderCannotPublishAnotherDawnNotice(fromFactReader: true);
        }

        private static void AssertNestedReaderCannotPublishAnotherDawnNotice(bool fromFactReader)
        {
            var root = new GameObject("M08 nested dawn notice opening");
            var values = new Dictionary<string, int>();
            SeedVerifiedM08Winch(values);
            var read = Reader(values);
            M08FirstWorldNoticeHost host = null;
            bool attempted = false;
            bool nestedOpened = false;
            Action attemptNested = () =>
            {
                if (attempted) return;
                attempted = true;
                nestedOpened = host.TryOpen();
            };
            try
            {
                host = new M08FirstWorldNoticeHost(root.transform, () =>
                {
                    if (!fromFactReader) attemptNested();
                    return true;
                }, key =>
                {
                    if (fromFactReader) attemptNested();
                    return read(key);
                }, (key, value) => values[key] = value);
                Assert.That(host.TryOpen(), Is.True);
                Assert.That(attempted, Is.True);
                Assert.That(nestedOpened, Is.False);
                Assert.That(root.transform.childCount, Is.EqualTo(1));
                Assert.That(host.ActiveView, Is.Not.Null);
                host.ActiveView.AcknowledgeButton.onClick.Invoke();
                Assert.That(host.NoticeRead, Is.True);
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DawnReaderCannotPublishAfterVoyageReplacement()
        {
            AssertDawnReaderCannotPublishAfterDisposalOrVoyageReplacement(dispose: false);
        }

        [Test]
        public void DawnReaderCannotPublishAfterDisposal()
        {
            AssertDawnReaderCannotPublishAfterDisposalOrVoyageReplacement(dispose: true);
        }

        private static void AssertDawnReaderCannotPublishAfterDisposalOrVoyageReplacement(bool dispose)
        {
            var root = new GameObject("M08 retired dawn notice opening");
            var values = new Dictionary<string, int>();
            SeedVerifiedM08Winch(values);
            var read = Reader(values);
            M08FirstWorldNoticeHost host = null;
            bool first = true;
            try
            {
                host = new M08FirstWorldNoticeHost(root.transform, () =>
                {
                    if (first)
                    {
                        first = false;
                        if (dispose) host.Dispose();
                        else
                        {
                            Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(
                                (key, value) => values[key] = value), Is.True);
                            SeedVerifiedM08Winch(values);
                        }
                    }
                    return true;
                }, read, (key, value) => values[key] = value);
                Assert.That(host.TryOpen(), Is.False);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(root.transform.childCount, Is.Zero);
                Assert.That(host.NoticeRead, Is.False);
                if (!dispose) Assert.That(host.TryOpen(), Is.True);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InterruptedDawnReaderReleasesOpeningReservation()
        {
            var root = new GameObject("M08 interrupted dawn notice opening");
            var values = new Dictionary<string, int>();
            SeedVerifiedM08Winch(values);
            M08FirstWorldNoticeHost host = null;
            bool first = true;
            try
            {
                host = new M08FirstWorldNoticeHost(root.transform, () =>
                {
                    if (first)
                    {
                        first = false;
                        throw new InvalidOperationException("Interrupted dawn observation");
                    }
                    return true;
                }, Reader(values), (key, value) => values[key] = value);
                Assert.Throws<InvalidOperationException>(() => host.TryOpen());
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(root.transform.childCount, Is.Zero);
                Assert.That(host.TryOpen(), Is.True);
                Assert.That(root.transform.childCount, Is.EqualTo(1));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
