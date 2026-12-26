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
    /// Where the scene offers it (offerPierBattle), the 强行突围 route is first
    /// fought for in an ORK story skirmish (<see cref="M07PierBattle"/>); the
    /// fight writes nothing and ends when the host is disposed. Where it offers
    /// offerCargoInspection, the 货运掩护 route first gets its salt crates past
    /// an inspection the same way (<see cref="M07CargoInspection"/>).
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
        private readonly bool offerPierBattle;
        private readonly bool offerCargoInspection;
        private IDisposable activePierBattle;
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
        /// <summary>The pier battle on screen, if any.</summary>
        public M07PierBattle ActivePierBattle =>
            activePierBattle is M07PierBattle battle && !battle.IsDisposed ? battle : null;
        /// <summary>
        /// Builds the pier battle (Unity parent, report). Tests replace it to
        /// report an outcome without ORK; the scene always fights in ORK.
        /// </summary>
        internal Func<Transform, Action<M07PierBattleOutcome>, IDisposable> PierBattleFactory { get; set; } =
            (uiParent, finished) => new M07PierBattle(uiParent, finished);
        /// <summary>The crate inspection on screen, if any.</summary>
        public M07CargoInspection ActiveCargoInspection =>
            activePierBattle is M07CargoInspection fight && !fight.IsDisposed ? fight : null;
        /// <summary>Builds the crate inspection; tests replace it like <see cref="PierBattleFactory"/>.</summary>
        internal Func<Transform, Action<M07PierBattleOutcome>, IDisposable> CargoInspectionFactory { get; set; } =
            (uiParent, finished) => new M07CargoInspection(uiParent, finished);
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
            M07YidaChoice defaultYidaChoice = M07YidaChoice.HandToInspector,
            bool offerPierBattle = false,
            bool offerCargoInspection = false)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.parent = parent;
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
            this.offerPierBattle = offerPierBattle;
            this.offerCargoInspection = offerCargoInspection;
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
                HandleReturnVoyageFinished,
                offerPierBattle ? new Func<Action<M07PierBattleOutcome>, IDisposable>(StartPierBattle) : null,
                offerCargoInspection ? new Func<Action<M07PierBattleOutcome>, IDisposable>(StartCargoInspection) : null);
            return true;
        }

        // The view's 强行突围 choice: the pier is fought for in ORK. The
        // report reaches only the view and session that asked; the fight
        // itself writes no fact.
        private IDisposable StartPierBattle(Action<M07PierBattleOutcome> finished) =>
            StartRouteFight(M06RescuePlan.ForceBreakout, PierBattleFactory, finished);

        // The view's 货运掩护 choice: the crates are got past the inspection in ORK.
        private IDisposable StartCargoInspection(Action<M07PierBattleOutcome> finished) =>
            StartRouteFight(M06RescuePlan.CargoCover, CargoInspectionFactory, finished);

        private IDisposable StartRouteFight(
            M06RescuePlan plan,
            Func<Transform, Action<M07PierBattleOutcome>, IDisposable> factory,
            Action<M07PierBattleOutcome> finished)
        {
            if ((activePierBattle is M07PierBattle stale && stale.IsDisposed) ||
                (activePierBattle is M07CargoInspection staleCargo && staleCargo.IsDisposed))
                activePierBattle = null;
            M07ExtractionNightView owner = activeView;
            M07ExtractionNightSession ownerSession = session;
            if (disposed || parent == null || finished == null || activePierBattle != null ||
                owner == null || ownerSession == null ||
                ownerSession.Stage != M07ExtractionStage.RouteExecution ||
                ownerSession.M06Record.Plan != plan || factory == null)
                return null;
            IDisposable started = null;
            bool reported = false;
            started = factory(parent, outcome =>
            {
                if (reported) return;
                reported = true;
                if (ReferenceEquals(activePierBattle, started))
                    activePierBattle = null;
                if (disposed || activeView != owner || session != ownerSession)
                    return;
                finished(outcome);
            });
            if (!reported)
                activePierBattle = started;
            return started;
        }

        private void EndPierBattle()
        {
            IDisposable battle = activePierBattle;
            activePierBattle = null;
            battle?.Dispose();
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

            bool taoJiRescued = taoJiRescuedInScene();
            if (!IsCurrentView(submittingView, submittingSession))
                return;

            // The view stays open: the voyage home is read before M07 ends.
            SubmitForCurrentView(submittingView, submittingSession,
                (read, write) => submittingSession.TryCompleteDockRollCall(
                    liangChoice, yidaChoice, taoJiRescued, read, write));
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
            EndPierBattle();
            activeView?.Dispose();
            activeView = null;
            openedArrivalSequence = null;
        }
    }
}
