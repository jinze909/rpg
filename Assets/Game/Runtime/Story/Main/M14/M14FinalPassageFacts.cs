using System;
using GamingIsLove.Makinom;

namespace Rpg.Runtime
{
    public enum M14PassageOutcome
    {
        PendingRemedy = 0,
        RouteASupervisedCivilianEstablished = 1,
        RouteBArmedPassageEstablished = 2,
        RouteCNeutralBypassEstablished = 3
    }

    public enum M14BorderForceAction
    {
        NotRouteB = 0,
        StopAtEscort = 1,
        PursueAndSeizeWarehouses = 2
    }

    public enum M14LuJunDisposition
    {
        NotSettledInRouteA = 0,
        RelievedOfCommand = 1,
        Detained = 2,
        WithdrewWithVolunteers = 3
    }

    /// <summary>
    /// Immutable M14 ("同一个海峡，不同的进场") final passage outcome persisted
    /// in Makinom. Enforces SCENE_SCRIPT_M14.md v1.2 (including 4122fd46) and
    /// NARRATIVE_FACTS.md:
    /// - Strictly gated on verified M13DepartureRiskFacts departure commitment.
    /// - Enforces 1-to-1 route-to-outcome alignment (Route A/B/C cannot claim
    ///   another route's main ending; PendingRemedy cannot trigger any ending).
    /// - Requires verified voluntary civilian exit counts (departing, staying,
    ///   undecided ticket-holders) rather than assuming gate opening = full exit.
    /// - Enforces Route B border_force_action isolation, Route A single Lu Jun
    ///   disposition, and M13DepartureRiskFacts A Yuan high-risk safety rules.
    /// </summary>
    public readonly struct M14FinalPassageRecord
    {
        public M14FinalPassageRecord(
            M13ApproachRoute executedRoute,
            M14PassageOutcome passageOutcome,
            bool civilianExitVerified,
            int verifiedDepartingCount,
            int verifiedStayingCount,
            int undecidedHoldingTicketCount,
            M14BorderForceAction borderForceAction,
            M14LuJunDisposition luJunDisposition,
            M14AyuanOutcome ayuanOutcome,
            bool fogMasteryBonusApplied)
            : this(
                executedRoute,
                passageOutcome,
                civilianExitVerified,
                verifiedDepartingCount,
                verifiedStayingCount,
                undecidedHoldingTicketCount,
                borderForceAction,
                luJunDisposition,
                ayuanOutcome,
                fogMasteryBonusApplied,
                yiLeiPresentWithAuthority: false,
                luJunPresentAtPass: false)
        {
        }

        public M14FinalPassageRecord(
            M13ApproachRoute executedRoute,
            M14PassageOutcome passageOutcome,
            bool civilianExitVerified,
            int verifiedDepartingCount,
            int verifiedStayingCount,
            int undecidedHoldingTicketCount,
            M14BorderForceAction borderForceAction,
            M14LuJunDisposition luJunDisposition,
            M14AyuanOutcome ayuanOutcome,
            bool fogMasteryBonusApplied,
            bool yiLeiPresentWithAuthority,
            bool luJunPresentAtPass)
        {
            ExecutedRoute = executedRoute;
            PassageOutcome = passageOutcome;
            CivilianExitVerified = civilianExitVerified;
            VerifiedDepartingCount = verifiedDepartingCount;
            VerifiedStayingCount = verifiedStayingCount;
            UndecidedHoldingTicketCount = undecidedHoldingTicketCount;
            BorderForceAction = borderForceAction;
            LuJunDisposition = luJunDisposition;
            AyuanOutcome = ayuanOutcome;
            FogMasteryBonusApplied = fogMasteryBonusApplied;
            YiLeiPresentWithAuthority = yiLeiPresentWithAuthority;
            LuJunPresentAtPass = luJunPresentAtPass;
        }

        public M13ApproachRoute ExecutedRoute { get; }
        public M14PassageOutcome PassageOutcome { get; }
        public bool CivilianExitVerified { get; }
        public int VerifiedDepartingCount { get; }
        public int VerifiedStayingCount { get; }
        public int UndecidedHoldingTicketCount { get; }
        public M14BorderForceAction BorderForceAction { get; }
        public M14LuJunDisposition LuJunDisposition { get; }
        public M14AyuanOutcome AyuanOutcome { get; }
        public bool FogMasteryBonusApplied { get; }
        public bool YiLeiPresentWithAuthority { get; }
        public bool LuJunPresentAtPass { get; }

        public int TotalAccountedCivilians =>
            VerifiedDepartingCount + VerifiedStayingCount + UndecidedHoldingTicketCount;

        public bool UnlocksMainEnding =>
            PassageOutcome != M14PassageOutcome.PendingRemedy && CivilianExitVerified &&
            M14FinalPassageFacts.HasValidCivilianCounts(ExecutedRoute, VerifiedDepartingCount,
                VerifiedStayingCount, UndecidedHoldingTicketCount);
    }

    public static class M14FinalPassageFacts
    {
        public const string ConfirmedKey = "rpg.story.m14.passage-confirmed";
        public const string ExecutedRouteKey = "rpg.story.m14.executed-route";
        public const string PassageOutcomeKey = "rpg.story.m14.final-passage-outcome";
        public const string CivilianExitVerifiedKey = "rpg.story.m14.civilian-exit-verified";
        public const string DepartingCountKey = "rpg.story.m14.civilian-departing-count";
        public const string StayingCountKey = "rpg.story.m14.civilian-staying-count";
        public const string UndecidedCountKey = "rpg.story.m14.civilian-undecided-count";
        public const string BorderForceActionKey = "rpg.story.m14.border-force-action";
        public const string LuJunDispositionKey = "rpg.story.m14.lu-jun-disposition";
        public const string FogMasteryBonusKey = "rpg.story.m14.fog-mastery-bonus";
        public const string YiLeiAuthorityKey = "rpg.story.m14.yi-lei-supervision-authority";
        public const string LuJunPresentKey = "rpg.story.m14.lu-jun-present-at-pass";

        public static M14PassageOutcome ExpectedEstablishedOutcome(M13ApproachRoute route)
        {
            switch (route)
            {
                case M13ApproachRoute.RouteASupervisedCivilian:
                    return M14PassageOutcome.RouteASupervisedCivilianEstablished;
                case M13ApproachRoute.RouteBBellTowerAssault:
                    return M14PassageOutcome.RouteBArmedPassageEstablished;
                case M13ApproachRoute.RouteCOldCanalNightRun:
                    return M14PassageOutcome.RouteCNeutralBypassEstablished;
                default:
                    return M14PassageOutcome.PendingRemedy;
            }
        }

        internal static bool HasValidCivilianCounts(M13ApproachRoute route,
            int departing, int staying, int undecided)
        {
            if (departing < 0 || staying < 0 || undecided < 0)
                return false;

            // Keep the public int total representable. A wrapped positive total
            // must not turn a corrupt census into an established passage.
            long total = (long)departing + staying + undecided;
            if (total <= 0 || total > int.MaxValue)
                return false;

            // B requires an actual safe exit batch and C requires actual
            // neutral reception. A gate or tickets alone cannot establish them.
            if (route == M13ApproachRoute.RouteBBellTowerAssault ||
                route == M13ApproachRoute.RouteCOldCanalNightRun)
                return departing > 0;

            return route == M13ApproachRoute.RouteASupervisedCivilian;
        }

        public static bool IsValidRecord(M14FinalPassageRecord record, Func<string, int> getInt)
        {
            if (getInt == null ||
                !Enum.IsDefined(typeof(M13ApproachRoute), record.ExecutedRoute) ||
                !Enum.IsDefined(typeof(M14PassageOutcome), record.PassageOutcome) ||
                !Enum.IsDefined(typeof(M14BorderForceAction), record.BorderForceAction) ||
                !Enum.IsDefined(typeof(M14LuJunDisposition), record.LuJunDisposition) ||
                !Enum.IsDefined(typeof(M14AyuanOutcome), record.AyuanOutcome))
                return false;

            if (!HasValidCivilianCounts(record.ExecutedRoute, record.VerifiedDepartingCount,
                    record.VerifiedStayingCount, record.UndecidedHoldingTicketCount))
                return false;

            if (!M13DepartureRiskFacts.TryReadDeparture(getInt, out M13DepartureRecord? departure) ||
                !departure.HasValue ||
                departure.Value.Route != record.ExecutedRoute)
                return false;

            if (record.PassageOutcome == M14PassageOutcome.PendingRemedy)
                return false;

            if (record.PassageOutcome != ExpectedEstablishedOutcome(record.ExecutedRoute))
                return false;

            if (!record.CivilianExitVerified)
                return false;

            // Route B border_force_action isolation.
            if (record.ExecutedRoute == M13ApproachRoute.RouteBBellTowerAssault)
            {
                if (record.BorderForceAction == M14BorderForceAction.NotRouteB)
                    return false;
            }
            else if (record.BorderForceAction != M14BorderForceAction.NotRouteB)
            {
                return false;
            }

            // Route A single Lu Jun disposition isolation.
            if (record.ExecutedRoute == M13ApproachRoute.RouteASupervisedCivilian)
            {
                if (record.LuJunDisposition == M14LuJunDisposition.NotSettledInRouteA)
                    return false;
            }
            else if (record.LuJunDisposition != M14LuJunDisposition.NotSettledInRouteA)
            {
                return false;
            }

            // Route A witness attendance facts apply only to Route A.
            if ((record.YiLeiPresentWithAuthority || record.LuJunPresentAtPass) &&
                record.ExecutedRoute != M13ApproachRoute.RouteASupervisedCivilian)
                return false;

            // Fog mastery bonus applies only to Route C night canal run.
            if (record.FogMasteryBonusApplied &&
                record.ExecutedRoute != M13ApproachRoute.RouteCOldCanalNightRun)
                return false;

            // Enforce M13/M14 A Yuan safety guarantee.
            if (record.AyuanOutcome != M14AyuanOutcome.Safe &&
                !departure.Value.CanAyuanSufferHighRiskOutcome)
                return false;

            return true;
        }

        public static bool HasAnyPersistedFacts(Func<string, int> getInt)
        {
            return getInt == null ||
                getInt(ConfirmedKey) != 0 ||
                getInt(ExecutedRouteKey) != 0 ||
                getInt(PassageOutcomeKey) != 0 ||
                getInt(CivilianExitVerifiedKey) != 0 ||
                getInt(DepartingCountKey) != 0 ||
                getInt(StayingCountKey) != 0 ||
                getInt(UndecidedCountKey) != 0 ||
                getInt(BorderForceActionKey) != 0 ||
                getInt(LuJunDispositionKey) != 0 ||
                getInt(FogMasteryBonusKey) != 0 ||
                getInt(YiLeiAuthorityKey) != 0 ||
                getInt(LuJunPresentKey) != 0 ||
                getInt(M13DepartureRiskFacts.AyuanOutcomeKey) != 0;
        }

        public static bool HasOrphanedDownstreamFacts(Func<string, int> getInt)
        {
            return getInt == null ||
                M15FinalRollCallFacts.HasAnyPersistedFacts(getInt) ||
                M15FinalRollCallFacts.HasOrphanedDownstreamFacts(getInt);
        }

        private static bool CompatiblePending(Func<string, int> getInt, string key, int expected)
        {
            int raw = getInt(key);
            return raw == 0 || raw == expected;
        }

        public static bool CanRecord(M14FinalPassageRecord record, Func<string, int> getInt)
        {
            return getInt != null &&
                getInt(ConfirmedKey) == 0 &&
                !HasOrphanedDownstreamFacts(getInt) &&
                IsValidRecord(record, getInt) &&
                CompatiblePending(getInt, M13DepartureRiskFacts.AyuanOutcomeKey, (int)record.AyuanOutcome) &&
                CompatiblePending(getInt, ExecutedRouteKey, (int)record.ExecutedRoute) &&
                CompatiblePending(getInt, PassageOutcomeKey, (int)record.PassageOutcome) &&
                CompatiblePending(getInt, CivilianExitVerifiedKey, record.CivilianExitVerified ? 1 : 0) &&
                CompatiblePending(getInt, DepartingCountKey, record.VerifiedDepartingCount) &&
                CompatiblePending(getInt, StayingCountKey, record.VerifiedStayingCount) &&
                CompatiblePending(getInt, UndecidedCountKey, record.UndecidedHoldingTicketCount) &&
                CompatiblePending(getInt, BorderForceActionKey, (int)record.BorderForceAction) &&
                CompatiblePending(getInt, LuJunDispositionKey, (int)record.LuJunDisposition) &&
                CompatiblePending(getInt, FogMasteryBonusKey, record.FogMasteryBonusApplied ? 1 : 0) &&
                CompatiblePending(getInt, YiLeiAuthorityKey, record.YiLeiPresentWithAuthority ? 1 : 0) &&
                CompatiblePending(getInt, LuJunPresentKey, record.LuJunPresentAtPass ? 1 : 0);
        }

        public static bool TryRecord(M14FinalPassageRecord record)
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryRecord(
                record,
                key => variables.GetInt(key),
                (key, value) => variables.Set(key, value));
        }

        public static bool TryRecord(
            M14FinalPassageRecord record,
            Func<string, int> getInt,
            Action<string, int> setInt)
        {
            if (getInt == null || setInt == null || !CanRecord(record, getInt))
                return false;

            // Persist or verify A Yuan outcome through M13DepartureRiskFacts first
            // so combat retries or partial writes never contradict settled fate.
            if (!M13DepartureRiskFacts.TryReadAyuanOutcome(getInt, out M14AyuanOutcome? settledAyuan))
                return false;
            if (settledAyuan.HasValue)
            {
                if (settledAyuan.Value != record.AyuanOutcome)
                    return false;
            }
            else if (!M13DepartureRiskFacts.TryRecordAyuanOutcome(record.AyuanOutcome, getInt, setInt))
            {
                return false;
            }

            // Write primary passage disposition and outcome keys first so an
            // interrupted save locks out competing outcomes while allowing retries.
            setInt(ExecutedRouteKey, (int)record.ExecutedRoute);
            setInt(PassageOutcomeKey, (int)record.PassageOutcome);
            setInt(BorderForceActionKey, (int)record.BorderForceAction);
            setInt(LuJunDispositionKey, (int)record.LuJunDisposition);
            setInt(CivilianExitVerifiedKey, record.CivilianExitVerified ? 1 : 0);
            setInt(DepartingCountKey, record.VerifiedDepartingCount);
            setInt(StayingCountKey, record.VerifiedStayingCount);
            setInt(UndecidedCountKey, record.UndecidedHoldingTicketCount);
            setInt(FogMasteryBonusKey, record.FogMasteryBonusApplied ? 1 : 0);
            setInt(YiLeiAuthorityKey, record.YiLeiPresentWithAuthority ? 1 : 0);
            setInt(LuJunPresentKey, record.LuJunPresentAtPass ? 1 : 0);
            setInt(ConfirmedKey, 1);
            return true;
        }

        public static bool TryRead(out M14FinalPassageRecord? record)
        {
            record = null;
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryRead(key => variables.GetInt(key), out record);
        }

        public static bool TryRead(Func<string, int> getInt, out M14FinalPassageRecord? record)
        {
            record = null;
            if (getInt == null)
                return false;
            if (getInt(ConfirmedKey) != 1)
                return true;

            if (!M13DepartureRiskFacts.TryReadAyuanOutcome(getInt, out M14AyuanOutcome? ayuan) ||
                !ayuan.HasValue)
                return true;

            int rawRoute = getInt(ExecutedRouteKey);
            int rawOutcome = getInt(PassageOutcomeKey);
            int rawExit = getInt(CivilianExitVerifiedKey);
            int departing = getInt(DepartingCountKey);
            int staying = getInt(StayingCountKey);
            int undecided = getInt(UndecidedCountKey);
            int rawForce = getInt(BorderForceActionKey);
            int rawLu = getInt(LuJunDispositionKey);
            int rawFogBonus = getInt(FogMasteryBonusKey);
            int rawYiLeiAuthority = getInt(YiLeiAuthorityKey);
            int rawLuJunPresent = getInt(LuJunPresentKey);

            if (!Enum.IsDefined(typeof(M13ApproachRoute), rawRoute) ||
                !Enum.IsDefined(typeof(M14PassageOutcome), rawOutcome) ||
                (rawExit != 0 && rawExit != 1) ||
                !Enum.IsDefined(typeof(M14BorderForceAction), rawForce) ||
                !Enum.IsDefined(typeof(M14LuJunDisposition), rawLu) ||
                (rawFogBonus != 0 && rawFogBonus != 1) ||
                (rawYiLeiAuthority != 0 && rawYiLeiAuthority != 1) ||
                (rawLuJunPresent != 0 && rawLuJunPresent != 1))
                return true;

            var saved = new M14FinalPassageRecord(
                (M13ApproachRoute)rawRoute,
                (M14PassageOutcome)rawOutcome,
                rawExit == 1,
                departing,
                staying,
                undecided,
                (M14BorderForceAction)rawForce,
                (M14LuJunDisposition)rawLu,
                ayuan.Value,
                rawFogBonus == 1,
                rawYiLeiAuthority == 1,
                rawLuJunPresent == 1);

            if (IsValidRecord(saved, getInt))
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
            setInt(ExecutedRouteKey, 0);
            setInt(PassageOutcomeKey, 0);
            setInt(CivilianExitVerifiedKey, 0);
            setInt(DepartingCountKey, 0);
            setInt(StayingCountKey, 0);
            setInt(UndecidedCountKey, 0);
            setInt(BorderForceActionKey, 0);
            setInt(LuJunDispositionKey, 0);
            setInt(FogMasteryBonusKey, 0);
            setInt(YiLeiAuthorityKey, 0);
            setInt(LuJunPresentKey, 0);
            return true;
        }
    }
}
