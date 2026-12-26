using System;

namespace Rpg.Runtime
{
    // After the M14 passage is saved the fleet still has to come home to
    // Linchao before the anniversary at the stele can count as the ceremony.
    // This owns transient scene evidence only: the live save and the M15 host
    // keep exclusive ownership of campaign and roll-call facts.
    //
    // Whether the player went round with the list of names is evidence of
    // this visit too: the roll call saves the count with its own record, and
    // a visit where nobody was asked leaves it at zero.
    public sealed class M15HomecomingArrival : IDisposable
    {
        private readonly Func<string, int> read;
        private readonly int arrival;
        private bool atHarbor;
        private bool disposed;

        private M15HomecomingArrival(Func<string, int> read, int arrival)
        {
            this.read = read;
            this.arrival = arrival;
        }

        public static bool TryBegin(Func<string, int> read, out M15HomecomingArrival visit)
        {
            visit = null;
            if (read == null)
                return false;
            int arrival = read(M05LandingFacts.ArrivalSequenceKey);
            if (arrival < 0 || !Ready(read) || read(M05LandingFacts.ArrivalSequenceKey) != arrival)
                return false;
            visit = new M15HomecomingArrival(read, arrival);
            return true;
        }

        // A confirmed M14 passage (only an established passage reads back)
        // and a clean slate from M15 on.
        private static bool Ready(Func<string, int> read) =>
            M14FinalPassageFacts.TryRead(read, out M14FinalPassageRecord? passage) &&
            passage.HasValue &&
            !M15FinalRollCallFacts.HasAnyPersistedFacts(read) &&
            !M15FinalRollCallFacts.HasOrphanedDownstreamFacts(read);

        // While the visit is current, the roll call's own commit writes its
        // payload before the confirmed marker and asks again whether the
        // ceremony is ready just before that marker. Only a confirmed roll
        // call (or anything later) ends the visit.
        private bool SameSetup() =>
            !disposed && read(M05LandingFacts.ArrivalSequenceKey) == arrival &&
            M14FinalPassageFacts.TryRead(read, out M14FinalPassageRecord? passage) &&
            passage.HasValue &&
            read(M15FinalRollCallFacts.ConfirmedKey) == 0 &&
            !M15FinalRollCallFacts.HasOrphanedDownstreamFacts(read);

        public bool IsCurrent => SameSetup();
        /// <summary>The fleet is home and the player walked up to the stele.</summary>
        public bool CeremonyReady => atHarbor && SameSetup();

        /// <summary>The stele's stone was asked about on this visit, whatever the answer.</summary>
        public bool StoneSettled { get; private set; }

        public void SettleStone() => StoneSettled = true;

        /// <summary>The list of names was offered on this visit, whatever the answer.</summary>
        public bool NamesSettled { get; private set; }
        /// <summary>How many pressed a thumbprint; zero when the player did not ask.</summary>
        public int ConsentedNames { get; private set; }

        public void SettleNames(int consented)
        {
            if (NamesSettled || disposed)
                return;
            NamesSettled = true;
            ConsentedNames = Math.Max(0, consented);
        }

        // Invoke only from the card's action, after the player came ashore.
        public bool TryComeAshore()
        {
            if (atHarbor || !SameSetup())
                return false;
            atHarbor = true;
            return true;
        }

        public void Dispose()
        {
            atHarbor = false;
            disposed = true;
        }
    }
}
