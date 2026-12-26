using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Scene-callable M10 ("靖湾会盟") host. Enforces verified M09BerthTableFacts,
    /// live Jingwan assembly presence, monotonic M05 arrival identity, and clean
    /// M10AssemblyFacts state (blocking torn/partial saves) before opening
    /// M10AssemblyView, and persists the outcome through M10AssemblySession with
    /// retry-safe idempotent commit recovery.
    /// </summary>
    public sealed class M10AssemblyHost : IDisposable
    {
        private readonly Transform parent;
        private readonly Func<bool> atJingwanAssembly;
        private readonly Func<bool> atLinchaoFerry;
        private readonly Func<bool> threeRecordsMatched;
        private readonly Func<bool> carriesM02BattleReport;
        private readonly Func<string, int> getInt;
        private readonly Action<string, int> setInt;
        private M10AssemblySession session;
        private M10AssemblyView activeView;
        private M10WorldNoticeThreeView activeWorldNoticeView;
        private int? openedArrivalSequence;
        private bool disposed;
        private bool opening;

        public M10AssemblySession Session => session;
        public M10AssemblyView ActiveView =>
            (activeView != null && !activeView.IsDisposed) ? activeView : null;
        public M10WorldNoticeThreeView ActiveWorldNoticeView
        {
            get
            {
                if (activeWorldNoticeView != null && activeWorldNoticeView.IsDisposed)
                {
                    activeWorldNoticeView.Dispose();
                    activeWorldNoticeView = null;
                }
                return activeWorldNoticeView;
            }
        }
        public bool IsDisposed => disposed;
        public bool IsCompleted =>
            M10AssemblyFacts.TryRead(getInt, out M10AssemblyRecord? saved) &&
            saved.HasValue;

        public M10AssemblyHost(
            Transform parent,
            Func<bool> atJingwanAssembly,
            Func<bool> threeRecordsMatched,
            Func<bool> carriesM02BattleReport,
            Func<string, int> getInt,
            Action<string, int> setInt,
            Func<bool> atLinchaoFerry = null)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.parent = parent;
            this.atJingwanAssembly = atJingwanAssembly ??
                throw new ArgumentNullException(nameof(atJingwanAssembly));
            this.atLinchaoFerry = atLinchaoFerry ?? (() => false);
            this.threeRecordsMatched = threeRecordsMatched ??
                throw new ArgumentNullException(nameof(threeRecordsMatched));
            this.carriesM02BattleReport = carriesM02BattleReport ??
                throw new ArgumentNullException(nameof(carriesM02BattleReport));
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            this.setInt = setInt ?? throw new ArgumentNullException(nameof(setInt));
        }

        public bool TryOpen()
        {
            if (disposed || parent == null || opening)
                return false;

            // The ferry notice and assembly share one opening slot, even
            // when scene or fact readers synchronously dispatch another open.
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
            }
            if (activeWorldNoticeView != null && activeWorldNoticeView.IsDisposed)
            {
                activeWorldNoticeView.Dispose();
                activeWorldNoticeView = null;
                openedArrivalSequence = null;
            }
            if (disposed || parent == null || activeView != null ||
                activeWorldNoticeView != null)
                return false;

            int arrivalSequence = getInt(M05LandingFacts.ArrivalSequenceKey);
            if (arrivalSequence < 0 || HasAnyPersistedFacts())
                return false;

            if (atLinchaoFerry())
            {
                if (M10AssemblyFacts.HasOrphanedDownstreamFacts(getInt) ||
                    !M05LandingFacts.TryRead(getInt, out M05LandingReport? landing) ||
                    !landing.HasValue ||
                    !M09BerthTableFacts.TryRead(getInt, out M09BerthTableRecord? berth) ||
                    !berth.HasValue ||
                    !M10WorldNoticeThreeFacts.TryReadForCurrentArrival(getInt, out bool noticeObserved) ||
                    noticeObserved)
                    return false;

                if (!CanPublishOpening(arrivalSequence))
                    return false;

                openedArrivalSequence = arrivalSequence;
                activeWorldNoticeView = new M10WorldNoticeThreeView(
                    parent, HandleNoticeAcknowledge);
                return true;
            }

            if (!atJingwanAssembly() ||
                !M10AssemblySession.TryCreateFromSavedFacts(getInt, out M10AssemblySession created) ||
                !CanPublishOpening(arrivalSequence))
                return false;

            session = created;
            openedArrivalSequence = arrivalSequence;
            activeView = new M10AssemblyView(
                parent,
                session,
                threeRecordsMatched,
                carriesM02BattleReport,
                () => M10AssemblyFacts.EvaluateRC02LeveragePenalty(getInt),
                () => M10AssemblyFacts.EvaluateRC05SupplyNeed(getInt),
                HandleCommitRequested,
                // The hall opens at the quay only after Yi Lei's bench matched the names.
                matchedAtBench: threeRecordsMatched,
                // Read-only: the hall shows the roster cases already settled.
                rosterEvidence: () => M10AssemblyFacts.ReadRosterEvidence(getInt),
                // Han Qiao counted the three calls at the memorial (M00).
                waitedForThirdCall: () =>
                    M00RollCallFacts.TryRead(getInt, out M00RollCallOutcome reveal) &&
                    reveal == M00RollCallOutcome.AnsweredThird,
                // Read-only: Rus's fate, the ledger and Yi Da from the M07 night.
                extractionNight: () =>
                    M07ExtractionFacts.TryRead(getInt, out M07ExtractionRecord? night) ? night : null,
                // Read-only: news from the regional stories already settled.
                readFacts: getInt);
            return true;
        }

        private bool CanPublishOpening(int arrivalSequence)
        {
            return !disposed && parent != null &&
                getInt(M05LandingFacts.ArrivalSequenceKey) == arrivalSequence &&
                !disposed && parent != null;
        }

        private bool HandleNoticeAcknowledge()
        {
            if (disposed || activeWorldNoticeView == null ||
                activeWorldNoticeView.IsDisposed || !atLinchaoFerry() ||
                !openedArrivalSequence.HasValue ||
                getInt(M05LandingFacts.ArrivalSequenceKey) != openedArrivalSequence.Value)
                return false;

            return M10WorldNoticeThreeFacts.TryRecord(getInt, setInt);
        }

        private bool HasAnyPersistedFacts()
        {
            return getInt(M10AssemblyFacts.ConfirmedKey) != 0 ||
                getInt(M10AssemblyFacts.WorldNoticeThreeKey) != 0 ||
                getInt(M10AssemblyFacts.RosterAccuracyKey) != 0 ||
                getInt(M10AssemblyFacts.BattleReportSourceKey) != 0 ||
                getInt(M10AssemblyFacts.HanLedgerUseKey) != 0 ||
                getInt(M10AssemblyFacts.SupplyContractKey) != 0 ||
                getInt(M10AssemblyFacts.LeverageWeakenedRC02Key) != 0 ||
                getInt(M10AssemblyFacts.CoversRC05FamiliesKey) != 0 ||
                getInt(M10AssemblyFacts.BellTowerSeizureKey) != 0;
        }

        private void HandleCommitRequested()
        {
            // A match at the earlier reconciliation table is not proof that
            // the three live records still agree when the assembly is saved.
            // Keep the panel retryable rather than publishing a stale clearance.
            var submittingView = activeView;
            var submittingSession = session;
            int? arrival = openedArrivalSequence;
            if (!IsCurrentAssembly(submittingView, submittingSession, arrival) ||
                !atJingwanAssembly() || !threeRecordsMatched() ||
                !IsCurrentVoyage(submittingView, submittingSession, arrival))
                return;

            // The live persistence callbacks may retire this assembly or
            // replace the voyage during validation, writing or readback.
            // Keep the original session incomplete and never close a replacement.
            void RequireCurrent()
            {
                if (!IsCurrentVoyage(submittingView, submittingSession, arrival))
                    throw new AbandonedAssemblyException();
            }

            int ReadWhileCurrent(string key)
            {
                int value = getInt(key);
                RequireCurrent();
                return value;
            }

            void WriteWhileCurrent(string key, int value)
            {
                RequireCurrent();
                setInt(key, value);
                RequireCurrent();
            }

            try
            {
                if (!submittingSession.TryCommit(ReadWhileCurrent, WriteWhileCurrent))
                    return;
            }
            catch (AbandonedAssemblyException)
            {
                return;
            }

            if (IsCurrentAssembly(submittingView, submittingSession, arrival))
            {
                submittingView.Dispose();
                activeView = null;
                openedArrivalSequence = null;
            }
        }

        private sealed class AbandonedAssemblyException : Exception { }

        private bool IsCurrentAssembly(M10AssemblyView view, M10AssemblySession proposed, int? arrival)
        {
            return !disposed && parent != null && view != null && !view.IsDisposed &&
                activeView == view && proposed != null && session == proposed &&
                arrival.HasValue && openedArrivalSequence == arrival;
        }

        private bool IsCurrentVoyage(M10AssemblyView view, M10AssemblySession proposed, int? arrival)
        {
            if (!IsCurrentAssembly(view, proposed, arrival))
                return false;
            int current = getInt(M05LandingFacts.ArrivalSequenceKey);
            return current == arrival.Value && IsCurrentAssembly(view, proposed, arrival);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            activeView?.Dispose();
            activeView = null;
            activeWorldNoticeView?.Dispose();
            activeWorldNoticeView = null;
            openedArrivalSequence = null;
        }
    }
}
