using System;

namespace Rpg.Runtime
{
    // After the bell-tower talk the player still has to call the crew to the
    // boatyard before the M13 departure table can count as a briefing. This
    // owns transient scene evidence only: the live save and the M13 host keep
    // exclusive ownership of campaign and departure facts.
    //
    // The six preparations of the M13 script (berths, contacts, settlement,
    // supply, allies, Aunt Jiang's account) count only once the player walks
    // through them at the chart table. Provisionally (SCENE_SCRIPT_M13.md
    // 暂定细节, 2026-12-17) each one resolves by its minimum workable plan, as
    // the script's general rule for the six says ("每项都有最低可行方案…没完成
    // 的支线不封锁主线"); nothing yet computes the per-item landing capacity.
    // The walk-through is scene evidence for tonight's briefing only.
    public sealed class M13DockEveArrival : IDisposable
    {
        private readonly Func<string, int> read;
        private readonly int arrival;
        private bool atBoatyard;
        private bool sixPreparationsChecked;
        private bool disposed;

        private M13DockEveArrival(Func<string, int> read, int arrival)
        {
            this.read = read;
            this.arrival = arrival;
        }

        public static bool TryBegin(Func<string, int> read, out M13DockEveArrival visit)
        {
            visit = null;
            if (read == null)
                return false;
            int arrival = read(M05LandingFacts.ArrivalSequenceKey);
            if (arrival < 0 || !Ready(read) || read(M05LandingFacts.ArrivalSequenceKey) != arrival)
                return false;
            visit = new M13DockEveArrival(read, arrival);
            return true;
        }

        // A confirmed M12 record and a clean M13/M14 slate: the bell-tower
        // talk is behind the player and nothing of the voyage is saved yet.
        private static bool Ready(Func<string, int> read) =>
            M12BridgeTruthFacts.TryRead(read, out M12BridgeTruthRecord? m12) && m12.HasValue &&
            !M13DepartureRiskFacts.HasAnyPersistedFacts(read) &&
            !M13DepartureRiskFacts.HasOrphanedDownstreamFacts(read);

        private bool SameSetup() =>
            !disposed && read(M05LandingFacts.ArrivalSequenceKey) == arrival && Ready(read);

        public bool IsCurrent => SameSetup();
        /// <summary>The crew sits around the crate at the boatyard tonight.</summary>
        public bool FleetBriefingReady => atBoatyard && SameSetup();
        /// <summary>The boats are here and the tide is in hand while the briefing holds.</summary>
        public bool CanDepartNow => FleetBriefingReady;
        /// <summary>The player walked through the six preparations during this briefing.</summary>
        public bool SafetyPrepComplete => sixPreparationsChecked && FleetBriefingReady;

        // Invoke only from the chart table's "check the six preparations".
        public bool TryWalkThroughSixPreparations()
        {
            if (sixPreparationsChecked || !FleetBriefingReady)
                return false;
            sixPreparationsChecked = true;
            return true;
        }

        // Invoke only from the card's action, after the player called the crew.
        public bool TryGatherAtBoatyard()
        {
            if (atBoatyard || !SameSetup())
                return false;
            atBoatyard = true;
            return true;
        }

        public void Dispose()
        {
            atBoatyard = false;
            sixPreparationsChecked = false;
            disposed = true;
        }
    }
}
