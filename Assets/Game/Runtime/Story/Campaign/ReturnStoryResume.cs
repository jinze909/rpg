using System;
using GamingIsLove.Makinom;

namespace Rpg.Runtime
{
    /// <summary>Where the title's Continue picks the story up again.</summary>
    public enum ReturnStoryResumePoint
    {
        /// <summary>Nothing to continue: no verified M06 rescue plan or M07 extraction record.</summary>
        None = 0,
        /// <summary>
        /// The extraction is saved but the voyage home (M07 section 四) was
        /// never read to the closed roster. Saves from before the voyage
        /// existed land here once, even if they already reached M08 or later.
        /// </summary>
        ReturnVoyage = 1,
        /// <summary>The voyage home is recorded: open the post-M07 campaign entry.</summary>
        CampaignEntry = 2,
        /// <summary>
        /// The M06 rescue plan and M05 landing are verified and M07 extraction
        /// night has not yet committed (with no torn M07 or M08+ successor
        /// facts): pick up at M07 extraction night without rebuilding the camp.
        /// </summary>
        M07ExtractionNight = 3,
        /// <summary>
        /// The M05 landing and Seran letter choice are verified and the M06
        /// rescue plan has not yet started committing (with no torn M06/M07 or
        /// orphaned M08+ facts): pick up in the M06 mine camp.
        /// </summary>
        M06MineCamp = 4,
        /// <summary>
        /// The M05 landing is verified and Seran's letter choice has not yet
        /// committed (with readable M05 letter/visit facts and no M06/M07 or
        /// orphaned M08+ facts): pick up in the M05 Red Salt outer harbor.
        /// </summary>
        M05RedSaltHarbor = 5
    }

    /// <summary>
    /// Reads the saved Makinom facts and names the single place a returning
    /// player can continue from. Only reads; every write stays with the
    /// chapter that owns the fact (M07ExtractionNightSession for the voyage
    /// marker, the M08+ hosts for later chapters).
    /// </summary>
    public static class ReturnStoryResume
    {
        public static ReturnStoryResumePoint Evaluate()
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables == null
                ? ReturnStoryResumePoint.None
                : Evaluate(key => variables.GetInt(key));
        }

        public static ReturnStoryResumePoint Evaluate(Func<string, int> getInt)
        {
            if (getInt == null)
                return ReturnStoryResumePoint.None;

            if (M07ExtractionFacts.TryRead(getInt, out M07ExtractionRecord? m07) && m07.HasValue)
            {
                // An unknown marker, or Tao Ji at the rudder although the roll
                // call did not rescue her, is a torn save: nothing to continue.
                if (!M07ExtractionFacts.TryReadReturnVoyage(getInt, out M07ReturnVoyageOutcome voyage))
                    return ReturnStoryResumePoint.None;

                if (voyage == M07ReturnVoyageOutcome.NotPlayed)
                    return M07ExtractionNightSession.TryCreateReturnVoyageFromSavedFacts(getInt, out _)
                        ? ReturnStoryResumePoint.ReturnVoyage
                        : ReturnStoryResumePoint.None;

                // The recorded voyage proves a readable extraction; the campaign
                // entry itself routes to the next chapter or the story ledger.
                return ReturnStoryResumePoint.CampaignEntry;
            }

            // Leaving M07 before the dock roll call commits keeps the verified
            // M06 rescue plan and M05 landing intact. Refuse torn M07 fields or
            // orphaned M08+ successor keys so corrupted saves still fail closed.
            if (M07ExtractionFacts.HasAnyPersistedFacts(getInt) ||
                M07ExtractionFacts.HasOrphanedM08SuccessorFacts(getInt) ||
                !M05LandingFacts.TryRead(getInt, out M05LandingReport? landing) ||
                !landing.HasValue)
                return ReturnStoryResumePoint.None;

            if (M07ExtractionNightSession.TryCreateFromSavedFacts(getInt, out _))
                return ReturnStoryResumePoint.M07ExtractionNight;

            if (M06RescuePlanFacts.HasAnyPersistedFacts(getInt))
                return ReturnStoryResumePoint.None;

            if (!M05LettersFacts.TryRead(getInt, out M05LetterDecision? letters))
                return ReturnStoryResumePoint.None;

            if (letters.HasValue)
                return ReturnStoryResumePoint.M06MineCamp;

            return M05HarborVisitFacts.TryRead(getInt, out _)
                ? ReturnStoryResumePoint.M05RedSaltHarbor
                : ReturnStoryResumePoint.None;
        }
    }
}
