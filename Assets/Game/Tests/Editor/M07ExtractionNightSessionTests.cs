using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    public sealed class M07ExtractionNightSessionTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedVerifiedM06(
            Dictionary<string, int> values,
            M06RescuePlan plan,
            M05LetterDecision? letterDecision = M05LetterDecision.TakePacket,
            int readyRescueBerths = 10,
            int receiverVesselReadyBerths = 0)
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
                new M05LandingReport(3, readyRescueBerths, true, true,
                    receiverVesselReadyBerths), read, write), Is.True);

            var letterOutcome = M06LetterDeliveryOutcome.NotCarried;
            if (letterDecision.HasValue)
            {
                Assert.That(M05LettersFacts.TryRecord(letterDecision.Value, read, write), Is.True);
                if (letterDecision.Value == M05LetterDecision.TakePacket)
                {
                    letterOutcome = M06LetterDeliveryOutcome.DeliveredWithPending;
            foreach (M06FamilyLetterRecipient recipient in new[]
            {
                M06FamilyLetterRecipient.TaoJi,
                M06FamilyLetterRecipient.LedgerMiner,
                M06FamilyLetterRecipient.PendingMiner
            })
                Assert.That(M06FamilyLetterDeliveryFacts.TryRecord(
                    recipient, read, write), Is.True);
                }
            }

            Assert.That(M06RescuePlanFacts.TryRecord(
                new M06ReunionRecord(plan, true, letterOutcome, true), read, write), Is.True);
        }

        private static M07ExtractionNightSession AtDock(Dictionary<string, int> values)
        {
            Func<string, int> read = Reader(values);
            Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(
                read, out M07ExtractionNightSession session), Is.True);
            session.ExecuteRoute(false, 30);
            session.AdvanceTunnelOpening();
            session.ResolveRusConfrontation(M07RusFate.Fled, M07LedgerState.Preserved);
            session.AdvanceReturnLettersCheck();
            Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.DockRollCall));
            return session;
        }

        [Test]
        public void SavedSessionReadsAggregateAdditionalBerthsFromTheVerifiedLanding()
        {
            var extra = new Dictionary<string, int>();
            SeedVerifiedM06(extra, M06RescuePlan.CargoCover, readyRescueBerths: 10);
            Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(
                Reader(extra), out M07ExtractionNightSession extraSession), Is.True);
            Assert.That(extraSession.DockCapacity.IsKnown, Is.True);
            Assert.That(extraSession.DockCapacity.PlannedFirstBatchBerths, Is.EqualTo(8));
            Assert.That(extraSession.DockCapacity.ReadyBerths, Is.EqualTo(10));
            Assert.That(extraSession.DockCapacity.AdditionalBerths, Is.EqualTo(2));
            Assert.That(extraSession.DockCapacity.BerthShortfall, Is.Zero);
            Assert.That(extraSession.DockCapacity.CanAssignAdditionalBerth(0), Is.True);
            Assert.That(extraSession.DockCapacity.CanAssignAdditionalBerth(1), Is.True);
            Assert.That(extraSession.DockCapacity.CanAssignAdditionalBerth(2), Is.False);
            Assert.That(extraSession.DockCapacity.RemainingAdditionalBerths(1), Is.EqualTo(1));

            var fullyReserved = new Dictionary<string, int>();
            SeedVerifiedM06(fullyReserved, M06RescuePlan.CargoCover, readyRescueBerths: 8);
            Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(
                Reader(fullyReserved), out M07ExtractionNightSession fullSession), Is.True);
            Assert.That(fullSession.DockCapacity.IsKnown, Is.True);
            Assert.That(fullSession.DockCapacity.AdditionalBerths, Is.Zero);
            Assert.That(fullSession.DockCapacity.BerthShortfall, Is.Zero);
            Assert.That(fullSession.DockCapacity.CanAssignAdditionalBerth(0), Is.False);

            var shortfall = new Dictionary<string, int>();
            SeedVerifiedM06(shortfall, M06RescuePlan.CargoCover, readyRescueBerths: 6);
            Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(
                Reader(shortfall), out M07ExtractionNightSession shortfallSession), Is.True);
            Assert.That(shortfallSession.DockCapacity.IsKnown, Is.True);
            Assert.That(shortfallSession.DockCapacity.AdditionalBerths, Is.Zero);
            Assert.That(shortfallSession.DockCapacity.BerthShortfall, Is.EqualTo(2));
            Assert.That(shortfallSession.DockCapacity.CanAssignAdditionalBerth(0), Is.False);
        }

        [Test]
        public void SavedSessionReadsSplitPlayerAndReceiverVesselCapacity()
        {
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.CargoCover,
                readyRescueBerths: 4, receiverVesselReadyBerths: 6);
            Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(
                Reader(values), out M07ExtractionNightSession session), Is.True);
            Assert.That(session.DockCapacity.IsKnown, Is.True);
            Assert.That(session.DockCapacity.ReadyBerths, Is.EqualTo(4));
            Assert.That(session.DockCapacity.ReceiverVesselBerths, Is.EqualTo(6));
            Assert.That(session.DockCapacity.TotalReadyBerths, Is.EqualTo(10));
            Assert.That(session.DockCapacity.AdditionalBerths, Is.EqualTo(2));
            Assert.That(session.DockCapacity.CanAssignTaoJiToPlayerVessel, Is.True);
            Assert.That(session.DockCapacity.CanAssignTaoJiToReceiverVessel, Is.True);
            Assert.That(session.DockCapacity.HasMultipleTaoJiVesselAssignments, Is.True);
        }

        [Test]
        public void NamedBoardingChoicesConsumeOnlyVerifiedAdditionalBerths()
        {
            var noSpare = new Dictionary<string, int>();
            SeedVerifiedM06(noSpare, M06RescuePlan.CargoCover,
                M05LetterDecision.LeaveForNextBoat, readyRescueBerths: 8);
            Func<string, int> noSpareRead = Reader(noSpare);
            Action<string, int> noSpareWrite = (key, value) => noSpare[key] = value;
            M07ExtractionNightSession full = AtDock(noSpare);

            Assert.That(full.CanTakeYidaAlong, Is.False);
            Assert.That(full.CanBoardLiang(M07YidaChoice.LeaveBehind), Is.False);
            Assert.That(full.TryCompleteDockRollCall(
                M07LiangChoice.PersuadedToLeave, M07YidaChoice.LeaveBehind,
                false, noSpareRead, noSpareWrite), Is.False,
                "A full reserve cannot be bypassed by persuasion.");
            Assert.That(full.TryCompleteDockRollCall(
                M07LiangChoice.ForcedToBoard, M07YidaChoice.LeaveBehind,
                false, noSpareRead, noSpareWrite), Is.False,
                "A full reserve cannot be bypassed by force.");
            Assert.That(full.TryCompleteDockRollCall(
                M07LiangChoice.StayOnIsland, M07YidaChoice.LeaveBehind,
                false, noSpareRead, noSpareWrite), Is.True,
                "The factual roll call can still close without extra passengers.");

            var oneSpare = new Dictionary<string, int>();
            SeedVerifiedM06(oneSpare, M06RescuePlan.CargoCover,
                M05LetterDecision.LeaveForNextBoat, readyRescueBerths: 9);
            Func<string, int> oneSpareRead = Reader(oneSpare);
            Action<string, int> oneSpareWrite = (key, value) => oneSpare[key] = value;
            M07ExtractionNightSession one = AtDock(oneSpare);

            Assert.That(one.CanTakeYidaAlong, Is.True);
            Assert.That(one.CanBoardLiang(M07YidaChoice.TakeAlong), Is.False,
                "Yida consumes the only additional berth before Liang is considered.");
            Assert.That(one.CanBoardLiang(M07YidaChoice.LeaveBehind), Is.True);
            Assert.That(one.TryCompleteDockRollCall(
                M07LiangChoice.ForcedToBoard, M07YidaChoice.TakeAlong,
                false, oneSpareRead, oneSpareWrite), Is.False);
            Assert.That(one.TryCompleteDockRollCall(
                M07LiangChoice.ForcedToBoard, M07YidaChoice.LeaveBehind,
                false, oneSpareRead, oneSpareWrite), Is.True);

            var twoSpare = new Dictionary<string, int>();
            SeedVerifiedM06(twoSpare, M06RescuePlan.CargoCover,
                M05LetterDecision.LeaveForNextBoat, readyRescueBerths: 10);
            Func<string, int> twoSpareRead = Reader(twoSpare);
            Action<string, int> twoSpareWrite = (key, value) => twoSpare[key] = value;
            M07ExtractionNightSession two = AtDock(twoSpare);

            Assert.That(two.DockCapacity.AdditionalBerths, Is.EqualTo(2));
            Assert.That(two.CanBoardLiang(M07YidaChoice.TakeAlong), Is.True);
            Assert.That(two.TryCompleteDockRollCall(
                M07LiangChoice.ForcedToBoard, M07YidaChoice.TakeAlong,
                false, twoSpareRead, twoSpareWrite), Is.True,
                "Two verified extra berths permit Yida and Liang to board together.");
        }

        [Test]
        public void OldDockRollCallCannotSettleIdenticalNewVoyage()
        {
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.CargoCover,
                M05LetterDecision.LeaveForNextBoat);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(
                read, out var oldSession), Is.True);
            oldSession.ExecuteRoute(false, 30);
            oldSession.AdvanceTunnelOpening();
            oldSession.ResolveRusConfrontation(
                M07RusFate.Arrested, M07LedgerState.Preserved);
            oldSession.AdvanceReturnLettersCheck();
            int originalSequence = read(M05LandingFacts.ArrivalSequenceKey);

            Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(write),
                Is.True);
            Assert.That(oldSession.TryCompleteDockRollCall(
                M07LiangChoice.StayOnIsland, M07YidaChoice.HandToInspector,
                false, read, write), Is.False);
            SeedVerifiedM06(values, M06RescuePlan.CargoCover,
                M05LetterDecision.LeaveForNextBoat);
            Assert.That(read(M05LandingFacts.ArrivalSequenceKey),
                Is.GreaterThan(originalSequence));

            int staleWrites = 0;
            Assert.That(oldSession.TryCompleteDockRollCall(
                M07LiangChoice.StayOnIsland, M07YidaChoice.HandToInspector,
                false, read, (k, v) => { staleWrites++; values[k] = v; }), Is.False);
            Assert.That(staleWrites, Is.Zero);
            Assert.That(read(M07ExtractionFacts.ConfirmedKey), Is.Zero);
            Assert.That(oldSession.Stage, Is.EqualTo(M07ExtractionStage.DockRollCall));

            Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(
                read, out var current), Is.True);
            current.ExecuteRoute(false, 30);
            current.AdvanceTunnelOpening();
            current.ResolveRusConfrontation(
                M07RusFate.Arrested, M07LedgerState.Preserved);
            current.AdvanceReturnLettersCheck();
            Assert.That(current.TryCompleteDockRollCall(
                M07LiangChoice.StayOnIsland, M07YidaChoice.HandToInspector,
                false, read, write), Is.True);
            Assert.That(M07ExtractionFacts.TryRead(
                read, out M07ExtractionRecord? saved), Is.True);
            Assert.That(saved.HasValue, Is.True);
            Assert.That(saved.Value.BoardedFirstBatchCount, Is.EqualTo(30));
            Assert.That(oldSession.TryCompleteDockRollCall(
                M07LiangChoice.StayOnIsland, M07YidaChoice.HandToInspector,
                false, read, write), Is.False);
        }

        [Test]
        public void UnscoutedPlanPaysOneExtraRouteCostAndStillSavesAValidNight()
        {
            foreach (M06RescuePlan plan in new[]
            {
                M06RescuePlan.OfficialHandover,
                M06RescuePlan.CargoCover,
                M06RescuePlan.MinerShutdown,
                M06RescuePlan.ForceBreakout
            })
            {
                foreach (int scouting in new[]
                {
                    M06MineCampReconFacts.PlanScoutingUnknown,
                    M06MineCampReconFacts.PlanScouted,
                    M06MineCampReconFacts.PlanUnscouted
                })
                {
                    var values = new Dictionary<string, int>();
                    SeedVerifiedM06(values, plan, M05LetterDecision.TakePacket);
                    values[M06MineCampReconFacts.PlanScoutingKey] = scouting;
                    Func<string, int> read = Reader(values);
                    Action<string, int> write = (k, v) => values[k] = v;

                    Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                    bool unscouted = scouting == M06MineCampReconFacts.PlanUnscouted;
                    Assert.That(session.PlanUnscouted, Is.EqualTo(unscouted),
                        "Only a plan M06 marked unscouted pays extra; old saves (0) pay nothing more.");

                    session.ExecuteRoute(blockedInField: false, boardedFirstBatchCount: 30);
                    M07RouteCostFlags expected = M07ExtractionFacts.RequiredCostForPlan(plan);
                    if (unscouted)
                        expected |= M07ExtractionFacts.UnscoutedCostForPlan(plan);
                    Assert.That(session.RouteCosts, Is.EqualTo(expected), $"{plan} scouting={scouting}");
                    Assert.That(M07ExtractionFacts.UnscoutedCostForPlan(plan) &
                        M07ExtractionFacts.RequiredCostForPlan(plan), Is.EqualTo(M07RouteCostFlags.None),
                        "The extra cost is always a cost the plan would not pay anyway.");

                    session.AdvanceTunnelOpening();
                    session.ResolveRusConfrontation(M07RusFate.Fled, M07LedgerState.Preserved);
                    session.AdvanceReturnLettersCheck();
                    Assert.That(session.TryCompleteDockRollCall(
                        M07LiangChoice.StayOnIsland,
                        M07YidaChoice.HandToInspector,
                        taoJiRescued: true,
                        read, write), Is.True);
                    Assert.That(M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? saved), Is.True);
                    Assert.That(saved.HasValue, Is.True);
                    Assert.That(saved.Value.RouteCosts, Is.EqualTo(expected));
                }
            }
        }

        [Test]
        public void MinerShutdownPlaysOldZhangFarewellSeparatesFiveHundredFromBoardedAndPersists()
        {
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.MinerShutdown, M05LetterDecision.TakePacket);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            Assert.Throws<ArgumentOutOfRangeException>(() => session.ExecuteRoute(false, 500));

            session.ExecuteRoute(blockedInField: false, boardedFirstBatchCount: 300);
            Assert.That(session.PumpState, Is.EqualTo(M07PumpShutdownState.SafelyStoppedThreeHours));
            Assert.That(session.LowerLevelEvacuatedCount, Is.EqualTo(500));
            Assert.That(session.OldZhangFarewellSpoken, Is.True);
            Assert.That(session.RouteCosts, Is.EqualTo(M07RouteCostFlags.PumpOverhaulShiftCost));

            session.AdvanceTunnelOpening();
            Assert.That(session.TunnelGateOpened, Is.True);

            session.ResolveRusConfrontation(M07RusFate.Arrested, M07LedgerState.PartiallyBurned);
            Assert.That(session.AccountabilityPreserved, Is.True);
            Assert.That(session.FormatRollCallRosterSource(zh: true), Does.Contain("伊蕾监察副本"));

            session.AdvanceReturnLettersCheck();
            Assert.That(session.ReturnLettersCollected, Is.True);

            Assert.That(session.TryCompleteDockRollCall(
                M07LiangChoice.StayOnIsland,
                M07YidaChoice.HandToInspector,
                taoJiRescued: true,
                read, write), Is.True);

            // The record commits at the roll call; the voyage home follows.
            Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
            Assert.That(session.VoyagePage, Is.EqualTo(M07ReturnVoyagePage.CastOff));
            Assert.That(session.XiaoqiAnsweredByNumberSeventyTwo, Is.True);
            Assert.That(M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? saved), Is.True);
            Assert.That(saved.HasValue, Is.True);
            Assert.That(saved.Value.ExecutedRoute, Is.EqualTo(M07ExecutedRoute.MinerShutdown));
            Assert.That(saved.Value.BoardedFirstBatchCount, Is.EqualTo(300));
            Assert.That(saved.Value.LowerLevelEvacuatedCount, Is.EqualTo(500));
            Assert.That(read(M07ExtractionFacts.ReturnVoyageKey), Is.Zero);

            session.AdvanceReturnVoyagePage();
            session.AdvanceReturnVoyagePage();
            session.AdvanceReturnVoyagePage();
            Assert.That(session.VoyagePage, Is.EqualTo(M07ReturnVoyagePage.Roster));
            Assert.That(session.TryCompleteReturnVoyage(read, write), Is.True);
            Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.Completed));
            Assert.That(read(M07ExtractionFacts.ReturnVoyageKey), Is.EqualTo(2));
        }

        [Test]
        public void NonShutdownRouteNeverTriggersPumpStopAndUnseenLettersProduceNoReplies()
        {
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.CargoCover, letterDecision: M05LetterDecision.LeaveForNextBoat);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            Assert.That(session.HasReturnLetters, Is.False);

            session.ExecuteRoute(blockedInField: false, boardedFirstBatchCount: 220);
            Assert.That(session.PumpState, Is.EqualTo(M07PumpShutdownState.KeptRunning));
            Assert.That(session.LowerLevelEvacuatedCount, Is.Zero);
            Assert.That(session.OldZhangFarewellSpoken, Is.False);

            session.AdvanceTunnelOpening();
            session.ResolveRusConfrontation(M07RusFate.Fled, M07LedgerState.Preserved);
            Assert.That(session.FormatRollCallRosterSource(zh: true), Does.Contain("转运名册原件"));

            session.AdvanceReturnLettersCheck();
            Assert.That(session.ReturnLettersCollected, Is.False);

            Assert.That(session.TryCompleteDockRollCall(
                M07LiangChoice.ForcedToBoard,
                M07YidaChoice.TakeAlong,
                taoJiRescued: true,
                read, write), Is.True);
            Assert.That(session.CompletedRecord.Value.StrainsShenRelation, Is.True);
        }

        [Test]
        public void MissingTaoJiAtTheGangwayIgnoresAStaleReceiverVesselSelection()
        {
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.CargoCover,
                readyRescueBerths: 0, receiverVesselReadyBerths: 3);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;

            Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(read,
                out M07ExtractionNightSession session), Is.True);
            session.ExecuteRoute(blockedInField: false, boardedFirstBatchCount: 220);
            session.AdvanceTunnelOpening();
            session.ResolveRusConfrontation(M07RusFate.Fled, M07LedgerState.Preserved);
            session.AdvanceReturnLettersCheck();

            Assert.That(session.TryCompleteDockRollCall(
                M07LiangChoice.StayOnIsland,
                M07YidaChoice.LeaveBehind,
                taoJiRescued: false,
                read, write,
                M07TaoJiVesselAssignment.ReceiverVessel), Is.True);
            Assert.That(M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? saved), Is.True);
            Assert.That(saved.HasValue, Is.True);
            Assert.That(saved.Value.TaoJiRescued, Is.False);
            Assert.That(saved.Value.TaoJiVesselAssignment,
                Is.EqualTo(M07TaoJiVesselAssignment.NotBoarded));
        }

        [Test]
        public void TaoJiWaitingForNextRunSurvivesNonBoardedNormalization()
        {
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.CargoCover,
                readyRescueBerths: 6, receiverVesselReadyBerths: 0);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;

            Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(read,
                out M07ExtractionNightSession session), Is.True);
            Assert.That(session.DockCapacity.HasWaitingTaoJiOption, Is.True);
            session.ExecuteRoute(blockedInField: false, boardedFirstBatchCount: 220);
            session.AdvanceTunnelOpening();
            session.ResolveRusConfrontation(M07RusFate.Fled, M07LedgerState.Preserved);
            session.AdvanceReturnLettersCheck();

            Assert.That(session.TryCompleteDockRollCall(
                M07LiangChoice.StayOnIsland,
                M07YidaChoice.LeaveBehind,
                taoJiRescued: false,
                read, write,
                M07TaoJiVesselAssignment.WaitingNextRun), Is.True);
            Assert.That(M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? saved), Is.True);
            Assert.That(saved.HasValue, Is.True);
            Assert.That(saved.Value.TaoJiRescued, Is.False);
            Assert.That(saved.Value.TaoJiVesselAssignment,
                Is.EqualTo(M07TaoJiVesselAssignment.WaitingNextRun));
        }

        [Test]
        public void BlockedPlanPivotsToFallbackWithStackedCostsAndRetryableSave()
        {
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.ForceBreakout, letterDecision: null);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            session.ExecuteRoute(blockedInField: true, boardedFirstBatchCount: 160);
            Assert.That(session.ExecutedRoute, Is.EqualTo(M07ExecutedRoute.FallbackOfficialHandover));
            Assert.That(session.RouteCosts.HasFlag(M07RouteCostFlags.PierRepairAndInjuryCost), Is.True);
            Assert.That(session.RouteCosts.HasFlag(M07RouteCostFlags.FallbackTransferCost), Is.True);
            Assert.That(session.OldZhangFarewellSpoken, Is.False);

            session.AdvanceTunnelOpening();
            session.ResolveRusConfrontation(M07RusFate.LostContract, M07LedgerState.PartiallyBurned);
            session.AdvanceReturnLettersCheck();

            int failOnce = 0;
            Assert.Throws<InvalidOperationException>(() =>
                session.TryCompleteDockRollCall(
                    M07LiangChoice.PersuadedToLeave,
                    M07YidaChoice.LeaveBehind,
                    taoJiRescued: true,
                    read, (k, v) =>
                    {
                        if (k == M07ExtractionFacts.LiangChoiceKey && failOnce++ == 0)
                            throw new InvalidOperationException("Interrupted M07 save");
                        write(k, v);
                    }));
            Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.DockRollCall));

            Assert.That(session.TryCompleteDockRollCall(
                M07LiangChoice.PersuadedToLeave,
                M07YidaChoice.LeaveBehind,
                taoJiRescued: true,
                read, write), Is.True);
            Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
        }
    }
}
