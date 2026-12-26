using System;

namespace Rpg.Runtime
{
    // After the M15 roll call is saved, some days pass in Linchao before the
    // epilogue's ordinary afternoon. This owns transient scene evidence only:
    // the live save and the M16 host keep exclusive ownership of campaign and
    // epilogue facts.
    //
    // Shen Li's willingness and the closing tone are read from saved facts
    // every time they are asked, so the host's open and commit checks see the
    // same answer as long as the save is unchanged.
    public sealed class M16AfternoonArrival : IDisposable
    {
        private readonly Func<string, int> read;
        private readonly int arrival;
        private bool outside;
        private bool tookBoat;
        private bool disposed;

        private M16AfternoonArrival(Func<string, int> read, int arrival)
        {
            this.read = read;
            this.arrival = arrival;
        }

        public static bool TryBegin(Func<string, int> read, out M16AfternoonArrival visit)
        {
            visit = null;
            if (read == null)
                return false;
            int arrival = read(M05LandingFacts.ArrivalSequenceKey);
            if (arrival < 0 || !Ready(read) || read(M05LandingFacts.ArrivalSequenceKey) != arrival)
                return false;
            visit = new M16AfternoonArrival(read, arrival);
            return true;
        }

        // A confirmed roll call, the banquet answered if Shen Li was there to
        // ask, and nothing yet written for the epilogue.
        private static bool Ready(Func<string, int> read) =>
            M15FinalRollCallFacts.TryRead(read, out M15FinalRollCallRecord? rollCall) &&
            rollCall.HasValue &&
            BanquetSettled(read) &&
            !M16EpilogueFacts.HasAnyPersistedFacts(read);

        /// <summary>
        /// True once nothing is left to say at the M15 banquet: Shen Li is not
        /// around to ask, or your plan is saved.
        /// </summary>
        public static bool BanquetSettled(Func<string, int> read) =>
            read != null &&
            M15FinalRollCallFacts.TryReadShenFuturePlan(read, out M15ShenFuturePlan? plan) &&
            (plan.HasValue || !ShenLiStillAround(read));

        /// <summary>
        /// The banquet question is due: a confirmed roll call, Shen Li still
        /// around, no plan saved and no epilogue fact.
        /// </summary>
        public static bool BanquetDue(Func<string, int> read) =>
            read != null &&
            M15FinalRollCallFacts.TryRead(read, out M15FinalRollCallRecord? rollCall) &&
            rollCall.HasValue &&
            ShenLiStillAround(read) &&
            M15FinalRollCallFacts.TryReadShenFuturePlan(read, out M15ShenFuturePlan? plan) &&
            !plan.HasValue &&
            !M16EpilogueFacts.HasAnyPersistedFacts(read);

        // While the visit is current the epilogue's own commit may write its
        // payload before the confirmed marker; only a confirmed epilogue
        // ends the visit.
        private bool SameSetup() =>
            !disposed && read(M05LandingFacts.ArrivalSequenceKey) == arrival &&
            M15FinalRollCallFacts.TryRead(read, out M15FinalRollCallRecord? rollCall) &&
            rollCall.HasValue &&
            read(M16EpilogueFacts.ConfirmedKey) == 0;

        public bool IsCurrent => SameSetup();
        /// <summary>The player chose to stay in Linchao and stepped outside.</summary>
        public bool AtLinchaoAfternoon => outside && SameSetup();
        /// <summary>The player took the boat to Jingwan instead (route C).</summary>
        public bool AtJingwanAfternoon => tookBoat && SameSetup();
        public bool ShenLiWillingToMeet => ShenLiStillAround(read);
        public M16RespectAgencyTone ClosingTone => ResolveClosingTone(read);

        // Invoke only from the card's action, after the player stepped out.
        public bool TryStepOutside()
        {
            if (outside || tookBoat || !SameSetup())
                return false;
            outside = true;
            return true;
        }

        // Invoke only from the card's action: the afternoon is spent in
        // Jingwan, so it is never also the Linchao afternoon.
        public bool TryTakeBoatToJingwan()
        {
            if (outside || tookBoat || !SameSetup())
                return false;
            tookBoat = true;
            return true;
        }

        // Only an explicit M08 split means she left the crew before the
        // banquet. Parting at the banquet is read in ResolveClosingTone: she
        // still comes, to settle things.
        public static bool ShenLiStillAround(Func<string, int> read) =>
            read != null &&
            M08FirstWorldNoticeFacts.TryReadShenDivision(read, out M08ShenDivision division) &&
            division == M08ShenDivision.ContinueTogether;

        /// <summary>
        /// respect_agency, derived and never stored. Only saved choices that
        /// say whether someone was asked first count: Liang Bo's own choice in
        /// M07 (being forced aboard is an override), asking Shen Li first in
        /// M11, and exposing Shi Leng in RC-02: he is sent back to debt with
        /// no say in it. The other RC-02 results, RC-01, RC-03 and Xiaoqi's
        /// name do not record deciding over anyone's head, so they count
        /// neither way. A parting you told her
        /// at the M15 banquet comes first: she only comes to settle things.
        /// Every recorded choice asked and none overridden reads as respected; overrides
        /// repeated at least twice read as deciding for others; anything else,
        /// including too little to judge, stays neutral.
        /// </summary>
        public static M16RespectAgencyTone ResolveClosingTone(Func<string, int> read)
        {
            if (!ShenLiStillAround(read))
                return M16RespectAgencyTone.ShenLiDeclinedMeeting;
            if (M15FinalRollCallFacts.TryReadShenFuturePlan(read, out M15ShenFuturePlan? plan) &&
                plan == M15ShenFuturePlan.PartWays)
                return M16RespectAgencyTone.PartedWaysWithClosure;

            int overrides = 0;
            bool liangAsked = false;
            if (M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? extraction) &&
                extraction.HasValue)
            {
                if (extraction.Value.LiangChoice == M07LiangChoice.ForcedToBoard)
                    overrides++;
                else
                    liangAsked = true;
            }

            if (RC02ZhengYuanFacts.TryRead(read, out RC02ZhengYuanRecord? borrowedName) &&
                borrowedName.HasValue &&
                borrowedName.Value.Resolution == RC02Resolution.ExposeImpostor)
                overrides++;

            bool shenAsked =
                M11ReverseRescueFacts.TryRead(read, out M11ReverseRescueRecord? rescue) &&
                rescue.HasValue &&
                rescue.Value.DivisionPact == M11ShenDivisionPact.MutualConsultAndDivision;

            if (overrides >= 2)
                return M16RespectAgencyTone.DecidedForOthersOften;
            if (overrides == 0 && liangAsked && shenAsked)
                return M16RespectAgencyTone.RespectedOthersChoices;
            return M16RespectAgencyTone.NeutralMixedExperience;
        }

        public void Dispose()
        {
            outside = false;
            tookBoat = false;
            disposed = true;
        }
    }
}
