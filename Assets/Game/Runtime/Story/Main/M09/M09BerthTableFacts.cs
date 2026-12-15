using System;
using GamingIsLove.Makinom;

namespace Rpg.Runtime
{
    [Flags]
    public enum M09BerthExchangeFlags
    {
        None = 0,
        HanQiaoCivilianVoyage = 1 << 0,
        ShipwrightExtraBerths = 1 << 1,
        QiQueCargoVoyage = 1 << 2
    }

    public enum M09RuiyaOutcome
    {
        Rescued = 1,
        Deferred = 2,
        NotRescued = 3
    }

    /// <summary>
    /// Immutable M09 second-batch berth table and landing capacity record.
    /// Never double-counts M07's first-batch off-island evacuees, preserves
    /// unassigned pending names accurately, and gates Shen Li's reconciliation
    /// on her actual presence in the party. Ruiya's outcome is not part of
    /// the table: it is settled later, at the east-shore night crossing
    /// (SCENE_SCRIPT_M09 section three), through
    /// M09BerthTableFacts.TryRecordRuiyaOutcome.
    /// </summary>
    public readonly struct M09BerthTableRecord
    {
        public M09BerthTableRecord(
            int totalBerths,
            int pendingNames,
            M09BerthExchangeFlags exchanges,
            bool qiDebtDisclosedHere,
            bool shenReconciled,
            bool shipwrightFeePaid = false)
        {
            TotalBerths = totalBerths;
            PendingNames = pendingNames;
            Exchanges = exchanges;
            QiDebtDisclosedHere = qiDebtDisclosedHere;
            ShenReconciled = shenReconciled;
            ShipwrightFeePaid = shipwrightFeePaid;
        }

        public int TotalBerths { get; }
        public int PendingNames { get; }
        public M09BerthExchangeFlags Exchanges { get; }
        public bool QiDebtDisclosedHere { get; }
        public bool ShenReconciled { get; }
        // True only after the party actually pays the shipyard in place
        // of asking Shen Li to teach the apprentices for two days.
        public bool ShipwrightFeePaid { get; }
        public int AssignedCount => Math.Min(TotalBerths, PendingNames);
        public int RemainingUnassigned => Math.Max(0, PendingNames - TotalBerths);
    }

    /// <summary>
    /// Persists and reads back M09 second-batch landing capacity and Ruiya
    /// outcomes through Makinom's single global variable store, gated strictly
    /// on verified M07ExtractionFacts.
    /// The table and Ruiya are two commits. The table commits capacity and
    /// exchanges only; the east-shore night crossing then writes Ruiya's
    /// outcome once, into the same survivor-ruiya key, while the confirmed
    /// table exists and no M10 fact has been written. An unset Ruiya on a
    /// confirmed table reads as Deferred (the script's default).
    /// Saves from before the split signed Ruiya into the table record; those
    /// still read through the legacy signature with their saved outcome.
    /// </summary>
    public static class M09BerthTableFacts
    {
        public const string ConfirmedKey = "rpg.story.m09.berth-table-confirmed";
        public const string PendingSignatureKey = "rpg.story.m09.pending-table-signature";
        public const string TotalBerthsKey = "rpg.story.m09.landing-capacity";
        public const string PendingNamesKey = "rpg.story.m09.pending-names";
        public const string ExchangesKey = "rpg.story.m09.berth-exchanges";
        public const string RuiyaOutcomeKey = "rpg.story.m09.survivor-ruiya";
        public const string QiDebtDisclosedKey = "rpg.story.m09.qi-debt-disclosed";
        public const string ShenReconciledKey = "rpg.story.m09.shen-reconciled";
        public const string ShipwrightFeePaidKey = "rpg.story.m09.shipwright-fee-paid";
        public const string ShipwrightFeePaidInWorldKey = "rpg.story.m09.shipwright-fee-paid-in-world";
        public const string ShipwrightFeePaidInWorldArrivalKey = "rpg.story.m09.shipwright-fee-paid-in-world-arrival";

        public const int DefaultBaseBerths = 18;
        public const int DefaultPendingNames = 23;
        public const int AllExchangesMask =
            (int)(M09BerthExchangeFlags.HanQiaoCivilianVoyage |
                  M09BerthExchangeFlags.ShipwrightExtraBerths |
                  M09BerthExchangeFlags.QiQueCargoVoyage);

        // A torn Makinom write must not be retried with a different set of
        // passengers, exchanges, debt or Shen Li consent.
        // The signed intent is stored first, before any individual payload.
        // The tag keeps split-schema signatures apart from legacy ones,
        // which also signed the Ruiya outcome.
        private const int SplitSchemaTag = 2;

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

        private static int Signature(M09BerthTableRecord record, Func<string, int> read)
        {
            unchecked
            {
                uint hash = 2166136261u;
                hash = MixSignature(hash, SplitSchemaTag);
                hash = MixSignature(hash, record.TotalBerths);
                hash = MixSignature(hash, record.PendingNames);
                hash = MixSignature(hash, (int)record.Exchanges);
                hash = MixSignature(hash, record.QiDebtDisclosedHere ? 1 : 0);
                hash = MixSignature(hash, record.ShenReconciled ? 1 : 0);
                hash = MixSignature(hash, record.ShipwrightFeePaid ? 1 : 0);
                hash = MixSignature(hash, read(M05LandingFacts.ArrivalSequenceKey));
                int signature = (int)hash;
                return signature == 0 ? 1 : signature;
            }
        }

        // Read-only: the signature saves wrote before the split, when the
        // table committed Ruiya's outcome with the rest of the record.
        // Nothing writes this form any more.
        private static int LegacySignature(M09BerthTableRecord record, int rawRuiya,
            Func<string, int> read)
        {
            unchecked
            {
                uint hash = 2166136261u;
                hash = MixSignature(hash, record.TotalBerths);
                hash = MixSignature(hash, record.PendingNames);
                hash = MixSignature(hash, (int)record.Exchanges);
                hash = MixSignature(hash, rawRuiya);
                hash = MixSignature(hash, record.QiDebtDisclosedHere ? 1 : 0);
                hash = MixSignature(hash, record.ShenReconciled ? 1 : 0);
                hash = MixSignature(hash, record.ShipwrightFeePaid ? 1 : 0);
                hash = MixSignature(hash, read(M05LandingFacts.ArrivalSequenceKey));
                int signature = (int)hash;
                return signature == 0 ? 1 : signature;
            }
        }

        private static bool CompatiblePending(Func<string, int> read, string key, int expected)
        {
            int actual = read(key);
            return actual == 0 || actual == expected;
        }

        /// <summary>
        /// True when any berth-negotiation payload exists, including a torn
        /// commit marker. The independent second-world notice is deliberately
        /// excluded: reading it does not consume or orphan the berth-table stage.
        /// </summary>
        public static bool HasAnyBerthTableFacts(Func<string, int> getInt)
        {
            return getInt == null ||
                getInt(ConfirmedKey) != 0 ||
                getInt(PendingSignatureKey) != 0 ||
                getInt(TotalBerthsKey) != 0 ||
                getInt(PendingNamesKey) != 0 ||
                getInt(ExchangesKey) != 0 ||
                getInt(RuiyaOutcomeKey) != 0 ||
                getInt(QiDebtDisclosedKey) != 0 ||
                getInt(ShenReconciledKey) != 0 ||
                getInt(ShipwrightFeePaidKey) != 0;
        }

        public static bool HasAnyPersistedFacts(Func<string, int> getInt)
        {
            return HasAnyBerthTableFacts(getInt) ||
                M09SecondWorldNoticeFacts.HasAnyPersistedFacts(getInt);
        }

        public static bool HasOrphanedDownstreamFacts(Func<string, int> getInt)
        {
            return getInt == null ||
                HasOrphanedShipwrightFeeFacts(getInt) ||
                M10AssemblyFacts.HasAnyPersistedFacts(getInt) ||
                M10AssemblyFacts.HasOrphanedDownstreamFacts(getInt);
        }

        public static bool CanRecord(M09BerthTableRecord record, Func<string, int> getInt)
        {
            if (getInt == null || getInt(ConfirmedKey) != 0 ||
                HasOrphanedDownstreamFacts(getInt) ||
                !IsValidRecord(record, getInt))
                return false;

            // Papers authorize a new Han Qiao booking. A confirmed manifest
            // predating this rule must still open M10 without M02 paperwork.
            if ((record.Exchanges & M09BerthExchangeFlags.HanQiaoCivilianVoyage) != 0 &&
                (!M02OfficialDockFacts.TryReadEffective(getInt, out bool registered) || !registered))
                return false;

            int pending = getInt(PendingSignatureKey);
            if (pending == 0)
            {
                // A legacy orphan payload with no signed intent is ambiguous:
                // only an empty table may start an entirely new write.
                return getInt(TotalBerthsKey) == 0 &&
                    getInt(PendingNamesKey) == 0 &&
                    getInt(ExchangesKey) == 0 &&
                    getInt(RuiyaOutcomeKey) == 0 &&
                    getInt(QiDebtDisclosedKey) == 0 &&
                    getInt(ShenReconciledKey) == 0 &&
                    getInt(ShipwrightFeePaidKey) == 0;
            }

            // The table never writes Ruiya: an outcome beside an unfinished
            // table is a torn legacy write or a stray crossing, not ours.
            return pending == Signature(record, getInt) &&
                getInt(RuiyaOutcomeKey) == 0 &&
                CompatiblePending(getInt, TotalBerthsKey, record.TotalBerths) &&
                CompatiblePending(getInt, PendingNamesKey, record.PendingNames) &&
                CompatiblePending(getInt, ExchangesKey, (int)record.Exchanges) &&
                CompatiblePending(getInt, QiDebtDisclosedKey, record.QiDebtDisclosedHere ? 1 : 0) &&
                CompatiblePending(getInt, ShenReconciledKey, record.ShenReconciled ? 1 : 0) &&
                CompatiblePending(getInt, ShipwrightFeePaidKey, record.ShipwrightFeePaid ? 1 : 0);
        }

        public static bool TryRecord(M09BerthTableRecord record)
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryRecord(
                record,
                key => variables.GetInt(key),
                (key, value) => variables.Set(key, value));
        }

        public static bool TryRecord(
            M09BerthTableRecord record,
            Func<string, int> getInt,
            Action<string, int> setInt)
        {
            if (getInt == null || setInt == null || !CanRecord(record, getInt))
                return false;

            setInt(PendingSignatureKey, Signature(record, getInt));
            setInt(ConfirmedKey, 0);
            setInt(TotalBerthsKey, record.TotalBerths);
            setInt(PendingNamesKey, record.PendingNames);
            setInt(ExchangesKey, (int)record.Exchanges);
            setInt(QiDebtDisclosedKey, record.QiDebtDisclosedHere ? 1 : 0);
            setInt(ShenReconciledKey, record.ShenReconciled ? 1 : 0);
            setInt(ShipwrightFeePaidKey, record.ShipwrightFeePaid ? 1 : 0);
            setInt(ConfirmedKey, 1);
            return true;
        }

        public static bool TryRead(out M09BerthTableRecord? record)
        {
            record = null;
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryRead(key => variables.GetInt(key), out record);
        }

        public static bool TryRead(Func<string, int> getInt, out M09BerthTableRecord? record)
        {
            record = null;
            if (getInt == null)
                return false;
            if (getInt(ConfirmedKey) != 1)
                return true;

            int berths = getInt(TotalBerthsKey);
            int pending = getInt(PendingNamesKey);
            int rawExchanges = getInt(ExchangesKey);
            int rawRuiya = getInt(RuiyaOutcomeKey);
            int rawQiDebt = getInt(QiDebtDisclosedKey);
            int rawShen = getInt(ShenReconciledKey);
            int rawShipwrightFee = getInt(ShipwrightFeePaidKey);

            // Unset Ruiya (0) is valid: the crossing has not settled it yet.
            if (rawExchanges < 0 || (rawExchanges & ~AllExchangesMask) != 0 ||
                (rawRuiya != 0 && !Enum.IsDefined(typeof(M09RuiyaOutcome), rawRuiya)) ||
                (rawQiDebt != 0 && rawQiDebt != 1) ||
                (rawShen != 0 && rawShen != 1) ||
                (rawShipwrightFee != 0 && rawShipwrightFee != 1))
                return true;

            var saved = new M09BerthTableRecord(
                berths,
                pending,
                (M09BerthExchangeFlags)rawExchanges,
                rawQiDebt == 1,
                rawShen == 1,
                rawShipwrightFee == 1);

            // Old confirmed saves predate this intent key; every one of them
            // also committed Ruiya with the table. Signed saves must still
            // match their original facts and arrival, through either the
            // split signature (Ruiya unset or settled by the crossing) or
            // the legacy one (Ruiya signed into the table).
            int pendingSignature = getInt(PendingSignatureKey);
            bool signatureMatches = pendingSignature == 0
                ? rawRuiya != 0
                : pendingSignature == Signature(saved, getInt) ||
                    (rawRuiya != 0 &&
                     pendingSignature == LegacySignature(saved, rawRuiya, getInt));
            if (signatureMatches && IsValidRecord(saved, getInt))
                record = saved;
            return true;
        }

        /// <summary>
        /// Reads the live-world proof that the player settled the shipwright's
        /// quoted fee during this arrival. Zero/zero means no quote has been
        /// settled; an arrival-only write is a retryable interrupted commit.
        /// </summary>
        public static bool TryReadShipwrightFeePaidInWorld(Func<string, int> getInt, out bool paid)
        {
            paid = false;
            if (getInt == null)
                return false;
            int rawPaid = getInt(ShipwrightFeePaidInWorldKey);
            int rawArrival = getInt(ShipwrightFeePaidInWorldArrivalKey);
            if (rawPaid == 0 && rawArrival == 0)
                return true;

            int arrival = getInt(M05LandingFacts.ArrivalSequenceKey);
            if ((rawPaid != 0 && rawPaid != 1) || arrival < 0 || rawArrival != arrival ||
                (rawPaid == 0 && getInt(ConfirmedKey) != 0) ||
                !M08WorkshopDepositFacts.TryRead(getInt, out bool depositPaid) || !depositPaid ||
                !M08FirstWorldNoticeFacts.TryReadShenDivision(getInt, out M08ShenDivision division) ||
                division != M08ShenDivision.SplitPaths)
                return false;
            paid = rawPaid == 1;
            return true;
        }

        public static bool CanRecordShipwrightFeePaidInWorld(Func<string, int> getInt)
        {
            // The first berth-table open records the independent second-world notice.
            // That notice must not block this separate, arrival-bound shipwright payment.
            if (getInt == null || HasAnyBerthTableFacts(getInt) ||
                M10AssemblyFacts.HasAnyPersistedFacts(getInt) ||
                M10AssemblyFacts.HasOrphanedDownstreamFacts(getInt) ||
                getInt(M05LandingFacts.ArrivalSequenceKey) < 0 ||
                !M08WorkshopDepositFacts.TryRead(getInt, out bool depositPaid) || !depositPaid ||
                !M08FirstWorldNoticeFacts.TryReadShenDivision(getInt, out M08ShenDivision division) ||
                division != M08ShenDivision.SplitPaths ||
                !TryReadShipwrightFeePaidInWorld(getInt, out bool alreadyPaid) || alreadyPaid)
                return false;
            return true;
        }

        public static bool TryRecordShipwrightFeePaidInWorld(
            Func<string, int> getInt, Action<string, int> setInt)
        {
            if (getInt == null || setInt == null)
                return false;
            if (TryReadShipwrightFeePaidInWorld(getInt, out bool alreadyPaid) && alreadyPaid)
                return true;
            if (!CanRecordShipwrightFeePaidInWorld(getInt))
                return false;

            int arrival = getInt(M05LandingFacts.ArrivalSequenceKey);
            int savedArrival = getInt(ShipwrightFeePaidInWorldArrivalKey);
            if (savedArrival == 0)
                setInt(ShipwrightFeePaidInWorldArrivalKey, arrival);
            else if (savedArrival != arrival)
                return false;
            // The paid flag is the commit marker; a partial arrival write is retryable.
            setInt(ShipwrightFeePaidInWorldKey, 1);
            return TryReadShipwrightFeePaidInWorld(getInt, out bool paid) && paid;
        }

        public static bool HasOrphanedShipwrightFeeFacts(Func<string, int> getInt)
        {
            if (getInt == null)
                return true;
            if (getInt(ShipwrightFeePaidInWorldKey) == 0 &&
                getInt(ShipwrightFeePaidInWorldArrivalKey) == 0)
                return false;
            return !TryReadShipwrightFeePaidInWorld(getInt, out _);
        }

        /// <summary>
        /// Reads Ruiya's settled outcome beside a verified, confirmed table.
        /// Returns false when there is no valid table (or the outcome is
        /// corrupt); otherwise true, with a null outcome while the east-shore
        /// crossing has not settled it yet.
        /// </summary>
        public static bool TryReadRuiyaOutcome(Func<string, int> getInt,
            out M09RuiyaOutcome? outcome)
        {
            outcome = null;
            if (getInt == null ||
                !TryRead(getInt, out M09BerthTableRecord? table) || !table.HasValue)
                return false;
            int raw = getInt(RuiyaOutcomeKey);
            if (raw == 0)
                return true;
            if (!Enum.IsDefined(typeof(M09RuiyaOutcome), raw))
                return false;
            outcome = (M09RuiyaOutcome)raw;
            return true;
        }

        /// <summary>
        /// Ruiya's outcome as later chapters see it: the crossing's settled
        /// value, or Deferred when the confirmed table exists and the crossing
        /// never settled her (SCENE_SCRIPT_M09: default is deferred). Null when
        /// the table itself is missing, torn or corrupt. Never writes.
        /// </summary>
        public static M09RuiyaOutcome? ReadRuiyaOutcomeOrDeferred(Func<string, int> getInt)
        {
            if (!TryReadRuiyaOutcome(getInt, out M09RuiyaOutcome? outcome))
                return null;
            return outcome ?? M09RuiyaOutcome.Deferred;
        }

        /// <summary>
        /// The east-shore crossing may settle Ruiya only after the table is
        /// confirmed, only once, and only before any M10 fact exists.
        /// </summary>
        public static bool CanRecordRuiyaOutcome(Func<string, int> getInt)
        {
            return getInt != null &&
                TryReadRuiyaOutcome(getInt, out M09RuiyaOutcome? settled) &&
                !settled.HasValue &&
                !HasOrphanedDownstreamFacts(getInt);
        }

        public static bool TryRecordRuiyaOutcome(M09RuiyaOutcome outcome)
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryRecordRuiyaOutcome(
                outcome,
                key => variables.GetInt(key),
                (key, value) => variables.Set(key, value));
        }

        /// <summary>
        /// Writes Ruiya's outcome as one value, so it cannot tear. The table's
        /// signature does not cover it; the confirmed table's own arrival
        /// identity and the reset for a new voyage bound its lifetime.
        /// </summary>
        public static bool TryRecordRuiyaOutcome(
            M09RuiyaOutcome outcome,
            Func<string, int> getInt,
            Action<string, int> setInt)
        {
            if (setInt == null || !Enum.IsDefined(typeof(M09RuiyaOutcome), outcome) ||
                !CanRecordRuiyaOutcome(getInt))
                return false;
            setInt(RuiyaOutcomeKey, (int)outcome);
            return TryReadRuiyaOutcome(getInt, out M09RuiyaOutcome? saved) &&
                saved == outcome;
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
            setInt(TotalBerthsKey, 0);
            setInt(PendingNamesKey, 0);
            setInt(ExchangesKey, 0);
            setInt(RuiyaOutcomeKey, 0);
            setInt(QiDebtDisclosedKey, 0);
            setInt(ShenReconciledKey, 0);
            setInt(ShipwrightFeePaidKey, 0);
            setInt(ShipwrightFeePaidInWorldKey, 0);
            setInt(ShipwrightFeePaidInWorldArrivalKey, 0);
            return M09SecondWorldNoticeFacts.TryResetForNewVoyage(setInt);
        }

        private static bool IsValidRecord(M09BerthTableRecord record, Func<string, int> getInt)
        {
            if (record.TotalBerths <= 0 || record.PendingNames <= 0)
                return false;
            int rawExchanges = (int)record.Exchanges;
            if (rawExchanges < 0 || (rawExchanges & ~AllExchangesMask) != 0)
                return false;
            if (record.QiDebtDisclosedHere &&
                (record.Exchanges & M09BerthExchangeFlags.QiQueCargoVoyage) == 0)
                return false;
            // A shipyard fee has a real, separately negotiated cost: it
            // cannot be saved unless the shipwright berth deal exists.
            if (record.ShipwrightFeePaid &&
                (record.Exchanges & M09BerthExchangeFlags.ShipwrightExtraBerths) == 0)
                return false;

            if (!M07ExtractionFacts.TryRead(getInt, out M07ExtractionRecord? m07) ||
                !m07.HasValue)
                return false;

            return true;
        }
    }

    /// <summary>
    /// Records the second M09 world notice once per verified M05 arrival.
    /// The notice is independent of berth negotiation, but belongs to the
    /// same voyage and must not leak into a replayed arrival.
    /// </summary>
    public static class M09SecondWorldNoticeFacts
    {
        public const string ConfirmedArrivalKey = "rpg.story.m09.second-world-notice-arrival";

        public static bool TryRead(Func<string, int> getInt, out bool seen)
        {
            seen = false;
            if (getInt == null)
                return false;
            int arrival = getInt(M05LandingFacts.ArrivalSequenceKey);
            int recordedArrival = getInt(ConfirmedArrivalKey);
            if (arrival < 0 || recordedArrival < 0)
                return false;
            if (recordedArrival == 0 || recordedArrival != arrival)
                return true;
            if (!M07ExtractionFacts.TryRead(getInt, out M07ExtractionRecord? m07) || !m07.HasValue)
                return false;
            seen = true;
            return true;
        }

        public static bool TryRecord(Func<string, int> getInt, Action<string, int> setInt)
        {
            if (getInt == null || setInt == null)
                return false;
            int arrival = getInt(M05LandingFacts.ArrivalSequenceKey);
            if (arrival <= 0 || !M07ExtractionFacts.TryRead(getInt, out M07ExtractionRecord? m07) || !m07.HasValue)
                return false;
            int recordedArrival = getInt(ConfirmedArrivalKey);
            if (recordedArrival < 0)
                return false;
            if (recordedArrival == arrival)
                return true;
            if (getInt(M05LandingFacts.ArrivalSequenceKey) != arrival ||
                !M07ExtractionFacts.TryRead(getInt, out m07) || !m07.HasValue)
                return false;
            try
            {
                setInt(ConfirmedArrivalKey, arrival);
            }
            catch
            {
                // A save callback can throw after its write was committed.
                // Read back before deciding whether the notice remains pending.
                return getInt(ConfirmedArrivalKey) == arrival &&
                    getInt(M05LandingFacts.ArrivalSequenceKey) == arrival &&
                    M07ExtractionFacts.TryRead(getInt, out m07) && m07.HasValue;
            }
            return getInt(ConfirmedArrivalKey) == arrival &&
                getInt(M05LandingFacts.ArrivalSequenceKey) == arrival &&
                M07ExtractionFacts.TryRead(getInt, out m07) && m07.HasValue;
        }

        public static bool HasAnyPersistedFacts(Func<string, int> getInt)
        {
            if (getInt == null)
                return true;
            int arrival = getInt(M05LandingFacts.ArrivalSequenceKey);
            int recordedArrival = getInt(ConfirmedArrivalKey);
            if (arrival < 0 || recordedArrival < 0)
                return true;
            return arrival > 0 && recordedArrival == arrival;
        }

        public static bool TryResetForNewVoyage(Action<string, int> setInt)
        {
            if (setInt == null)
                return false;
            setInt(ConfirmedArrivalKey, 0);
            return true;
        }
    }
}
