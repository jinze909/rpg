using System;

namespace Rpg.Runtime
{
    public enum M06ReunionStage
    {
        VesselBriefing = 0,
        PumpRoomWitnesses = 1,
        LetterHandoff = 2,
        OulinRetaliationTruth = 3,
        RescuePlanDecision = 4,
        Completed = 5,
        ShenResponse = 6
    }

    public enum M06ReunionGreeting
    {
        ComeToBringYouBack = 0,
        UglyWrenchNames = 1,
        DiscussWithdrawalOrChannel = 2
    }

    /// <summary>
    /// The player's response to Shen Li after learning about the two miners
    /// who died during Rus's retaliation. This is an interpersonal choice,
    /// not a score or a replacement for the later M07 Liang decision.
    /// </summary>
    public enum M06ShenResponse
    {
        AskAboutMiners = 1,
        HelpRepairValve = 2,
        LetHerSpeak = 3
    }

    /// <summary>
    /// Authoritative M06 ("她没有在原地等你") pump-room reunion and rescue-plan
    /// state machine. Grounds Shen Li's vessel/draft briefing in verified M04
    /// and M05 landing facts (N77), gates family-letter delivery strictly on an
    /// actually carried M05 packet (N76), and records the mutually exclusive
    /// rescue plan without inventing capacity or deliveries.
    /// </summary>
    public sealed class M06PumpRoomReunionSession
    {
        // Sessions opened from a verified landing are bound to that arrival,
        // not just its crew/berth numbers. Directly constructed preview
        // sessions retain the existing public constructor contract.
        private readonly int? openedArrivalSequence;
        private readonly Func<string, int> read;
        private readonly Action<string, int> write;
        private M06FamilyLetterDeliverySnapshot letterDelivery;
        public M04DepartureRecord Departure { get; }
        public M05LandingReport Landing { get; }
        public M05LetterDecision? LetterDecision { get; }
        public M06ReunionStage Stage { get; private set; }
        public M06ReunionGreeting? SelectedGreeting { get; private set; }
        public bool CanAskTonightFirstBatch => Landing.HasUsableLandingCapacity;
        public bool HasCarriedLetters => LetterDecision == M05LetterDecision.TakePacket;
        public int LettersCarriedCount => M05LettersFacts.LettersCarried(LetterDecision);
        public bool PumpRoomWitnessed { get; private set; }
        public bool LettersHandled => HasCarriedLetters &&
            letterDelivery.AllKnownRecipientsHandled;
        public bool PendingReturnLetterNoted => letterDelivery.HasPendingReturn;
        public int LettersHandledCount => letterDelivery.HandledCount;
        public M06FamilyLetterDeliverySnapshot LetterDelivery => letterDelivery;
        public bool IsLetterHandled(M06FamilyLetterRecipient recipient) =>
            letterDelivery.IsHandled(recipient);
        public bool RetaliationHistoryHeard { get; private set; }
        public M06RescuePlan? ConfirmedPlan { get; private set; }
        public M06ShenResponse? SelectedShenResponse { get; private set; }

        public M06PumpRoomReunionSession(
            M04DepartureRecord departure,
            M05LandingReport landing,
            M05LetterDecision? letterDecision)
            : this(departure, landing, letterDecision, null, null, null, default)
        {
        }

        private M06PumpRoomReunionSession(
            M04DepartureRecord departure,
            M05LandingReport landing,
            M05LetterDecision? letterDecision,
            int? arrivalSequence,
            Func<string, int> read,
            Action<string, int> write,
            M06FamilyLetterDeliverySnapshot letterDelivery)
        {
            if (landing.CrewArrived <= 0 || landing.CrewArrived > departure.AssignedCrew)
                throw new ArgumentOutOfRangeException(nameof(landing),
                    "M06 requires a verified M05 landing crew count within M04 departure crew.");
            if (landing.ReadyRescueBerths < 0 || landing.ReadyRescueBerths > departure.AvailableBerths)
                throw new ArgumentOutOfRangeException(nameof(landing),
                    "M06 ready berths cannot exceed M04 departure berths.");
            if (landing.ReadyRescueBerths > 0 && (!landing.TenderArrived || !landing.ReceiverMet))
                throw new ArgumentException(
                    "Usable rescue berths require both an arrived tender and a met receiver.",
                    nameof(landing));

            Departure = departure;
            Landing = landing;
            LetterDecision = letterDecision;
            openedArrivalSequence = arrivalSequence;
            this.read = read;
            this.write = write;
            this.letterDelivery = letterDelivery;
            Stage = M06ReunionStage.VesselBriefing;
        }

        public static bool TryCreateFromSavedFacts(
            Func<string, int> getInt,
            out M06PumpRoomReunionSession session)
        {
            return TryCreateFromSavedFacts(getInt, null, out session);
        }

        public static bool TryCreateFromSavedFacts(
            Func<string, int> getInt,
            Action<string, int> setInt,
            out M06PumpRoomReunionSession session)
        {
            session = null;
            if (!TryReadEntryFacts(getInt, out M04DepartureRecord? departure,
                out M05LandingReport? landing, out M05LetterDecision? letters,
                out M06FamilyLetterDeliverySnapshot letterDelivery))
                return false;

            session = new M06PumpRoomReunionSession(
                departure.Value, landing.Value, letters,
                getInt(M05LandingFacts.ArrivalSequenceKey),
                getInt, setInt, letterDelivery);
            return true;
        }

        internal static bool CanOpenFromSavedFacts(Func<string, int> getInt)
        {
            return TryReadEntryFacts(getInt, out _, out _, out _, out _);
        }

        private static bool TryReadEntryFacts(
            Func<string, int> getInt,
            out M04DepartureRecord? departure,
            out M05LandingReport? landing,
            out M05LetterDecision? letters,
            out M06FamilyLetterDeliverySnapshot letterDelivery)
        {
            departure = null;
            landing = null;
            letters = null;
            letterDelivery = default;
            if (getInt == null || M06RescuePlanFacts.HasOrphanedDownstreamFacts(getInt))
                return false;
            if (!M04DepartureFacts.TryRead(getInt, out departure) ||
                !departure.HasValue ||
                !M05LandingFacts.TryRead(getInt, out landing) ||
                !landing.HasValue)
                return false;

            // A missing Seran answer is playable, but a malformed nonzero
            // answer is not a refusal. Do not silently skip the carried letters.
            if (!M05LettersFacts.TryRead(getInt, out letters) ||
                (!letters.HasValue && getInt(M05LettersFacts.DecisionKey) != 0))
                return false;

            return M06FamilyLetterDeliveryFacts.TryRead(getInt, out letterDelivery);
        }

        public string FormatVesselBriefing(bool zh)
        {
            string routeDraft = FormatRouteDraft(Departure.Route, zh);
            if (!Landing.HasUsableLandingCapacity)
            {
                return zh
                    ? $"你把船一样一样报给她：{routeDraft}船员到了 {Landing.CrewArrived} 人。领航船到了，可用的接应舱位还没落实。"
                    : $"You give her the boats one by one: {routeDraft} {Landing.CrewArrived} crew made it. The lead boat is in, but no pickup berths are secured yet.";
            }

            return zh
                ? $"你把船和舱位一样一样报给她：{routeDraft}船员到了 {Landing.CrewArrived} 人，接驳艇和接应都会合了，核过的空舱 {Landing.ReadyRescueBerths} 个。"
                : $"You give her the boats and berths one by one: {routeDraft} {Landing.CrewArrived} crew made it; the tender and the receiver have met, and {Landing.ReadyRescueBerths} berths are checked and empty.";
        }

        public string FormatWithdrawalOrChannelChoice(bool zh)
        {
            if (CanAskTonightFirstBatch)
            {
                return zh
                    ? "船在外港，舱位也核过。今晚能不能先送一批？"
                    : "Berths are checked. Can a first group go tonight?";
            }

            return zh
                ? "领航船到了。接人还缺一截，我们先把能走的水道核一下。"
                : "Pickup's still short. Let's check which channels are passable first.";
        }

        public void AnswerVesselBriefing(M06ReunionGreeting greeting)
        {
            EnsureStage(M06ReunionStage.VesselBriefing);
            if (!Enum.IsDefined(typeof(M06ReunionGreeting), greeting))
                throw new ArgumentOutOfRangeException(nameof(greeting));

            SelectedGreeting = greeting;
            Stage = M06ReunionStage.PumpRoomWitnesses;
        }

        public void WitnessPumpRoomAndInspection()
        {
            EnsureStage(M06ReunionStage.PumpRoomWitnesses);
            PumpRoomWitnessed = true;
            // Validation N76: skip letter handoff completely if M05 did not carry the packet.
            Stage = HasCarriedLetters && !LettersHandled
                ? M06ReunionStage.LetterHandoff
                : M06ReunionStage.OulinRetaliationTruth;
        }

        public bool TryDeliverCarriedLetter(M06FamilyLetterRecipient recipient)
        {
            EnsureStage(M06ReunionStage.LetterHandoff);
            if (!HasCarriedLetters || read == null || write == null ||
                !HasSameSavedArrival(read) ||
                !M06FamilyLetterDeliveryFacts.TryRecord(recipient, read, write) ||
                !M06FamilyLetterDeliveryFacts.TryRead(
                    read, out M06FamilyLetterDeliverySnapshot saved))
                return false;

            letterDelivery = saved;
            return true;
        }

        public bool ContinueAfterLetterHandoff()
        {
            EnsureStage(M06ReunionStage.LetterHandoff);
            if (!LettersHandled || !PendingReturnLetterNoted)
                return false;
            Stage = M06ReunionStage.OulinRetaliationTruth;
            return true;
        }

        public void HearOulinRetaliationTruth()
        {
            EnsureStage(M06ReunionStage.OulinRetaliationTruth);
            RetaliationHistoryHeard = true;
            Stage = M06ReunionStage.ShenResponse;
        }

        public void RespondToShen(M06ShenResponse response)
        {
            EnsureStage(M06ReunionStage.ShenResponse);
            if (!Enum.IsDefined(typeof(M06ShenResponse), response))
                throw new ArgumentOutOfRangeException(nameof(response));

            SelectedShenResponse = response;
            Stage = M06ReunionStage.RescuePlanDecision;
        }

        public bool TryConfirmRescuePlan(
            M06RescuePlan plan,
            Func<string, int> getInt,
            Action<string, int> setInt)
        {
            EnsureStage(M06ReunionStage.RescuePlanDecision);
            if (!Enum.IsDefined(typeof(M06RescuePlan), plan))
                throw new ArgumentOutOfRangeException(nameof(plan));

            var outcome = LettersHandled
                ? M06LetterDeliveryOutcome.DeliveredWithPending
                : M06LetterDeliveryOutcome.NotCarried;
            var record = new M06ReunionRecord(
                plan,
                Landing.HasUsableLandingCapacity,
                outcome,
                RetaliationHistoryHeard,
                SelectedShenResponse);

            if (getInt == null || setInt == null ||
                !HasSameSavedArrival(getInt) ||
                !M06RescuePlanFacts.TryRead(getInt, out M06ReunionRecord? existing))
                return false;

            // The Makinom confirmation marker may have been written before
            // its acknowledgement was lost. Only the exact choice, evidence
            // and Shen response may be acknowledged; never rewrite it.
            if (existing.HasValue)
            {
                if (!Matches(record, existing.Value))
                    return false;
            }
            else if (getInt(M06RescuePlanFacts.ConfirmedKey) != 0 ||
                     !M06RescuePlanFacts.TryRecord(record, getInt, setInt))
            {
                return false;
            }

            if (!M06RescuePlanFacts.TryRead(getInt, out M06ReunionRecord? saved) ||
                !saved.HasValue || !Matches(record, saved.Value))
                return false;

            ConfirmedPlan = plan;
            Stage = M06ReunionStage.Completed;
            return true;
        }

        private bool HasSameSavedArrival(Func<string, int> getInt)
        {
            if (!openedArrivalSequence.HasValue)
                return true;

            if (getInt(M05LandingFacts.ArrivalSequenceKey) != openedArrivalSequence.Value ||
                !M05LandingFacts.TryRead(getInt, out M05LandingReport? liveLanding) ||
                !liveLanding.HasValue ||
                liveLanding.Value.CrewArrived != Landing.CrewArrived ||
                liveLanding.Value.ReadyRescueBerths != Landing.ReadyRescueBerths ||
                liveLanding.Value.TenderArrived != Landing.TenderArrived ||
                liveLanding.Value.ReceiverMet != Landing.ReceiverMet ||
                !M05LettersFacts.TryRead(getInt, out M05LetterDecision? liveLetters) ||
                liveLetters != LetterDecision ||
                (!liveLetters.HasValue && getInt(M05LettersFacts.DecisionKey) != 0))
                return false;

            return true;
        }

        private static bool Matches(M06ReunionRecord expected, M06ReunionRecord saved)
        {
            return expected.Plan == saved.Plan &&
                expected.ReportedUsableCapacity == saved.ReportedUsableCapacity &&
                expected.LetterDelivery == saved.LetterDelivery &&
                expected.RetaliationHistoryHeard == saved.RetaliationHistoryHeard &&
                expected.ShenResponse == saved.ShenResponse;
        }

        public static string FormatPlanLabel(M06RescuePlan plan, bool zh)
        {
            switch (plan)
            {
                case M06RescuePlan.OfficialHandover:
                    return RpgChoiceConsequences.Label(
                        zh ? "凭伊蕾的副本走移交" : "Legal release via Yi Lei",
                        zh ? "慢，补给账涨" : "slow, costly", zh);
                case M06RescuePlan.CargoCover:
                    return RpgChoiceConsequences.Label(
                        zh ? "人藏盐箱走货船" : "Hide them in salt crates",
                        zh ? "让出运费" : "freight lost", zh);
                case M06RescuePlan.MinerShutdown:
                    return RpgChoiceConsequences.Label(
                        zh ? "先撤五百人，停泵三小时" : "Move 500 up; stop pump 3h",
                        zh ? "检修费" : "repair costs", zh);
                case M06RescuePlan.ForceBreakout:
                    return RpgChoiceConsequences.Label(
                        zh ? "武装夺栈桥" : "Seize the pier",
                        zh ? "码头毁，有人伤" : "wreckage, wounded", zh);
                default:
                    throw new ArgumentOutOfRangeException(nameof(plan));
            }
        }

        // What you tell Shen Li about the hull that came for her.
        private static string FormatRouteDraft(M03VoyageChoice route, bool zh)
        {
            switch (route)
            {
                case M03VoyageChoice.HanQiaoOfficial:
                    return zh ? "韩峤的官船停在外港，吃水六尺；" : "Han Qiao's official ship is in the outer harbor, six-chi draft;";
                case M03VoyageChoice.LuJunEscort:
                    return zh ? "两条护航船在礁外，浅水艇进港，吃水四尺半；" : "two escort ships wait off the reef, and a shallow tender came in at four and a half chi;";
                case M03VoyageChoice.QiQueMerchant:
                    return zh ? "祁雀的民船在礁外，吃水是祁雀出港前亲手量的那个数；" : "Qi Que's merchant boat is off the reef, drawing exactly what Qi Que measured herself before sailing;";
                case M03VoyageChoice.MixedWithOfficial:
                    return zh ? "官船打底，配了接驳艇；" : "an official hull with a tender alongside;";
                case M03VoyageChoice.MixedWithCivilian:
                    return zh ? "民船打底，护卫和接驳艇跟着；" : "a civilian hull with an escort and a tender;";
                default:
                    return zh ? "船已经进港；" : "the ship is in;";
            }
        }

        private void EnsureStage(M06ReunionStage expected)
        {
            if (Stage != expected)
                throw new InvalidOperationException(
                    $"M06 reunion expected stage {expected}, but is currently in {Stage}.");
        }
    }
}
