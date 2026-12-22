using System;
using System.Collections.Generic;
using GamingIsLove.Makinom;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class M14FinalPassageTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        internal static void SeedM13Departure(
            Dictionary<string, int> values,
            M13ApproachRoute route,
            bool safetyPrepComplete,
            bool qiWarning = false,
            bool highRiskConsent = false,
            bool threeBellSignal = false)
        {
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            Assert.That(M13DepartureRiskFacts.TryRecordDeparture(new M13DepartureRecord(
                route, safetyPrepComplete, qiWarning, highRiskConsent, threeBellSignal),
                read, write), Is.True);
        }

        [Test]
        public void RouteARequiresM13CredentialsSingleLuDispositionAndGuaranteesAyuanSafe()
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            Assert.That(M14FinalPassageSession.TryCreateFromSavedFacts(read, out var blocked), Is.False);
            Assert.That(blocked, Is.Null);

            SeedM13Departure(values, M13ApproachRoute.RouteASupervisedCivilian, safetyPrepComplete: true);
            Assert.That(M14FinalPassageSession.TryCreateFromSavedFacts(read, out var session), Is.True);

            // Wrong route action or missing credentials must fail.
            Assert.That(session.TryResolveRouteBBellTowerAssault(true, M14BorderForceAction.StopAtEscort), Is.False);
            Assert.That(session.TryResolveRouteASupervisedSquare(
                validSupervisionCredentials: false, validPortGuarantee: true,
                M14LuJunDisposition.RelievedOfCommand), Is.False);

            Assert.That(session.TryResolveRouteASupervisedSquare(
                validSupervisionCredentials: true, validPortGuarantee: true,
                M14LuJunDisposition.RelievedOfCommand), Is.True);
            Assert.That(session.Phase, Is.EqualTo(M14Phase.CivilianExitVerification));

            // Zero total civilians cannot pass verification.
            Assert.That(session.TryVerifyCivilianExit(0, 0, 0), Is.False);
            Assert.That(session.TryVerifyCivilianExit(18, 4, 3), Is.True);

            // Route A guarantees A Yuan Safe.
            Assert.That(session.TrySettleAyuanAndCommit(M14AyuanOutcome.Lost, read, write), Is.False);
            Assert.That(session.TrySettleAyuanAndCommit(M14AyuanOutcome.Safe, read, write), Is.True);

            Assert.That(session.IsCompleted, Is.True);
            Assert.That(session.CompletedRecord.Value.UnlocksMainEnding, Is.True);
            Assert.That(session.CompletedRecord.Value.PassageOutcome,
                Is.EqualTo(M14PassageOutcome.RouteASupervisedCivilianEstablished));
            Assert.That(session.CompletedRecord.Value.TotalAccountedCivilians, Is.EqualTo(25));
        }

        [Test]
        public void RouteBHighRiskConsentAllowsNonSafeAyuanAndRecordsBorderForceAction()
        {
            var values = new Dictionary<string, int>();
            SeedM13Departure(values, M13ApproachRoute.RouteBBellTowerAssault,
                safetyPrepComplete: false, qiWarning: true, highRiskConsent: true, threeBellSignal: true);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            Assert.That(M14FinalPassageSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            Assert.That(session.TryResolveRouteBBellTowerAssault(
                threeOpenDoorBellsRung: false, M14BorderForceAction.StopAtEscort), Is.False);
            Assert.That(session.TryResolveRouteBBellTowerAssault(
                threeOpenDoorBellsRung: true, M14BorderForceAction.PursueAndSeizeWarehouses), Is.True);
            Assert.That(session.TryVerifyCivilianExit(14, 2, 0), Is.True);
            Assert.That(session.TrySettleAyuanAndCommit(
                M14AyuanOutcome.SeverelyInjuredRetired, read, write), Is.True);

            Assert.That(M14FinalPassageFacts.TryRead(read, out M14FinalPassageRecord? saved), Is.True);
            Assert.That(saved.Value.BorderForceAction, Is.EqualTo(M14BorderForceAction.PursueAndSeizeWarehouses));
            Assert.That(saved.Value.AyuanOutcome, Is.EqualTo(M14AyuanOutcome.SeverelyInjuredRetired));
            Assert.That(M13DepartureRiskFacts.TryReadAyuanOutcome(read, out M14AyuanOutcome? m13Ayuan), Is.True);
            Assert.That(m13Ayuan, Is.EqualTo(M14AyuanOutcome.SeverelyInjuredRetired));
        }

        [Test]
        public void RouteCCommitRecoversFromInterruptedWriteAndLostAckAfterConfirm()
        {
            var values = new Dictionary<string, int>();
            SeedM13Departure(values, M13ApproachRoute.RouteCOldCanalNightRun, safetyPrepComplete: true);
            Func<string, int> read = Reader(values);
            int preCommitFails = 0;
            int confirmCommits = 0;
            Action<string, int> unstable = (k, v) =>
            {
                if (k == M14FinalPassageFacts.PassageOutcomeKey && preCommitFails++ == 0)
                    throw new InvalidOperationException("Interrupted before confirm");
                values[k] = v;
                if (k == M14FinalPassageFacts.ConfirmedKey && v == 1 && ++confirmCommits == 1)
                    throw new InvalidOperationException("Lost ack after confirm");
            };

            Assert.That(M14FinalPassageSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            Assert.That(session.TryResolveRouteCOldCanalRun(
                fogRelayCompleted: true, fogMasteryBonusAvailable: true), Is.True);
            Assert.That(session.TryVerifyCivilianExit(20, 0, 2), Is.True);

            Assert.Throws<InvalidOperationException>(() =>
                session.TrySettleAyuanAndCommit(M14AyuanOutcome.Safe, read, unstable));
            Assert.That(session.IsCompleted, Is.False);

            Assert.Throws<InvalidOperationException>(() =>
                session.TrySettleAyuanAndCommit(M14AyuanOutcome.Safe, read, unstable));
            Assert.That(confirmCommits, Is.EqualTo(1));

            Assert.That(session.TrySettleAyuanAndCommit(M14AyuanOutcome.Safe, read, unstable), Is.True);
            Assert.That(confirmCommits, Is.EqualTo(1));
            Assert.That(session.CompletedRecord.Value.FogMasteryBonusApplied, Is.True);
        }

        [Test]
        public void NestedSettlementCannotChangeAyuanOutcomeOrReopenTheVerifiedCensus()
        {
            var values = new Dictionary<string, int>();
            SeedM13Departure(values, M13ApproachRoute.RouteCOldCanalNightRun,
                safetyPrepComplete: false, qiWarning: true, highRiskConsent: true);
            Func<string, int> read = Reader(values);
            Assert.That(M14FinalPassageSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            Assert.That(session.TryResolveRouteCOldCanalRun(true, false), Is.True);
            Assert.That(session.TryVerifyCivilianExit(20, 1, 2), Is.True);

            int nestedWrites = 0;
            int confirmWrites = 0;
            bool attempted = false;
            Action<string, int> nestedWrite = (k, v) =>
            {
                nestedWrites++;
                values[k] = v;
            };
            Action<string, int> write = (k, v) =>
            {
                if (!attempted)
                {
                    attempted = true;
                    // The reopen operation is deliberately host-internal.
                    // Exercise it without widening the runtime API for tests.
                    var reopen = typeof(M14FinalPassageSession).GetMethod(
                        "TryReopenCivilianExitVerification",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    Assert.That(reopen, Is.Not.Null);
                    Assert.That(reopen.Invoke(session, null), Is.EqualTo(false));
                    Assert.That(session.TryVerifyCivilianExit(1, 0, 0), Is.False);
                    Assert.That(session.TrySettleAyuanAndCommit(M14AyuanOutcome.Lost, read, nestedWrite), Is.False);
                    Assert.That(session.TrySettleAyuanAndCommit(
                        M14AyuanOutcome.SeverelyInjuredRetired, read, nestedWrite), Is.False);
                    Assert.That(session.IsCompleted, Is.False);
                }
                values[k] = v;
                if (k == M14FinalPassageFacts.ConfirmedKey)
                    confirmWrites++;
            };

            // The missed withdrawal window has only the script's two outcomes.
            Assert.That(session.TrySettleAyuanAndCommit(M14AyuanOutcome.Safe, read, write), Is.False);
            Assert.That(attempted, Is.False);
            Assert.That(M14FinalPassageFacts.HasAnyPersistedFacts(read), Is.False);
            Assert.That(session.TrySettleAyuanAndCommit(
                M14AyuanOutcome.SeverelyInjuredRetired, read, write), Is.True);
            Assert.That(attempted, Is.True);
            Assert.That(nestedWrites, Is.Zero);
            Assert.That(confirmWrites, Is.EqualTo(1));
            Assert.That(session.IsCompleted, Is.True);
            Assert.That(M14FinalPassageFacts.TryRead(read, out var saved), Is.True);
            Assert.That(saved.HasValue, Is.True);
            Assert.That(saved.Value.AyuanOutcome, Is.EqualTo(M14AyuanOutcome.SeverelyInjuredRetired));
            Assert.That(saved.Value.VerifiedDepartingCount, Is.EqualTo(20));
            Assert.That(saved.Value.VerifiedStayingCount, Is.EqualTo(1));
            Assert.That(saved.Value.UndecidedHoldingTicketCount, Is.EqualTo(2));
            Assert.That(M13DepartureRiskFacts.TryReadAyuanOutcome(read, out var crewOutcome), Is.True);
            Assert.That(crewOutcome, Is.EqualTo(M14AyuanOutcome.SeverelyInjuredRetired));
        }

        [Test]
        public void MismatchedRouteOutcomeCorruptDataAndUpstreamResetFailClosed()
        {
            var values = new Dictionary<string, int>();
            SeedM13Departure(values, M13ApproachRoute.RouteCOldCanalNightRun, safetyPrepComplete: true);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            // Cannot claim Route A ending while M13 departed on Route C.
            Assert.That(M14FinalPassageFacts.TryRecord(new M14FinalPassageRecord(
                M13ApproachRoute.RouteCOldCanalNightRun,
                M14PassageOutcome.RouteASupervisedCivilianEstablished,
                true, 10, 0, 0,
                M14BorderForceAction.NotRouteB, M14LuJunDisposition.NotSettledInRouteA,
                M14AyuanOutcome.Safe, false), read, write), Is.False);

            Assert.That(M14FinalPassageFacts.TryRecord(new M14FinalPassageRecord(
                M13ApproachRoute.RouteCOldCanalNightRun,
                M14PassageOutcome.RouteCNeutralBypassEstablished,
                true, 10, 0, 0,
                M14BorderForceAction.NotRouteB, M14LuJunDisposition.NotSettledInRouteA,
                M14AyuanOutcome.Safe, false), read, write), Is.True);

            values[M14FinalPassageFacts.PassageOutcomeKey] = 99;
            Assert.That(M14FinalPassageFacts.TryRead(read, out M14FinalPassageRecord? corrupt), Is.True);
            Assert.That(corrupt, Is.Null);

            values[M14FinalPassageFacts.PassageOutcomeKey] =
                (int)M14PassageOutcome.RouteCNeutralBypassEstablished;
            Assert.That(M13DepartureRiskFacts.TryResetForNewVoyage(write), Is.True);
            Assert.That(M14FinalPassageFacts.TryRead(read, out M14FinalPassageRecord? stale), Is.True);
            Assert.That(stale, Is.Null);

            Assert.That(M14FinalPassageFacts.TryResetForNewVoyage(write), Is.True);
            Assert.That(values[M14FinalPassageFacts.ConfirmedKey], Is.Zero);
            Assert.That(M14FinalPassageFacts.TryRead(null, out _), Is.False);
            Assert.That(M14FinalPassageFacts.TryResetForNewVoyage(null), Is.False);
            if (!Maki.Initialized || Maki.Game?.Variables == null)
                Assert.That(M14FinalPassageFacts.TryRead(out _), Is.False);
        }
        [Test]
        public void RouteARejectsOverflowingCensusAndAllowsCorrectedCounts()
        {
            AssertOverflowingCensusCannotAdvanceOrPersistAndCorrectedCountsCanRetry(M13ApproachRoute.RouteASupervisedCivilian);
        }

        [Test]
        public void RouteBRejectsOverflowingCensusAndAllowsCorrectedCounts()
        {
            AssertOverflowingCensusCannotAdvanceOrPersistAndCorrectedCountsCanRetry(M13ApproachRoute.RouteBBellTowerAssault);
        }

        [Test]
        public void RouteCRejectsOverflowingCensusAndAllowsCorrectedCounts()
        {
            AssertOverflowingCensusCannotAdvanceOrPersistAndCorrectedCountsCanRetry(M13ApproachRoute.RouteCOldCanalNightRun);
        }

        private static void AssertOverflowingCensusCannotAdvanceOrPersistAndCorrectedCountsCanRetry(M13ApproachRoute route)
        {
            var values = new Dictionary<string, int>();
            SeedM13Departure(values, route, safetyPrepComplete: true,
                threeBellSignal: route == M13ApproachRoute.RouteBBellTowerAssault);
            Func<string, int> read = Reader(values);
            int writes = 0;
            Action<string, int> write = (k, v) => { writes++; values[k] = v; };
            Assert.That(M14FinalPassageSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            ResolveRoute(session, route);

            // Three large positive counts wrap to a positive int in unchecked arithmetic.
            Assert.That(session.TryVerifyCivilianExit(int.MaxValue, int.MaxValue, 3), Is.False);
            Assert.That(session.TryVerifyCivilianExit(int.MaxValue, 1, 0), Is.False);
            Assert.That(session.Phase, Is.EqualTo(M14Phase.CivilianExitVerification));
            Assert.That(session.CivilianExitVerified, Is.False);
            var invalid = RecordForRoute(route, int.MaxValue, int.MaxValue, 3);
            Assert.That(invalid.UnlocksMainEnding, Is.False);
            Assert.That(M14FinalPassageFacts.TryRecord(invalid, read, write), Is.False);
            Assert.That(writes, Is.Zero);

            Assert.That(session.TryVerifyCivilianExit(12, 2, 1), Is.True);
            Assert.That(session.TrySettleAyuanAndCommit(M14AyuanOutcome.Safe, read, write), Is.True);
            Assert.That(session.CompletedRecord.Value.TotalAccountedCivilians, Is.EqualTo(15));

            // An otherwise confirmed save with a wrapped total must not unlock M15.
            values[M14FinalPassageFacts.DepartingCountKey] = int.MaxValue;
            values[M14FinalPassageFacts.StayingCountKey] = int.MaxValue;
            values[M14FinalPassageFacts.UndecidedCountKey] = 3;
            Assert.That(M14FinalPassageFacts.TryRead(read, out var corrupt), Is.True);
            Assert.That(corrupt, Is.Null);
        }

        [Test]
        public void RouteBRequiresActualDepartingCivilians()
        {
            AssertPassageRequiresActualDepartingCivilians(M13ApproachRoute.RouteBBellTowerAssault);
        }

        [Test]
        public void RouteCRequiresActualDepartingCivilians()
        {
            AssertPassageRequiresActualDepartingCivilians(M13ApproachRoute.RouteCOldCanalNightRun);
        }

        private static void AssertPassageRequiresActualDepartingCivilians(M13ApproachRoute route)
        {
            var values = new Dictionary<string, int>();
            SeedM13Departure(values, route, safetyPrepComplete: true,
                threeBellSignal: route == M13ApproachRoute.RouteBBellTowerAssault);
            Func<string, int> read = Reader(values);
            int writes = 0;
            Action<string, int> write = (k, v) => { writes++; values[k] = v; };
            Assert.That(M14FinalPassageSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            ResolveRoute(session, route);
            Assert.That(session.TryVerifyCivilianExit(0, 7, 2), Is.False);
            Assert.That(session.Phase, Is.EqualTo(M14Phase.CivilianExitVerification));
            var invalid = RecordForRoute(route, 0, 7, 2);
            Assert.That(invalid.UnlocksMainEnding, Is.False);
            Assert.That(M14FinalPassageFacts.TryRecord(invalid, read, write), Is.False);
            Assert.That(writes, Is.Zero);

            Assert.That(session.TryVerifyCivilianExit(1, 7, 2), Is.True);
            Assert.That(session.TrySettleAyuanAndCommit(M14AyuanOutcome.Safe, read, write), Is.True);
            Assert.That(session.CompletedRecord.Value.UnlocksMainEnding, Is.True);
            values[M14FinalPassageFacts.DepartingCountKey] = 0;
            Assert.That(M14FinalPassageFacts.TryRead(read, out var corrupt), Is.True);
            Assert.That(corrupt, Is.Null);
        }

        [Test]
        public void SupervisedCivilianRouteRetainsVoluntaryStayAndTicketCounts()
        {
            var values = new Dictionary<string, int>();
            var route = M13ApproachRoute.RouteASupervisedCivilian;
            SeedM13Departure(values, route, safetyPrepComplete: true);
            Func<string, int> read = Reader(values);
            Assert.That(M14FinalPassageSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            ResolveRoute(session, route);
            Assert.That(session.TryVerifyCivilianExit(0, 7, 2), Is.True);
            Assert.That(session.TrySettleAyuanAndCommit(M14AyuanOutcome.Safe, read,
                (k, v) => values[k] = v), Is.True);
            Assert.That(session.CompletedRecord.Value.TotalAccountedCivilians, Is.EqualTo(9));
        }

        [Test]
        public void YiLeiAuthorityAndLuJunPassPresenceRoundTripValidateIsolationAndReset()
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            // Route A persists both presence facts cleanly and reads them back.
            SeedM13Departure(values, M13ApproachRoute.RouteASupervisedCivilian, safetyPrepComplete: true);
            Assert.That(M14FinalPassageSession.TryCreateFromSavedFacts(
                read, yiLeiPresentWithAuthority: true, luJunPresentAtPass: true,
                out var session), Is.True);
            Assert.That(session.YiLeiPresentWithAuthority, Is.True);
            Assert.That(session.LuJunPresentAtPass, Is.True);
            Assert.That(session.TryResolveRouteASupervisedSquare(
                true, true, M14LuJunDisposition.RelievedOfCommand), Is.True);
            Assert.That(session.TryVerifyCivilianExit(12, 4, 2), Is.True);
            Assert.That(session.TrySettleAyuanAndCommit(M14AyuanOutcome.Safe, read, write), Is.True);

            Assert.That(M14FinalPassageFacts.TryRead(read, out var saved), Is.True);
            Assert.That(saved.HasValue, Is.True);
            Assert.That(saved.Value.YiLeiPresentWithAuthority, Is.True);
            Assert.That(saved.Value.LuJunPresentAtPass, Is.True);

            // Corrupt values on either presence key must fail closed on TryRead.
            values[M14FinalPassageFacts.YiLeiAuthorityKey] = 2;
            Assert.That(M14FinalPassageFacts.TryRead(read, out var corruptYiLei), Is.True);
            Assert.That(corruptYiLei, Is.Null);
            values[M14FinalPassageFacts.YiLeiAuthorityKey] = 1;

            values[M14FinalPassageFacts.LuJunPresentKey] = -1;
            Assert.That(M14FinalPassageFacts.TryRead(read, out var corruptLuJun), Is.True);
            Assert.That(corruptLuJun, Is.Null);
            values[M14FinalPassageFacts.LuJunPresentKey] = 1;

            // Reset clears both keys so HasAnyPersistedFacts returns false once M13 Ayuan outcome is also cleared.
            Assert.That(M14FinalPassageFacts.TryResetForNewVoyage(write), Is.True);
            Assert.That(M13DepartureRiskFacts.TryResetForNewVoyage(write), Is.True);
            Assert.That(values[M14FinalPassageFacts.YiLeiAuthorityKey], Is.Zero);
            Assert.That(values[M14FinalPassageFacts.LuJunPresentKey], Is.Zero);
            Assert.That(M14FinalPassageFacts.HasAnyPersistedFacts(read), Is.False);

            // Torn presence key alone is detected by HasAnyPersistedFacts.
            values[M14FinalPassageFacts.YiLeiAuthorityKey] = 1;
            Assert.That(M14FinalPassageFacts.HasAnyPersistedFacts(read), Is.True);
            values[M14FinalPassageFacts.YiLeiAuthorityKey] = 0;

            values[M14FinalPassageFacts.LuJunPresentKey] = 1;
            Assert.That(M14FinalPassageFacts.HasAnyPersistedFacts(read), Is.True);
            values[M14FinalPassageFacts.LuJunPresentKey] = 0;

            // Route B and Route C reject records asserting Route A witness attendance.
            var routeBValues = new Dictionary<string, int>();
            SeedM13Departure(routeBValues, M13ApproachRoute.RouteBBellTowerAssault,
                safetyPrepComplete: true, threeBellSignal: true);
            Func<string, int> readB = Reader(routeBValues);
            Action<string, int> writeB = (k, v) => routeBValues[k] = v;
            var invalidRouteB = new M14FinalPassageRecord(
                M13ApproachRoute.RouteBBellTowerAssault,
                M14PassageOutcome.RouteBArmedPassageEstablished,
                true, 5, 2, 1,
                M14BorderForceAction.StopAtEscort,
                M14LuJunDisposition.NotSettledInRouteA,
                M14AyuanOutcome.Safe,
                false,
                yiLeiPresentWithAuthority: true,
                luJunPresentAtPass: false);
            Assert.That(M14FinalPassageFacts.TryRecord(invalidRouteB, readB, writeB), Is.False);

            var routeCValues = new Dictionary<string, int>();
            SeedM13Departure(routeCValues, M13ApproachRoute.RouteCOldCanalNightRun, safetyPrepComplete: true);
            Func<string, int> readC = Reader(routeCValues);
            Action<string, int> writeC = (k, v) => routeCValues[k] = v;
            var invalidRouteC = new M14FinalPassageRecord(
                M13ApproachRoute.RouteCOldCanalNightRun,
                M14PassageOutcome.RouteCNeutralBypassEstablished,
                true, 5, 2, 1,
                M14BorderForceAction.NotRouteB,
                M14LuJunDisposition.NotSettledInRouteA,
                M14AyuanOutcome.Safe,
                false,
                yiLeiPresentWithAuthority: false,
                luJunPresentAtPass: true);
            Assert.That(M14FinalPassageFacts.TryRecord(invalidRouteC, readC, writeC), Is.False);
        }

        [Test]
        public void RouteAViewRendersAuthoredYiLeiAndLuJunBranchesBilinguallyAndRevalidatesLive()
        {
            var root = new GameObject("M14 Route A Yi Lei and Lu Jun test");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            SeedM13Departure(values, M13ApproachRoute.RouteASupervisedCivilian, safetyPrepComplete: true);

            bool yiLeiAuthority = true;
            bool luJunAtPass = true;
            M14FinalPassageHost host = null;
            string savedLanguage = RpgUiLocalization.Language;
            try
            {
                host = new M14FinalPassageHost(
                    root.transform,
                    () => true,
                    () => true,
                    () => true,
                    () => false,
                    () => false,
                    () => false,
                    () => new M14CivilianCounts(12, 3, 2),
                    () => yiLeiAuthority,
                    () => luJunAtPass,
                    read,
                    write);

                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                Assert.That(view, Is.Not.Null);

                view.Pager.FinishAll();
                view.RelieveLuJunButton.onClick.Invoke();
                Assert.That(host.Session.Phase, Is.EqualTo(M14Phase.CivilianExitVerification));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Pager.FullText, Does.Contain("伊蕾把监察副本一页一页摊开"));
                Assert.That(view.Pager.FullText, Does.Contain("伊蕾：“一张还船票，另一张问各人的打算。”"));
                Assert.That(view.Pager.FullText, Does.Contain("伊蕾：“天亮了再来。这一行给你留着。”"));
                Assert.That(view.Pager.FullText, Does.Contain("钟楼的栏杆边，陆钧站在高处"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(view.Pager.FullText, Does.Contain("Yi Lei spreads the supervision copy page by page"));
                Assert.That(view.Pager.FullText, Does.Contain("Yi Lei: \"One to return tickets, the other to ask what each person wants.\""));
                Assert.That(view.Pager.FullText, Does.Contain("Yi Lei: \"Come back at first light. This line is yours.\""));
                Assert.That(view.Pager.FullText, Does.Contain("By the bell-tower railing, Lu Jun stands above the square"));

                view.Pager.FinishAll();
                view.VerifyCivilianExitButton.onClick.Invoke();
                Assert.That(host.Session.Phase, Is.EqualTo(M14Phase.AyuanPositionResolution));

                // Flipping live presence before commit must block persistence.
                view.Pager.FinishAll();
                luJunAtPass = false;
                view.SettleAyuanSafeButton.onClick.Invoke();
                Assert.That(host.IsCompleted, Is.False);
                Assert.That(M14FinalPassageFacts.HasAnyPersistedFacts(read), Is.False);

                // Restoring live presence allows commit and persists both flags.
                luJunAtPass = true;
                view.Pager.FinishAll();
                view.SettleAyuanSafeButton.onClick.Invoke();
                Assert.That(host.IsCompleted, Is.True);
                Assert.That(M14FinalPassageFacts.TryRead(read, out var record), Is.True);
                Assert.That(record.HasValue, Is.True);
                Assert.That(record.Value.YiLeiPresentWithAuthority, Is.True);
                Assert.That(record.Value.LuJunPresentAtPass, Is.True);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(savedLanguage);
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void ResolveRoute(M14FinalPassageSession session, M13ApproachRoute route)
        {
            bool resolved;
            switch (route)
            {
                case M13ApproachRoute.RouteASupervisedCivilian:
                    resolved = session.TryResolveRouteASupervisedSquare(true, true,
                        M14LuJunDisposition.Detained);
                    break;
                case M13ApproachRoute.RouteBBellTowerAssault:
                    resolved = session.TryResolveRouteBBellTowerAssault(true,
                        M14BorderForceAction.StopAtEscort);
                    break;
                default:
                    resolved = session.TryResolveRouteCOldCanalRun(true, false);
                    break;
            }
            Assert.That(resolved, Is.True);
        }

        private static M14FinalPassageRecord RecordForRoute(M13ApproachRoute route,
            int departing, int staying, int undecided)
        {
            return new M14FinalPassageRecord(route,
                M14FinalPassageFacts.ExpectedEstablishedOutcome(route), true,
                departing, staying, undecided,
                route == M13ApproachRoute.RouteBBellTowerAssault
                    ? M14BorderForceAction.StopAtEscort : M14BorderForceAction.NotRouteB,
                route == M13ApproachRoute.RouteASupervisedCivilian
                    ? M14LuJunDisposition.Detained : M14LuJunDisposition.NotSettledInRouteA,
                M14AyuanOutcome.Safe, false);
        }
    }
}
