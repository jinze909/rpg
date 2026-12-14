using System;
using GamingIsLove.Makinom;

namespace Rpg.Runtime
{
    /// <summary>Where the title's Continue picks the story up again.</summary>
    public enum ReturnStoryResumePoint
    {
        /// <summary>Nothing to continue: no chosen M03 route or later verified resume point.</summary>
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
        M05RedSaltHarbor = 5,
        /// <summary>
        /// The M03 voyage route is chosen and the M05 landing has not yet
        /// committed (with readable M04 farewell, cup, departure and roster
        /// facts and no M05 letter/visit/position, M06/M07 or orphaned M08+
        /// facts): pick up at Xiaodou's dockside farewell with the route kept,
        /// without replaying the bridge battle or Lu Jun's camp.
        /// </summary>
        M04XiaodouFarewell = 6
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
                !M05LandingFacts.TryRead(getInt, out M05LandingReport? landing))
                return ReturnStoryResumePoint.None;

            // Before the landing commits, the only resume point is M04: the
            // M03 route is chosen and Xiaodou's farewell opens with it kept.
            if (!landing.HasValue)
                return CanResumeAtM04(getInt)
                    ? ReturnStoryResumePoint.M04XiaodouFarewell
                    : ReturnStoryResumePoint.None;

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

        /// <summary>
        /// True when saved facts can replay M04 from Xiaodou's farewell to the
        /// crossing without a step waiting on an unreadable fact: a readable
        /// M03 route, a canonical M00 prompt, readable farewell/cup/roster
        /// values, a departure (if any) for that same route, a sailed leg only
        /// with its confirmed departure and a readable, unfailed fog outcome,
        /// and nothing from M05 onward while the landing is uncommitted.
        /// </summary>
        private static bool CanResumeAtM04(Func<string, int> getInt)
        {
            // Mid-M03 (no route yet) or a torn confession/secrecy pair.
            if (!M03LuJunFacts.TryRead(getInt, out _, out _, out M03VoyageChoice? route) ||
                !route.HasValue)
                return false;
            if (!ReturnOpeningContinuation.TryReadXiaodouPrompted(getInt, out _))
                return false;

            // Any M05 or later fact while the landing is uncommitted belongs
            // to a torn save (or an interrupted reset of an older voyage).
            if (HasM05OrLaterFacts(getInt))
                return false;

            int realLine = getInt(M04XiaodouFarewellFacts.RealLineKey);
            int cup = getInt(M04QiQueCupFacts.CupCarriedKey);
            if (realLine < 0 || realLine > 2 || cup < 0 || cup > 3)
                return false;

            int reconciled = getInt(M04RosterFacts.ReconciledKey);
            if (reconciled != 0 && reconciled != 1)
                return false;
            if (reconciled == 1 &&
                (!M04RosterFacts.TryRead(getInt, out M04RosterSummaryRecord? roster) || !roster.HasValue))
                return false;

            int confirmed = getInt(M04DepartureFacts.ConfirmedKey);
            int sailed = getInt(M04DepartureFacts.SailedKey);
            int sequence = getInt(M04DepartureFacts.SailingSequenceKey);
            if ((confirmed != 0 && confirmed != 1) || (sailed != 0 && sailed != 1) ||
                sequence < 0 || sequence == int.MaxValue)
                return false;

            if (confirmed == 0)
                // Not confirmed yet: the wharf verifies a fresh departure.
                return sailed == 0 && M04DepartureFacts.CanBeginFreshFogLeg(getInt);

            if (!M04DepartureFacts.TryRead(getInt, out M04DepartureRecord? departure) ||
                !departure.HasValue || departure.Value.Route != route.Value)
                return false;

            if (sailed == 0)
                // Confirmed but unsailed: the preflight offers the cast-off.
                return M04DepartureFacts.CanBeginFreshFogLeg(getInt);

            // Sailed with the landing pending: the fog leg is either unplayed
            // (and clean) or a readable success awaiting the landing.
            if (!FogListeningFacts.TryRead(getInt, out FogListeningRecord? fog))
                return false;
            if (fog.HasValue)
                return fog.Value.Succeeded;
            return getInt(FogListeningFacts.CompletedKey) == 0 &&
                !FogListeningFacts.HasUnconfirmedPayload(getInt);
        }

        // M05 landing payload, letters, visits, position and ferry, and the
        // M06 recon, letters and rescue plan (M07/M08+ are checked earlier).
        private static bool HasM05OrLaterFacts(Func<string, int> getInt)
        {
            return getInt(M05LandingFacts.ConfirmedKey) != 0 ||
                getInt(M05LandingFacts.PendingSignatureKey) != 0 ||
                getInt(M05LandingFacts.PendingArrivalSequenceKey) != 0 ||
                getInt(M05LandingFacts.CrewArrivedKey) != 0 ||
                getInt(M05LandingFacts.ReadyBerthsKey) != 0 ||
                getInt(M05LandingFacts.ReceiverVesselReadyBerthsKey) != 0 ||
                getInt(M05LandingFacts.TenderArrivedKey) != 0 ||
                getInt(M05LandingFacts.ReceiverMetKey) != 0 ||
                getInt(M05LastFerry.PassengerKey) != 0 ||
                getInt(M05LettersFacts.DecisionKey) != 0 ||
                getInt(M05HarborVisitFacts.VisitedMaskKey) != 0 ||
                getInt(M05HarborPositionFacts.PositionKey) != 0 ||
                getInt(M06MineCampReconFacts.ObservedMaskKey) != 0 ||
                getInt(M06FamilyLetterDeliveryFacts.StatusMaskKey) != 0 ||
                M06RescuePlanFacts.HasAnyPersistedFacts(getInt);
        }
    }
}
