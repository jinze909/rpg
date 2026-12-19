using System;

namespace Rpg.Runtime
{
    // Who sits down at the M15 banquet besides your own crew. Only ST-05's
    // couple is wired so far: once their story in the Jingwan courtyard is
    // done (Cheng Wu made his own call on the survey), Yu He comes to the
    // anniversary with a basket of bread. Cheng Wu comes with her when he
    // stayed local; when he took the survey he is still away a year on, and
    // the map he posted has arrived instead (SCENE_SCRIPT_ST05 section four,
    // M15 section six). ST05TwoDoorsFacts keeps the arrivals and refuses
    // them once any M15 fact is saved, so they are recorded when the fleet
    // comes ashore for the anniversary, before the roll call; the banquet
    // only shows them.
    public static class M15BanquetGuests
    {
        public const string TogetherBodyKey = "m15.banquet.guests.st05_together";
        public const string AwayBodyKey = "m15.banquet.guests.st05_away";
        public const string SeatLabelKey = "m15.banquet.guests.sit";
        /// <summary>Shen Li's question once the guests have set the scene.</summary>
        public const string SeatedShenBodyKey = "m15.banquet.body_seated";

        /// <summary>
        /// Records the guests' arrival for the anniversary. Away: Cheng Wu's
        /// survey started, his letter and map were sent and delivered, then
        /// Yu He arrives with bread. Local: both arrive, he with the map and
        /// she with bread. False (and nothing written) when ST-05 is not done
        /// through Cheng Wu's decision, they already came, or M15 has begun.
        /// </summary>
        public static bool TryArrive(Func<string, int> read, Action<string, int> write)
        {
            if (read == null || write == null ||
                ST05TwoDoorsFacts.HasOrphanedDownstreamFacts(read) ||
                !ST05TwoDoorsFacts.TryRead(read, out ST05TwoDoorsOutcome? st05) ||
                !st05.HasValue || !st05.Value.Assignment.HasValue || st05.Value.YuheArrived)
                return false;
            if (st05.Value.Assignment == ST05ChengAssignment.AcceptOutsideSurvey)
                return ST05TwoDoorsFacts.TryStartOutsideWork(read, write) &&
                    ST05TwoDoorsFacts.TryMarkLetterSent(read, write) &&
                    ST05TwoDoorsFacts.TryMarkLetterDelivered(read, write) &&
                    ST05TwoDoorsFacts.TryMarkYuheM15Arrival(true, read, write);
            return ST05TwoDoorsFacts.TryMarkChengM15Arrival(true, read, write) &&
                ST05TwoDoorsFacts.TryMarkYuheM15Arrival(true, read, write);
        }

        /// <summary>True once ST-05's couple came for the anniversary.</summary>
        public static bool Seated(Func<string, int> read) =>
            read != null &&
            ST05TwoDoorsFacts.TryRead(read, out ST05TwoDoorsOutcome? st05) &&
            st05.HasValue && st05.Value.ShowM15Bread;

        /// <summary>
        /// The guests' card is due: a saved roll call, no epilogue yet, and
        /// guests who came.
        /// </summary>
        public static bool Due(Func<string, int> read) =>
            read != null &&
            M15FinalRollCallFacts.TryRead(read, out M15FinalRollCallRecord? rollCall) &&
            rollCall.HasValue &&
            !M16EpilogueFacts.HasAnyPersistedFacts(read) &&
            Seated(read);

        public static string BodyKey(Func<string, int> read) =>
            ST05TwoDoorsFacts.TryRead(read, out ST05TwoDoorsOutcome? st05) &&
            st05.HasValue && st05.Value.ShowM15LetterInsteadOfCheng
                ? AwayBodyKey : TogetherBodyKey;
    }
}
