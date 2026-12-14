using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Shared seeds for the M09 split commit: the berth table confirms
    /// capacity first, and the east-shore crossing settles Ruiya afterwards.
    /// </summary>
    internal static class M09SplitCommitTestFacts
    {
        internal static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        // M04 departure, the fog crossing and an actual M05 landing, which
        // mints a new monotonic arrival sequence each time it is recorded.
        internal static void SeedLanding(Dictionary<string, int> values)
        {
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            var manifest = new M04DepartureManifest(
                M03VoyageChoice.QiQueMerchant, "Confirmed hull", "A Yuan",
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
                new M05LandingReport(3, 10, true, true), read, write), Is.True);
        }

        // M06 reunion, M07 extraction and its voyage home on the current landing.
        internal static void SeedExtraction(Dictionary<string, int> values,
            bool taoJiRescued = false)
        {
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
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
                taoJiRescued: taoJiRescued), read, write), Is.True);
            Assert.That(M07ExtractionFacts.TryRecordReturnVoyage(read, write), Is.True);
        }

        // Downstream chapter fixtures that book Han Qiao's civilian run
        // need the earlier M02 stamp, just like a new booking in play.
        internal static void SeedStampedHanQiaoTable(Func<string, int> read, Action<string, int> write)
        {
            write(M02OfficialDockFacts.LivingRegistrationStampedKey, 1);
            Assert.That(M09BerthTableFacts.TryRecord(new M09BerthTableRecord(
                20, 23, M09BerthExchangeFlags.HanQiaoCivilianVoyage,
                qiDebtDisclosedHere: false, shenReconciled: false), read, write), Is.True);
        }

        // The standard path: Qi Que's cargo voyage (debt disclosed here) and
        // the shipwright's extra berths fit all 23 names; Shen Li reconciled.
        internal static M09BerthTableRecord StandardTable =>
            new M09BerthTableRecord(
                23, 23,
                M09BerthExchangeFlags.QiQueCargoVoyage |
                M09BerthExchangeFlags.ShipwrightExtraBerths,
                qiDebtDisclosedHere: true,
                shenReconciled: true);

        // M07 extraction and a confirmed berth table on the current landing,
        // with Ruiya still unsettled.
        internal static void SeedTableOnCurrentLanding(Dictionary<string, int> values,
            bool taoJiRescued = false)
        {
            SeedExtraction(values, taoJiRescued);
            Assert.That(M09BerthTableFacts.TryRecord(StandardTable, Reader(values),
                (key, value) => values[key] = value), Is.True);
        }

        // A fresh landing through a confirmed berth table, Ruiya unsettled.
        internal static void SeedConfirmedTable(Dictionary<string, int> values,
            bool taoJiRescued = false)
        {
            SeedLanding(values);
            SeedTableOnCurrentLanding(values, taoJiRescued);
        }
    }

    public sealed class M09RuiyaSplitCommitTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return M09SplitCommitTestFacts.Reader(values);
        }

        // M08's workshop deposit and first world notice, which precede M09.
        private static void SeedM08(Dictionary<string, int> values)
        {
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            var winch = new M08FirstWinchOrderSession();
            Assert.That(winch.TryAcquirePart(M08WinchPart.ScrapGear), Is.True);
            Assert.That(winch.TryAcquirePart(M08WinchPart.DockCable), Is.True);
            Assert.That(winch.TryAssemble(), Is.True);
            Assert.That(winch.TryTightenCable(), Is.True);
            Assert.That(winch.TryTestLift(), Is.True);
            Assert.That(M08WorkshopDepositFacts.TryConfirm(winch, read, write), Is.True);
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);
        }

        private static void ReachJetty(M09EastShoreNightCrossingView view)
        {
            view.ListenOrProceedButton.onClick.Invoke();
            view.ListenOrProceedButton.onClick.Invoke();
            view.ListenOrProceedButton.onClick.Invoke();
        }

        private static M09EastShoreNightCrossingHost NewCrossing(
            Transform parent, Dictionary<string, int> values)
        {
            return new M09EastShoreNightCrossingHost(
                parent, () => true, () => 4, () => 2,
                _ => false, _ => true,
                Reader(values), (key, value) => values[key] = value);
        }

        // The pre-split writer signed Ruiya into the table record. This is
        // that formula, kept here only to build saves made before the split.
        private static int PreSplitSignature(M09BerthTableRecord record, int ruiya, int arrival)
        {
            unchecked
            {
                uint hash = 2166136261u;
                int[] signed =
                {
                    record.TotalBerths, record.PendingNames, (int)record.Exchanges, ruiya,
                    record.QiDebtDisclosedHere ? 1 : 0, record.ShenReconciled ? 1 : 0,
                    record.ShipwrightFeePaid ? 1 : 0, arrival
                };
                foreach (int value in signed)
                {
                    for (int shift = 0; shift < 32; shift += 8)
                    {
                        hash ^= (byte)(value >> shift);
                        hash *= 16777619u;
                    }
                }
                int signature = (int)hash;
                return signature == 0 ? 1 : signature;
            }
        }

        private static void WritePreSplitTable(Dictionary<string, int> values,
            M09BerthTableRecord record, M09RuiyaOutcome ruiya, bool signedIntent)
        {
            values[M09BerthTableFacts.PendingSignatureKey] = signedIntent
                ? PreSplitSignature(record, (int)ruiya,
                    Reader(values)(M05LandingFacts.ArrivalSequenceKey))
                : 0;
            values[M09BerthTableFacts.ConfirmedKey] = 0;
            values[M09BerthTableFacts.TotalBerthsKey] = record.TotalBerths;
            values[M09BerthTableFacts.PendingNamesKey] = record.PendingNames;
            values[M09BerthTableFacts.ExchangesKey] = (int)record.Exchanges;
            values[M09BerthTableFacts.RuiyaOutcomeKey] = (int)ruiya;
            values[M09BerthTableFacts.QiDebtDisclosedKey] = record.QiDebtDisclosedHere ? 1 : 0;
            values[M09BerthTableFacts.ShenReconciledKey] = record.ShenReconciled ? 1 : 0;
            values[M09BerthTableFacts.ShipwrightFeePaidKey] = record.ShipwrightFeePaid ? 1 : 0;
            values[M09BerthTableFacts.ConfirmedKey] = 1;
        }

        [Test]
        public void BerthTableCommitsCapacityWithoutRuiyaWhichThenReadsAsDeferred()
        {
            var values = new Dictionary<string, int>();
            M09SplitCommitTestFacts.SeedLanding(values);
            M09SplitCommitTestFacts.SeedExtraction(values);
            SeedM08(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;

            var session = new M09BerthTableSession();
            Assert.That(session.TryNegotiateExchange(M09BerthExchangeFlags.QiQueCargoVoyage, 3), Is.True);
            Assert.That(session.TryNegotiateExchange(M09BerthExchangeFlags.ShipwrightExtraBerths, 2), Is.True);
            Assert.That(session.TrySettleBerthTable(read, write), Is.True);

            Assert.That(M09BerthTableFacts.TryRead(read, out M09BerthTableRecord? table), Is.True);
            Assert.That(table.HasValue, Is.True);
            Assert.That(table.Value.TotalBerths, Is.EqualTo(23));
            Assert.That(values.ContainsKey(M09BerthTableFacts.RuiyaOutcomeKey), Is.False,
                "The table never writes Ruiya's outcome.");
            Assert.That(M09BerthTableFacts.TryReadRuiyaOutcome(read, out M09RuiyaOutcome? settled), Is.True);
            Assert.That(settled, Is.Null);
            Assert.That(M09BerthTableFacts.ReadRuiyaOutcomeOrDeferred(read),
                Is.EqualTo(M09RuiyaOutcome.Deferred));
            Assert.That(values.ContainsKey(M09BerthTableFacts.RuiyaOutcomeKey), Is.False,
                "Reading the default must not write it.");

            // The midgame flow is complete without the optional crossing.
            var root = new GameObject("M09 split commit midgame");
            try
            {
                using (var flow = new ReturnMidgameFlowHost(
                    root.transform, new ReturnMidgameFlowContext(), read, write))
                {
                    Assert.That(flow.EvaluateNextRequiredStage(),
                        Is.EqualTo(ReturnMidgameStage.ReadyForActThree));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void MidgameBerthTableOpensWithoutAnyRuiyaSceneInput()
        {
            var values = new Dictionary<string, int>();
            M09SplitCommitTestFacts.SeedLanding(values);
            M09SplitCommitTestFacts.SeedExtraction(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            SeedM08(values);

            var root = new GameObject("M09 split commit table without Ruiya");
            try
            {
                var context = new ReturnMidgameFlowContext
                {
                    AtSecondBatchTable = () => true,
                    ShenLiPresentAtTable = () => true,
                    BaseBerths = () => 18,
                    PendingNames = () => 23
                };
                using (var flow = new ReturnMidgameFlowHost(root.transform, context, read, write))
                {
                    Assert.That(flow.TryOpenNextRequiredStage(), Is.True);
                    var table = flow.ActiveBerthTableHost;
                    Assert.That(table, Is.Not.Null);
                    M09BerthTableHostTests.AdvanceBerthOpeningForTableChecks(table.ActiveView);
                    table.ActiveView.QiQueButton.onClick.Invoke();
                    table.ActiveView.ShipwrightButton.onClick.Invoke();
                    table.ActiveView.SettleButton.onClick.Invoke();
                    Assert.That(table.HasRecordedTable, Is.True);
                    Assert.That(read(M09BerthTableFacts.RuiyaOutcomeKey), Is.Zero);
                    Assert.That(flow.TryOpenNextRequiredStage(), Is.False);
                    Assert.That(flow.CurrentStage, Is.EqualTo(ReturnMidgameStage.ReadyForActThree));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CrossingOpensOnlyAfterConfirmedTableWhileRuiyaIsUnsettled()
        {
            var root = new GameObject("M09 split commit crossing gate");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            M09EastShoreNightCrossingHost host = null;
            try
            {
                // No table yet: the crossing cannot settle Ruiya beside nothing.
                M09SplitCommitTestFacts.SeedLanding(values);
                M09SplitCommitTestFacts.SeedExtraction(values);
                Assert.That(M09BerthTableFacts.CanRecordRuiyaOutcome(read), Is.False);
                host = NewCrossing(root.transform, values);
                Assert.That(host.TryOpen(), Is.False);
                host.Dispose();

                // A torn (unconfirmed) table does not open it either.
                Assert.Throws<InvalidOperationException>(() =>
                    M09BerthTableFacts.TryRecord(
                        M09SplitCommitTestFacts.StandardTable, read, (key, value) =>
                        {
                            values[key] = value;
                            if (key == M09BerthTableFacts.TotalBerthsKey)
                                throw new InvalidOperationException("Torn table");
                        }));
                Assert.That(M09BerthTableFacts.CanRecordRuiyaOutcome(read), Is.False);
                host = NewCrossing(root.transform, values);
                Assert.That(host.TryOpen(), Is.False);
                host.Dispose();

                // The confirmed table opens it while Ruiya is unset.
                Assert.That(M09BerthTableFacts.TryRecord(
                    M09SplitCommitTestFacts.StandardTable, read,
                    (key, value) => values[key] = value), Is.True);
                Assert.That(M09BerthTableFacts.CanRecordRuiyaOutcome(read), Is.True);
                host = NewCrossing(root.transform, values);
                Assert.That(host.TryOpen(), Is.True);
                host.Dispose();

                // Any M10 fact closes the crossing window.
                values[M10AssemblyFacts.ConfirmedKey] = 1;
                Assert.That(M09BerthTableFacts.CanRecordRuiyaOutcome(read), Is.False);
                host = NewCrossing(root.transform, values);
                Assert.That(host.TryOpen(), Is.False);
                host.Dispose();
                values.Remove(M10AssemblyFacts.ConfirmedKey);

                // Once settled, Ruiya is never settled again.
                Assert.That(M09BerthTableFacts.TryRecordRuiyaOutcome(
                    M09RuiyaOutcome.Deferred, read, (key, value) => values[key] = value), Is.True);
                Assert.That(M09BerthTableFacts.CanRecordRuiyaOutcome(read), Is.False);
                Assert.That(M09BerthTableFacts.TryRecordRuiyaOutcome(
                    M09RuiyaOutcome.Rescued, read, (key, value) => values[key] = value), Is.False);
                Assert.That(read(M09BerthTableFacts.RuiyaOutcomeKey),
                    Is.EqualTo((int)M09RuiyaOutcome.Deferred));
                host = NewCrossing(root.transform, values);
                Assert.That(host.TryOpen(), Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CrossingWritesRuiyaOutcomeIntoTheM09Facts()
        {
            var root = new GameObject("M09 split commit crossing write");
            var values = new Dictionary<string, int>();
            M09SplitCommitTestFacts.SeedConfirmedTable(values);
            Func<string, int> read = Reader(values);
            M09EastShoreNightCrossingHost host = null;
            try
            {
                host = NewCrossing(root.transform, values);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                ReachJetty(view);
                view.RiskOrRefuseButton.onClick.Invoke();
                view.FinishButton.onClick.Invoke();

                Assert.That(host.IsCommitted, Is.True);
                Assert.That(host.CommittedOutcome, Is.EqualTo(M09RuiyaOutcome.NotRescued));
                Assert.That(read(M09BerthTableFacts.RuiyaOutcomeKey),
                    Is.EqualTo((int)M09RuiyaOutcome.NotRescued));
                Assert.That(M09BerthTableFacts.TryReadRuiyaOutcome(read, out M09RuiyaOutcome? saved), Is.True);
                Assert.That(saved, Is.EqualTo(M09RuiyaOutcome.NotRescued));
                // Settling Ruiya leaves the table record intact.
                Assert.That(M09BerthTableFacts.TryRead(read, out M09BerthTableRecord? table), Is.True);
                Assert.That(table.HasValue, Is.True);
                Assert.That(table.Value.TotalBerths, Is.EqualTo(23));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DeclinedSceneCommitWritesNoRuiyaOutcome()
        {
            var root = new GameObject("M09 split commit declined crossing");
            var values = new Dictionary<string, int>();
            M09SplitCommitTestFacts.SeedConfirmedTable(values);
            bool accept = false;
            M09EastShoreNightCrossingHost host = null;
            try
            {
                host = new M09EastShoreNightCrossingHost(
                    root.transform, () => true, () => 4, () => 2,
                    _ => false, _ => accept,
                    Reader(values), (key, value) => values[key] = value);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                ReachJetty(view);
                view.DeferButton.onClick.Invoke();
                Assert.Throws<InvalidOperationException>(() => view.FinishButton.onClick.Invoke());
                Assert.That(values.ContainsKey(M09BerthTableFacts.RuiyaOutcomeKey), Is.False);
                Assert.That(host.IsCommitted, Is.False);

                accept = true;
                view.FinishButton.onClick.Invoke();
                Assert.That(host.IsCommitted, Is.True);
                Assert.That(Reader(values)(M09BerthTableFacts.RuiyaOutcomeKey),
                    Is.EqualTo((int)M09RuiyaOutcome.Deferred));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void M13ReadsRuiyaFromTheCrossingAndDefaultsToDeferred()
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Assert.That(M13CompanionPresence.Read(read).RuiyaOutcome, Is.Null,
                "No M09 table: Ruiya is unknown, not deferred.");

            M09SplitCommitTestFacts.SeedConfirmedTable(values);
            var before = new Dictionary<string, int>(values);
            M13CompanionPresence unsettled = M13CompanionPresence.Read(read);
            Assert.That(unsettled.RuiyaOutcome, Is.EqualTo(M09RuiyaOutcome.Deferred));
            Assert.That(unsettled.RuiyaRescued, Is.False);
            CollectionAssert.AreEquivalent(before, values, "Reading Ruiya writes nothing.");

            Assert.That(M09BerthTableFacts.TryRecordRuiyaOutcome(
                M09RuiyaOutcome.Rescued, read, (key, value) => values[key] = value), Is.True);
            M13CompanionPresence rescued = M13CompanionPresence.Read(read);
            Assert.That(rescued.RuiyaOutcome, Is.EqualTo(M09RuiyaOutcome.Rescued));
            Assert.That(rescued.RuiyaRescued, Is.True);

            // A corrupt outcome is unknown, never a rescue or a default.
            values[M09BerthTableFacts.RuiyaOutcomeKey] = 9;
            Assert.That(M13CompanionPresence.Read(read).RuiyaOutcome, Is.Null);
            Assert.That(M09BerthTableFacts.TryRead(read, out M09BerthTableRecord? corrupt), Is.True);
            Assert.That(corrupt, Is.Null);
        }

        [Test]
        public void ConfirmedHanQiaoTablesWithoutM02PapersStillOpenM10WithoutBackfill()
        {
            var values = new Dictionary<string, int>();
            M09SplitCommitTestFacts.SeedLanding(values);
            M09SplitCommitTestFacts.SeedExtraction(values);
            SeedM08(values);
            var read = Reader(values);
            var legacy = new M09BerthTableRecord(
                20, 23, M09BerthExchangeFlags.HanQiaoCivilianVoyage, false, false);

            void CheckReadback()
            {
                var before = new Dictionary<string, int>(values);
                Assert.That(read(M02OfficialDockFacts.LivingRegistrationStampedKey), Is.Zero);
                Assert.That(read(M02MissingReturnFacts.ApprovalKey), Is.Zero);
                Assert.That(M09BerthTableFacts.TryRead(read, out var saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.Exchanges, Is.EqualTo(legacy.Exchanges));
                Assert.That(saved.Value.TotalBerths, Is.EqualTo(legacy.TotalBerths));
                Assert.That(M10AssemblySession.TryCreateFromSavedFacts(read, out _), Is.True);
                Assert.That(values, Is.EquivalentTo(before));
            }

            // Current split layout, confirmed before the paper requirement.
            M09SplitCommitTestFacts.SeedStampedHanQiaoTable(read, (key, value) => values[key] = value);
            values.Remove(M02OfficialDockFacts.LivingRegistrationStampedKey);
            CheckReadback();

            // Both historical layouts signed Ruiya into the table or stored
            // her there before the intent signature existed.
            WritePreSplitTable(values, legacy, M09RuiyaOutcome.Rescued, signedIntent: true);
            CheckReadback();
            WritePreSplitTable(values, legacy, M09RuiyaOutcome.Rescued, signedIntent: false);
            CheckReadback();
        }

        [Test]
        public void PreSplitSavesWithRuiyaInTheTableStillRead()
        {
            var values = new Dictionary<string, int>();
            M09SplitCommitTestFacts.SeedLanding(values);
            M09SplitCommitTestFacts.SeedExtraction(values);
            Func<string, int> read = Reader(values);
            M09BerthTableRecord legacy = M09SplitCommitTestFacts.StandardTable;

            // Signed pre-split save.
            WritePreSplitTable(values, legacy, M09RuiyaOutcome.Rescued, signedIntent: true);
            Assert.That(M09BerthTableFacts.TryRead(read, out M09BerthTableRecord? signedSave), Is.True);
            Assert.That(signedSave.HasValue, Is.True);
            Assert.That(signedSave.Value.TotalBerths, Is.EqualTo(23));
            Assert.That(signedSave.Value.QiDebtDisclosedHere, Is.True);
            Assert.That(M09BerthTableFacts.TryReadRuiyaOutcome(read, out M09RuiyaOutcome? signedRuiya), Is.True);
            Assert.That(signedRuiya, Is.EqualTo(M09RuiyaOutcome.Rescued));
            Assert.That(M13CompanionPresence.Read(read).RuiyaOutcome, Is.EqualTo(M09RuiyaOutcome.Rescued));
            Assert.That(M09BerthTableFacts.CanRecordRuiyaOutcome(read), Is.False,
                "The crossing cannot settle Ruiya again on a pre-split save.");

            // The legacy signature still binds Ruiya: a changed outcome is torn.
            values[M09BerthTableFacts.RuiyaOutcomeKey] = (int)M09RuiyaOutcome.NotRescued;
            Assert.That(M09BerthTableFacts.TryRead(read, out M09BerthTableRecord? altered), Is.True);
            Assert.That(altered, Is.Null);
            Assert.That(M13CompanionPresence.Read(read).RuiyaOutcome, Is.Null);

            // Unsigned saves from before the intent key always carried Ruiya.
            WritePreSplitTable(values, legacy, M09RuiyaOutcome.Deferred, signedIntent: false);
            Assert.That(M09BerthTableFacts.TryRead(read, out M09BerthTableRecord? unsigned), Is.True);
            Assert.That(unsigned.HasValue, Is.True);
            Assert.That(M09BerthTableFacts.ReadRuiyaOutcomeOrDeferred(read),
                Is.EqualTo(M09RuiyaOutcome.Deferred));
            values[M09BerthTableFacts.RuiyaOutcomeKey] = 0;
            Assert.That(M09BerthTableFacts.TryRead(read, out M09BerthTableRecord? incomplete), Is.True);
            Assert.That(incomplete, Is.Null, "An unsigned table without Ruiya is not a pre-split save.");
        }

        [Test]
        public void StrayRuiyaOutcomeBlocksANewTableCommit()
        {
            var values = new Dictionary<string, int>();
            M09SplitCommitTestFacts.SeedLanding(values);
            M09SplitCommitTestFacts.SeedExtraction(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            M09BerthTableRecord table = M09SplitCommitTestFacts.StandardTable;

            // Torn split write after the signed intent, then a stray outcome.
            Assert.Throws<InvalidOperationException>(() =>
                M09BerthTableFacts.TryRecord(table, read, (key, value) =>
                {
                    write(key, value);
                    if (key == M09BerthTableFacts.PendingSignatureKey)
                        throw new InvalidOperationException("Torn just after intent");
                }));
            values[M09BerthTableFacts.RuiyaOutcomeKey] = (int)M09RuiyaOutcome.Rescued;
            Assert.That(M09BerthTableFacts.CanRecord(table, read), Is.False);
            Assert.That(M09BerthTableFacts.TryRecordRuiyaOutcome(
                M09RuiyaOutcome.Deferred, read, write), Is.False);
            values.Remove(M09BerthTableFacts.RuiyaOutcomeKey);
            Assert.That(M09BerthTableFacts.TryRecord(table, read, write), Is.True);
        }

        [Test]
        public void NewVoyageResetsClearTheCrossingOutcome()
        {
            var values = new Dictionary<string, int>();
            M09SplitCommitTestFacts.SeedConfirmedTable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            Assert.That(M09BerthTableFacts.TryRecordRuiyaOutcome(
                M09RuiyaOutcome.Rescued, read, write), Is.True);

            Assert.That(M09BerthTableFacts.TryResetForNewVoyage(write), Is.True);
            Assert.That(read(M09BerthTableFacts.RuiyaOutcomeKey), Is.Zero);
            Assert.That(M09BerthTableFacts.HasAnyPersistedFacts(read), Is.False);
            Assert.That(M09BerthTableFacts.CanRecordRuiyaOutcome(read), Is.False);
            Assert.That(M09BerthTableFacts.ReadRuiyaOutcomeOrDeferred(read), Is.Null);

            // The ledger and opening resets clear it through the same owner.
            Assert.That(M09BerthTableFacts.TryRecord(
                M09SplitCommitTestFacts.StandardTable, read, write), Is.True);
            Assert.That(M09BerthTableFacts.TryRecordRuiyaOutcome(
                M09RuiyaOutcome.NotRescued, read, write), Is.True);
            Assert.That(ReturnStoryLedger.TryResetAllDownstreamVoyageFacts(write), Is.True);
            Assert.That(read(M09BerthTableFacts.RuiyaOutcomeKey), Is.Zero);

            M09SplitCommitTestFacts.SeedTableOnCurrentLanding(values);
            Assert.That(M09BerthTableFacts.TryRecordRuiyaOutcome(
                M09RuiyaOutcome.Deferred, read, write), Is.True);
            Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(write), Is.True);
            Assert.That(read(M09BerthTableFacts.RuiyaOutcomeKey), Is.Zero);
        }
    }
}
