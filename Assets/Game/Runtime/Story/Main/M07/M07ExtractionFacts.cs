using System;
using GamingIsLove.Makinom;

namespace Rpg.Runtime
{
    public enum M07ExecutedRoute
    {
        OfficialHandover = 1,
        CargoCover = 2,
        MinerShutdown = 3,
        ForceBreakout = 4,
        FallbackOfficialHandover = 5
    }

    public enum M07PumpShutdownState
    {
        KeptRunning = 0,
        SafelyStoppedThreeHours = 1
    }

    [Flags]
    public enum M07RouteCostFlags
    {
        None = 0,
        HarborSupplyDebt = 1 << 0,
        FreightCapacityLoss = 1 << 1,
        PumpOverhaulShiftCost = 1 << 2,
        PierRepairAndInjuryCost = 1 << 3,
        FallbackTransferCost = 1 << 4
    }

    public enum M07RusFate
    {
        Arrested = 1,
        Fled = 2,
        LostContract = 3,
        Sheltered = 4
    }

    public enum M07LedgerState
    {
        Preserved = 1,
        PartiallyBurned = 2
    }

    public enum M07LiangChoice
    {
        StayOnIsland = 1,
        PersuadedToLeave = 2,
        ForcedToBoard = 3
    }

    public enum M07YidaChoice
    {
        TakeAlong = 1,
        HandToInspector = 2,
        LeaveBehind = 3
    }

    public enum M07TaoJiVesselAssignment
    {
        NotBoarded = 0,
        PlayerVessel = 1,
        ReceiverVessel = 2,
        WaitingNextRun = 3
    }

    /// <summary>
    /// SCENE_SCRIPT_M07 section 四: whether the return voyage was played to
    /// the closed roster and Tao Ji's committed destination. She repairs the
    /// rudder only on the player's vessel; the receiver-vessel outcome records
    /// her confirmed return without claiming she was aboard this boat.
    /// </summary>
    public enum M07ReturnVoyageOutcome
    {
        NotPlayed = 0,
        PlayedWithoutTaoJi = 1,
        PlayedWithTaoJiAtRudder = 2,
        PlayedWithTaoJiOnReceiverVessel = 3
    }

    /// <summary>
    /// Immutable M07 ("把还活着的人带出来") extraction night outcome persisted in
    /// Makinom. Keeps lower-level evacuation (500 to upper gallery under
    /// MinerShutdown) strictly separate from first-batch off-island boarding
    /// (up to 300 across multiple boats/trips), preserves incurred route costs
    /// on fallback, and never borrows the 3-hour pump shutdown for other plans.
    /// </summary>
    public readonly struct M07ExtractionRecord
    {
        public M07ExtractionRecord(
            M07ExecutedRoute executedRoute,
            M07PumpShutdownState pumpState,
            M07RouteCostFlags routeCosts,
            int boardedFirstBatchCount,
            int lowerLevelEvacuatedCount,
            M07RusFate rusFate,
            M07LedgerState ledgerState,
            M07LiangChoice liangChoice,
            M07YidaChoice yidaChoice,
            bool taoJiRescued,
            M07TaoJiVesselAssignment? taoJiVesselAssignment = null)
        {
            ExecutedRoute = executedRoute;
            PumpState = pumpState;
            RouteCosts = routeCosts;
            BoardedFirstBatchCount = boardedFirstBatchCount;
            LowerLevelEvacuatedCount = lowerLevelEvacuatedCount;
            RusFate = rusFate;
            LedgerState = ledgerState;
            LiangChoice = liangChoice;
            YidaChoice = yidaChoice;
            TaoJiRescued = taoJiRescued;
            TaoJiVesselAssignment = taoJiVesselAssignment ??
                (taoJiRescued
                    ? M07TaoJiVesselAssignment.PlayerVessel
                    : M07TaoJiVesselAssignment.NotBoarded);
        }

        public M07ExecutedRoute ExecutedRoute { get; }
        public M07PumpShutdownState PumpState { get; }
        public M07RouteCostFlags RouteCosts { get; }
        public int BoardedFirstBatchCount { get; }
        public int LowerLevelEvacuatedCount { get; }
        public M07RusFate RusFate { get; }
        public M07LedgerState LedgerState { get; }
        public M07LiangChoice LiangChoice { get; }
        public M07YidaChoice YidaChoice { get; }
        public bool TaoJiRescued { get; }
        public M07TaoJiVesselAssignment TaoJiVesselAssignment { get; }
        public bool StrainsShenRelation => LiangChoice == M07LiangChoice.ForcedToBoard;
    }

    public enum M07ManifestPerson
    {
        Liang = 1,
        Oulin = 2,
        TaoJi = 3,
        XiaoqiSeventyTwo = 4,
        ShenLi = 5,
        AYuan = 6
    }

    public enum M07ManifestStatus
    {
        Aboard = 1,
        StayedByChoice = 2,
        WaitingNextRun = 3,
        NotFound = 4
    }

    public enum M07ManifestDestination
    {
        PlayerVessel = 1,
        ReceiverVessel = 2,
        NextRun = 3,
        Island = 4,
        Unknown = 5
    }

    /// <summary>
    /// A named person's actual M07 roll-call outcome. Entries are derived
    /// from committed M07 choices and the verified M05 arrival; they do not
    /// create a second Makinom save authority.
    /// </summary>
    public readonly struct M07NamedRescueManifestEntry
    {
        public M07NamedRescueManifestEntry(
            M07ManifestPerson person,
            M07ManifestStatus status,
            M07ManifestDestination destination,
            bool wasTakenAgainstWill = false)
        {
            Person = person;
            Status = status;
            Destination = destination;
            WasTakenAgainstWill = wasTakenAgainstWill;
        }

        public M07ManifestPerson Person { get; }
        public M07ManifestStatus Status { get; }
        public M07ManifestDestination Destination { get; }
        public bool WasTakenAgainstWill { get; }
    }

    /// <summary>
    /// Materializes the named cast represented on the authored return-voyage
    /// page. Unnamed first-batch evacuees and the separate upper-level group
    /// remain aggregate counts until their canonical roster is authored.
    /// Yida remains in his separate roll-call fact, not this voyage-page list.
    /// </summary>
    public static class M07NamedRescueManifest
    {
        public static M07NamedRescueManifestEntry[] Build(
            M07ExtractionRecord record, bool aYuanAboard)
        {
            if (!Enum.IsDefined(typeof(M07LiangChoice), record.LiangChoice) ||
                !Enum.IsDefined(typeof(M07TaoJiVesselAssignment), record.TaoJiVesselAssignment))
                throw new ArgumentOutOfRangeException(nameof(record));

            bool taoJiAboard =
                record.TaoJiVesselAssignment == M07TaoJiVesselAssignment.PlayerVessel ||
                record.TaoJiVesselAssignment == M07TaoJiVesselAssignment.ReceiverVessel;
            if (record.TaoJiRescued != taoJiAboard)
                throw new ArgumentException(
                    "Tao Ji's rescued flag must agree with her committed vessel assignment.",
                    nameof(record));

            var entries = new System.Collections.Generic.List<M07NamedRescueManifestEntry>();

            switch (record.LiangChoice)
            {
                case M07LiangChoice.StayOnIsland:
                    entries.Add(new M07NamedRescueManifestEntry(
                        M07ManifestPerson.Liang, M07ManifestStatus.StayedByChoice,
                        M07ManifestDestination.Island));
                    break;
                case M07LiangChoice.PersuadedToLeave:
                    entries.Add(new M07NamedRescueManifestEntry(
                        M07ManifestPerson.Liang, M07ManifestStatus.Aboard,
                        M07ManifestDestination.PlayerVessel));
                    break;
                case M07LiangChoice.ForcedToBoard:
                    entries.Add(new M07NamedRescueManifestEntry(
                        M07ManifestPerson.Liang, M07ManifestStatus.Aboard,
                        M07ManifestDestination.PlayerVessel, wasTakenAgainstWill: true));
                    break;
            }

            entries.Add(new M07NamedRescueManifestEntry(
                M07ManifestPerson.Oulin, M07ManifestStatus.Aboard,
                M07ManifestDestination.PlayerVessel));

            switch (record.TaoJiVesselAssignment)
            {
                case M07TaoJiVesselAssignment.PlayerVessel:
                    entries.Add(new M07NamedRescueManifestEntry(
                        M07ManifestPerson.TaoJi, M07ManifestStatus.Aboard,
                        M07ManifestDestination.PlayerVessel));
                    break;
                case M07TaoJiVesselAssignment.ReceiverVessel:
                    entries.Add(new M07NamedRescueManifestEntry(
                        M07ManifestPerson.TaoJi, M07ManifestStatus.Aboard,
                        M07ManifestDestination.ReceiverVessel));
                    break;
                case M07TaoJiVesselAssignment.WaitingNextRun:
                    entries.Add(new M07NamedRescueManifestEntry(
                        M07ManifestPerson.TaoJi, M07ManifestStatus.WaitingNextRun,
                        M07ManifestDestination.NextRun));
                    break;
                default:
                    entries.Add(new M07NamedRescueManifestEntry(
                        M07ManifestPerson.TaoJi, M07ManifestStatus.NotFound,
                        M07ManifestDestination.Unknown));
                    break;
            }

            entries.Add(new M07NamedRescueManifestEntry(
                M07ManifestPerson.XiaoqiSeventyTwo, M07ManifestStatus.Aboard,
                M07ManifestDestination.PlayerVessel));
            entries.Add(new M07NamedRescueManifestEntry(
                M07ManifestPerson.ShenLi, M07ManifestStatus.Aboard,
                M07ManifestDestination.PlayerVessel));
            if (aYuanAboard)
            {
                entries.Add(new M07NamedRescueManifestEntry(
                    M07ManifestPerson.AYuan, M07ManifestStatus.Aboard,
                    M07ManifestDestination.PlayerVessel));
            }

            return entries.ToArray();
        }
    }

    /// <summary>
    /// Persists and reads back M07 extraction outcomes through the single
    /// existing Makinom global variable store. Gated strictly on verified
    /// M06RescuePlanFacts and enforces narrative route/cost invariants.
    /// </summary>
    public static class M07ExtractionFacts
    {
        public const string ConfirmedKey = "rpg.story.m07.extraction-confirmed";
        public const string ExecutedRouteKey = "rpg.story.m07.executed-route";
        public const string PumpStateKey = "rpg.story.m07.pump-shutdown-state";
        public const string RouteCostsKey = "rpg.story.m07.route-cost-flags";
        public const string BoardedFirstBatchKey = "rpg.story.m07.boarded-first-batch";
        public const string LowerLevelEvacuatedKey = "rpg.story.m07.lower-level-evacuated";
        public const string RusFateKey = "rpg.story.m07.rus-fate";
        public const string LedgerStateKey = "rpg.story.m07.ledger-state";
        public const string LiangChoiceKey = "rpg.story.m07.survivor-liang";
        public const string YidaChoiceKey = "rpg.story.m07.survivor-yida";
        public const string TaoJiRescuedKey = "rpg.story.m07.survivor-taoji";
        public const string TaoJiVesselAssignmentKey = "rpg.story.m07.survivor-taoji-vessel";
        /// <summary>
        /// 0 not played, 1 played without Tao Ji, 2 Tao Ji on the player's
        /// vessel at the rudder, 3 Tao Ji returned on the receiver vessel.
        /// Written when the roster page of the voyage home is closed;
        /// only meaningful beside a confirmed extraction record.
        /// </summary>
        public const string ReturnVoyageKey = "rpg.story.m07.return-voyage";

        public const int MaxFirstBatchBoarded = 300;
        public const int LowerLevelMinerCount = 500;
        public const int AllCostFlagsMask =
            (int)(M07RouteCostFlags.HarborSupplyDebt |
                  M07RouteCostFlags.FreightCapacityLoss |
                  M07RouteCostFlags.PumpOverhaulShiftCost |
                  M07RouteCostFlags.PierRepairAndInjuryCost |
                  M07RouteCostFlags.FallbackTransferCost);

        public static bool HasAnyPersistedFacts(Func<string, int> getInt)
        {
            return getInt == null ||
                getInt(ConfirmedKey) != 0 ||
                getInt(ExecutedRouteKey) != 0 ||
                getInt(PumpStateKey) != 0 ||
                getInt(RouteCostsKey) != 0 ||
                getInt(BoardedFirstBatchKey) != 0 ||
                getInt(LowerLevelEvacuatedKey) != 0 ||
                getInt(RusFateKey) != 0 ||
                getInt(LedgerStateKey) != 0 ||
                getInt(LiangChoiceKey) != 0 ||
                getInt(YidaChoiceKey) != 0 ||
                getInt(TaoJiRescuedKey) != 0 ||
                getInt(TaoJiVesselAssignmentKey) != 0 ||
                getInt(ReturnVoyageKey) != 0;
        }

        // M08, RC-01..RC-05, ST-06, and M09..M16 are strictly downstream of a
        // completed M07 extraction. A torn new-voyage reset may clear M07 while
        // leaving an older commission, dock reply, dawn notice, roster case,
        // Tao Ji homecoming, berth table, or Act-3 outcome. Read raw values:
        // any partially written successor proves this is not a clean extraction.
        public static bool HasOrphanedM08SuccessorFacts(Func<string, int> getInt)
        {
            return getInt == null ||
                getInt(M08WorkshopDepositFacts.CompletedKey) != 0 ||
                M08WorkshopDepositFacts.HasOrphanedDownstreamFacts(getInt) ||
                M08FirstWorldNoticeFacts.HasOrphanedRosterCaseFacts(getInt) ||
                M09BerthTableFacts.HasAnyPersistedFacts(getInt) ||
                M09BerthTableFacts.HasOrphanedDownstreamFacts(getInt) ||
                ST06TaoJiHomecomingFacts.HasAnyPersistedFacts(getInt);
        }

        private static bool CompatiblePending(Func<string, int> getInt, string key, int expected)
        {
            int raw = getInt(key);
            return raw == 0 || raw == expected;
        }

        public static bool CanRecord(M07ExtractionRecord record, Func<string, int> getInt)
        {
            // A voyage-home marker without a confirmed extraction belongs to
            // a torn reset of an older voyage; never adopt it.
            if (getInt == null || getInt(ConfirmedKey) != 0 ||
                getInt(ReturnVoyageKey) != 0 ||
                HasOrphanedM08SuccessorFacts(getInt))
                return false;
            return IsValidRecord(record, getInt) &&
                CompatiblePending(getInt, ExecutedRouteKey, (int)record.ExecutedRoute) &&
                CompatiblePending(getInt, PumpStateKey, (int)record.PumpState) &&
                CompatiblePending(getInt, RouteCostsKey, (int)record.RouteCosts) &&
                CompatiblePending(getInt, BoardedFirstBatchKey, record.BoardedFirstBatchCount) &&
                CompatiblePending(getInt, LowerLevelEvacuatedKey, record.LowerLevelEvacuatedCount) &&
                CompatiblePending(getInt, RusFateKey, (int)record.RusFate) &&
                CompatiblePending(getInt, LedgerStateKey, (int)record.LedgerState) &&
                CompatiblePending(getInt, LiangChoiceKey, (int)record.LiangChoice) &&
                CompatiblePending(getInt, YidaChoiceKey, (int)record.YidaChoice) &&
                CompatiblePending(getInt, TaoJiRescuedKey, record.TaoJiRescued ? 1 : 0) &&
                CompatiblePending(getInt, TaoJiVesselAssignmentKey, (int)record.TaoJiVesselAssignment);
        }

        public static bool TryRecord(M07ExtractionRecord record)
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryRecord(
                record,
                key => variables.GetInt(key),
                (key, value) => variables.Set(key, value));
        }

        public static bool TryRecord(
            M07ExtractionRecord record,
            Func<string, int> getInt,
            Action<string, int> setInt)
        {
            if (getInt == null || setInt == null || !CanRecord(record, getInt))
                return false;

            // Write primary route and survivor choices first so an interrupted
            // save locks out competing outcomes while allowing identical retries.
            setInt(ExecutedRouteKey, (int)record.ExecutedRoute);
            setInt(LiangChoiceKey, (int)record.LiangChoice);
            setInt(YidaChoiceKey, (int)record.YidaChoice);
            setInt(RusFateKey, (int)record.RusFate);
            setInt(LedgerStateKey, (int)record.LedgerState);
            setInt(PumpStateKey, (int)record.PumpState);
            setInt(RouteCostsKey, (int)record.RouteCosts);
            setInt(BoardedFirstBatchKey, record.BoardedFirstBatchCount);
            setInt(LowerLevelEvacuatedKey, record.LowerLevelEvacuatedCount);
            setInt(TaoJiRescuedKey, record.TaoJiRescued ? 1 : 0);
            setInt(TaoJiVesselAssignmentKey, (int)record.TaoJiVesselAssignment);
            setInt(ConfirmedKey, 1);
            return true;
        }

        public static bool TryRead(out M07ExtractionRecord? record)
        {
            record = null;
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryRead(key => variables.GetInt(key), out record);
        }

        public static bool TryRead(Func<string, int> getInt, out M07ExtractionRecord? record)
        {
            record = null;
            if (getInt == null)
                return false;
            if (getInt(ConfirmedKey) != 1)
                return true;

            int rawRoute = getInt(ExecutedRouteKey);
            int rawPump = getInt(PumpStateKey);
            int rawCosts = getInt(RouteCostsKey);
            int rawBoarded = getInt(BoardedFirstBatchKey);
            int rawLower = getInt(LowerLevelEvacuatedKey);
            int rawRus = getInt(RusFateKey);
            int rawLedger = getInt(LedgerStateKey);
            int rawLiang = getInt(LiangChoiceKey);
            int rawYida = getInt(YidaChoiceKey);
            int rawTaoJi = getInt(TaoJiRescuedKey);
            int rawTaoJiVessel = getInt(TaoJiVesselAssignmentKey);

            if (!Enum.IsDefined(typeof(M07ExecutedRoute), rawRoute) ||
                !Enum.IsDefined(typeof(M07PumpShutdownState), rawPump) ||
                rawCosts < 0 || (rawCosts & ~AllCostFlagsMask) != 0 ||
                !Enum.IsDefined(typeof(M07RusFate), rawRus) ||
                !Enum.IsDefined(typeof(M07LedgerState), rawLedger) ||
                !Enum.IsDefined(typeof(M07LiangChoice), rawLiang) ||
                !Enum.IsDefined(typeof(M07YidaChoice), rawYida) ||
                (rawTaoJi != 0 && rawTaoJi != 1) ||
                (rawTaoJiVessel != 0 &&
                 !Enum.IsDefined(typeof(M07TaoJiVesselAssignment), rawTaoJiVessel)))
                return true;

            M07TaoJiVesselAssignment taoJiVesselAssignment = rawTaoJiVessel == 0
                ? (rawTaoJi == 1
                    ? M07TaoJiVesselAssignment.PlayerVessel
                    : M07TaoJiVesselAssignment.NotBoarded)
                : (M07TaoJiVesselAssignment)rawTaoJiVessel;

            var saved = new M07ExtractionRecord(
                (M07ExecutedRoute)rawRoute,
                (M07PumpShutdownState)rawPump,
                (M07RouteCostFlags)rawCosts,
                rawBoarded,
                rawLower,
                (M07RusFate)rawRus,
                (M07LedgerState)rawLedger,
                (M07LiangChoice)rawLiang,
                (M07YidaChoice)rawYida,
                rawTaoJi == 1,
                taoJiVesselAssignment);

            if (IsValidRecord(saved, getInt,
                allowLegacyTaoJiVessel: rawTaoJiVessel == 0,
                allowLegacyUnknownDockCapacity: true))
                record = saved;
            return true;
        }

        public static bool TryResetForNewVoyage()
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryResetForNewVoyage(
                (key, value) => variables.Set(key, value));
        }

        public static bool TryResetForNewVoyage(Action<string, int> setInt)
        {
            if (setInt == null)
                return false;
            setInt(ConfirmedKey, 0);
            setInt(ReturnVoyageKey, 0);
            setInt(ExecutedRouteKey, 0);
            setInt(PumpStateKey, 0);
            setInt(RouteCostsKey, 0);
            setInt(BoardedFirstBatchKey, 0);
            setInt(LowerLevelEvacuatedKey, 0);
            setInt(RusFateKey, 0);
            setInt(LedgerStateKey, 0);
            setInt(LiangChoiceKey, 0);
            setInt(YidaChoiceKey, 0);
            setInt(TaoJiRescuedKey, 0);
            setInt(TaoJiVesselAssignmentKey, 0);
            return true;
        }

        /// <summary>
        /// The voyage-home outcome this confirmed extraction allows once the
        /// roster is closed: a rescued Tao Ji is either at the player's rudder
        /// or on the receiver vessel; otherwise she is not aboard this voyage.
        /// </summary>
        public static M07ReturnVoyageOutcome ReturnVoyageOutcomeFor(M07ExtractionRecord record)
        {
            if (!record.TaoJiRescued)
                return M07ReturnVoyageOutcome.PlayedWithoutTaoJi;
            return record.TaoJiVesselAssignment == M07TaoJiVesselAssignment.ReceiverVessel
                ? M07ReturnVoyageOutcome.PlayedWithTaoJiOnReceiverVessel
                : M07ReturnVoyageOutcome.PlayedWithTaoJiAtRudder;
        }

        public static bool TryReadReturnVoyage(out M07ReturnVoyageOutcome outcome)
        {
            outcome = M07ReturnVoyageOutcome.NotPlayed;
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryReadReturnVoyage(
                key => variables.GetInt(key), out outcome);
        }

        /// <summary>
        /// Read the voyage-home marker. False for an unknown value, a played
        /// voyage without a readable confirmed extraction, or a Tao Ji boarding
        /// outcome inconsistent with the confirmed rescue record. A save from
        /// before the voyage existed reads as NotPlayed.
        /// </summary>
        public static bool TryReadReturnVoyage(
            Func<string, int> getInt, out M07ReturnVoyageOutcome outcome)
        {
            outcome = M07ReturnVoyageOutcome.NotPlayed;
            if (getInt == null)
                return false;
            int raw = getInt(ReturnVoyageKey);
            if (raw == 0)
                return true;
            if (!Enum.IsDefined(typeof(M07ReturnVoyageOutcome), raw))
                return false;
            if (!TryRead(getInt, out M07ExtractionRecord? record) || !record.HasValue ||
                (M07ReturnVoyageOutcome)raw != ReturnVoyageOutcomeFor(record.Value))
                return false;
            outcome = (M07ReturnVoyageOutcome)raw;
            return true;
        }

        /// <summary>
        /// Record that the voyage home was played to the closed roster.
        /// Requires the confirmed extraction record; accepts an identical
        /// earlier write (commit-then-throw retry) and refuses any other
        /// stored value.
        /// </summary>
        public static bool TryRecordReturnVoyage(
            Func<string, int> getInt, Action<string, int> setInt)
        {
            if (getInt == null || setInt == null ||
                !TryRead(getInt, out M07ExtractionRecord? record) || !record.HasValue)
                return false;
            int expected = (int)ReturnVoyageOutcomeFor(record.Value);
            int existing = getInt(ReturnVoyageKey);
            if (existing == expected)
                return true;
            if (existing != 0)
                return false;
            setInt(ReturnVoyageKey, expected);
            return getInt(ReturnVoyageKey) == expected;
        }

        /// <summary>
        /// Provisional (2026-12-26, 暂定，待 John 确认): the extra cost of a
        /// plan whose M06 lead nobody looked at. The ship waits longer in
        /// harbor (supply debt); a slow handover that is already paying that
        /// debt instead holds the boat with cargo still aboard.
        /// </summary>
        public static M07RouteCostFlags UnscoutedCostForPlan(M06RescuePlan plan)
        {
            return plan == M06RescuePlan.OfficialHandover
                ? M07RouteCostFlags.FreightCapacityLoss
                : M07RouteCostFlags.HarborSupplyDebt;
        }

        public static M07RouteCostFlags RequiredCostForPlan(M06RescuePlan plan)
        {
            switch (plan)
            {
                case M06RescuePlan.OfficialHandover:
                    return M07RouteCostFlags.HarborSupplyDebt;
                case M06RescuePlan.CargoCover:
                    return M07RouteCostFlags.FreightCapacityLoss;
                case M06RescuePlan.MinerShutdown:
                    return M07RouteCostFlags.PumpOverhaulShiftCost;
                case M06RescuePlan.ForceBreakout:
                    return M07RouteCostFlags.PierRepairAndInjuryCost;
                default:
                    throw new ArgumentOutOfRangeException(nameof(plan));
            }
        }

        private static bool IsValidRecord(
            M07ExtractionRecord record, Func<string, int> getInt,
            bool allowLegacyTaoJiVessel = false,
            bool allowLegacyUnknownDockCapacity = false)
        {
            if (!Enum.IsDefined(typeof(M07ExecutedRoute), record.ExecutedRoute) ||
                !Enum.IsDefined(typeof(M07PumpShutdownState), record.PumpState) ||
                !Enum.IsDefined(typeof(M07RusFate), record.RusFate) ||
                !Enum.IsDefined(typeof(M07LedgerState), record.LedgerState) ||
                !Enum.IsDefined(typeof(M07LiangChoice), record.LiangChoice) ||
                !Enum.IsDefined(typeof(M07YidaChoice), record.YidaChoice) ||
                !Enum.IsDefined(typeof(M07TaoJiVesselAssignment), record.TaoJiVesselAssignment))
                return false;

            bool taoJiBoarded = record.TaoJiVesselAssignment ==
                    M07TaoJiVesselAssignment.PlayerVessel ||
                record.TaoJiVesselAssignment == M07TaoJiVesselAssignment.ReceiverVessel;
            if (record.TaoJiRescued != taoJiBoarded)
                return false;

            bool hasDockCapacity = M07AggregateDockCapacity.TryRead(
                getInt, out M07AggregateDockCapacity dockCapacity);
            int additionalBerthsRequired =
                (record.YidaChoice == M07YidaChoice.TakeAlong ? 1 : 0) +
                (record.LiangChoice != M07LiangChoice.StayOnIsland ? 1 : 0);
            if (hasDockCapacity)
            {
                if (additionalBerthsRequired > dockCapacity.AdditionalBerths)
                    return false;
                if (record.TaoJiVesselAssignment ==
                        M07TaoJiVesselAssignment.PlayerVessel &&
                    !dockCapacity.CanAssignTaoJiToPlayerVessel && !allowLegacyTaoJiVessel)
                    return false;
                if (record.TaoJiVesselAssignment ==
                        M07TaoJiVesselAssignment.ReceiverVessel &&
                    !dockCapacity.CanAssignTaoJiToReceiverVessel)
                    return false;
                if (record.TaoJiVesselAssignment ==
                        M07TaoJiVesselAssignment.WaitingNextRun &&
                    !dockCapacity.HasWaitingTaoJiOption)
                    return false;
            }
            else
            {
                // New writes fail closed without M04/M05 capacity proof. Existing
                // records remain readable for saves made before split capacity.
                if (additionalBerthsRequired > 0 && !allowLegacyUnknownDockCapacity)
                    return false;
                if (record.TaoJiVesselAssignment ==
                        M07TaoJiVesselAssignment.ReceiverVessel ||
                    record.TaoJiVesselAssignment ==
                        M07TaoJiVesselAssignment.WaitingNextRun)
                    return false;
            }

            int rawCosts = (int)record.RouteCosts;
            if (rawCosts <= 0 || (rawCosts & ~AllCostFlagsMask) != 0)
                return false;

            if (record.BoardedFirstBatchCount <= 0 ||
                record.BoardedFirstBatchCount > MaxFirstBatchBoarded)
                return false;

            if (!M06RescuePlanFacts.TryRead(getInt, out M06ReunionRecord? m06) ||
                !m06.HasValue)
                return false;

            M06RescuePlan chosenPlan = m06.Value.Plan;
            M07RouteCostFlags requiredOriginalCost = RequiredCostForPlan(chosenPlan);

            // Executed route must match the M06 plan or be a fallback official handover.
            if (record.ExecutedRoute == M07ExecutedRoute.FallbackOfficialHandover)
            {
                // Fallback preserves both the incurred original-route loss and fallback cost.
                if ((record.RouteCosts & requiredOriginalCost) == 0 ||
                    (record.RouteCosts & M07RouteCostFlags.FallbackTransferCost) == 0)
                    return false;
            }
            else
            {
                if ((int)record.ExecutedRoute != (int)chosenPlan)
                    return false;
                if ((record.RouteCosts & requiredOriginalCost) == 0)
                    return false;
            }

            // Only MinerShutdown performs the 3-hour safe pump shutdown and 500-miner
            // upper-level evacuation; other routes keep the main pump running.
            if (record.ExecutedRoute == M07ExecutedRoute.MinerShutdown)
            {
                if (record.PumpState != M07PumpShutdownState.SafelyStoppedThreeHours ||
                    record.LowerLevelEvacuatedCount != LowerLevelMinerCount)
                    return false;
            }
            else
            {
                if (record.PumpState != M07PumpShutdownState.KeptRunning ||
                    record.LowerLevelEvacuatedCount != 0)
                    return false;
            }

            return true;
        }
    }
}
