using System;
using System.Collections.Generic;
using GamingIsLove.Makinom;
using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    public sealed class ST06TaoJiHomecomingTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        internal static void SeedM07(
            Dictionary<string, int> values,
            bool taoJiRescued,
            bool recordReturnVoyage = true,
            M07TaoJiVesselAssignment? taoJiVesselAssignment = null,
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
                new M05LandingReport(3, 10, true, true,
                    receiverVesselReadyBerths), read, write), Is.True);
            Assert.That(M06RescuePlanFacts.TryRecord(
                new M06ReunionRecord(
                    M06RescuePlan.OfficialHandover,
                    true,
                    M06LetterDeliveryOutcome.NotCarried,
                    true),
                read, write), Is.True);
            Assert.That(M07ExtractionFacts.TryRecord(
                new M07ExtractionRecord(
                    M07ExecutedRoute.OfficialHandover,
                    M07PumpShutdownState.KeptRunning,
                    M07RouteCostFlags.HarborSupplyDebt,
                    boardedFirstBatchCount: 300,
                    lowerLevelEvacuatedCount: 0,
                    M07RusFate.Arrested,
                    M07LedgerState.Preserved,
                    M07LiangChoice.StayOnIsland,
                    M07YidaChoice.HandToInspector,
                    taoJiRescued: taoJiRescued,
                    taoJiVesselAssignment: taoJiVesselAssignment),
                read, write), Is.True);
            if (recordReturnVoyage)
                Assert.That(M07ExtractionFacts.TryRecordReturnVoyage(read, write), Is.True);
        }

        [Test]
        public void HomecomingRequiresTaoJiRescuedInM07()
        {
            var values = new Dictionary<string, int>();
            SeedM07(values, taoJiRescued: false);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out var session), Is.False);
            Assert.That(session, Is.Null);
            Assert.That(ST06TaoJiHomecomingFacts.TryRecord(
                new ST06HomecomingRecord(
                    ST06ChairResolution.RefundAndRebuild, false, true, false,
                    ST06LetterStatus.NotSent, false),
                read, write), Is.False);
        }

        [Test]
        public void CoverUpRetainsUnremediatedTrustLossAndInTransitLetterDoesNotAppearOnM16Desk()
        {
            var values = new Dictionary<string, int>();
            SeedM07(values, taoJiRescued: true);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            session.ResolveBrokenChair(ST06ChairResolution.CoverUp);
            Assert.That(session.HasUnremediatedCoverUpTrustLoss, Is.True);

            // Ticket cannot be enclosed while letter is merely in transit.
            Assert.Throws<ArgumentException>(() =>
                session.SetPostReturnLetterProgress(true, ST06LetterStatus.InTransit, true));

            session.SetPostReturnLetterProgress(true, ST06LetterStatus.InTransit, false);
            Assert.That(session.TrySettle(read, write), Is.True);

            Assert.That(ST06TaoJiHomecomingFacts.TryRead(read, out ST06HomecomingRecord? saved), Is.True);
            Assert.That(saved.HasValue, Is.True);
            Assert.That(saved.Value.HasUnremediatedCoverUpTrustLoss, Is.True);
            Assert.That(saved.Value.ShouldPlaceLetterOnM16Desk, Is.False);
            Assert.That(saved.Value.WelcomeDinnerHeld, Is.False);
        }

        [Test]
        public void DeliveredLetterWithFarTravelEnclosesMarketTicketAndSupportsRemediationAndRetry()
        {
            var values = new Dictionary<string, int>();
            SeedM07(values, taoJiRescued: true);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            session.ResolveBrokenChair(ST06ChairResolution.CoverUp);
            Assert.That(session.TryRemediateCoverUp(), Is.True);
            Assert.That(session.HasUnremediatedCoverUpTrustLoss, Is.False);
            session.RecordWelcomeDinner();
            session.SetPostReturnLetterProgress(true, ST06LetterStatus.Delivered, true);

            int failOnce = 0;
            Assert.Throws<InvalidOperationException>(() =>
                session.TrySettle(read, (k, v) =>
                {
                    if (k == ST06TaoJiHomecomingFacts.LetterStatusKey && failOnce++ == 0)
                        throw new InvalidOperationException("Interrupted ST06 write");
                    write(k, v);
                }));
            Assert.That(session.IsSettled, Is.False);

            Assert.That(session.TrySettle(read, write), Is.True);
            Assert.That(ST06TaoJiHomecomingFacts.TryRead(read, out ST06HomecomingRecord? saved), Is.True);
            Assert.That(saved.Value.ShouldPlaceLetterOnM16Desk, Is.True);
            Assert.That(saved.Value.MarketTicketEnclosed, Is.True);
            Assert.That(saved.Value.WelcomeDinnerHeld, Is.True);

            Assert.That(ST06TaoJiHomecomingFacts.TryResetForNewVoyage(write), Is.True);
            Assert.That(ST06TaoJiHomecomingFacts.TryRead(read, out ST06HomecomingRecord? reset), Is.True);
            Assert.That(reset, Is.Null);

            Assert.That(ST06TaoJiHomecomingFacts.TryRead(null, out _), Is.False);
            if (!Maki.Initialized || Maki.Game?.Variables == null)
                Assert.That(ST06TaoJiHomecomingFacts.TryRead(out _), Is.False);
        }

        [Test]
        public void HomecomingRequiresReturnVoyageWithTaoJiAtRudderAndRejectsInvalidMarkers()
        {
            var record = new ST06HomecomingRecord(
                ST06ChairResolution.RefundAndRebuild, false, true, false,
                ST06LetterStatus.NotSent, false);

            var values = new Dictionary<string, int>();
            SeedM07(values, taoJiRescued: true, recordReturnVoyage: false);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            // Unplayed, mismatched, or undefined voyage markers all fail closed.
            foreach (int badMarker in new[] { 0, (int)M07ReturnVoyageOutcome.PlayedWithoutTaoJi, 3, -1 })
            {
                values[M07ExtractionFacts.ReturnVoyageKey] = badMarker;
                Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out _), Is.False,
                    $"marker={badMarker}");
                Assert.That(ST06TaoJiHomecomingFacts.CanRecord(record, read), Is.False,
                    $"marker={badMarker}");
                Assert.That(ST06TaoJiHomecomingFacts.TryRecord(record, read, write), Is.False,
                    $"marker={badMarker}");
            }

            // A forged key 2 when Tao Ji was not rescued must also fail closed.
            var forged = new Dictionary<string, int>();
            SeedM07(forged, taoJiRescued: false, recordReturnVoyage: false);
            forged[M07ExtractionFacts.ReturnVoyageKey] = (int)M07ReturnVoyageOutcome.PlayedWithTaoJiAtRudder;
            Func<string, int> forgedRead = Reader(forged);
            Action<string, int> forgedWrite = (k, v) => forged[k] = v;
            Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(forgedRead, out _), Is.False);
            Assert.That(ST06TaoJiHomecomingFacts.CanRecord(record, forgedRead), Is.False);
            Assert.That(ST06TaoJiHomecomingFacts.TryRecord(record, forgedRead, forgedWrite), Is.False);

            // Recording the return voyage with Tao Ji at the rudder unlocks ST-06,
            // and clearing or corrupting the voyage marker afterward fails closed on TryRead.
            values[M07ExtractionFacts.ReturnVoyageKey] = 0;
            Assert.That(M07ExtractionFacts.TryRecordReturnVoyage(read, write), Is.True);
            Assert.That(read(M07ExtractionFacts.ReturnVoyageKey),
                Is.EqualTo((int)M07ReturnVoyageOutcome.PlayedWithTaoJiAtRudder));
            Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            Assert.That(session, Is.Not.Null);
            Assert.That(ST06TaoJiHomecomingFacts.TryRecord(record, read, write), Is.True);
            Assert.That(ST06TaoJiHomecomingFacts.TryRead(read, out ST06HomecomingRecord? saved), Is.True);
            Assert.That(saved.HasValue, Is.True);

            foreach (int invalidMarker in new[] { 0, (int)M07ReturnVoyageOutcome.PlayedWithoutTaoJi, 3 })
            {
                values[M07ExtractionFacts.ReturnVoyageKey] = invalidMarker;
                Assert.That(ST06TaoJiHomecomingFacts.TryRead(read, out ST06HomecomingRecord? invalidRead), Is.True,
                    $"TryRead marker={invalidMarker}");
                Assert.That(invalidRead, Is.Null, $"TryRead marker={invalidMarker}");
            }
        }
        [Test]
        public void HomecomingAlsoAcceptsTaoJiReturningOnTheReceiverVessel()
        {
            var values = new Dictionary<string, int>();
            SeedM07(values, taoJiRescued: true, recordReturnVoyage: false,
                taoJiVesselAssignment: M07TaoJiVesselAssignment.ReceiverVessel,
                receiverVesselReadyBerths: 3);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;

            Assert.That(M07ExtractionFacts.TryRecordReturnVoyage(read, write), Is.True);
            Assert.That(read(M07ExtractionFacts.ReturnVoyageKey),
                Is.EqualTo((int)M07ReturnVoyageOutcome.PlayedWithTaoJiOnReceiverVessel));
            Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(
                read, out ST06TaoJiHomecomingSession session), Is.True);
            Assert.That(session, Is.Not.Null);

            var record = new ST06HomecomingRecord(
                ST06ChairResolution.RefundAndRebuild, false, true, false,
                ST06LetterStatus.NotSent, false);
            Assert.That(ST06TaoJiHomecomingFacts.TryRecord(record, read, write), Is.True);
            Assert.That(ST06TaoJiHomecomingFacts.TryRead(read,
                out ST06HomecomingRecord? saved), Is.True);
            Assert.That(saved.HasValue, Is.True);
        }

        [Test]
        public void PlaneIsKeptOnlyAfterTheSupperAndOlderSavesReadAsUndecided()
        {
            var values = new Dictionary<string, int>();
            SeedM07(values, taoJiRescued: true);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            session.ResolveBrokenChair(ST06ChairResolution.TaoJiExplainsHerself);
            // The plane comes out of the cabinet the night of the supper.
            Assert.That(session.TryKeepPlane(ST06PlaneKeeper.BackToTaoJi), Is.False);
            session.RecordWelcomeDinner();
            Assert.That(session.TryKeepPlane(ST06PlaneKeeper.NotDecided), Is.False);
            Assert.That(session.TryKeepPlane(ST06PlaneKeeper.SharedOnWorkbench), Is.True);
            Assert.That(session.TryKeepPlane(ST06PlaneKeeper.BackToTaoJi), Is.False,
                "The plane is decided once.");
            Assert.That(session.PlaneKeeper, Is.EqualTo(ST06PlaneKeeper.SharedOnWorkbench));

            Assert.That(session.TrySettle(read, write), Is.True);
            Assert.That(read(ST06TaoJiHomecomingFacts.PlaneKeeperKey),
                Is.EqualTo((int)ST06PlaneKeeper.SharedOnWorkbench));
            Assert.That(ST06TaoJiHomecomingFacts.TryRead(read, out ST06HomecomingRecord? saved), Is.True);
            Assert.That(saved.Value.PlaneKeeper, Is.EqualTo(ST06PlaneKeeper.SharedOnWorkbench));

            // A save made before the plane scene existed has no plane key.
            values.Remove(ST06TaoJiHomecomingFacts.PlaneKeeperKey);
            Assert.That(ST06TaoJiHomecomingFacts.TryRead(read, out saved), Is.True);
            Assert.That(saved.HasValue, Is.True);
            Assert.That(saved.Value.PlaneKeeper, Is.EqualTo(ST06PlaneKeeper.NotDecided));

            // An unknown value is a torn record, not a guess.
            values[ST06TaoJiHomecomingFacts.PlaneKeeperKey] = 9;
            Assert.That(ST06TaoJiHomecomingFacts.TryRead(read, out saved), Is.True);
            Assert.That(saved.HasValue, Is.False);

            Assert.That(ST06TaoJiHomecomingFacts.TryResetForNewVoyage(write), Is.True);
            Assert.That(read(ST06TaoJiHomecomingFacts.PlaneKeeperKey), Is.Zero);
            Assert.That(ST06TaoJiHomecomingFacts.HasAnyPersistedFacts(read), Is.False);
        }

        [Test]
        public void PavilionIsRepairedOnceAndOlderSavesReadAsUndecided()
        {
            var values = new Dictionary<string, int>();
            SeedM07(values, taoJiRescued: true);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            session.ResolveBrokenChair(ST06ChairResolution.TeachJointTogether);
            Assert.That(session.TryRepairPavilion(ST06PavilionRepair.NotDecided), Is.False);
            // Market day does not wait for the supper.
            Assert.That(session.TryRepairPavilion(ST06PavilionRepair.TheirOwnCall), Is.True);
            Assert.That(session.TryRepairPavilion(ST06PavilionRepair.KeepOldOpenPassage), Is.False,
                "The pavilion is decided once.");

            Assert.That(session.TrySettle(read, write), Is.True);
            Assert.That(read(ST06TaoJiHomecomingFacts.PavilionRepairKey),
                Is.EqualTo((int)ST06PavilionRepair.TheirOwnCall));
            Assert.That(ST06TaoJiHomecomingFacts.TryRead(read, out ST06HomecomingRecord? saved), Is.True);
            Assert.That(saved.Value.PavilionRepair, Is.EqualTo(ST06PavilionRepair.TheirOwnCall));
            Assert.That(saved.Value.WelcomeDinnerHeld, Is.False);

            values.Remove(ST06TaoJiHomecomingFacts.PavilionRepairKey);
            Assert.That(ST06TaoJiHomecomingFacts.TryRead(read, out saved), Is.True);
            Assert.That(saved.Value.PavilionRepair, Is.EqualTo(ST06PavilionRepair.NotDecided));

            values[ST06TaoJiHomecomingFacts.PavilionRepairKey] = 7;
            Assert.That(ST06TaoJiHomecomingFacts.TryRead(read, out saved), Is.True);
            Assert.That(saved.HasValue, Is.False, "An unknown value is a torn record.");

            Assert.That(ST06TaoJiHomecomingFacts.TryResetForNewVoyage(write), Is.True);
            Assert.That(ST06TaoJiHomecomingFacts.HasAnyPersistedFacts(read), Is.False);
            values[ST06TaoJiHomecomingFacts.PavilionRepairKey] = (int)ST06PavilionRepair.KeepOldOpenPassage;
            Assert.That(ST06TaoJiHomecomingFacts.HasAnyPersistedFacts(read), Is.True,
                "A torn save holding only the pavilion still counts as ST-06 begun.");
        }

        [Test]
        public void LivelihoodIsSettledOnceAndDecidesTheLetter()
        {
            var values = new Dictionary<string, int>();
            SeedM07(values, taoJiRescued: true);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            session.ResolveBrokenChair(ST06ChairResolution.RefundAndRebuild);
            Assert.That(session.TryChooseLivelihood(ST06Livelihood.NotDecided), Is.False);
            Assert.That(session.TryChooseLivelihood(ST06Livelihood.TravelingMender), Is.True);
            Assert.That(session.TryChooseLivelihood(ST06Livelihood.PartnerWithXiaoman), Is.False,
                "She settles her work once.");
            Assert.That(session.TaoJiTraveledFar, Is.True);
            Assert.That(session.LetterStatus, Is.EqualTo(ST06LetterStatus.Delivered));
            Assert.That(session.MarketTicketEnclosed, Is.False,
                "No ticket back for a market you never went to.");

            Assert.That(session.TrySettle(read, write), Is.True);
            Assert.That(ST06TaoJiHomecomingFacts.TryRead(read, out ST06HomecomingRecord? saved), Is.True);
            Assert.That(saved.Value.Livelihood, Is.EqualTo(ST06Livelihood.TravelingMender));
            Assert.That(saved.Value.ShouldPlaceLetterOnM16Desk, Is.True);

            values.Remove(ST06TaoJiHomecomingFacts.LivelihoodKey);
            Assert.That(ST06TaoJiHomecomingFacts.TryRead(read, out saved), Is.True);
            Assert.That(saved.Value.Livelihood, Is.EqualTo(ST06Livelihood.NotDecided),
                "Older saves read as undecided.");

            values[ST06TaoJiHomecomingFacts.LivelihoodKey] = 9;
            Assert.That(ST06TaoJiHomecomingFacts.TryRead(read, out saved), Is.True);
            Assert.That(saved.HasValue, Is.False, "An unknown value is a torn record.");

            values[ST06TaoJiHomecomingFacts.LivelihoodKey] = (int)ST06Livelihood.PartnerWithXiaoman;
            Assert.That(ST06TaoJiHomecomingFacts.TryRead(read, out saved), Is.True);
            Assert.That(saved.HasValue, Is.False,
                "A partner in the old shop has not gone far.");

            Assert.That(ST06TaoJiHomecomingFacts.TryResetForNewVoyage(write), Is.True);
            Assert.That(ST06TaoJiHomecomingFacts.HasAnyPersistedFacts(read), Is.False);
            values[ST06TaoJiHomecomingFacts.LivelihoodKey] = (int)ST06Livelihood.RepairStallAcrossTheStreet;
            Assert.That(ST06TaoJiHomecomingFacts.HasAnyPersistedFacts(read), Is.True,
                "A torn save holding only her work still counts as ST-06 begun.");
        }

        [Test]
        public void TheTicketComesOnlyWhenYouWereThereOnMarketDay()
        {
            var values = new Dictionary<string, int>();
            SeedM07(values, taoJiRescued: true);
            Func<string, int> read = Reader(values);

            Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            session.ResolveBrokenChair(ST06ChairResolution.TaoJiExplainsHerself);
            Assert.That(session.TryRepairPavilion(ST06PavilionRepair.KeepOldOpenPassage), Is.True);
            Assert.That(session.TryChooseLivelihood(ST06Livelihood.TravelingMender), Is.True);
            Assert.That(session.MarketTicketEnclosed, Is.True);

            Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out var stays), Is.True);
            stays.ResolveBrokenChair(ST06ChairResolution.TaoJiExplainsHerself);
            Assert.That(stays.TryRepairPavilion(ST06PavilionRepair.KeepOldOpenPassage), Is.True);
            Assert.That(stays.TryChooseLivelihood(ST06Livelihood.RepairStallAcrossTheStreet), Is.True);
            Assert.That(stays.TaoJiTraveledFar, Is.False);
            Assert.That(stays.LetterStatus, Is.EqualTo(ST06LetterStatus.NotSent));
            Assert.That(stays.MarketTicketEnclosed, Is.False);
        }

        [Test]
        public void ARecordThatKeepsThePlaneWithoutTheSupperIsRefused()
        {
            var values = new Dictionary<string, int>();
            SeedM07(values, taoJiRescued: true);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            var noSupper = new ST06HomecomingRecord(
                ST06ChairResolution.RefundAndRebuild, false, false, false,
                ST06LetterStatus.NotSent, false, ST06PlaneKeeper.BackToTaoJi);
            Assert.That(ST06TaoJiHomecomingFacts.TryRecord(noSupper, read, write), Is.False);
            Assert.That(ST06TaoJiHomecomingFacts.HasAnyPersistedFacts(read), Is.False);

            // A torn save holding only the plane still counts as ST-06 begun.
            values[ST06TaoJiHomecomingFacts.PlaneKeeperKey] = (int)ST06PlaneKeeper.FatherKeepsIt;
            Assert.That(ST06TaoJiHomecomingFacts.HasAnyPersistedFacts(read), Is.True);
        }

    }
}
