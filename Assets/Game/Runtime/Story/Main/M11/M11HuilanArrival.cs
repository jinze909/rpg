using System;

namespace Rpg.Runtime
{
    // The crossing must not count as an M11 visit before the player lands.
    // This owns transient scene evidence only: the live save and M11 host
    // retain exclusive ownership of campaign and outcome facts.
    public sealed class M11HuilanArrival : IDisposable
    {
        private readonly Func<string, int> read;
        private readonly int arrival;
        private readonly M08ShenDivision division;
        private bool isAtShore;
        private bool oulinArranged;
        private bool disposed;

        private M11HuilanArrival(Func<string, int> read, int arrival, M08ShenDivision division)
        {
            this.read = read;
            this.arrival = arrival;
            this.division = division;
        }

        public static bool TryBegin(Func<string, int> read, out M11HuilanArrival crossing)
        {
            crossing = null;
            if (read == null)
                return false;
            int arrival = read(M05LandingFacts.ArrivalSequenceKey);
            if (arrival < 0 ||
                !M10AssemblyFacts.TryRead(read, out M10AssemblyRecord? assembly) || !assembly.HasValue ||
                !M08FirstWorldNoticeFacts.TryReadShenDivision(read, out M08ShenDivision division) ||
                !M11ReverseRescueSession.TryCreateFromSavedFacts(read,
                    division == M08ShenDivision.ContinueTogether, false, out _) ||
                M11ReverseRescueFacts.HasAnyPersistedFacts(read) ||
                read(M05LandingFacts.ArrivalSequenceKey) != arrival)
                return false;
            crossing = new M11HuilanArrival(read, arrival, division);
            return true;
        }

        private bool SameSetup() =>
            !disposed && read(M05LandingFacts.ArrivalSequenceKey) == arrival &&
            M10AssemblyFacts.TryRead(read, out M10AssemblyRecord? assembly) && assembly.HasValue &&
            M08FirstWorldNoticeFacts.TryReadShenDivision(read, out M08ShenDivision current) &&
            current == division && read(M05LandingFacts.ArrivalSequenceKey) == arrival;

        public bool IsCurrent => SameSetup();
        public bool AuthoredCompanionsAvailable => IsCurrent && division == M08ShenDivision.ContinueTogether;
        public bool AtHuilanPass => isAtShore && SameSetup();
        public bool ShenLiAccompanying => AtHuilanPass && division == M08ShenDivision.ContinueTogether;
        public bool OulinParticipating => ShenLiAccompanying && oulinArranged;

        // Invoke only from the arrival action of the crossing UI, after the
        // story made the chosen arrangement visible. Never manufacture the
        // Oulin state from the existence of a save or the M10 hall alone.
        public bool TryLand(bool oulinActuallyArranged)
        {
            if (isAtShore || !SameSetup() || M11ReverseRescueFacts.HasAnyPersistedFacts(read))
                return false;
            oulinArranged = oulinActuallyArranged;
            isAtShore = true;
            return true;
        }

        public void Dispose()
        {
            isAtShore = false;
            disposed = true;
        }
    }
}
