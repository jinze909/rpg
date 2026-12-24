using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Scene-callable M09 east-shore night crossing host. Opens only after
    /// the M09 berth table is confirmed and while Ruiya is still unsettled
    /// (and before any M10 fact), with live night-ferry readiness and valid
    /// berth/household counts. When the crossing completes, the owning scene
    /// first accepts the verified outcome through its commit callback; the
    /// host then writes Ruiya's outcome once into the M09 Makinom facts
    /// (M09BerthTableFacts.TryRecordRuiyaOutcome), never a parallel store.
    /// </summary>
    public sealed class M09EastShoreNightCrossingHost : IDisposable
    {
        private readonly Transform parent;
        private readonly Func<bool> nightFerryReady;
        private readonly Func<int> availableBerths;
        private readonly Func<int> observedHouseholdSize;
        private readonly Func<int, bool> confirmActuallyBoarded;
        private readonly Func<M09EastShoreNightCrossingSession, bool> commitVerifiedOutcome;
        private readonly Func<bool> shenLiPresentAtJetty;
        private readonly Func<string, int> getInt;
        private readonly Action<string, int> setInt;
        // An otherwise identical replayed voyage is a different M05 arrival;
        // stale UI must not invoke actual-boarding or save callbacks.
        private int? openedArrivalSequence;
        private int? openedAvailableBerths;
        private int? openedHouseholdSize;
        private M09EastShoreNightCrossingSession session;
        private M09EastShoreNightCrossingView activeView;
        private M09RuiyaOutcome? committedOutcome;
        private int committedBoardedCount;
        private bool verifyingBoarding;
        private bool opening;
        private bool disposed;

        public M09EastShoreNightCrossingSession Session => session;
        public M09EastShoreNightCrossingView ActiveView =>
            activeView != null && !activeView.IsDisposed ? activeView : null;
        public M09RuiyaOutcome? CommittedOutcome => committedOutcome;
        public int CommittedBoardedCount => committedBoardedCount;
        public bool IsCommitted => committedOutcome.HasValue;
        public bool IsDisposed => disposed;

        // commitVerifiedOutcome runs before the Ruiya fact write. If the
        // write is then refused the panel stays open and a retry calls the
        // callback again, so it must be idempotent and must never write
        // M09BerthTableFacts.RuiyaOutcomeKey itself.
        public M09EastShoreNightCrossingHost(
            Transform parent,
            Func<bool> nightFerryReady,
            Func<int> availableBerths,
            Func<int> observedHouseholdSize,
            Func<int, bool> confirmActuallyBoarded,
            Func<M09EastShoreNightCrossingSession, bool> commitVerifiedOutcome,
            Func<string, int> getInt,
            Action<string, int> setInt,
            Func<bool> shenLiPresentAtJetty = null)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.parent = parent;
            this.nightFerryReady = nightFerryReady ??
                throw new ArgumentNullException(nameof(nightFerryReady));
            this.availableBerths = availableBerths ??
                throw new ArgumentNullException(nameof(availableBerths));
            this.observedHouseholdSize = observedHouseholdSize ??
                throw new ArgumentNullException(nameof(observedHouseholdSize));
            this.confirmActuallyBoarded = confirmActuallyBoarded ??
                throw new ArgumentNullException(nameof(confirmActuallyBoarded));
            this.commitVerifiedOutcome = commitVerifiedOutcome ??
                throw new ArgumentNullException(nameof(commitVerifiedOutcome));
            this.shenLiPresentAtJetty = shenLiPresentAtJetty;
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            this.setInt = setInt ?? throw new ArgumentNullException(nameof(setInt));
        }

        public bool TryOpen()
        {
            if (disposed || parent == null || opening)
                return false;

            // Readiness and transfer-count callbacks may synchronously try
            // opening this same dialogue. Only the original caller owns it.
            opening = true;
            try
            {
                return TryOpenCore();
            }
            finally
            {
                opening = false;
            }
        }

        private bool TryOpenCore()
        {
            if (activeView != null && activeView.IsDisposed)
            {
                activeView.Dispose();
                activeView = null;
                openedArrivalSequence = null;
                openedAvailableBerths = null;
                openedHouseholdSize = null;
            }

            if (disposed || parent == null || activeView != null || IsCommitted)
                return false;

            int arrivalSequence = getInt(M05LandingFacts.ArrivalSequenceKey);
            if (arrivalSequence < 0 || !nightFerryReady() || !RuiyaStillUnsettled())
                return false;

            int berths = availableBerths();
            int household = observedHouseholdSize();
            // A count reader may retire the host or advance the arrival.
            // Recheck persisted state before creating the UI, and check
            // lifetime again after the final potentially reentrant read.
            if (berths < 0 || household <= 0 || disposed || parent == null ||
                !RuiyaStillUnsettled() ||
                getInt(M05LandingFacts.ArrivalSequenceKey) != arrivalSequence ||
                disposed || parent == null)
                return false;

            // Capture the scene's party state once for this roll call. A later
            // party change cannot rewrite who asked Ruiya after the scene opened.
            bool shenLiPresent = shenLiPresentAtJetty != null &&
                shenLiPresentAtJetty();
            if (disposed || parent == null || !nightFerryReady() ||
                !RuiyaStillUnsettled() ||
                getInt(M05LandingFacts.ArrivalSequenceKey) != arrivalSequence)
                return false;

            bool qiQueGaveUpCargoRun =
                M09BerthTableFacts.TryRead(getInt, out M09BerthTableRecord? table) && table.HasValue &&
                (table.Value.Exchanges & M09BerthExchangeFlags.QiQueCargoVoyage) != 0;
            M09ShipwrightRecap shipwrightRecap = table.HasValue &&
                (table.Value.Exchanges & M09BerthExchangeFlags.ShipwrightExtraBerths) != 0
                    ? (table.Value.ShipwrightFeePaid ? M09ShipwrightRecap.FeePaid : M09ShipwrightRecap.ShenLiTaught)
                    : M09ShipwrightRecap.None;
            openedArrivalSequence = arrivalSequence;
            openedAvailableBerths = berths;
            openedHouseholdSize = household;
            session = new M09EastShoreNightCrossingSession(berths);
            activeView = new M09EastShoreNightCrossingView(
                parent,
                session,
                household,
                TryVerifyActualBoarding,
                HandleCompleted,
                shenLiPresent,
                qiQueGaveUpCargoRun,
                shipwrightRecap);
            return true;
        }

        private bool TryVerifyActualBoarding(int count)
        {
            // Boarding verification can consume real manifest capacity.
            // A callback that reenters the UI must not verify it twice.
            if (verifyingBoarding || disposed || activeView == null || activeView.IsDisposed)
                return false;

            verifyingBoarding = true;
            try
            {
                // A stale voyage, competing settlement or torn payload
                // invalidates the panel before real boarding begins.
                var boardingView = activeView;
                return IsCurrentVoyage(boardingView) && nightFerryReady() &&
                    RuiyaStillUnsettled() && LiveTransferCountsMatch() &&
                    IsCurrentVoyage(boardingView) &&
                    confirmActuallyBoarded(count) && IsCurrentVoyage(boardingView);
            }
            finally
            {
                verifyingBoarding = false;
            }
        }

        private void HandleCompleted(M09EastShoreNightCrossingSession completed)
        {
            var submittingView = activeView;
            if (disposed || submittingView == null || submittingView.IsDisposed ||
                completed != session || !completed.IsComplete ||
                !completed.Outcome.HasValue || !nightFerryReady() ||
                // A competing Ruiya settlement, a missing, torn or corrupted
                // M09 table, or orphaned Act-3 downstream facts must not be
                // overwritten by this panel.
                !RuiyaStillUnsettled() ||
                !IsCurrentVoyage(submittingView) || !LiveTransferCountsMatch(
                    allowVerifiedBoardingConsumption: true) ||
                // The transfer-count callbacks may replay the voyage, so the
                // voyage is checked again after them; not a duplicate.
                !IsCurrentVoyage(submittingView))
                throw new InvalidOperationException(
                    "Night crossing outcome cannot be committed while scene is not ready.");

            if (!commitVerifiedOutcome(completed))
                throw new InvalidOperationException(
                    "Authoritative M09 night crossing commit was declined or incomplete.");

            // The scene callback may retire the panel, replace the voyage or
            // settle Ruiya elsewhere. Recheck before the single fact write.
            if (disposed || submittingView.IsDisposed || completed != session ||
                !IsCurrentVoyage(submittingView) || !RuiyaStillUnsettled() ||
                !M09BerthTableFacts.TryRecordRuiyaOutcome(
                    completed.Outcome.Value, getInt, setInt))
                throw new InvalidOperationException(
                    "Authoritative M09 night crossing commit was declined or incomplete.");

            committedOutcome = completed.Outcome;
            committedBoardedCount = completed.ActuallyBoardedCount;
            activeView?.Dispose();
            activeView = null;
            openedArrivalSequence = null;
            openedAvailableBerths = null;
            openedHouseholdSize = null;
        }

        // The crossing belongs between the confirmed table and M10: Ruiya
        // can be settled once, and never beside a missing or torn table.
        private bool RuiyaStillUnsettled()
        {
            return M09BerthTableFacts.CanRecordRuiyaOutcome(getInt);
        }

        // Before verifying boarding, the live berth and household counts
        // must still equal those observed when the dialogue opened. After
        // confirmed boarding, some ferry controllers immediately deduct
        // precisely those occupied berths. That change is expected evidence
        // consumption, not another party stealing capacity. Refusals and
        // deferrals never occupy any berths, so they require an exact match.
        private bool LiveTransferCountsMatch(
            bool allowVerifiedBoardingConsumption = false)
        {
            int? berths = openedAvailableBerths;
            int? household = openedHouseholdSize;
            var expected = activeView;
            var expectedSession = session;
            if (!IsOpenView(expected) || !berths.HasValue || !household.HasValue ||
                observedHouseholdSize() != household.Value || !IsOpenView(expected))
                return false;

            int liveBerths = availableBerths();
            if (!IsOpenView(expected) || openedAvailableBerths != berths ||
                openedHouseholdSize != household || session != expectedSession)
                return false;
            if (liveBerths == berths.Value)
                return true;
            return allowVerifiedBoardingConsumption &&
                expectedSession != null && expectedSession.Outcome == M09RuiyaOutcome.Rescued &&
                expectedSession.ActuallyBoardedCount > 0 &&
                liveBerths == berths.Value - expectedSession.ActuallyBoardedCount;
        }

        private bool IsCurrentVoyage(M09EastShoreNightCrossingView expected)
        {
            int? arrival = openedArrivalSequence;
            if (!IsOpenView(expected) || !arrival.HasValue ||
                getInt(M05LandingFacts.ArrivalSequenceKey) != arrival.Value ||
                !IsOpenView(expected) || openedArrivalSequence != arrival)
                return false;

            // Legacy saves and scene-only tests may not carry a monotonic
            // arrival counter yet. Once an actual M05 arrival has minted one,
            // a reset clears its completion marker BEFORE the next arrival
            // increments the sequence; do not verify boarding in that gap.
            if (arrival.Value != 0 &&
                (!M05LandingFacts.TryRead(getInt, out M05LandingReport? landing) ||
                 !landing.HasValue))
                return false;
            return IsOpenView(expected) && openedArrivalSequence == arrival &&
                getInt(M05LandingFacts.ArrivalSequenceKey) == arrival.Value &&
                IsOpenView(expected) && openedArrivalSequence == arrival;
        }

        private bool IsOpenView(M09EastShoreNightCrossingView expected)
        {
            return !disposed && parent != null && expected != null &&
                activeView == expected && !expected.IsDisposed;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            activeView?.Dispose();
            activeView = null;
            openedArrivalSequence = null;
            openedAvailableBerths = null;
            openedHouseholdSize = null;
        }
    }
}
