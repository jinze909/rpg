using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RC01ChenYanHostLifecycleTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedM08RosterCasesAvailable(Dictionary<string, int> values)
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
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);
        }

        [Test]
        public void ExternalViewDisposalClearsActiveViewAndAllowsCleanReopen()
        {
            var root = new GameObject("RC01 lifecycle external dispose");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            RC01ChenYanHost host = null;
            try
            {
                host = new RC01ChenYanHost(root.transform, () => true, read, write);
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
        public void RegistrationAnswersRemainBoundToTheOriginalFerryArrival()
        {
            var root = new GameObject("RC01 registration arrival guard");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            bool atFerry = true;
            RC01ChenYanHost host = null;
            try
            {
                host = new RC01ChenYanHost(root.transform, () => atFerry, read, write);
                Assert.That(host.TryOpen(), Is.True);
                RC01ChenYanSession session = host.Session;

                Assert.That(session.TryObserveClue(RC01FerryClues.WristScar), Is.True);
                Assert.That(session.TryObserveClue(RC01FerryClues.DoughHumTune), Is.True);
                Assert.That(session.TryObserveClue(RC01FerryClues.BlankShrineTablet), Is.True);
                Assert.That(session.TryConfrontAtFerry(), Is.True);
                Assert.That(session.TryTalkToLinSu(), Is.True);
                Assert.That(session.TryTalkToQiuniang(), Is.True);
                Assert.That(session.TrySelectOutcome(RC01ChenYanOutcome.RestoreLivingName), Is.True);
                Assert.That(session.TrySettleRosterEntry(
                    RC01ChenYanOutcome.RestoreLivingName, read, write), Is.False);
                Assert.That(session.Stage, Is.EqualTo(RC01InvestigationStage.AwaitingRegistration));

                Assert.That(host.TryRecordHouseholdConsent(
                    RC01Household.LinSu, RC01ChenYanOutcome.RestoreLivingName, true), Is.True);
                Assert.That(values[RC01ChenYanFacts.LinSuRestoreConsentKey], Is.EqualTo(1));

                atFerry = false;
                Assert.That(host.TryRecordHouseholdConsent(
                    RC01Household.Qiuniang, RC01ChenYanOutcome.RestoreLivingName, true), Is.False);
                Assert.That(values.ContainsKey(RC01ChenYanFacts.QiuniangRestoreConsentKey), Is.False);

                atFerry = true;
                int originalArrival = read(M05LandingFacts.ArrivalSequenceKey);
                values[M05LandingFacts.ArrivalSequenceKey] = originalArrival + 1;
                Assert.That(host.TryRecordAuthorityApproval(
                    RC01ChenYanOutcome.RestoreLivingName, RC01Registrar.YiLei), Is.False);
                Assert.That(values.ContainsKey(RC01ChenYanFacts.AuthorityRestoreApprovalKey), Is.False);
                Assert.That(host.HasRequiredRegistrationApprovals(), Is.False);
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
            var root = new GameObject("RC01 lifecycle destroyed canvas");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            RC01ChenYanHost host = null;
            try
            {
                host = new RC01ChenYanHost(root.transform, () => true, read, write);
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
            var root = new GameObject("RC01 lifecycle destroyed parent");
            var values = new Dictionary<string, int>();
            SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            RC01ChenYanHost host = null;
            try
            {
                host = new RC01ChenYanHost(root.transform, () => true, read, write);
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
