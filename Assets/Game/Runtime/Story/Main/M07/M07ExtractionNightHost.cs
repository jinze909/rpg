using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Scene-callable M07 ("把还活着的人带出来") extraction-night and pre-dawn
    /// dock roll-call host. Enforces upstream M06RescuePlanFacts, live scene
    /// readiness, M05 arrival voyage identity, and clean M07ExtractionFacts
    /// before opening M07ExtractionNightView, and persists roll-call settlement
    /// to Makinom with interrupted-write retry and idempotent commit-then-throw
    /// recovery. The view stays open after the roll call commits for the
    /// voyage home and is released when its roster closes.
    /// </summary>
    public sealed class M07ExtractionNightHost : IDisposable
    {
        private readonly Transform parent;
        private readonly Func<bool> nightExtractionReady;
        private readonly Func<bool> taoJiRescuedInScene;
        private readonly Func<string, int> getInt;
        private readonly Action<string, int> setInt;
        private readonly int defaultBoardedCount;
        private readonly int fallbackBoardedCount;
        private readonly M07YidaChoice defaultYidaChoice;
        private int? openedArrivalSequence;
        private M07ExtractionNightSession session;
        private M07ExtractionNightView activeView;
        private bool disposed;
        private bool opening;

        public M07ExtractionNightSession Session => session;
        public M07ExtractionNightView ActiveView
        {
            get
            {
                PruneDisposedView();
                return activeView;
            }
        }
        public bool IsDisposed => disposed;
        /// <summary>The extraction record is committed (at the dock roll call).</summary>
        public bool IsCompleted =>
            M07ExtractionFacts.TryRead(getInt, out M07ExtractionRecord? saved) &&
            saved.HasValue;
        /// <summary>The voyage home after the roll call was read to the closed roster.</summary>
        public bool IsReturnVoyageCompleted =>
            IsCompleted &&
            M07ExtractionFacts.TryReadReturnVoyage(getInt, out M07ReturnVoyageOutcome outcome) &&
            outcome != M07ReturnVoyageOutcome.NotPlayed;

        public M07ExtractionNightHost(
            Transform parent,
            Func<bool> nightExtractionReady,
            Func<bool> taoJiRescuedInScene,
            Func<string, int> getInt,
            Action<string, int> setInt,
            int defaultBoardedCount = 300,
            int fallbackBoardedCount = 180,
            M07YidaChoice defaultYidaChoice = M07YidaChoice.HandToInspector)
        {
            this.parent = parent ?? throw new ArgumentNullException(nameof(parent));
            this.nightExtractionReady = nightExtractionReady ??
                throw new ArgumentNullException(nameof(nightExtractionReady));
            this.taoJiRescuedInScene = taoJiRescuedInScene ??
                throw new ArgumentNullException(nameof(taoJiRescuedInScene));
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            this.setInt = setInt ?? throw new ArgumentNullException(nameof(setInt));
            if (defaultBoardedCount <= 0 || defaultBoardedCount > M07ExtractionFacts.MaxFirstBatchBoarded)
                throw new ArgumentOutOfRangeException(nameof(defaultBoardedCount));
            if (fallbackBoardedCount <= 0 || fallbackBoardedCount > M07ExtractionFacts.MaxFirstBatchBoarded)
                throw new ArgumentOutOfRangeException(nameof(fallbackBoardedCount));
            if (!Enum.IsDefined(typeof(M07YidaChoice), defaultYidaChoice))
                throw new ArgumentOutOfRangeException(nameof(defaultYidaChoice));

            this.defaultBoardedCount = defaultBoardedCount;
            this.fallbackBoardedCount = fallbackBoardedCount;
            this.defaultYidaChoice = defaultYidaChoice;
        }

        private bool HasAnyPersistedFacts()
        {
            return getInt(M07ExtractionFacts.ConfirmedKey) != 0 ||
                getInt(M07ExtractionFacts.ExecutedRouteKey) != 0 ||
                getInt(M07ExtractionFacts.PumpStateKey) != 0 ||
                getInt(M07ExtractionFacts.RouteCostsKey) != 0 ||
                getInt(M07ExtractionFacts.BoardedFirstBatchKey) != 0 ||
                getInt(M07ExtractionFacts.LowerLevelEvacuatedKey) != 0 ||
                getInt(M07ExtractionFacts.RusFateKey) != 0 ||
                getInt(M07ExtractionFacts.LedgerStateKey) != 0 ||
                getInt(M07ExtractionFacts.LiangChoiceKey) != 0 ||
                getInt(M07ExtractionFacts.YidaChoiceKey) != 0 ||
                getInt(M07ExtractionFacts.TaoJiRescuedKey) != 0 ||
                getInt(M07ExtractionFacts.ReturnVoyageKey) != 0 ||
                M07ExtractionFacts.HasOrphanedM08SuccessorFacts(getInt);
        }

        private void PruneDisposedView()
        {
            if (activeView != null && activeView.IsDisposed)
            {
                activeView = null;
                session = null;
                openedArrivalSequence = null;
            }
        }

        public bool TryOpen()
        {
            if (opening)
                return false;

            // A readiness or persisted-fact reader can synchronously dispatch
            // another open before the outer call publishes its view.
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
            PruneDisposedView();

            if (!CanOpenView() || !nightExtractionReady() || !CanOpenView() ||
                HasAnyPersistedFacts() || !CanOpenView())
                return false;

            int arrivalSequence = getInt(M05LandingFacts.ArrivalSequenceKey);
            if (arrivalSequence < 0)
                return false;

            if (!M07ExtractionNightSession.TryCreateFromSavedFacts(
                    getInt, out M07ExtractionNightSession created) ||
                !CanOpenView() ||
                getInt(M05LandingFacts.ArrivalSequenceKey) != arrivalSequence ||
                !CanOpenView())
                return false;

            openedArrivalSequence = arrivalSequence;
            session = created;
            activeView = new M07ExtractionNightView(
                parent,
                session,
                HandleRollCallConfirmed,
                defaultBoardedCount,
                fallbackBoardedCount,
                defaultYidaChoice,
                taoJiRescuedInScene,
                HandleReturnVoyageFinished);
            return true;
        }

        /// <summary>
        /// Open only the voyage home of a saved extraction whose roster was
        /// never closed (title Continue). The roll call is already committed,
        /// so the view starts on the first voyage page and closing the roster
        /// marks M07ExtractionFacts.ReturnVoyageKey exactly like a live night.
        /// Refuses while a view is open, when the voyage is already recorded,
        /// or when the saved extraction, M06 plan or M05 landing is unreadable.
        /// </summary>
        public bool TryOpenReturnVoyage()
        {
            if (opening)
                return false;

            opening = true;
            try
            {
                return TryOpenReturnVoyageCore();
            }
            finally
            {
                opening = false;
            }
        }

        private bool TryOpenReturnVoyageCore()
        {
            PruneDisposedView();

            if (!CanOpenView() || !nightExtractionReady() || !CanOpenView())
                return false;

            int arrivalSequence = getInt(M05LandingFacts.ArrivalSequenceKey);
            if (arrivalSequence < 0 || !CanOpenView())
                return false;

            if (!M07ExtractionNightSession.TryCreateReturnVoyageFromSavedFacts(
                    getInt, out M07ExtractionNightSession created) ||
                !CanOpenView() ||
                getInt(M05LandingFacts.ArrivalSequenceKey) != arrivalSequence ||
                !CanOpenView())
                return false;

            openedArrivalSequence = arrivalSequence;
            session = created;
            // The roll-call callback can never fire: the session is already
            // past the dock. Only the roster close reaches the host.
            activeView = new M07ExtractionNightView(
                parent,
                session,
                HandleRollCallConfirmed,
                defaultBoardedCount,
                fallbackBoardedCount,
                defaultYidaChoice,
                taoJiRescuedInScene,
                HandleReturnVoyageFinished);
            return true;
        }

        private void HandleRollCallConfirmed(
            M07LiangChoice liangChoice,
            M07YidaChoice yidaChoice)
        {
            PruneDisposedView();
            var submittingView = activeView;
            var submittingSession = session;
            if (!IsCurrentView(submittingView, submittingSession) ||
                !nightExtractionReady() ||
                !IsCurrentView(submittingView, submittingSession))
                return;

            bool taoJiAtGangway = taoJiRescuedInScene();
            if (!IsCurrentView(submittingView, submittingSession))
                return;

            M07TaoJiVesselAssignment taoJiVessel = submittingView.SelectedTaoJiVesselAssignment;
            if (!taoJiAtGangway)
                taoJiVessel = M07TaoJiVesselAssignment.NotBoarded;
            bool taoJiRescued = taoJiAtGangway &&
                (taoJiVessel == M07TaoJiVesselAssignment.PlayerVessel ||
                 taoJiVessel == M07TaoJiVesselAssignment.ReceiverVessel);

            // The view stays open: the voyage home is read before M07 ends.
            SubmitForCurrentView(submittingView, submittingSession,
                (read, write) => submittingSession.TryCompleteDockRollCall(
                    liangChoice, yidaChoice, taoJiRescued, read, write, taoJiVessel));
        }

        private void HandleReturnVoyageFinished()
        {
            PruneDisposedView();
            var submittingView = activeView;
            var submittingSession = session;
            if (!IsCurrentView(submittingView, submittingSession) ||
                !nightExtractionReady() ||
                !IsCurrentView(submittingView, submittingSession))
                return;

            // The session re-checks the saved voyage and the exact committed
            // extraction record before marking the voyage home.
            if (!SubmitForCurrentView(submittingView, submittingSession,
                    (read, write) => submittingSession.TryCompleteReturnVoyage(read, write)))
                return;

            submittingView.Dispose();
            activeView = null;
            openedArrivalSequence = null;
        }

        // Runs one guarded Makinom submission for the view that asked for it.
        // Every read and write first proves that view and its arrival are
        // still current; a callback that resets and reopens the rescue flow
        // retires the old payload instead of publishing the rest of it.
        private bool SubmitForCurrentView(
            M07ExtractionNightView submittingView,
            M07ExtractionNightSession submittingSession,
            Func<Func<string, int>, Action<string, int>, bool> submit)
        {
            int? submittingArrival = openedArrivalSequence;

            void RequireCurrentRollCall()
            {
                if (openedArrivalSequence != submittingArrival ||
                    !IsCurrentView(submittingView, submittingSession) ||
                    openedArrivalSequence != submittingArrival)
                    throw new RetiredRollCallException();
            }

            int ReadCurrent(string key)
            {
                RequireCurrentRollCall();
                int value = getInt(key);
                RequireCurrentRollCall();
                return value;
            }

            void WriteCurrent(string key, int value)
            {
                // A fact callback can synchronously reset and reopen the
                // rescue flow. Do not publish the remaining old payload.
                RequireCurrentRollCall();
                setInt(key, value);
                RequireCurrentRollCall();
            }

            try
            {
                if (!submit(ReadCurrent, WriteCurrent))
                    return false;

                RequireCurrentRollCall();
                return true;
            }
            catch (RetiredRollCallException)
            {
                // Match the pre-submit stale-view behavior. Store failures
                // (including a commit followed by a lost ack) propagate.
                return false;
            }
        }

        private sealed class RetiredRollCallException : InvalidOperationException { }

        private bool CanOpenView() =>
            !disposed && parent != null && activeView == null;

        private bool IsOpenView(M07ExtractionNightView expectedView,
            M07ExtractionNightSession expectedSession) =>
            !disposed && parent != null && expectedView != null &&
            expectedSession != null && activeView == expectedView &&
            session == expectedSession && !expectedView.IsDisposed;

        private bool IsCurrentView(M07ExtractionNightView expectedView,
            M07ExtractionNightSession expectedSession)
        {
            int? arrival = openedArrivalSequence;
            if (!IsOpenView(expectedView, expectedSession) || !arrival.HasValue)
                return false;

            int currentArrival = getInt(M05LandingFacts.ArrivalSequenceKey);
            return IsOpenView(expectedView, expectedSession) &&
                openedArrivalSequence == arrival && currentArrival == arrival.Value;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            activeView?.Dispose();
            activeView = null;
            openedArrivalSequence = null;
        }
    }
}
