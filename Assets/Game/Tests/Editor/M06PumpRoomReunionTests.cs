using System;
using System.Collections.Generic;
using GamingIsLove.Makinom;
using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    public sealed class M06PumpRoomReunionTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedVerifiedM05Arrival(
            Dictionary<string, int> values,
            M03VoyageChoice route = M03VoyageChoice.QiQueMerchant,
            int assignedCrew = 4,
            int availableBerths = 16,
            int crewArrived = 3,
            int readyBerths = 10,
            bool tenderArrived = true,
            bool receiverMet = true,
            M05LetterDecision? letterDecision = null)
        {
            Action<string, int> write = (key, value) => values[key] = value;
            Func<string, int> read = Reader(values);

            bool officialStamp = route == M03VoyageChoice.HanQiaoOfficial ||
                route == M03VoyageChoice.MixedWithOfficial;
            bool escortFlag = route == M03VoyageChoice.LuJunEscort;

            var manifest = new M04DepartureManifest(
                route,
                "Confirmed hull",
                "A Yuan",
                assignedCrew,
                "Shallow tender",
                true,
                availableBerths,
                Math.Min(8, availableBerths),
                "Named receiver",
                officialStamp,
                escortFlag);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);

            var fog = new FogListeningSession(
                new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                maxListenFocus: 1,
                maxHullIntegrity: 2);
            fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(fog.IsComplete && fog.Succeeded, Is.True);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);

            var landing = new M05LandingReport(
                crewArrived, readyBerths, tenderArrived, receiverMet);
            Assert.That(M05LandingFacts.TryRecord(landing, read, write), Is.True);

            if (letterDecision.HasValue)
                Assert.That(M05LettersFacts.TryRecord(letterDecision.Value, read, write), Is.True);
        }

        private static void SeedCompletedLetterHandoff(Dictionary<string, int> values)
        {
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            foreach (M06FamilyLetterRecipient recipient in new[]
            {
                M06FamilyLetterRecipient.TaoJi,
                M06FamilyLetterRecipient.LedgerMiner,
                M06FamilyLetterRecipient.PendingMiner
            })
                Assert.That(M06FamilyLetterDeliveryFacts.TryRecord(
                    recipient, read, write), Is.True);
        }

        [Test]
        public void ReunionCannotStartOrPersistWithoutVerifiedM05Landing()
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;

            Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(read, out var session), Is.False);
            Assert.That(session, Is.Null);

            var record = new M06ReunionRecord(
                M06RescuePlan.OfficialHandover,
                reportedUsableCapacity: true,
                M06LetterDeliveryOutcome.NotCarried,
                retaliationHistoryHeard: true);
            Assert.That(M06RescuePlanFacts.TryRecord(record, read, write), Is.False);
            Assert.That(values, Is.Empty);
        }

        [Test]
        public void ZeroUsableBerthsBlocksTonightDeparturePromiseAndReportsLeadBoatOnly()
        {
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(
                values,
                route: M03VoyageChoice.QiQueMerchant,
                crewArrived: 2,
                readyBerths: 0,
                tenderArrived: false,
                receiverMet: false);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;

            Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            Assert.That(session.CanAskTonightFirstBatch, Is.False,
                "Validation N77: lead boat arrival with 0 ready berths cannot promise tonight's extraction.");
            Assert.That(session.FormatVesselBriefing(zh: true),
                Does.Contain("领航船到了，可用的接应舱位还没落实"));
            Assert.That(session.FormatWithdrawalOrChannelChoice(zh: true),
                Does.Contain("先把能走的水道核一下"));
            Assert.That(session.FormatWithdrawalOrChannelChoice(zh: true),
                Does.Not.Contain("今晚能不能先送一批"));

            // Attempting to record usable capacity as true must be rejected.
            Assert.That(M06RescuePlanFacts.TryRecord(
                new M06ReunionRecord(
                    M06RescuePlan.OfficialHandover,
                    reportedUsableCapacity: true,
                    M06LetterDeliveryOutcome.NotCarried,
                    retaliationHistoryHeard: true),
                read, write), Is.False);

            session.AnswerVesselBriefing(M06ReunionGreeting.DiscussWithdrawalOrChannel);
            session.WitnessPumpRoomAndInspection();
            session.HearOulinRetaliationTruth();
            session.RespondToShen(M06ShenResponse.HelpRepairValve);
            Assert.That(session.TryConfirmRescuePlan(M06RescuePlan.OfficialHandover, read, write), Is.True);
            Assert.That(M06RescuePlanFacts.TryRead(read, out M06ReunionRecord? saved), Is.True);
            Assert.That(saved.HasValue, Is.True);
            Assert.That(saved.Value.ReportedUsableCapacity, Is.False);
        }

        [Test]
        public void VerifiedUsableCapacityAllowsFirstBatchInquiryAndMatchesDepartureDraft()
        {
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(
                values,
                route: M03VoyageChoice.LuJunEscort,
                assignedCrew: 4,
                availableBerths: 20,
                crewArrived: 4,
                readyBerths: 12,
                tenderArrived: true,
                receiverMet: true);
            Func<string, int> read = Reader(values);

            Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            Assert.That(session.CanAskTonightFirstBatch, Is.True);
            Assert.That(session.FormatVesselBriefing(zh: true), Does.Contain("吃水四尺半"));
            Assert.That(session.FormatVesselBriefing(zh: true), Does.Contain("12"));
            Assert.That(session.FormatWithdrawalOrChannelChoice(zh: true),
                Does.Contain("今晚能不能先送一批"));
        }

        [Test]
        public void RefusedOrUnopenedM05LettersSkipsDeliveryAndRejectsFabricatedDeliverySave()
        {
            foreach (M05LetterDecision? decision in new M05LetterDecision?[]
                { null, M05LetterDecision.LeaveForNextBoat })
            {
                var values = new Dictionary<string, int>();
                SeedVerifiedM05Arrival(values, letterDecision: decision);
                Func<string, int> read = Reader(values);
                Action<string, int> write = (key, value) => values[key] = value;

                Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                Assert.That(session.HasCarriedLetters, Is.False);
                Assert.That(session.LettersCarriedCount, Is.Zero);

                session.AnswerVesselBriefing(M06ReunionGreeting.ComeToBringYouBack);
                session.WitnessPumpRoomAndInspection();
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.OulinRetaliationTruth),
                    "Validation N76: M06 must skip letter delivery if M05 did not take the packet.");
                Assert.Throws<InvalidOperationException>(() =>
                    session.TryDeliverCarriedLetter(M06FamilyLetterRecipient.TaoJi));

                Assert.That(M06RescuePlanFacts.TryRecord(
                    new M06ReunionRecord(
                        M06RescuePlan.CargoCover,
                        reportedUsableCapacity: true,
                        M06LetterDeliveryOutcome.DeliveredWithPending,
                        retaliationHistoryHeard: true),
                    read, write), Is.False,
                    "Validation N76: cannot record delivered letters without a carried M05 packet.");

                session.HearOulinRetaliationTruth();

                session.RespondToShen(M06ShenResponse.HelpRepairValve);
                Assert.That(session.TryConfirmRescuePlan(M06RescuePlan.CargoCover, read, write), Is.True);
                Assert.That(M06RescuePlanFacts.TryRead(read, out M06ReunionRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.LetterDelivery, Is.EqualTo(M06LetterDeliveryOutcome.NotCarried));
            }
        }

        [Test]
        public void CorruptNonzeroSeranChoiceCannotBecomeNotCarriedAtM06()
        {
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values);
            Func<string, int> read = Reader(values);
            int writes = 0;
            Action<string, int> write = (k, v) =>
            {
                writes++;
                values[k] = v;
            };
            var notCarried = new M06ReunionRecord(
                M06RescuePlan.OfficialHandover,
                reportedUsableCapacity: true,
                M06LetterDeliveryOutcome.NotCarried,
                retaliationHistoryHeard: true);

            foreach (int corrupt in new[] { -1, 3, 999 })
            {
                values[M05LettersFacts.DecisionKey] = corrupt;
                Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(
                    read, out M06PumpRoomReunionSession refused), Is.False);
                Assert.That(refused, Is.Null);
                Assert.That(M06RescuePlanFacts.TryRecord(
                    notCarried, read, write), Is.False,
                    "A damaged Seran choice cannot be recorded as a deliberate refusal.");
                Assert.That(writes, Is.Zero);
                Assert.That(read(M05LettersFacts.DecisionKey), Is.EqualTo(corrupt));
            }

            // Missing really is different from corrupt: M06 may skip
            // handoff only when no M05 answer was ever recorded.
            values[M05LettersFacts.DecisionKey] = 0;
            Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(
                read, out M06PumpRoomReunionSession session), Is.True);
            Assert.That(session.HasCarriedLetters, Is.False);
            Assert.That(M06RescuePlanFacts.TryRecord(notCarried, read, write), Is.True);
            Assert.That(M06RescuePlanFacts.TryRead(
                read, out M06ReunionRecord? saved), Is.True);
            Assert.That(saved.HasValue, Is.True);

            values[M05LettersFacts.DecisionKey] = 999;
            Assert.That(M06RescuePlanFacts.TryRead(
                read, out M06ReunionRecord? corrupted), Is.True);
            Assert.That(corrupted, Is.Null,
                "An already saved reunion cannot mask subsequently corrupted letters.");
            values[M05LettersFacts.DecisionKey] = 0;
            Assert.That(M06RescuePlanFacts.TryRead(
                read, out M06ReunionRecord? recovered), Is.True);
            Assert.That(recovered.HasValue, Is.True);
        }

        [Test]
        public void TakenM05LettersPlaysDeliveryWithPendingReturnBeforeOulinTruth()
        {
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values, letterDecision: M05LetterDecision.TakePacket);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;

            Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(
                read, write, out var session), Is.True);
            Assert.That(session.HasCarriedLetters, Is.True);
            Assert.That(session.LettersCarriedCount, Is.EqualTo(M05LettersFacts.PacketLetterCount));

            session.AnswerVesselBriefing(M06ReunionGreeting.UglyWrenchNames);
            session.WitnessPumpRoomAndInspection();
            Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.LetterHandoff));
            Assert.Throws<InvalidOperationException>(() => session.HearOulinRetaliationTruth());
            Assert.That(session.ContinueAfterLetterHandoff(), Is.False);

            Assert.That(session.TryDeliverCarriedLetter(M06FamilyLetterRecipient.TaoJi), Is.True);
            Assert.That(session.IsLetterHandled(M06FamilyLetterRecipient.TaoJi), Is.True);
            Assert.That(session.LetterDelivery.StatusFor(M06FamilyLetterRecipient.TaoJi),
                Is.EqualTo(M06FamilyLetterStatus.DeliveredAndReadTwice));
            Assert.That(session.LettersHandled, Is.False);

            Assert.That(session.TryDeliverCarriedLetter(M06FamilyLetterRecipient.LedgerMiner), Is.True);
            Assert.That(session.LetterDelivery.StatusFor(M06FamilyLetterRecipient.LedgerMiner),
                Is.EqualTo(M06FamilyLetterStatus.DeliveredUnread));
            Assert.That(session.TryDeliverCarriedLetter(M06FamilyLetterRecipient.PendingMiner), Is.True);
            Assert.That(session.LettersHandled, Is.True);
            Assert.That(session.PendingReturnLetterNoted, Is.True);
            Assert.That(session.ContinueAfterLetterHandoff(), Is.True);
            Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.OulinRetaliationTruth));

            session.HearOulinRetaliationTruth();

            session.RespondToShen(M06ShenResponse.HelpRepairValve);
            Assert.That(session.RetaliationHistoryHeard, Is.True);
            Assert.That(session.TryConfirmRescuePlan(M06RescuePlan.MinerShutdown, read, write), Is.True);
            Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.Completed));
            Assert.That(session.ConfirmedPlan, Is.EqualTo(M06RescuePlan.MinerShutdown));

            Assert.That(M06RescuePlanFacts.TryRead(read, out M06ReunionRecord? saved), Is.True);
            Assert.That(saved.HasValue, Is.True);
            Assert.That(saved.Value.Plan, Is.EqualTo(M06RescuePlan.MinerShutdown));
            Assert.That(saved.Value.ShenResponse, Is.EqualTo(M06ShenResponse.HelpRepairValve));
            Assert.That(saved.Value.LetterDelivery, Is.EqualTo(M06LetterDeliveryOutcome.DeliveredWithPending));
            Assert.That(saved.Value.RetaliationHistoryHeard, Is.True);
        }

        [Test]
        public void AllFourRescuePlansPersistAndReadBackWithoutCorruptingEachOther()
        {
            foreach (M06RescuePlan plan in new[]
            {
                M06RescuePlan.OfficialHandover,
                M06RescuePlan.CargoCover,
                M06RescuePlan.MinerShutdown,
                M06RescuePlan.ForceBreakout
            })
            {
                var values = new Dictionary<string, int>();
                SeedVerifiedM05Arrival(values);
                Func<string, int> read = Reader(values);
                Action<string, int> write = (key, value) => values[key] = value;

                Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                session.AnswerVesselBriefing(M06ReunionGreeting.ComeToBringYouBack);
                session.WitnessPumpRoomAndInspection();
                session.HearOulinRetaliationTruth();
                session.RespondToShen(M06ShenResponse.HelpRepairValve);
                Assert.That(session.TryConfirmRescuePlan(plan, read, write), Is.True);

                Assert.That(M06RescuePlanFacts.TryRead(read, out M06ReunionRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.Plan, Is.EqualTo(plan));
                Assert.That(M06PumpRoomReunionSession.FormatPlanLabel(plan, zh: true), Is.Not.Empty);
                Assert.That(M06PumpRoomReunionSession.FormatPlanLabel(plan, zh: false), Is.Not.Empty);

                // Duplicate confirmation cannot overwrite the settled rescue plan.
                Assert.That(M06RescuePlanFacts.TryRecord(
                    new M06ReunionRecord(
                        M06RescuePlan.OfficialHandover,
                        reportedUsableCapacity: true,
                        M06LetterDeliveryOutcome.NotCarried,
                        retaliationHistoryHeard: true),
                    read, write), Is.False);
            }
        }


        [Test]
        public void InterruptedReunionWriteLocksOriginalPlanAndShenResponseUntilReset()
        {
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values, letterDecision: M05LetterDecision.TakePacket);
            SeedCompletedLetterHandoff(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            var first = new M06ReunionRecord(
                M06RescuePlan.OfficialHandover, true,
                M06LetterDeliveryOutcome.DeliveredWithPending, true,
                M06ShenResponse.HelpRepairValve);
            var changedPlan = new M06ReunionRecord(
                M06RescuePlan.CargoCover, true,
                M06LetterDeliveryOutcome.DeliveredWithPending, true,
                M06ShenResponse.HelpRepairValve);
            var changedResponse = new M06ReunionRecord(
                M06RescuePlan.OfficialHandover, true,
                M06LetterDeliveryOutcome.DeliveredWithPending, true,
                M06ShenResponse.LetHerSpeak);

            Assert.Throws<InvalidOperationException>(() =>
                M06RescuePlanFacts.TryRecord(first, read, (key, value) =>
                {
                    write(key, value);
                    if (key == M06RescuePlanFacts.PlanKey)
                        throw new InvalidOperationException("Makinom interrupted before confirm");
                }));
            Assert.That(read(M06RescuePlanFacts.ConfirmedKey), Is.Zero);
            Assert.That(read(M06RescuePlanFacts.PendingSignatureKey), Is.Not.Zero);
            Assert.That(M06RescuePlanFacts.TryRead(read, out M06ReunionRecord? torn), Is.True);
            Assert.That(torn, Is.Null);

            Assert.That(M06RescuePlanFacts.TryRecord(changedPlan, read, write), Is.False);
            Assert.That(M06RescuePlanFacts.TryRecord(changedResponse, read, write), Is.False);
            Assert.That(read(M06RescuePlanFacts.PlanKey),
                Is.EqualTo((int)M06RescuePlan.OfficialHandover));

            Assert.That(M06RescuePlanFacts.TryRecord(first, read, write), Is.True);
            Assert.That(M06RescuePlanFacts.TryRead(read, out M06ReunionRecord? saved), Is.True);
            Assert.That(saved.HasValue, Is.True);
            Assert.That(saved.Value.Plan, Is.EqualTo(first.Plan));
            Assert.That(saved.Value.ShenResponse, Is.EqualTo(first.ShenResponse));

            int originalArrival = read(M05LandingFacts.ArrivalSequenceKey);
            values[M05LandingFacts.ArrivalSequenceKey] = originalArrival + 1;
            Assert.That(M06RescuePlanFacts.TryRead(read, out M06ReunionRecord? stale), Is.True);
            Assert.That(stale, Is.Null,
                "A signed rescue decision cannot be carried into a different voyage.");
            values[M05LandingFacts.ArrivalSequenceKey] = originalArrival;

            values[M06RescuePlanFacts.PendingSignatureKey] = 0;
            Assert.That(M06RescuePlanFacts.TryRead(read, out M06ReunionRecord? legacy), Is.True);
            Assert.That(legacy.HasValue, Is.True,
                "Confirmed records from before the intent key remain compatible.");

            Assert.That(M06RescuePlanFacts.TryResetForNewVoyage(write), Is.True);
            Assert.That(read(M06RescuePlanFacts.PendingSignatureKey), Is.Zero);
            values[M06RescuePlanFacts.PlanKey] = (int)M06RescuePlan.OfficialHandover;
            Assert.That(M06RescuePlanFacts.TryRecord(changedPlan, read, write), Is.False,
                "Unsigned orphaned rescue payloads cannot be overwritten.");
            Assert.That(M06RescuePlanFacts.TryResetForNewVoyage(write), Is.True);
            Assert.That(M06RescuePlanFacts.TryRecord(changedPlan, read, write), Is.True);
        }

        [Test]
        public void InterruptedSaveWriteKeepsDecisionOpenForRetryAndCorruptOrChangedVoyageInvalidatesRead()
        {
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values, route: M03VoyageChoice.QiQueMerchant);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;

            Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            session.AnswerVesselBriefing(M06ReunionGreeting.ComeToBringYouBack);
            session.WitnessPumpRoomAndInspection();
            session.HearOulinRetaliationTruth();
            session.RespondToShen(M06ShenResponse.HelpRepairValve);

            int failOnce = 0;
            Assert.Throws<InvalidOperationException>(() =>
                session.TryConfirmRescuePlan(M06RescuePlan.ForceBreakout, read, (key, value) =>
                {
                    if (key == M06RescuePlanFacts.PlanKey && failOnce++ == 0)
                        throw new InvalidOperationException("Interrupted Makinom write");
                    write(key, value);
                }));
            Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.RescuePlanDecision),
                "An interrupted write must keep the decision open for retry.");
            Assert.That(M06RescuePlanFacts.TryRead(read, out M06ReunionRecord? partial), Is.True);
            Assert.That(partial, Is.Null);

            Assert.That(session.TryConfirmRescuePlan(M06RescuePlan.ForceBreakout, read, write), Is.True);
            Assert.That(M06RescuePlanFacts.TryRead(read, out M06ReunionRecord? confirmed), Is.True);
            Assert.That(confirmed.HasValue, Is.True);
            Assert.That(confirmed.Value.Plan, Is.EqualTo(M06RescuePlan.ForceBreakout));

            // Changing M03 route invalidates upstream M05 landing and therefore M06 readback.
            var encounter = new M03LuJunEncounter(M02BridgeEvidence.None, true);
            encounter.Begin();
            encounter.ObserveRollCall();
            encounter.Ask(M03LuJunOpening.NeedAShip);
            encounter.ChooseVoyage(M03VoyageChoice.HanQiaoOfficial);
            Assert.That(M03LuJunFacts.TryRecord(encounter, write), Is.True);
            Assert.That(M06RescuePlanFacts.TryRead(read, out M06ReunionRecord? stale), Is.True);
            Assert.That(stale, Is.Null);

            Assert.That(M06RescuePlanFacts.TryResetForNewVoyage(write), Is.True);
            Assert.That(values[M06RescuePlanFacts.ConfirmedKey], Is.Zero);
            Assert.That(values[M06RescuePlanFacts.PlanKey], Is.Zero);
        }

        [Test]
        public void ThreeDistinctShenResponsesAreRequiredAndPersistAcrossSaveRead()
        {
            foreach (M06ShenResponse response in new[]
            {
                M06ShenResponse.AskAboutMiners,
                M06ShenResponse.HelpRepairValve,
                M06ShenResponse.LetHerSpeak
            })
            {
                var values = new Dictionary<string, int>();
                SeedVerifiedM05Arrival(values);
                Func<string, int> read = Reader(values);
                Action<string, int> write = (key, value) => values[key] = value;
                Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                session.AnswerVesselBriefing(M06ReunionGreeting.ComeToBringYouBack);
                session.WitnessPumpRoomAndInspection();
                session.HearOulinRetaliationTruth();
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.ShenResponse));
                Assert.Throws<InvalidOperationException>(() =>
                    session.TryConfirmRescuePlan(M06RescuePlan.OfficialHandover, read, write));
                Assert.Throws<ArgumentOutOfRangeException>(() =>
                    session.RespondToShen((M06ShenResponse)99));
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.ShenResponse));
                session.RespondToShen(response);
                Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.RescuePlanDecision));
                Assert.That(session.TryConfirmRescuePlan(M06RescuePlan.OfficialHandover, read, write), Is.True);
                Assert.That(M06RescuePlanFacts.TryRead(read, out M06ReunionRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.ShenResponse, Is.EqualTo(response));
            }
        }

        [Test]
        public void OldSavedM06RecordWithoutResponseRemainsReadable()
        {
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            Assert.That(M06RescuePlanFacts.TryRecord(
                new M06ReunionRecord(M06RescuePlan.CargoCover, true,
                    M06LetterDeliveryOutcome.NotCarried, true), read, write), Is.True);
            Assert.That(M06RescuePlanFacts.TryRead(read, out M06ReunionRecord? oldRecord), Is.True);
            Assert.That(oldRecord.HasValue, Is.True);
            Assert.That(oldRecord.Value.ShenResponse, Is.Null);
            values[M06RescuePlanFacts.ShenResponseKey] = 99;
            Assert.That(M06RescuePlanFacts.TryRead(read, out M06ReunionRecord? corrupt), Is.True);
            Assert.That(corrupt, Is.Null);
        }

        [Test]
        public void MissingSaveAuthorityOrNullDelegatesNeverFabricateM06Facts()
        {
            var record = new M06ReunionRecord(
                M06RescuePlan.OfficialHandover,
                reportedUsableCapacity: true,
                M06LetterDeliveryOutcome.NotCarried,
                retaliationHistoryHeard: true);

            Assert.That(M06RescuePlanFacts.TryRead(null, out M06ReunionRecord? missing), Is.False);
            Assert.That(missing, Is.Null);
            Assert.That(M06RescuePlanFacts.TryRecord(record, null, (_, __) => { }), Is.False);
            Assert.That(M06RescuePlanFacts.TryRecord(record, _ => 0, null), Is.False);
            Assert.That(M06RescuePlanFacts.TryResetForNewVoyage(null), Is.False);

            if (!Maki.Initialized || Maki.Game?.Variables == null)
            {
                Assert.That(M06RescuePlanFacts.TryRead(out M06ReunionRecord? unbound), Is.False);
                Assert.That(unbound, Is.Null);
                Assert.That(M06RescuePlanFacts.TryRecord(record), Is.False);
                Assert.That(M06RescuePlanFacts.TryResetForNewVoyage(), Is.False);
            }
        }

        [Test]
        public void OldPumpRoomDecisionCannotWriteToIdenticalNewVoyage()
        {
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(
                read, out var oldSession), Is.True);
            oldSession.AnswerVesselBriefing(M06ReunionGreeting.ComeToBringYouBack);
            oldSession.WitnessPumpRoomAndInspection();
            oldSession.HearOulinRetaliationTruth();
            oldSession.RespondToShen(M06ShenResponse.LetHerSpeak);
            int originalSequence = read(M05LandingFacts.ArrivalSequenceKey);

            Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(write), Is.True);
            Assert.That(oldSession.TryConfirmRescuePlan(
                M06RescuePlan.CargoCover, read, write), Is.False);
            SeedVerifiedM05Arrival(values);
            Assert.That(read(M05LandingFacts.ArrivalSequenceKey),
                Is.GreaterThan(originalSequence));

            int oldWrites = 0;
            Assert.That(oldSession.TryConfirmRescuePlan(M06RescuePlan.CargoCover,
                read, (k, v) => { oldWrites++; values[k] = v; }), Is.False);
            Assert.That(oldWrites, Is.Zero);
            Assert.That(oldSession.Stage, Is.EqualTo(M06ReunionStage.RescuePlanDecision));
            Assert.That(read(M06RescuePlanFacts.ConfirmedKey), Is.Zero);

            Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(
                read, out var newSession), Is.True);
            newSession.AnswerVesselBriefing(M06ReunionGreeting.ComeToBringYouBack);
            newSession.WitnessPumpRoomAndInspection();
            newSession.HearOulinRetaliationTruth();
            newSession.RespondToShen(M06ShenResponse.HelpRepairValve);
            Assert.That(newSession.TryConfirmRescuePlan(
                M06RescuePlan.OfficialHandover, read, write), Is.True);
            Assert.That(M06RescuePlanFacts.TryRead(
                read, out M06ReunionRecord? saved), Is.True);
            Assert.That(saved.HasValue, Is.True);
            Assert.That(saved.Value.Plan, Is.EqualTo(M06RescuePlan.OfficialHandover));
            Assert.That(oldSession.TryConfirmRescuePlan(
                M06RescuePlan.CargoCover, read, write), Is.False);
        }

        [Test]
        public void CommittedRescuePlanWithLostAcknowledgementCanRetryWithoutDuplicateWrite()
        {
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values);
            Func<string, int> read = Reader(values);
            Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            session.AnswerVesselBriefing(M06ReunionGreeting.ComeToBringYouBack);
            session.WitnessPumpRoomAndInspection();
            session.HearOulinRetaliationTruth();
            session.RespondToShen(M06ShenResponse.HelpRepairValve);

            int committed = 0;
            Action<string, int> unreliable = (key, value) =>
            {
                values[key] = value;
                if (key == M06RescuePlanFacts.ConfirmedKey && value == 1 && ++committed == 1)
                    throw new InvalidOperationException("Lost acknowledgement after Makinom commit");
            };

            Assert.Throws<InvalidOperationException>(() =>
                session.TryConfirmRescuePlan(M06RescuePlan.CargoCover, read, unreliable));
            Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.RescuePlanDecision));
            Assert.That(M06RescuePlanFacts.TryRead(read, out M06ReunionRecord? saved), Is.True);
            Assert.That(saved.HasValue, Is.True);
            Assert.That(saved.Value.Plan, Is.EqualTo(M06RescuePlan.CargoCover));
            Assert.That(session.TryConfirmRescuePlan(
                M06RescuePlan.ForceBreakout, read, unreliable), Is.False);
            values[M06RescuePlanFacts.ShenResponseKey] = (int)M06ShenResponse.LetHerSpeak;
            Assert.That(session.TryConfirmRescuePlan(
                M06RescuePlan.CargoCover, read, unreliable), Is.False,
                "The companion response is part of the committed choice.");
            values[M06RescuePlanFacts.ShenResponseKey] = (int)M06ShenResponse.HelpRepairValve;
            Assert.That(session.TryConfirmRescuePlan(
                M06RescuePlan.CargoCover, read, unreliable), Is.True);
            Assert.That(committed, Is.EqualTo(1));
            Assert.That(session.ConfirmedPlan, Is.EqualTo(M06RescuePlan.CargoCover));
            Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.Completed));
        }

        [Test]
        public void ShenLiNamesUnscoutedPlansAndTheConfirmedPlanRecordsWhetherItWasScouted()
        {
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            Assert.That(session.ReconMask, Is.Zero, "This save looked at no camp lead.");

            string[] clauseKeys =
            {
                "m06.pump_reunion.unscouted.escort",
                "m06.pump_reunion.unscouted.ledger",
                "m06.pump_reunion.unscouted.pump",
                "m06.pump_reunion.unscouted.guard"
            };
            string all = session.FormatUnscoutedWarning(zh: true);
            foreach (string key in clauseKeys)
                Assert.That(all, Does.Contain(RpgUiLocalization.Get(key, RpgUiLocalization.Chinese)));
            Assert.That(all, Does.Not.Match("[0-9０-９]"), "No numbers: consequences stay hidden by default.");
            string english = session.FormatUnscoutedWarning(zh: false);
            Assert.That(english, Does.StartWith("Shen Li: \"N"));

            session.ReconMask = M06MineCampReconFacts.AllLeadsMask &
                ~(1 << (int)M06MineCampLead.SupplyLedger);
            string ledgerOnly = session.FormatUnscoutedWarning(zh: true);
            Assert.That(ledgerOnly, Does.Contain(
                RpgUiLocalization.Get("m06.pump_reunion.unscouted.ledger", RpgUiLocalization.Chinese)));
            Assert.That(ledgerOnly, Does.Not.Contain(
                RpgUiLocalization.Get("m06.pump_reunion.unscouted.escort", RpgUiLocalization.Chinese)));
            Assert.That(session.IsPlanScouted(M06RescuePlan.CargoCover), Is.False);
            Assert.That(session.IsPlanScouted(M06RescuePlan.MinerShutdown), Is.True);

            session.AnswerVesselBriefing(M06ReunionGreeting.ComeToBringYouBack);
            session.WitnessPumpRoomAndInspection();
            session.HearOulinRetaliationTruth();
            session.RespondToShen(M06ShenResponse.HelpRepairValve);
            Assert.That(session.TryConfirmRescuePlan(M06RescuePlan.CargoCover, read, write), Is.True,
                "An unscouted plan can still be chosen.");
            Assert.That(read(M06MineCampReconFacts.PlanScoutingKey),
                Is.EqualTo(M06MineCampReconFacts.PlanUnscouted));

            session.ReconMask = M06MineCampReconFacts.AllLeadsMask;
            Assert.That(session.FormatUnscoutedWarning(zh: true), Is.Empty);
            Assert.That(session.FormatUnscoutedWarning(zh: false), Is.Empty);

            Assert.That(M06RescuePlanFacts.TryResetForNewVoyage(write), Is.True);
            Assert.That(read(M06MineCampReconFacts.PlanScoutingKey),
                Is.EqualTo(M06MineCampReconFacts.PlanScoutingUnknown));
        }

        [Test]
        public void CorruptedConfirmedRecordDoesNotGetRewritten()
        {
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values);
            Func<string, int> read = Reader(values);
            Assert.That(M06PumpRoomReunionSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            session.AnswerVesselBriefing(M06ReunionGreeting.ComeToBringYouBack);
            session.WitnessPumpRoomAndInspection();
            session.HearOulinRetaliationTruth();
            session.RespondToShen(M06ShenResponse.LetHerSpeak);

            values[M06RescuePlanFacts.ConfirmedKey] = 1;
            int writes = 0;
            Assert.That(session.TryConfirmRescuePlan(
                M06RescuePlan.OfficialHandover, read,
                (k, v) => { writes++; values[k] = v; }), Is.False);
            Assert.That(writes, Is.Zero);
            Assert.That(session.Stage, Is.EqualTo(M06ReunionStage.RescuePlanDecision));
        }
    }
}
