using System;

namespace Rpg.Runtime
{
    // After the M13 departure the fleet still has to make its approach to
    // Huilan before M14 can count as the strait action: the landing at the
    // square by day (route A), the climb into the bell tower at night (route
    // B) or the run into the old canal in the fog (route C). This owns
    // transient scene evidence only: the live save and the M14 host keep
    // exclusive ownership of campaign and passage facts.
    //
    // Route B: the three strokes mean "open" only because the convoy and the
    // people inside were told so at the boatyard; the saved departure says
    // whether they were (M13 will not save route B without it). Route C: the
    // relay of names through the fog is the canal run itself, and listening
    // to the fog counts only when the reef case (RC-04) was closed after all
    // three listening rounds.
    //
    // Presence and papers come from saved facts where the game records them:
    // Yi Lei's supervision copy is valid only if the bell-tower record kept
    // her authority. Han Qiao's port guarantee holds while the bell-tower
    // record does not have him already out of office; once he is out, the
    // berth guarantee has to come from the current harbor staff, which the
    // player asks for at the harbor office before weighing anchor (held as
    // scene evidence for this arrival, like the landing itself). Nothing yet
    // records Lu Jun leaving the pass, so he stands at the railing as on the
    // script's standard path.
    //
    // The census at the two tables is the script's standard path as
    // provisionally authored on 2026-12-16 (SCENE_SCRIPT_M14.md 新增细节):
    // no in-game registration produces it yet.
    public sealed class M14StraitArrival : IDisposable
    {
        public const int StandardDeparting = 18;
        public const int StandardStaying = 3;
        public const int StandardUndecided = 1;
        public const bool StandardLuJunPresentAtPass = true;

        private readonly Func<string, int> read;
        private readonly int arrival;
        private bool atSquare;
        private bool actingPortGuarantee;
        private bool disposed;

        private M14StraitArrival(Func<string, int> read, int arrival)
        {
            this.read = read;
            this.arrival = arrival;
        }

        public const string AyuanHumsKey = "m14.landing.ayuan_hums";
        public const string XiaoqiPumpKey = "m14.landing.xiaoqi_pump";
        public const string XiaoqiNamesHimselfKey = "m14.landing.xiaoqi_name";
        public const string XiaoqiNamesHimselfAfterAdviceKey = "m14.landing.xiaoqi_name.after_advice";
        public const string XiaoqiNamesHimselfAfterNoRushKey = "m14.landing.xiaoqi_name.after_no_rush";
        public const string XiaoqiNameWordKey = "m14.landing.xiaoqi_name.word";
        public const string XiaoqiSaysTheNameKey = "m14.landing.xiaoqi_name.qing";

        /// <summary>
        /// The name Xiaoqi chose for himself (provisional, 暂定待 John 确认),
        /// as the roll call keeps it. Shown through <see cref="XiaoqiNameIn"/>
        /// so English reads it in its own spelling.
        /// </summary>
        public const string XiaoqiChosenName = "晴";

        /// <summary>
        /// SCENE_SCRIPT_M13 三·推进确认, as the boats leave the yard: A Yuan
        /// goes back to the helm humming, only when no high-risk post took
        /// him (M13 record); Xiaoqi tightens the hand pump's last screw and
        /// Shen Li swaps his wrench, only when M13 seated Xiaoqi. Empty when
        /// neither holds or nothing is saved. Read-only.
        /// </summary>
        public static string CastOffBodyKeys(Func<string, int> read) =>
            RpgStoryChoiceCardView.JoinBodyKeys(CastOffPages(read));

        /// <summary>
        /// The yard's lines in order, one page each: together they run past
        /// the portrait card in English, so the card turns between them.
        /// </summary>
        public static string[] CastOffPages(Func<string, int> read)
        {
            if (read == null)
                return Array.Empty<string>();
            var keys = new System.Collections.Generic.List<string>();
            if (M13DepartureRiskFacts.TryReadDeparture(read, out M13DepartureRecord? departure) &&
                departure.HasValue && !departure.Value.CanAyuanSufferHighRiskOutcome)
                keys.Add(AyuanHumsKey);
            if (M13CompanionPresence.Read(read).XiaoqiPresent)
            {
                keys.Add(XiaoqiPumpKey);
                keys.Add(XiaoqiNamePageKey(read));
                keys.Add(XiaoqiSaysTheNameKey);
            }
            return keys.ToArray();
        }

        /// <summary>
        /// CHARACTERS 小七 / SCENE_SCRIPT_M08 一·起名: the name is his to
        /// choose, some time between M08 and M15. Provisional (暂定待 John
        /// 确认): out of the yard, under a sky with no roof over it, he tells
        /// you the name he picked. What you said at the M08 supper only
        /// changes how he opens; the name is his either way.
        /// </summary>
        internal static string XiaoqiNamePageKey(Func<string, int> read)
        {
            if (M08CourtyardDinnerFacts.TryRead(read, out M08XiaoqiNameAdvice advice))
            {
                if (advice == M08XiaoqiNameAdvice.OfferedSomeNames)
                    return XiaoqiNamesHimselfAfterAdviceKey;
                if (advice == M08XiaoqiNameAdvice.NoRush)
                    return XiaoqiNamesHimselfAfterNoRushKey;
            }
            return XiaoqiNamesHimselfKey;
        }

        /// <summary>
        /// The name Xiaoqi chose, once a confirmed M13 departure had him on
        /// deck as the boats left the yard (the page above); null otherwise,
        /// and the roll call reads his number. Derived from the saved
        /// departure, so it is kept in one place.
        /// </summary>
        public static string ChosenXiaoqiName(Func<string, int> read)
        {
            if (read == null ||
                !M13DepartureRiskFacts.TryReadDeparture(read, out M13DepartureRecord? departure) ||
                !departure.HasValue || !M13CompanionPresence.Read(read).XiaoqiPresent)
                return null;
            return XiaoqiChosenName;
        }

        /// <summary>The kept name in the reader's language.</summary>
        public static string XiaoqiNameIn(string kept, bool zh)
        {
            if (kept != XiaoqiChosenName)
                return kept;
            return RpgUiLocalization.Get(XiaoqiNameWordKey,
                zh ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
        }

        public static bool TryBegin(Func<string, int> read, out M14StraitArrival visit)
        {
            visit = null;
            if (read == null)
                return false;
            int arrival = read(M05LandingFacts.ArrivalSequenceKey);
            if (arrival < 0 || !TryReadSetup(read, out _) ||
                read(M05LandingFacts.ArrivalSequenceKey) != arrival)
                return false;
            visit = new M14StraitArrival(read, arrival);
            return true;
        }

        // A confirmed M13 departure, a confirmed M12 record, and a clean
        // slate from M14 on.
        private static bool TryReadSetup(Func<string, int> read,
            out M12BridgeTruthRecord m12, out M13DepartureRecord m13)
        {
            m12 = default;
            m13 = default;
            if (!M13DepartureRiskFacts.TryReadDeparture(read, out M13DepartureRecord? departure) ||
                !departure.HasValue ||
                !M12BridgeTruthFacts.TryRead(read, out M12BridgeTruthRecord? bridge) || !bridge.HasValue ||
                M14FinalPassageFacts.HasAnyPersistedFacts(read) ||
                M14FinalPassageFacts.HasOrphanedDownstreamFacts(read))
                return false;
            m12 = bridge.Value;
            m13 = departure.Value;
            return true;
        }

        private static bool TryReadSetup(Func<string, int> read, out M12BridgeTruthRecord m12) =>
            TryReadSetup(read, out m12, out _);

        private bool SameSetup(out M12BridgeTruthRecord m12, out M13DepartureRecord m13)
        {
            m12 = default;
            m13 = default;
            return !disposed && read(M05LandingFacts.ArrivalSequenceKey) == arrival &&
                TryReadSetup(read, out m12, out m13);
        }

        private bool SameSetup(out M12BridgeTruthRecord m12) => SameSetup(out m12, out _);

        private bool ByDay(out M12BridgeTruthRecord m12) =>
            SameSetup(out m12, out M13DepartureRecord m13) &&
            m13.Route == M13ApproachRoute.RouteASupervisedCivilian;

        private bool OnRoute(M13ApproachRoute route, out M13DepartureRecord m13) =>
            SameSetup(out _, out m13) && m13.Route == route;

        public bool IsCurrent => SameSetup(out _);
        /// <summary>The route the saved departure took, while this arrival is current.</summary>
        public M13ApproachRoute? Route =>
            SameSetup(out _, out M13DepartureRecord m13) ? m13.Route : (M13ApproachRoute?)null;
        /// <summary>The fleet made its approach and the player is at the route's first action.</summary>
        public bool AtStraitAction => atSquare && SameSetup(out _);
        public bool ValidSupervisionCredentials =>
            atSquare && ByDay(out M12BridgeTruthRecord m12) && m12.YiLeiPresentWithAuthority;
        public bool YiLeiPresentWithAuthority => ValidSupervisionCredentials;
        public bool ValidPortGuarantee =>
            atSquare && ByDay(out M12BridgeTruthRecord m12) &&
            (!m12.HanQiaoAlreadyOutOfOffice || actingPortGuarantee);
        /// <summary>
        /// The day landing needs a berth guarantee: Han Qiao is out of office
        /// and the current harbor staff have not yet issued one for this
        /// voyage. The night routes land no one at the square's berths.
        /// </summary>
        public bool NeedsActingPortGuarantee =>
            ByDay(out M12BridgeTruthRecord m12) && m12.HanQiaoAlreadyOutOfOffice &&
            !actingPortGuarantee;
        /// <summary>Route B: up in the tower, and the convoy was told three strokes mean "open".</summary>
        public bool ThreeOpenDoorBellsRung =>
            atSquare && OnRoute(M13ApproachRoute.RouteBBellTowerAssault, out M13DepartureRecord m13) &&
            m13.ThreeBellReverseSignalAgreed;
        /// <summary>Route C: in the canal, where the boats answer each other name by name.</summary>
        public bool FogRelayCompleted =>
            atSquare && OnRoute(M13ApproachRoute.RouteCOldCanalNightRun, out _);
        /// <summary>Route C, and the reef case taught the player to hear people in the fog.</summary>
        public bool FogMasteryBonusAvailable =>
            FogRelayCompleted &&
            RC04DingYueReefFacts.TryRead(read, out RC04ReefRecord? reef) && reef.HasValue;

        // Invoke only from the harbor-office card's action.
        public bool TrySecureActingPortGuarantee()
        {
            if (atSquare || !NeedsActingPortGuarantee)
                return false;
            actingPortGuarantee = true;
            return true;
        }
        public bool LuJunPresentAtPass =>
            atSquare && ByDay(out _) && StandardLuJunPresentAtPass;
        public M14CivilianCounts CivilianCounts => AtStraitAction
            ? new M14CivilianCounts(StandardDeparting, StandardStaying, StandardUndecided)
            : default;

        // Invoke only from the card's action, after the player made the landing.
        public bool TryLandAtSquare()
        {
            if (atSquare || !SameSetup(out _) || NeedsActingPortGuarantee)
                return false;
            atSquare = true;
            return true;
        }

        public void Dispose()
        {
            atSquare = false;
            actingPortGuarantee = false;
            disposed = true;
        }
    }
}
