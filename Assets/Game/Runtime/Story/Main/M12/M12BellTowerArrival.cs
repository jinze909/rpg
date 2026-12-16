using System;

namespace Rpg.Runtime
{
    // After the M11 night the player still has to send the appointment slip
    // into the pass before Lu Jun's bell-tower talk can count as a visit.
    // This owns transient scene evidence only: the live save and the M12 host
    // keep exclusive ownership of campaign and outcome facts.
    //
    // Presence comes from saved facts where the game records them: Shen Li
    // guards the boat only if she actually came for the M11 rescue, the M03
    // confession and secrecy answers come from Lu Jun's camp, and Lin Su can
    // speak only after RC-01. Nothing in the game yet records Aunt Jiang
    // staying home or Yi Lei losing her mandate, so those follow the scene
    // script's standard path (she came by boat; Yi Lei still supervises).
    public sealed class M12BellTowerArrival : IDisposable
    {
        private readonly Func<string, int> read;
        private readonly int arrival;
        private bool atBellTower;
        private bool disposed;

        private M12BellTowerArrival(Func<string, int> read, int arrival)
        {
            this.read = read;
            this.arrival = arrival;
        }

        public static bool TryBegin(Func<string, int> read, out M12BellTowerArrival visit)
        {
            visit = null;
            if (read == null)
                return false;
            int arrival = read(M05LandingFacts.ArrivalSequenceKey);
            if (arrival < 0 || M12BridgeTruthFacts.HasAnyPersistedFacts(read) ||
                !TryReadSetup(read, out bool shenLi, out bool confession, out bool secrecy, out bool rc01) ||
                !M12BridgeTruthSession.TryCreateFromSavedFacts(read, confession, secrecy, shenLi, rc01,
                    StandardJiangShenPresence, StandardYiLeiAuthority, out _) ||
                read(M05LandingFacts.ArrivalSequenceKey) != arrival)
                return false;
            visit = new M12BellTowerArrival(read, arrival);
            return true;
        }

        public const M12JiangShenPresence StandardJiangShenPresence = M12JiangShenPresence.InPerson;
        public const bool StandardYiLeiAuthority = true;

        private static bool TryReadSetup(Func<string, int> read, out bool shenLi,
            out bool priorConfession, out bool secrecyPromised, out bool rc01Completed)
        {
            shenLi = priorConfession = secrecyPromised = rc01Completed = false;
            if (!M11ReverseRescueFacts.TryRead(read, out M11ReverseRescueRecord? m11) || !m11.HasValue ||
                !M03LuJunFacts.TryRead(read, out M03LuConfession confession,
                    out M03SecrecyAnswer secrecy, out _) ||
                !M12BridgeTruthFacts.TryEvaluateRC01Completed(read, out rc01Completed))
                return false;
            // A missing M03 record reads as "never asked", which can only
            // remove Lu Jun's callback, never invent one.
            shenLi = m11.Value.DivisionPact != M11ShenDivisionPact.NoneShenAbsent;
            priorConfession = confession != M03LuConfession.NotAsked;
            secrecyPromised = secrecy == M03SecrecyAnswer.PromiseSecrecy;
            return true;
        }

        private bool SameSetup() =>
            !disposed && read(M05LandingFacts.ArrivalSequenceKey) == arrival &&
            TryReadSetup(read, out _, out _, out _, out _);

        public bool IsCurrent => SameSetup();
        /// <summary>Shen Li came for the M11 rescue and now guards the boat outside the pass.</summary>
        public bool ShenLiGuardingBoat => IsCurrent && Read().shenLi;
        public bool AtBellTowerCamp => atBellTower && SameSetup();
        public bool ShenLiAccompanying => AtBellTowerCamp && Read().shenLi;
        public bool M03PriorConfession => AtBellTowerCamp && Read().confession;
        public bool M03SecrecyPromised => AtBellTowerCamp && Read().secrecy;
        public bool LinSuPresent => AtBellTowerCamp && Read().rc01;
        public M12JiangShenPresence JiangShenPresence =>
            AtBellTowerCamp ? StandardJiangShenPresence : M12JiangShenPresence.None;
        public bool YiLeiPresentWithAuthority => AtBellTowerCamp && StandardYiLeiAuthority;

        private (bool shenLi, bool confession, bool secrecy, bool rc01) Read()
        {
            TryReadSetup(read, out bool shenLi, out bool confession, out bool secrecy, out bool rc01);
            return (shenLi, confession, secrecy, rc01);
        }

        // Invoke only from the card's action, after the player sent the slip.
        public bool TryEnterBellTower()
        {
            if (atBellTower || !SameSetup() || M12BridgeTruthFacts.HasAnyPersistedFacts(read))
                return false;
            atBellTower = true;
            return true;
        }

        public void Dispose()
        {
            atBellTower = false;
            disposed = true;
        }
    }
}
