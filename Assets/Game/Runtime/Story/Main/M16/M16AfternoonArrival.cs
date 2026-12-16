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

        // A confirmed roll call and nothing yet written for the epilogue.
        private static bool Ready(Func<string, int> read) =>
            M15FinalRollCallFacts.TryRead(read, out M15FinalRollCallRecord? rollCall) &&
            rollCall.HasValue &&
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
        public bool ShenLiWillingToMeet => ShenLiStillAround(read);
        public M16RespectAgencyTone ClosingTone => ResolveClosingTone(read);

        // Invoke only from the card's action, after the player stepped out.
        public bool TryStepOutside()
        {
            if (outside || !SameSetup())
                return false;
            outside = true;
            return true;
        }

        // Only an explicit M08 split means she left the crew. Nothing later
        // records a break between the two of them yet.
        public static bool ShenLiStillAround(Func<string, int> read) =>
            read != null &&
            M08FirstWorldNoticeFacts.TryReadShenDivision(read, out M08ShenDivision division) &&
            division == M08ShenDivision.ContinueTogether;

        /// <summary>
        /// respect_agency, derived and never stored. Only saved choices that
        /// say whether someone was asked first count: Liang Bo's own choice in
        /// M07 (being forced aboard is the one recorded override) and asking
        /// Shen Li first in M11. Roster cases and Xiaoqi's name do not record
        /// whether you asked, so they count neither way. Every recorded
        /// choice asked and none overridden reads as respected; overrides
        /// repeated at least twice read as deciding for others; anything else,
        /// including too little to judge, stays neutral.
        /// </summary>
        public static M16RespectAgencyTone ResolveClosingTone(Func<string, int> read)
        {
            if (!ShenLiStillAround(read))
                return M16RespectAgencyTone.ShenLiDeclinedMeeting;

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
            disposed = true;
        }
    }
}
