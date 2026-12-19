using System;

namespace Rpg.Runtime
{
    // Who sits down at the M15 banquet besides your own crew. ST-06's Tao Ji
    // and Xiaoman sit together once ST-06 is saved and she stayed home
    // (with Xiaoman's word on the customers if the chair cover-up was never
    // made right). ST-05's couple: once their story in the Jingwan courtyard is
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
        /// <summary>The banquet's opening line when ST-05's couple did not come.</summary>
        public const string OpeningKey = "m15.banquet.guests.opening";
        /// <summary>ST-06: Tao Ji and Xiaoman at one table, Xiaoman's pastries.</summary>
        public const string TaoJiKey = "m15.banquet.guests.st06";
        /// <summary>
        /// ST-06 with the chair cover-up never made right: Xiaoman comes but
        /// says the two customers are still owed an explanation and a refund.
        /// </summary>
        public const string TaoJiCoverUpKey = "m15.banquet.guests.st06_cover_up";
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

        /// <summary>
        /// True once any regional guests are at the banquet: ST-05's couple
        /// who came for the anniversary, or Tao Ji and Xiaoman.
        /// </summary>
        public static bool Seated(Func<string, int> read) =>
            ST05CoupleSeated(read) || TaoJiSeated(read);

        /// <summary>True once ST-05's couple came for the anniversary.</summary>
        public static bool ST05CoupleSeated(Func<string, int> read) =>
            read != null &&
            ST05TwoDoorsFacts.TryRead(read, out ST05TwoDoorsOutcome? st05) &&
            st05.HasValue && st05.Value.ShowM15Bread;

        /// <summary>
        /// SCENE_SCRIPT_M15 六·ST-06: Tao Ji sits with Xiaoman when ST-06 was
        /// saved and she stayed home (the same rule that has her answer the
        /// roll call); she is not invented when she went travelling far.
        /// </summary>
        public static bool TaoJiSeated(Func<string, int> read) =>
            read != null &&
            ST06TaoJiHomecomingFacts.TryRead(read, out ST06HomecomingRecord? st06) &&
            st06.HasValue && !st06.Value.TaoJiTraveledFar;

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

        /// <summary>
        /// The guests' card body: ST-05's couple (with the banquet's opening)
        /// or the opening alone, then Tao Ji and Xiaoman when they came.
        /// </summary>
        public static string BodyKey(Func<string, int> read)
        {
            string first = !ST05CoupleSeated(read) ? OpeningKey
                : ST05TwoDoorsFacts.TryRead(read, out ST05TwoDoorsOutcome? st05) &&
                    st05.HasValue && st05.Value.ShowM15LetterInsteadOfCheng
                    ? AwayBodyKey : TogetherBodyKey;
            if (!TaoJiSeated(read))
                return first;
            bool coverUp = ST06TaoJiHomecomingFacts.TryRead(read, out ST06HomecomingRecord? st06) &&
                st06.HasValue && st06.Value.HasUnremediatedCoverUpTrustLoss;
            return RpgStoryChoiceCardView.JoinBodyKeys(first, coverUp ? TaoJiCoverUpKey : TaoJiKey);
        }
    }
}
