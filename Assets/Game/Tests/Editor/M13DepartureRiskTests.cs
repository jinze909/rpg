using System;
using System.Collections.Generic;
using GamingIsLove.Makinom;
using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    public sealed class M13DepartureRiskTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        [Test]
        public void UnpreparedRouteBOrCIsBlockedWithoutQiWarningAndSeparateConsent()
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            var session = new M13DepartureRiskSession(safetyPreparationComplete: false);
            session.AgreeThreeBellReverseSignal();

            Assert.That(session.CanConfirmDeparture(M13ApproachRoute.RouteASupervisedCivilian), Is.True);
            Assert.That(session.CanConfirmDeparture(M13ApproachRoute.RouteBBellTowerAssault), Is.False,
                "Picking Route B without safety prep or explicit risk consent must be blocked.");
            Assert.That(session.CanConfirmDeparture(M13ApproachRoute.RouteCOldCanalNightRun), Is.False);
            Assert.That(session.TryAcceptHighRiskConsent(), Is.False,
                "Consent cannot be accepted before Qi Que delivers the explicit warning.");

            session.DeliverQiQueWarning();
            Assert.That(session.CanConfirmDeparture(M13ApproachRoute.RouteBBellTowerAssault), Is.False,
                "Warning alone does not authorize unprepared high-risk departure.");

            Assert.That(session.TryAcceptHighRiskConsent(), Is.True);
            Assert.That(session.CanConfirmDeparture(M13ApproachRoute.RouteBBellTowerAssault), Is.True);
            Assert.That(session.TryConfirmDeparture(M13ApproachRoute.RouteBBellTowerAssault, read, write), Is.True);

            Assert.That(M13DepartureRiskFacts.TryReadDeparture(read, out M13DepartureRecord? saved), Is.True);
            Assert.That(saved.HasValue, Is.True);
            Assert.That(saved.Value.CanAyuanSufferHighRiskOutcome, Is.True);

            Assert.That(M13DepartureRiskFacts.TryRecordAyuanOutcome(
                M14AyuanOutcome.SeverelyInjuredRetired, read, write), Is.True);
            Assert.That(M13DepartureRiskFacts.TryReadAyuanOutcome(read, out M14AyuanOutcome? outcome), Is.True);
            Assert.That(outcome, Is.EqualTo(M14AyuanOutcome.SeverelyInjuredRetired));

            // Subsequent combat retry cannot overwrite the settled outcome.
            Assert.That(M13DepartureRiskFacts.TryRecordAyuanOutcome(
                M14AyuanOutcome.Lost, read, write), Is.False);
        }

        [Test]
        public void RouteBRequiresThreeBellReverseSignalAgreementAndSafePrepGuaranteesAyuanSafe()
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            var session = new M13DepartureRiskSession(safetyPreparationComplete: false);
            Assert.That(session.TryConfirmSafetyPreparation(true), Is.True);
            Assert.That(session.CanConfirmDeparture(M13ApproachRoute.RouteBBellTowerAssault), Is.False,
                "Route B requires the 3-bell reverse-signal agreement with the fleet.");

            session.AgreeThreeBellReverseSignal();
            Assert.That(session.TryConfirmDeparture(M13ApproachRoute.RouteBBellTowerAssault, read, write), Is.True);

            // With complete safety preparation, A Yuan cannot suffer injury or loss.
            Assert.That(M13DepartureRiskFacts.TryRecordAyuanOutcome(
                M14AyuanOutcome.Lost, read, write), Is.False);
            Assert.That(M13DepartureRiskFacts.TryRecordAyuanOutcome(
                M14AyuanOutcome.SeverelyInjuredRetired, read, write), Is.False);
            Assert.That(M13DepartureRiskFacts.TryRecordAyuanOutcome(
                M14AyuanOutcome.Safe, read, write), Is.True);
        }

        [Test]
        public void RouteANeverSendsAyuanToHighRiskPostAndAlwaysRejectsNonSafeOutcome()
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            var session = new M13DepartureRiskSession(safetyPreparationComplete: false);
            session.DeliverQiQueWarning();
            session.TryAcceptHighRiskConsent();
            Assert.That(session.TryConfirmDeparture(M13ApproachRoute.RouteASupervisedCivilian, read, write), Is.True);

            Assert.That(M13DepartureRiskFacts.TryRecordAyuanOutcome(
                M14AyuanOutcome.Lost, read, write), Is.False);
            Assert.That(M13DepartureRiskFacts.TryRecordAyuanOutcome(
                M14AyuanOutcome.Safe, read, write), Is.True);
        }

        [Test]
        public void InterruptedSaveRetriesCleanlyAndCorruptOrResetSavesNeverFabricateDeparture()
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            var session = new M13DepartureRiskSession(safetyPreparationComplete: true);
            int failOnce = 0;
            Assert.Throws<InvalidOperationException>(() =>
                session.TryConfirmDeparture(M13ApproachRoute.RouteCOldCanalNightRun, read, (k, v) =>
                {
                    if (k == M13DepartureRiskFacts.RouteKey && failOnce++ == 0)
                        throw new InvalidOperationException("Interrupted M13 save");
                    write(k, v);
                }));
            Assert.That(session.IsDeparted, Is.False);
            Assert.That(M13DepartureRiskFacts.TryReadDeparture(read, out M13DepartureRecord? partial), Is.True);
            Assert.That(partial, Is.Null);

            Assert.That(session.TryConfirmDeparture(M13ApproachRoute.RouteCOldCanalNightRun, read, write), Is.True);
            Assert.That(M13DepartureRiskFacts.TryResetForNewVoyage(write), Is.True);
            Assert.That(M13DepartureRiskFacts.TryReadDeparture(read, out M13DepartureRecord? reset), Is.True);
            Assert.That(reset, Is.Null);

            Assert.That(M13DepartureRiskFacts.TryReadDeparture(null, out _), Is.False);
            if (!Maki.Initialized || Maki.Game?.Variables == null)
                Assert.That(M13DepartureRiskFacts.TryReadDeparture(out _), Is.False);
        }
        [Test]
        public void MissingDepartureConfirmationReadbackLeavesSessionRetryable()
        {
            var values = new Dictionary<string, int>();
            var read = Reader(values);
            var session = new M13DepartureRiskSession(true);
            var route = M13ApproachRoute.RouteCOldCanalNightRun;
            Assert.That(session.TryConfirmDeparture(route, read, (k, v) =>
            {
                if (k != M13DepartureRiskFacts.DepartureConfirmedKey)
                    values[k] = v;
            }), Is.False);
            Assert.That(session.IsDeparted, Is.False);
            Assert.That(session.TryConfirmDeparture(route, read, (k, v) => values[k] = v), Is.True);
            Assert.That(session.ConfirmedRoute, Is.EqualTo(route));
        }

        [Test]
        public void SameRouteWithAlteredRiskFactsCannotBeAcknowledged()
        {
            var values = new Dictionary<string, int>();
            var read = Reader(values);
            var session = new M13DepartureRiskSession(false);
            var route = M13ApproachRoute.RouteCOldCanalNightRun;
            session.DeliverQiQueWarning();
            Assert.That(session.TryAcceptHighRiskConsent(), Is.True);
            Assert.That(session.TryConfirmDeparture(route, read, (k, v) =>
                values[k] = k == M13DepartureRiskFacts.SafetyPrepKey ? 1 : v), Is.False);
            Assert.That(session.IsDeparted, Is.False);
            Assert.That(M13DepartureRiskFacts.TryReadDeparture(read, out var saved), Is.True);
            Assert.That(saved.Value.Route, Is.EqualTo(route));
            Assert.That(saved.Value.SafetyPreparationComplete, Is.True);
            int writes = 0;
            Assert.That(session.TryConfirmDeparture(route, read, (k, v) => writes++), Is.False);
            Assert.That(writes, Is.Zero);
        }

        [Test]
        public void LostAcknowledgementRecoversExactDepartureAndBlocksNestedMutation()
        {
            var values = new Dictionary<string, int>();
            var read = Reader(values);
            var session = new M13DepartureRiskSession(false);
            var route = M13ApproachRoute.RouteCOldCanalNightRun;
            session.DeliverQiQueWarning();
            Assert.That(session.TryAcceptHighRiskConsent(), Is.True);
            int writes = 0;
            Assert.Throws<InvalidOperationException>(() =>
                session.TryConfirmDeparture(route, read, (k, v) =>
                {
                    if (++writes == 1)
                    {
                        Assert.That(session.TryConfirmSafetyPreparation(true), Is.False);
                        session.AgreeThreeBellReverseSignal();
                        Assert.That(session.TryConfirmDeparture(M13ApproachRoute.RouteASupervisedCivilian,
                            read, (nestedKey, nestedValue) => Assert.Fail("Nested departure wrote facts")), Is.False);
                    }
                    values[k] = v;
                    if (k == M13DepartureRiskFacts.DepartureConfirmedKey)
                        throw new InvalidOperationException("Lost departure acknowledgement");
                }));
            Assert.That(session.IsDeparted, Is.False);
            Assert.That(session.SafetyPreparationComplete, Is.False);
            Assert.That(session.ThreeBellReverseSignalAgreed, Is.False);
            Assert.That(session.ExplicitHighRiskConsent, Is.True);
            Assert.That(session.TryConfirmDeparture(route, read,
                (k, v) => Assert.Fail("Acknowledgement recovery rewrote facts")), Is.True);
            Assert.That(writes, Is.EqualTo(6));
            Assert.That(session.ConfirmedRoute, Is.EqualTo(route));
        }

        [Test]
        public void AyuanOutcomeCannotBeBackfilledAfterM14OrLaterStoryFactsExist()
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            int ayuanWrites = 0;
            Action<string, int> write = (key, value) =>
            {
                if (key == M13DepartureRiskFacts.AyuanOutcomeKey)
                    ayuanWrites++;
                values[key] = value;
            };

            // Route A's clean settlement is always Safe.
            Assert.That(M13DepartureRiskFacts.TryRecordDeparture(
                new M13DepartureRecord(
                    M13ApproachRoute.RouteASupervisedCivilian,
                    safetyPreparationComplete: true,
                    qiQueWarningGiven: false,
                    explicitHighRiskConsent: false,
                    threeBellReverseSignalAgreed: false),
                read, write), Is.True);

            // Even an interrupted M14 payload must not be interpreted as a
            // blank passage that can have its crew's outcome written later.
            values[M14FinalPassageFacts.PassageOutcomeKey] =
                (int)M14PassageOutcome.RouteASupervisedCivilianEstablished;
            Assert.That(M13DepartureRiskFacts.TryRecordAyuanOutcome(
                M14AyuanOutcome.Safe, read, write), Is.False);
            Assert.That(ayuanWrites, Is.Zero);

            values[M14FinalPassageFacts.PassageOutcomeKey] = 0;
            values[M14FinalPassageFacts.ConfirmedKey] = 1;
            Assert.That(M13DepartureRiskFacts.TryRecordAyuanOutcome(
                M14AyuanOutcome.Safe, read, write), Is.False);
            values[M14FinalPassageFacts.ConfirmedKey] = 0;

            // Later rolls must never be allowed to exist before A Yuan's
            // outcome is first written, even if M14 keys were reset.
            values[M15FinalRollCallFacts.ConfirmedKey] = 1;
            Assert.That(M13DepartureRiskFacts.TryRecordAyuanOutcome(
                M14AyuanOutcome.Safe, read, write), Is.False);
            values[M15FinalRollCallFacts.ConfirmedKey] = 0;

            // Clearing the orphaned facts restores the normal M14 write path.
            Assert.That(M13DepartureRiskFacts.TryRecordAyuanOutcome(
                M14AyuanOutcome.Safe, read, write), Is.True);
            Assert.That(ayuanWrites, Is.EqualTo(1));
        }

    }
}
