using System;

namespace Rpg.Runtime
{
    public enum M07ExtractionStage
    {
        RouteExecution = 0,
        OulinLockAndYidaGate = 1,
        RusLedgerConfrontation = 2,
        ReturnLettersCheck = 3,
        DockRollCall = 4,
        ReturnVoyage = 5,
        Completed = 6
    }

    /// <summary>
    /// The four advance-only pages of the voyage home (SCENE_SCRIPT_M07
    /// section 四): casting off, the rudder tenon, the fog, the roster.
    /// </summary>
    public enum M07ReturnVoyagePage
    {
        CastOff = 1,
        RudderTenon = 2,
        Fog = 3,
        Roster = 4
    }

    /// <summary>
    /// Authoritative M07 ("把还活着的人带出来") extraction-night and pre-dawn
    /// dock roll-call state machine. Executes only the chosen M06 rescue plan
    /// (or pivots to FallbackOfficialHandover with stacked costs), restricts
    /// the 3-hour pump shutdown & "对不住了，老张" strictly to MinerShutdown,
    /// gates return letters on actually delivered M06 letters, and persists
    /// the final M07ExtractionRecord with retry safety. The record commits at
    /// the roll call; the voyage home that follows is read page by page and
    /// only marks M07ExtractionFacts.ReturnVoyageKey when its roster closes.
    /// </summary>
    public sealed class M07ExtractionNightSession
    {
        // An extraction conversation may remain open while M03 begins the
        // next voyage. Even identical M06 rescue plans must not allow its old
        // dock roll-call to settle the new voyage. Only M05 owns this ID.
        private readonly int? openedArrivalSequence;
        public M06ReunionRecord M06Record { get; }
        public M07ExtractionStage Stage { get; private set; }
        public M07ExecutedRoute? ExecutedRoute { get; private set; }
        public M07PumpShutdownState PumpState { get; private set; }
        public M07RouteCostFlags RouteCosts { get; private set; }
        public int BoardedFirstBatchCount { get; private set; }
        public int LowerLevelEvacuatedCount { get; private set; }
        public bool OldZhangFarewellSpoken { get; private set; }
        public bool TunnelGateOpened { get; private set; }
        public M07RusFate? RusFate { get; private set; }
        public M07LedgerState? LedgerState { get; private set; }
        public bool AccountabilityPreserved => LedgerState.HasValue;
        public bool HasReturnLetters =>
            M06Record.LetterDelivery == M06LetterDeliveryOutcome.DeliveredWithPending;
        public bool ReturnLettersCollected { get; private set; }
        public bool XiaoqiAnsweredByNumberSeventyTwo { get; private set; }
        public M07ExtractionRecord? CompletedRecord { get; private set; }
        /// <summary>Current page of the voyage home (CastOff before it starts).</summary>
        public M07ReturnVoyagePage VoyagePage { get; private set; } = M07ReturnVoyagePage.CastOff;
        /// <summary>True only when Tao Ji is on the player's actual return vessel.</summary>
        public bool TaoJiAboard => CompletedRecord.HasValue &&
            CompletedRecord.Value.TaoJiRescued &&
            CompletedRecord.Value.TaoJiVesselAssignment == M07TaoJiVesselAssignment.PlayerVessel;
        public bool TaoJiRescued => CompletedRecord.HasValue && CompletedRecord.Value.TaoJiRescued;
        public M07TaoJiVesselAssignment TaoJiVesselAssignment =>
            CompletedRecord.HasValue
                ? CompletedRecord.Value.TaoJiVesselAssignment
                : M07TaoJiVesselAssignment.NotBoarded;
        /// <summary>
        /// A Yuan sails the boat home: true when this session was loaded from
        /// saves with a readable M05 landing (authored previews leave it false).
        /// </summary>
        public bool AYuanAboard { get; }
        /// <summary>
        /// Named roll-call outcomes represented on the return-voyage page,
        /// derived from committed choices and the verified M05 arrival.
        /// </summary>
        public M07NamedRescueManifestEntry[] NamedRescueManifest =>
            CompletedRecord.HasValue
                ? M07NamedRescueManifest.Build(CompletedRecord.Value, AYuanAboard)
                : Array.Empty<M07NamedRescueManifestEntry>();

        /// <summary>Aggregate spare berths verified by the M04 manifest and M05 landing; default means unknown.</summary>
        public M07AggregateDockCapacity DockCapacity { get; private set; }
        /// <summary>Yida can board only when one verified additional berth is available.</summary>
        public bool CanTakeYidaAlong => DockCapacity.CanAssignAdditionalBerth(0);

        /// <summary>
        /// Liang's boarding choice consumes one additional berth after Yida's
        /// selected choice has been accounted for.
        /// </summary>
        public bool CanBoardLiang(M07YidaChoice yidaChoice)
        {
            if (!Enum.IsDefined(typeof(M07YidaChoice), yidaChoice))
                return false;
            int alreadyAssigned = yidaChoice == M07YidaChoice.TakeAlong ? 1 : 0;
            return DockCapacity.CanAssignAdditionalBerth(alreadyAssigned);
        }

        /// <summary>
        /// A next-run promise is justified only by a verified M04/M05 berth
        /// shortfall. Unknown legacy records and previews never invent waiters.
        /// </summary>
        public bool HasVerifiedNextBoatWaiters =>
            DockCapacity.IsKnown && DockCapacity.BerthShortfall > 0;
        public M07ReturnVoyageOutcome? ReturnVoyageOutcome { get; private set; }

        public M07ExtractionNightSession(M06ReunionRecord m06Record)
            : this(m06Record, null)
        {
        }

        private M07ExtractionNightSession(
            M06ReunionRecord m06Record, int? arrivalSequence, bool aYuanAboard = false)
        {
            if (!Enum.IsDefined(typeof(M06RescuePlan), m06Record.Plan))
                throw new ArgumentOutOfRangeException(nameof(m06Record));
            M06Record = m06Record;
            openedArrivalSequence = arrivalSequence;
            AYuanAboard = aYuanAboard;
            Stage = M07ExtractionStage.RouteExecution;
        }

        public static bool TryCreateFromSavedFacts(
            Func<string, int> getInt,
            out M07ExtractionNightSession session)
        {
            session = null;
            if (getInt == null)
                return false;
            if (!M06RescuePlanFacts.TryRead(getInt, out M06ReunionRecord? m06) ||
                !m06.HasValue)
                return false;

            bool aYuanAboard = M05LandingFacts.TryRead(getInt, out M05LandingReport? landing) &&
                landing.HasValue;
            M07AggregateDockCapacity.TryRead(getInt, out M07AggregateDockCapacity dockCapacity);
            session = new M07ExtractionNightSession(
                m06.Value, getInt(M05LandingFacts.ArrivalSequenceKey), aYuanAboard)
            {
                DockCapacity = dockCapacity,
                PlanUnscouted = getInt(M06MineCampReconFacts.PlanScoutingKey) ==
                    M06MineCampReconFacts.PlanUnscouted
            };
            return true;
        }

        /// <summary>
        /// Reopen the voyage home of a saved extraction whose roster was never
        /// closed (the player left between the roll call and the roster, or
        /// the save predates the voyage). The session starts on the first
        /// voyage page with the saved record as its committed roll call, so
        /// closing the roster writes the same marker a live night would.
        /// Refuses unless the extraction record, the M06 plan and the current
        /// M05 landing are all readable and the voyage marker is still 0.
        /// </summary>
        public static bool TryCreateReturnVoyageFromSavedFacts(
            Func<string, int> getInt,
            out M07ExtractionNightSession session)
        {
            session = null;
            if (getInt == null ||
                getInt(M07ExtractionFacts.ReturnVoyageKey) != 0 ||
                !M07ExtractionFacts.TryRead(getInt, out M07ExtractionRecord? saved) ||
                !saved.HasValue ||
                !M06RescuePlanFacts.TryRead(getInt, out M06ReunionRecord? m06) ||
                !m06.HasValue ||
                !M05LandingFacts.TryRead(getInt, out M05LandingReport? landing) ||
                !landing.HasValue)
                return false;

            int arrivalSequence = getInt(M05LandingFacts.ArrivalSequenceKey);
            if (arrivalSequence < 0)
                return false;

            M07ExtractionRecord record = saved.Value;
            M07AggregateDockCapacity.TryRead(getInt, out M07AggregateDockCapacity dockCapacity);
            var resumed = new M07ExtractionNightSession(m06.Value, arrivalSequence, aYuanAboard: true)
            {
                DockCapacity = dockCapacity,
                ExecutedRoute = record.ExecutedRoute,
                PumpState = record.PumpState,
                RouteCosts = record.RouteCosts,
                BoardedFirstBatchCount = record.BoardedFirstBatchCount,
                LowerLevelEvacuatedCount = record.LowerLevelEvacuatedCount,
                OldZhangFarewellSpoken = record.ExecutedRoute == M07ExecutedRoute.MinerShutdown,
                TunnelGateOpened = true,
                RusFate = record.RusFate,
                LedgerState = record.LedgerState,
                ReturnLettersCollected =
                    m06.Value.LetterDelivery == M06LetterDeliveryOutcome.DeliveredWithPending,
                XiaoqiAnsweredByNumberSeventyTwo = true,
                CompletedRecord = record,
                VoyagePage = M07ReturnVoyagePage.CastOff,
                Stage = M07ExtractionStage.ReturnVoyage
            };
            session = resumed;
            return true;
        }

        /// <summary>
        /// True when M06 recorded that the chosen plan's camp lead was never
        /// looked at. The route then also pays
        /// <see cref="M07ExtractionFacts.UnscoutedCostForPlan"/>.
        /// </summary>
        public bool PlanUnscouted { get; set; }

        public void ExecuteRoute(bool blockedInField, int boardedFirstBatchCount)
        {
            EnsureStage(M07ExtractionStage.RouteExecution);
            if (boardedFirstBatchCount <= 0 ||
                boardedFirstBatchCount > M07ExtractionFacts.MaxFirstBatchBoarded)
                throw new ArgumentOutOfRangeException(nameof(boardedFirstBatchCount),
                    "First-batch off-island boarding must be between 1 and 300.");

            M07RouteCostFlags baseCost = M07ExtractionFacts.RequiredCostForPlan(M06Record.Plan);
            if (PlanUnscouted)
                baseCost |= M07ExtractionFacts.UnscoutedCostForPlan(M06Record.Plan);
            if (blockedInField)
            {
                ExecutedRoute = M07ExecutedRoute.FallbackOfficialHandover;
                PumpState = M07PumpShutdownState.KeptRunning;
                LowerLevelEvacuatedCount = 0;
                OldZhangFarewellSpoken = false;
                RouteCosts = baseCost | M07RouteCostFlags.FallbackTransferCost;
            }
            else
            {
                ExecutedRoute = (M07ExecutedRoute)(int)M06Record.Plan;
                bool isShutdown = M06Record.Plan == M06RescuePlan.MinerShutdown;
                PumpState = isShutdown
                    ? M07PumpShutdownState.SafelyStoppedThreeHours
                    : M07PumpShutdownState.KeptRunning;
                LowerLevelEvacuatedCount = isShutdown
                    ? M07ExtractionFacts.LowerLevelMinerCount
                    : 0;
                OldZhangFarewellSpoken = isShutdown;
                RouteCosts = baseCost;
            }

            BoardedFirstBatchCount = boardedFirstBatchCount;
            Stage = M07ExtractionStage.OulinLockAndYidaGate;
        }

        public void AdvanceTunnelOpening()
        {
            EnsureStage(M07ExtractionStage.OulinLockAndYidaGate);
            TunnelGateOpened = true;
            Stage = M07ExtractionStage.RusLedgerConfrontation;
        }

        public void ResolveRusConfrontation(M07RusFate rusFate, M07LedgerState ledgerState)
        {
            EnsureStage(M07ExtractionStage.RusLedgerConfrontation);
            if (!Enum.IsDefined(typeof(M07RusFate), rusFate))
                throw new ArgumentOutOfRangeException(nameof(rusFate));
            if (!Enum.IsDefined(typeof(M07LedgerState), ledgerState))
                throw new ArgumentOutOfRangeException(nameof(ledgerState));

            RusFate = rusFate;
            LedgerState = ledgerState;
            Stage = M07ExtractionStage.ReturnLettersCheck;
        }

        public void AdvanceReturnLettersCheck()
        {
            EnsureStage(M07ExtractionStage.ReturnLettersCheck);
            ReturnLettersCollected = HasReturnLetters;
            Stage = M07ExtractionStage.DockRollCall;
        }

        public string FormatRollCallRosterSource(bool zh)
        {
            bool burned = LedgerState == M07LedgerState.PartiallyBurned;
            if (burned)
            {
                return zh
                    ? "伊蕾监察副本和矿工们自己抄下的名单"
                    : "Yi Lei's inspection copy and the list the miners copied out themselves";
            }
            return zh
                ? "从账房火里抢出来的转运名册原件"
                : "the original transfer roster you pulled out of Rus's fire";
        }

        public bool TryCompleteDockRollCall(
            M07LiangChoice liangChoice,
            M07YidaChoice yidaChoice,
            bool taoJiRescued,
            Func<string, int> getInt,
            Action<string, int> setInt,
            M07TaoJiVesselAssignment? taoJiVesselAssignment = null)
        {
            EnsureStage(M07ExtractionStage.DockRollCall);
            if (!Enum.IsDefined(typeof(M07LiangChoice), liangChoice))
                throw new ArgumentOutOfRangeException(nameof(liangChoice));
            if (!Enum.IsDefined(typeof(M07YidaChoice), yidaChoice))
                throw new ArgumentOutOfRangeException(nameof(yidaChoice));

            // Yida and Liang are not part of the reserved first batch. Their
            // boarding choices must fit in separately verified spare berths.
            if ((yidaChoice == M07YidaChoice.TakeAlong && !CanTakeYidaAlong) ||
                (liangChoice != M07LiangChoice.StayOnIsland && !CanBoardLiang(yidaChoice)))
                return false;

            // A stale vessel selection must not mark Tao Ji as boarded.
            // Preserve the explicit wait-next-run choice, which is also a
            // valid non-boarded outcome.
            M07TaoJiVesselAssignment? committedTaoJiAssignment = taoJiRescued
                ? taoJiVesselAssignment
                : taoJiVesselAssignment == M07TaoJiVesselAssignment.WaitingNextRun
                    ? M07TaoJiVesselAssignment.WaitingNextRun
                    : M07TaoJiVesselAssignment.NotBoarded;
            var record = new M07ExtractionRecord(
                ExecutedRoute.Value,
                PumpState,
                RouteCosts,
                BoardedFirstBatchCount,
                LowerLevelEvacuatedCount,
                RusFate.Value,
                LedgerState.Value,
                liangChoice,
                yidaChoice,
                taoJiRescued,
                committedTaoJiAssignment);

            if (getInt == null || setInt == null ||
                !HasSameSavedVoyage(getInt) ||
                !M07ExtractionFacts.TryRead(getInt, out M07ExtractionRecord? existing))
                return false;

            // A Makinom commit can succeed before the acknowledgement
            // throws. A retry may accept the *same complete extraction
            // outcome* without writing again, but must never accept another
            // voyage's different boarding, route, ledger or survivor facts.
            if (existing.HasValue)
            {
                if (!MatchesRecord(record, existing.Value))
                    return false;
            }
            else if (getInt(M07ExtractionFacts.ConfirmedKey) != 0 ||
                     !M07ExtractionFacts.TryRecord(record, getInt, setInt))
            {
                return false;
            }

            if (!M07ExtractionFacts.TryRead(getInt, out M07ExtractionRecord? saved) ||
                !saved.HasValue || !MatchesRecord(record, saved.Value))
                return false;

            XiaoqiAnsweredByNumberSeventyTwo = true;
            CompletedRecord = record;
            // The gangway is up: the voyage home is read before M07 ends.
            VoyagePage = M07ReturnVoyagePage.CastOff;
            Stage = M07ExtractionStage.ReturnVoyage;
            return true;
        }

        /// <summary>Turn to the next page of the voyage home (not past the roster).</summary>
        public void AdvanceReturnVoyagePage()
        {
            EnsureStage(M07ExtractionStage.ReturnVoyage);
            if (VoyagePage == M07ReturnVoyagePage.Roster)
                throw new InvalidOperationException(
                    "The roster page closes the voyage home through TryCompleteReturnVoyage.");
            VoyagePage = (M07ReturnVoyagePage)((int)VoyagePage + 1);
        }

        /// <summary>
        /// Close the roster: mark the voyage home as played for this same
        /// saved voyage and extraction record. Idempotent for an identical
        /// earlier write; refuses another voyage or a different marker.
        /// </summary>
        public bool TryCompleteReturnVoyage(
            Func<string, int> getInt,
            Action<string, int> setInt)
        {
            EnsureStage(M07ExtractionStage.ReturnVoyage);
            if (VoyagePage != M07ReturnVoyagePage.Roster)
                throw new InvalidOperationException(
                    $"The voyage home closes on the roster page, but is on {VoyagePage}.");
            if (getInt == null || setInt == null || !CompletedRecord.HasValue ||
                !HasSameSavedVoyage(getInt) ||
                !M07ExtractionFacts.TryRead(getInt, out M07ExtractionRecord? saved) ||
                !saved.HasValue || !MatchesRecord(CompletedRecord.Value, saved.Value))
                return false;

            M07ReturnVoyageOutcome expected =
                M07ExtractionFacts.ReturnVoyageOutcomeFor(CompletedRecord.Value);
            if (!M07ExtractionFacts.TryRecordReturnVoyage(getInt, setInt) ||
                !M07ExtractionFacts.TryReadReturnVoyage(getInt, out M07ReturnVoyageOutcome stored) ||
                stored != expected)
                return false;

            ReturnVoyageOutcome = stored;
            Stage = M07ExtractionStage.Completed;
            return true;
        }

        private bool HasSameSavedVoyage(Func<string, int> getInt)
        {
            // Directly constructed authored previews retain the existing API.
            // All live sessions loaded from Makinom carry the verified ID.
            if (!openedArrivalSequence.HasValue)
                return true;

            if (getInt(M05LandingFacts.ArrivalSequenceKey) != openedArrivalSequence.Value ||
                !M05LandingFacts.TryRead(getInt, out M05LandingReport? landing) ||
                !landing.HasValue ||
                !M06RescuePlanFacts.TryRead(getInt, out M06ReunionRecord? savedM06) ||
                !savedM06.HasValue)
                return false;

            return savedM06.Value.Plan == M06Record.Plan &&
                savedM06.Value.ReportedUsableCapacity == M06Record.ReportedUsableCapacity &&
                savedM06.Value.LetterDelivery == M06Record.LetterDelivery &&
                savedM06.Value.RetaliationHistoryHeard == M06Record.RetaliationHistoryHeard &&
                savedM06.Value.ShenResponse == M06Record.ShenResponse;
        }

        private static bool MatchesRecord(
            M07ExtractionRecord expected, M07ExtractionRecord persisted)
        {
            return expected.ExecutedRoute == persisted.ExecutedRoute &&
                expected.PumpState == persisted.PumpState &&
                expected.RouteCosts == persisted.RouteCosts &&
                expected.BoardedFirstBatchCount == persisted.BoardedFirstBatchCount &&
                expected.LowerLevelEvacuatedCount == persisted.LowerLevelEvacuatedCount &&
                expected.RusFate == persisted.RusFate &&
                expected.LedgerState == persisted.LedgerState &&
                expected.LiangChoice == persisted.LiangChoice &&
                expected.YidaChoice == persisted.YidaChoice &&
                expected.TaoJiRescued == persisted.TaoJiRescued &&
                expected.TaoJiVesselAssignment == persisted.TaoJiVesselAssignment;
        }

        private void EnsureStage(M07ExtractionStage expected)
        {
            if (Stage != expected)
                throw new InvalidOperationException(
                    $"M07 extraction expected stage {expected}, but is currently in {Stage}.");
        }
    }
}
