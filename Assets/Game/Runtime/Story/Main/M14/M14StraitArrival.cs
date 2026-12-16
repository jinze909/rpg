using System;

namespace Rpg.Runtime
{
    // After the M13 departure the fleet still has to make the landing at
    // Huilan before the M14 square can count as the strait action. This owns
    // transient scene evidence only: the live save and the M14 host keep
    // exclusive ownership of campaign and passage facts.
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

        // A confirmed M13 departure by day (route A, the only one the game
        // can currently open), a confirmed M12 record, and a clean slate from
        // M14 on.
        private static bool TryReadSetup(Func<string, int> read, out M12BridgeTruthRecord m12)
        {
            m12 = default;
            if (!M13DepartureRiskFacts.TryReadDeparture(read, out M13DepartureRecord? departure) ||
                !departure.HasValue ||
                departure.Value.Route != M13ApproachRoute.RouteASupervisedCivilian ||
                !M12BridgeTruthFacts.TryRead(read, out M12BridgeTruthRecord? bridge) || !bridge.HasValue ||
                M14FinalPassageFacts.HasAnyPersistedFacts(read) ||
                M14FinalPassageFacts.HasOrphanedDownstreamFacts(read))
                return false;
            m12 = bridge.Value;
            return true;
        }

        private bool SameSetup(out M12BridgeTruthRecord m12)
        {
            m12 = default;
            return !disposed && read(M05LandingFacts.ArrivalSequenceKey) == arrival &&
                TryReadSetup(read, out m12);
        }

        public bool IsCurrent => SameSetup(out _);
        /// <summary>The ship is at the near-shore dock and the player walked into the square.</summary>
        public bool AtStraitAction => atSquare && SameSetup(out _);
        public bool ValidSupervisionCredentials =>
            atSquare && SameSetup(out M12BridgeTruthRecord m12) && m12.YiLeiPresentWithAuthority;
        public bool YiLeiPresentWithAuthority => ValidSupervisionCredentials;
        public bool ValidPortGuarantee =>
            atSquare && SameSetup(out M12BridgeTruthRecord m12) &&
            (!m12.HanQiaoAlreadyOutOfOffice || actingPortGuarantee);
        /// <summary>
        /// Han Qiao is out of office and the current harbor staff have not
        /// yet issued the berth guarantee for this voyage.
        /// </summary>
        public bool NeedsActingPortGuarantee =>
            SameSetup(out M12BridgeTruthRecord m12) && m12.HanQiaoAlreadyOutOfOffice &&
            !actingPortGuarantee;

        // Invoke only from the harbor-office card's action.
        public bool TrySecureActingPortGuarantee()
        {
            if (atSquare || !NeedsActingPortGuarantee)
                return false;
            actingPortGuarantee = true;
            return true;
        }
        public bool LuJunPresentAtPass => AtStraitAction && StandardLuJunPresentAtPass;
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
