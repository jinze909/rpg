using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class ReturnVoyageGateLedgerAndFinaleTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedThroughM07WithoutReturnVoyage(Dictionary<string, int> values)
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
        }

        private static void SeedM08AndM09(Dictionary<string, int> values)
        {
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            var winch = new M08FirstWinchOrderSession();
            Assert.That(winch.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
            Assert.That(winch.TryAcquirePart(M08WinchPart.DockCable), Is.True);
            Assert.That(winch.TryAssemble(), Is.True);
            Assert.That(winch.TryTightenCable(), Is.True);
            Assert.That(winch.TryTestLift(), Is.True);
            Assert.That(M08WorkshopDepositFacts.TryConfirm(winch, read, write), Is.True);
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);
            values[M02OfficialDockFacts.LivingRegistrationStampedKey] = 1;
            Assert.That(M09BerthTableFacts.TryRecord(new M09BerthTableRecord(
                20, 23, M09BerthExchangeFlags.HanQiaoCivilianVoyage,
                false, false), read, write), Is.True);
            // The night crossing settles Ruiya after the table (M09-RUIYA-001).
            Assert.That(M09BerthTableFacts.TryRecordRuiyaOutcome(M09RuiyaOutcome.Rescued, read, write), Is.True);
        }

        [Test]
        public void StoryLedgerReportsBeforeM08UntilM07ReturnVoyageIsRecorded()
        {
            var values = new Dictionary<string, int>();
            SeedThroughM07WithoutReturnVoyage(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            Assert.That(ReturnStoryLedger.TryBuildSnapshot(read, out ReturnStoryProgressSnapshot beforeVoyage), Is.True);
            Assert.That(beforeVoyage.ActiveChapter, Is.EqualTo(ReturnMainChapter.BeforeM08));

            values[M07ExtractionFacts.ReturnVoyageKey] = 99;
            Assert.That(ReturnStoryLedger.TryBuildSnapshot(read, out ReturnStoryProgressSnapshot corruptVoyage), Is.True);
            Assert.That(corruptVoyage.ActiveChapter, Is.EqualTo(ReturnMainChapter.BeforeM08));

            values[M07ExtractionFacts.ReturnVoyageKey] = 0;
            Assert.That(M07ExtractionFacts.TryRecordReturnVoyage(read, write), Is.True);
            Assert.That(ReturnStoryLedger.TryBuildSnapshot(read, out ReturnStoryProgressSnapshot afterVoyage), Is.True);
            Assert.That(afterVoyage.ActiveChapter, Is.EqualTo(ReturnMainChapter.M08FirstWorldNotice));
        }

        [Test]
        public void HarborCommandHubSnapshotHoldsBeforeM08EvenWithM09UntilReturnVoyageIsRecorded()
        {
            var root = new GameObject("Return voyage gate ledger");
            var values = new Dictionary<string, int>();
            SeedThroughM07WithoutReturnVoyage(values);
            SeedM08AndM09(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            ReturnHarborCommandHubHost hub = null;
            try
            {
                hub = new ReturnHarborCommandHubHost(root.transform, read, write);

                Assert.That(hub.TryBuildProgressSnapshot(out ReturnStoryProgressSnapshot beforeVoyage), Is.True);
                Assert.That(beforeVoyage.ActiveChapter, Is.EqualTo(ReturnMainChapter.BeforeM08));

                Assert.That(M07ExtractionFacts.TryRecordReturnVoyage(read, write), Is.True);

                Assert.That(hub.TryBuildProgressSnapshot(out ReturnStoryProgressSnapshot afterVoyage), Is.True);
                Assert.That(afterVoyage.ActiveChapter, Is.EqualTo(ReturnMainChapter.M10Assembly));
            }
            finally
            {
                hub?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CommandHubCannotOpenFinaleBeforeM07ReturnVoyageEvenWithDownstreamFacts()
        {
            var root = new GameObject("Return voyage finale entry gate");
            var values = new Dictionary<string, int>();
            SeedThroughM07WithoutReturnVoyage(values);
            SeedM08AndM09(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            ReturnHarborCommandHubHost hub = null;
            try
            {
                hub = new ReturnHarborCommandHubHost(root.transform, read, write);

                Assert.That(hub.FinaleHub.EvaluateNextStage(), Is.EqualTo(ReturnFinaleStage.None));
                Assert.That(hub.TryOpenNextFinaleStage(), Is.False,
                    "A saved M09 berth table must not bypass the M07 return-voyage gate.");
                Assert.That(hub.FinaleHub.HasActiveHost, Is.False);

                values[M07ExtractionFacts.ReturnVoyageKey] = 99;
                Assert.That(hub.FinaleHub.EvaluateNextStage(), Is.EqualTo(ReturnFinaleStage.None));
                Assert.That(hub.TryOpenNextFinaleStage(), Is.False,
                    "A corrupt return-voyage value must fail closed at the command hub.");

                values[M07ExtractionFacts.ReturnVoyageKey] = 0;
                Assert.That(M07ExtractionFacts.TryRecordReturnVoyage(read, write), Is.True);
                Assert.That(hub.FinaleHub.EvaluateNextStage(), Is.EqualTo(ReturnFinaleStage.M10Assembly));
            }
            finally
            {
                hub?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

    }
}
