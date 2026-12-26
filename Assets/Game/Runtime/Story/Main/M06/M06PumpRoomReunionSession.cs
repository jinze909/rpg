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

        /// <summary>
        /// The camp leads looked at before the pump room. Defaults to all
        /// four, so a session built without saved recon charges nothing.
        /// </summary>
        public int ReconMask { get; set; } = M06MineCampReconFacts.AllLeadsMask;

        public bool IsPlanScouted(M06RescuePlan plan) =>
            M06MineCampReconFacts.IsScoutedFor(ReconMask, plan);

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
            if (M06MineCampReconFacts.TryRead(getInt, out int reconMask))
                session.ReconMask = reconMask;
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

        // M9: copy lives in tools/localization/strings/m06_pump_reunion.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        /// <summary>
        /// Provisional (2026-12-26, 暂定，待 John 确认): Shen Li names the
        /// leads nobody looked at, without numbers, before the plan choice.
        /// Empty when every lead was looked at.
        /// </summary>
        public string FormatUnscoutedWarning(bool zh)
        {
            var clauses = new System.Collections.Generic.List<string>();
            for (int i = 1; i <= 4; i++)
            {
                var plan = (M06RescuePlan)i;
                if (!IsPlanScouted(plan))
                    clauses.Add(Copy(UnscoutedClauseKey(plan), zh));
            }
            if (clauses.Count == 0)
                return string.Empty;
            string joined = string.Join(Copy("m06.pump_reunion.unscouted.separator", zh), clauses);
            if (!zh)
                joined = char.ToUpperInvariant(joined[0]) + joined.Substring(1);
            return string.Format(Copy("m06.pump_reunion.unscouted.line", zh), joined);
        }

        private static string UnscoutedClauseKey(M06RescuePlan plan)
        {
            switch (plan)
            {
                case M06RescuePlan.OfficialHandover: return "m06.pump_reunion.unscouted.escort";
                case M06RescuePlan.CargoCover: return "m06.pump_reunion.unscouted.ledger";
                case M06RescuePlan.MinerShutdown: return "m06.pump_reunion.unscouted.pump";
                default: return "m06.pump_reunion.unscouted.guard";
            }
        }

        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        public string FormatVesselBriefing(bool zh)
        {
            string routeDraft = FormatRouteDraft(Departure.Route, zh);
            if (!Landing.HasUsableLandingCapacity)
            {
                return string.Format(Copy("m06.pump_reunion.briefing.no_capacity", zh),
                    routeDraft, Landing.CrewArrived);
            }

            return string.Format(Copy("m06.pump_reunion.briefing.capacity", zh),
                routeDraft, Landing.CrewArrived, Landing.ReadyRescueBerths);
        }

        public string FormatWithdrawalOrChannelChoice(bool zh)
        {
            if (CanAskTonightFirstBatch)
            {
                return Copy("m06.pump_reunion.withdrawal.first_batch", zh);
            }

            return Copy("m06.pump_reunion.withdrawal.check_channels", zh);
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

            setInt(M06MineCampReconFacts.PlanScoutingKey, IsPlanScouted(plan)
                ? M06MineCampReconFacts.PlanScouted
                : M06MineCampReconFacts.PlanUnscouted);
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
                        Copy("m06.pump_reunion.plan.official_handover", zh),
                        Copy("m06.pump_reunion.plan.official_handover_cost", zh), zh);
                case M06RescuePlan.CargoCover:
                    return RpgChoiceConsequences.Label(
                        Copy("m06.pump_reunion.plan.cargo_cover", zh),
                        Copy("m06.pump_reunion.plan.cargo_cover_cost", zh), zh);
                case M06RescuePlan.MinerShutdown:
                    return RpgChoiceConsequences.Label(
                        Copy("m06.pump_reunion.plan.miner_shutdown", zh),
                        Copy("m06.pump_reunion.plan.miner_shutdown_cost", zh), zh);
                case M06RescuePlan.ForceBreakout:
                    return RpgChoiceConsequences.Label(
                        Copy("m06.pump_reunion.plan.force_breakout", zh),
                        Copy("m06.pump_reunion.plan.force_breakout_cost", zh), zh);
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
                    return Copy("m06.pump_reunion.route.han_qiao", zh);
                case M03VoyageChoice.LuJunEscort:
                    return Copy("m06.pump_reunion.route.lu_jun", zh);
                case M03VoyageChoice.QiQueMerchant:
                    return Copy("m06.pump_reunion.route.qi_que", zh);
                case M03VoyageChoice.MixedWithOfficial:
                    return Copy("m06.pump_reunion.route.mixed_official", zh);
                case M03VoyageChoice.MixedWithCivilian:
                    return Copy("m06.pump_reunion.route.mixed_civilian", zh);
                default:
                    return Copy("m06.pump_reunion.route.default", zh);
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
