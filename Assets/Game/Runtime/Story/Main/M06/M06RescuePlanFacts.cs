using System;
using GamingIsLove.Makinom;

namespace Rpg.Runtime
{
    /// <summary>
    /// Mutually exclusive rescue plan decided with Shen Li in M06 ("她没有在原地等你").
    /// M07 executes only the chosen plan's actions and records its actual cost.
    /// </summary>
    public enum M06RescuePlan
    {
        OfficialHandover = 1,
        CargoCover = 2,
        MinerShutdown = 3,
        ForceBreakout = 4
    }

    /// <summary>
    /// Actual family-letter handoff outcome during M06. Never marks letters
    /// delivered if M05 refused or never opened Seran's eight-letter packet.
    /// </summary>
    public enum M06LetterDeliveryOutcome
    {
        NotCarried = 0,
        DeliveredWithPending = 1
    }

    /// <summary>
    /// Verified snapshot of M06 pump-room reunion facts persisted in Makinom.
    /// </summary>
    public readonly struct M06ReunionRecord
    {
        public M06ReunionRecord(
            M06RescuePlan plan,
            bool reportedUsableCapacity,
            M06LetterDeliveryOutcome letterDelivery,
            bool retaliationHistoryHeard,
            M06ShenResponse? shenResponse = null)
        {
            Plan = plan;
            ReportedUsableCapacity = reportedUsableCapacity;
            LetterDelivery = letterDelivery;
            RetaliationHistoryHeard = retaliationHistoryHeard;
            ShenResponse = shenResponse;
        }

        public M06RescuePlan Plan { get; }
        public bool ReportedUsableCapacity { get; }
        public M06LetterDeliveryOutcome LetterDelivery { get; }
        public bool RetaliationHistoryHeard { get; }
        public M06ShenResponse? ShenResponse { get; }
    }

    /// <summary>
    /// Persists and reads back M06 rescue plan and reunion facts through the
    /// single existing Makinom global variable store. Strictly gated on a
    /// verified M05 landing and consistent with actual M05 landing capacity
    /// (N77) and M05 family-letter carry status (N76).
    /// </summary>
    public static class M06RescuePlanFacts
    {
        public const string ConfirmedKey = "rpg.story.m06.reunion-confirmed";
        public const string PendingSignatureKey = "rpg.story.m06.reunion-pending-signature";
        public const string PlanKey = "rpg.story.m06.rescue-plan";
        public const string UsableCapacityKey = "rpg.story.m06.reported-usable-capacity";
        public const string LetterDeliveryKey = "rpg.story.m06.letter-delivery";
        public const string RetaliationHeardKey = "rpg.story.m06.retaliation-history-heard";
        public const string ShenResponseKey = "rpg.story.m06.shen-response";

        // Lock the first attempted rescue plan before writing any partial
        // payload. The M05 arrival identity prevents identical new voyages
        // from resurrecting an older interrupted or confirmed decision.
        private static uint MixSignature(uint hash, int value)
        {
            unchecked
            {
                for (int shift = 0; shift < 32; shift += 8)
                {
                    hash ^= (byte)(value >> shift);
                    hash *= 16777619u;
                }
                return hash;
            }
        }

        private static int Signature(M06ReunionRecord record, Func<string, int> read)
        {
            unchecked
            {
                uint hash = 2166136261u;
                hash = MixSignature(hash, (int)record.Plan);
                hash = MixSignature(hash, record.ReportedUsableCapacity ? 1 : 0);
                hash = MixSignature(hash, (int)record.LetterDelivery);
                hash = MixSignature(hash, record.RetaliationHistoryHeard ? 1 : 0);
                hash = MixSignature(hash, record.ShenResponse.HasValue
                    ? (int)record.ShenResponse.Value : 0);
                hash = MixSignature(hash, read(M05LandingFacts.ArrivalSequenceKey));
                int signature = (int)hash;
                return signature == 0 ? 1 : signature;
            }
        }

        private static bool CompatiblePending(Func<string, int> read,
            string key, int expected)
        {
            int saved = read(key);
            return saved == 0 || saved == expected;
        }

        public static bool HasOrphanedDownstreamFacts(Func<string, int> getInt)
        {
            return getInt == null ||
                M07ExtractionFacts.HasAnyPersistedFacts(getInt) ||
                M07ExtractionFacts.HasOrphanedM08SuccessorFacts(getInt);
        }

        public static bool CanRecord(M06ReunionRecord record, Func<string, int> getInt)
        {
            if (getInt == null || getInt(ConfirmedKey) != 0 ||
                HasOrphanedDownstreamFacts(getInt) ||
                !IsValidRecord(record, getInt))
                return false;

            if (record.LetterDelivery == M06LetterDeliveryOutcome.DeliveredWithPending &&
                !HasCompleteLetterHandoff(getInt))
                return false;

            int pending = getInt(PendingSignatureKey);
            if (pending == 0)
            {
                // An unsigned orphaned payload from a legacy interrupted
                // save cannot be interpreted as a new, freely editable plan.
                return getInt(PlanKey) == 0 &&
                    getInt(UsableCapacityKey) == 0 &&
                    getInt(LetterDeliveryKey) == 0 &&
                    getInt(RetaliationHeardKey) == 0 &&
                    getInt(ShenResponseKey) == 0;
            }

            return pending == Signature(record, getInt) &&
                CompatiblePending(getInt, PlanKey, (int)record.Plan) &&
                CompatiblePending(getInt, UsableCapacityKey,
                    record.ReportedUsableCapacity ? 1 : 0) &&
                CompatiblePending(getInt, LetterDeliveryKey,
                    (int)record.LetterDelivery) &&
                CompatiblePending(getInt, RetaliationHeardKey,
                    record.RetaliationHistoryHeard ? 1 : 0) &&
                CompatiblePending(getInt, ShenResponseKey,
                    record.ShenResponse.HasValue ? (int)record.ShenResponse.Value : 0);
        }

        public static bool TryRecord(M06ReunionRecord record)
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryRecord(record,
                key => variables.GetInt(key),
                (key, value) => variables.Set(key, value));
        }

        public static bool TryRecord(
            M06ReunionRecord record,
            Func<string, int> getInt,
            Action<string, int> setInt)
        {
            if (getInt == null || setInt == null || !CanRecord(record, getInt))
                return false;

            // Publish the signed intent first; a torn write may resume only
            // the identical original plan and Shen Li response.
            setInt(PendingSignatureKey, Signature(record, getInt));
            setInt(ConfirmedKey, 0);
            setInt(PlanKey, (int)record.Plan);
            setInt(UsableCapacityKey, record.ReportedUsableCapacity ? 1 : 0);
            setInt(LetterDeliveryKey, (int)record.LetterDelivery);
            setInt(RetaliationHeardKey, record.RetaliationHistoryHeard ? 1 : 0);
            setInt(ShenResponseKey, record.ShenResponse.HasValue ? (int)record.ShenResponse.Value : 0);
            setInt(ConfirmedKey, 1);
            return true;
        }

        public static bool HasAnyPersistedFacts(Func<string, int> getInt)
        {
            return getInt != null &&
                (getInt(ConfirmedKey) != 0 ||
                 getInt(PendingSignatureKey) != 0 ||
                 getInt(PlanKey) != 0 ||
                 getInt(UsableCapacityKey) != 0 ||
                 getInt(LetterDeliveryKey) != 0 ||
                 getInt(RetaliationHeardKey) != 0 ||
                 getInt(ShenResponseKey) != 0);
        }

        public static bool TryRead(out M06ReunionRecord? record)
        {
            record = null;
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryRead(
                key => variables.GetInt(key), out record);
        }

        public static bool TryRead(Func<string, int> getInt, out M06ReunionRecord? record)
        {
            record = null;
            if (getInt == null)
                return false;
            if (getInt(ConfirmedKey) != 1)
                return true;

            int rawPlan = getInt(PlanKey);
            int rawUsable = getInt(UsableCapacityKey);
            int rawLetters = getInt(LetterDeliveryKey);
            int rawRetaliation = getInt(RetaliationHeardKey);
            int rawShenResponse = getInt(ShenResponseKey);

            if (!Enum.IsDefined(typeof(M06RescuePlan), rawPlan) ||
                !Enum.IsDefined(typeof(M06LetterDeliveryOutcome), rawLetters) ||
                (rawUsable != 0 && rawUsable != 1) ||
                (rawRetaliation != 0 && rawRetaliation != 1) ||
                (rawShenResponse != 0 && !Enum.IsDefined(typeof(M06ShenResponse), rawShenResponse)))
                return true;

            var saved = new M06ReunionRecord(
                (M06RescuePlan)rawPlan,
                rawUsable == 1,
                (M06LetterDeliveryOutcome)rawLetters,
                rawRetaliation == 1,
                rawShenResponse == 0 ? (M06ShenResponse?)null : (M06ShenResponse)rawShenResponse);
            // Legacy confirmed records have no signature and stay readable.
            // Newly written records must match the original plan and voyage.
            int pending = getInt(PendingSignatureKey);
            bool valid = IsValidRecord(saved, getInt) &&
                (pending == 0 || pending == Signature(saved, getInt));
            // Old unsigned saves remain readable. Every newly signed record
            // must carry the individual handoff proof, not just a summary bit.
            if (valid && pending != 0 &&
                saved.LetterDelivery == M06LetterDeliveryOutcome.DeliveredWithPending)
                valid = HasCompleteLetterHandoff(getInt);
            if (valid)
                record = saved;
            return true;
        }

        public static bool TryResetForNewVoyage()
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryResetForNewVoyage(
                (key, value) => variables.Set(key, value));
        }

        public static bool TryResetForNewVoyage(Action<string, int> setInt)
        {
            if (setInt == null)
                return false;
            setInt(ConfirmedKey, 0);
            setInt(PendingSignatureKey, 0);
            setInt(PlanKey, 0);
            setInt(UsableCapacityKey, 0);
            setInt(LetterDeliveryKey, 0);
            setInt(RetaliationHeardKey, 0);
            setInt(ShenResponseKey, 0);
            setInt(M06MineCampReconFacts.PlanScoutingKey, M06MineCampReconFacts.PlanScoutingUnknown);
            return true;
        }

        private static bool IsValidRecord(M06ReunionRecord record, Func<string, int> getInt)
        {
            if (!Enum.IsDefined(typeof(M06RescuePlan), record.Plan) ||
                !Enum.IsDefined(typeof(M06LetterDeliveryOutcome), record.LetterDelivery) ||
                (record.ShenResponse.HasValue &&
                    !Enum.IsDefined(typeof(M06ShenResponse), record.ShenResponse.Value)))
                return false;

            if (!M05LandingFacts.TryRead(getInt, out M05LandingReport? landing) ||
                !landing.HasValue)
                return false;

            // Validation N77: M06 capacity report must match verified M05 landing.
            if (record.ReportedUsableCapacity != landing.Value.HasUsableLandingCapacity)
                return false;

            // Validation N76: an absent Seran answer is not a refusal, and
            // corrupt nonzero M05 codes may not authorize M06's "not carried"
            // outcome. Reads and direct-save entry points use the same gate.
            if (!M05LettersFacts.TryRead(getInt, out M05LetterDecision? decision) ||
                (!decision.HasValue && getInt(M05LettersFacts.DecisionKey) != 0))
                return false;
            bool carriedPacket = decision == M05LetterDecision.TakePacket;
            if (carriedPacket !=
                (record.LetterDelivery == M06LetterDeliveryOutcome.DeliveredWithPending))
                return false;

            return true;
        }

        private static bool HasCompleteLetterHandoff(Func<string, int> getInt)
        {
            return M06FamilyLetterDeliveryFacts.TryRead(
                    getInt, out M06FamilyLetterDeliverySnapshot snapshot) &&
                snapshot.AllKnownRecipientsHandled && snapshot.HasPendingReturn;
        }
    }
}
