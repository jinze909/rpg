using System;

namespace Rpg.Runtime
{
    // Who sits down at the M15 banquet besides your own crew. ST-01: Liu
    // Ling's ticket arrives by post when you are still in touch. ST-06's Tao Ji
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
        /// <summary>ST-01: Liu Ling's ticket, signed with her stage name.</summary>
        public const string TicketKeyGeneral = "m15.banquet.guests.st01_ticket";
        /// <summary>…and "欢迎来看" when you talked it through with her at White Reed.</summary>
        public const string TicketKeyWelcome = "m15.banquet.guests.st01_ticket_welcome";
        /// <summary>…and "我欠你一句谢谢" when you helped stage the abduction.</summary>
        public const string TicketKeyThanks = "m15.banquet.guests.st01_ticket_thanks";
        /// <summary>
        /// ST-01 broken off by the public boycott: no ticket and no
        /// reconciliation, only a public playbill showing she still performs
        /// (SCENE_SCRIPT_ST01 三·M15).
        /// </summary>
        public const string PlaybillKey = "m15.banquet.guests.st01_playbill";
        /// <summary>ST-02 joint contract: one lantern boat, "谢枝·闻笙 合制".</summary>
        public const string LampsJointKey = "m15.banquet.guests.st02_joint";
        /// <summary>ST-02 independent bids: two lamps, one name each, side by side.</summary>
        public const string LampsTwoKey = "m15.banquet.guests.st02_two";
        /// <summary>ST-03: the old bathhouse reopened under a freshly painted sign.</summary>
        public const string BathhouseSignKey = "m15.banquet.guests.st03_sign";
        /// <summary>ST-03: the new sign hangs over the laundry's back-room bath.</summary>
        public const string BathhouseBackroomKey = "m15.banquet.guests.st03_backroom";
        /// <summary>
        /// ST-03 sold: no new sign at the old site; Wu Su grumbles at the care
        /// home that the new tubs are too shallow (SCENE_SCRIPT_ST03 分岔·卖掉浴堂).
        /// </summary>
        public const string BathhouseCareHomeKey = "m15.banquet.guests.st03_care_home";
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
            // Liu Ling's ticket comes by post for the anniversary, whether or
            // not ST-05's couple come; both are saved before the roll call.
            bool ticket = TrySendLiuLingTicket(read, write);
            return TryArriveST05(read, write) || ticket;
        }

        /// <summary>
        /// SCENE_SCRIPT_ST01 三·M15: while you are still in touch after the
        /// second meeting (any theater choice but the public boycott), Liu
        /// Ling posts a ticket signed with her stage name, and it arrives
        /// for the anniversary. False (and nothing written) without that
        /// meeting, after the boycott, once it has arrived, or once M15 began.
        /// </summary>
        public static bool TrySendLiuLingTicket(Func<string, int> read, Action<string, int> write)
        {
            if (read == null || write == null ||
                ST01RegionalStoryFacts.HasOrphanedDownstreamFacts(read) ||
                !ST01RegionalStoryFacts.TryRead(read, out ST01RegionalOutcome st01) ||
                !st01.Theater.HasValue || st01.Theater.Value == ST01TheaterChoice.PublicBoycott ||
                st01.Ticket == ST01TicketStatus.Delivered)
                return false;
            return ST01RegionalStoryFacts.TryMarkTicketSent(read, write) &&
                ST01RegionalStoryFacts.TryMarkTicketDelivered(read, write);
        }

        private static bool TryArriveST05(Func<string, int> read, Action<string, int> write)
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
            ST05CoupleSeated(read) || TaoJiSeated(read) || LiuLingTicketArrived(read) ||
            LiuLingOnlyOnThePlaybill(read) ||
            LampsKey(read) != null || BathhouseKey(read) != null;

        /// <summary>
        /// SCENE_SCRIPT_M15 六·ST-02: the river lanterns once ST-02 is settled.
        /// Whether the anniversary falls on the next festival is not saved,
        /// so it is taken to (provisional). Null without ST-02.
        /// </summary>
        public static string LampsKey(Func<string, int> read)
        {
            if (read == null || !ST02RiverLanternsFacts.TryRead(read, out ST02RiverLanternsRecord? st02) ||
                !st02.HasValue)
                return null;
            return st02.Value.BidMode == ST02BidMode.JointBidWithWrittenTerms ? LampsJointKey : LampsTwoKey;
        }

        /// <summary>
        /// SCENE_SCRIPT_M15 六·ST-03: word from Zhongling once ST-03 is settled.
        /// The new sign at the old bathhouse or over the laundry's back room;
        /// when the old bathhouse was sold, no new sign goes up and the word is
        /// about the care home and Wu Su instead. Null without ST-03.
        /// </summary>
        public static string BathhouseKey(Func<string, int> read)
        {
            if (read == null || !ST03BathhouseFacts.TryRead(read, out ST03BathhouseRecord? st03) ||
                !st03.HasValue)
                return null;
            switch (st03.Value.M15Sign)
            {
                case ST03M15BathhouseSign.OriginalBathhouse:
                    return BathhouseSignKey;
                case ST03M15BathhouseSign.LaundryBackroom:
                    return BathhouseBackroomKey;
                case ST03M15BathhouseSign.NoNewSignAtOldSite:
                    return st03.Value.Choice == ST03BathhouseChoice.SellAndRelocateToCareHome
                        ? BathhouseCareHomeKey
                        : null;
                default:
                    return null;
            }
        }

        /// <summary>Liu Ling's ticket reached you for the anniversary.</summary>
        public static bool LiuLingTicketArrived(Func<string, int> read) =>
            read != null &&
            ST01RegionalStoryFacts.TryRead(read, out ST01RegionalOutcome st01) &&
            st01.ShowM15Ticket;

        /// <summary>
        /// The public boycott broke things off: she sends no ticket, but the
        /// banquet can still see from a public playbill that she performs.
        /// </summary>
        public static bool LiuLingOnlyOnThePlaybill(Func<string, int> read) =>
            read != null &&
            ST01RegionalStoryFacts.TryRead(read, out ST01RegionalOutcome st01) &&
            st01.Theater == ST01TheaterChoice.PublicBoycott;

        /// <summary>The ticket's line, worded by what Liu Ling wrote on it.</summary>
        public static string TicketKey(Func<string, int> read)
        {
            if (!ST01RegionalStoryFacts.TryRead(read, out ST01RegionalOutcome st01))
                return TicketKeyGeneral;
            switch (st01.M15TicketInscription)
            {
                case ST01TicketInscription.WelcomeToWatch:
                    return TicketKeyWelcome;
                case ST01TicketInscription.ThanksForHelping:
                    return TicketKeyThanks;
                default:
                    return TicketKeyGeneral;
            }
        }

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
            var keys = new System.Collections.Generic.List<string> { first };
            if (LiuLingTicketArrived(read))
                keys.Add(TicketKey(read));
            else if (LiuLingOnlyOnThePlaybill(read))
                keys.Add(PlaybillKey);
            string lamps = LampsKey(read);
            if (lamps != null)
                keys.Add(lamps);
            string bathhouse = BathhouseKey(read);
            if (bathhouse != null)
                keys.Add(bathhouse);
            if (TaoJiSeated(read))
            {
                bool coverUp = ST06TaoJiHomecomingFacts.TryRead(read, out ST06HomecomingRecord? st06) &&
                    st06.HasValue && st06.Value.HasUnremediatedCoverUpTrustLoss;
                keys.Add(coverUp ? TaoJiCoverUpKey : TaoJiKey);
            }
            return keys.Count == 1 ? first : RpgStoryChoiceCardView.JoinBodyKeys(keys.ToArray());
        }
    }
}
