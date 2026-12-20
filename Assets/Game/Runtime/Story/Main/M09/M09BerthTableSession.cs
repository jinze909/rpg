using System;

namespace Rpg.Runtime
{
    /// <summary>
    /// Authoritative M09 second-batch berth table negotiation session.
    /// Computes shortfall dynamically from actual base berths and pending
    /// second-batch names (default 18 berths / 23 pending = 5 shortfall,
    /// separate from M07's first-batch evacuees), allows combining any subset
    /// of the three capacity exchanges, discloses Qi Que's ship debt if not
    /// already known, and never plays Shen Li's reconciliation when she is
    /// absent or has split from the party.
    /// </summary>
    public sealed class M09BerthTableSession
    {
        public int BaseBerths { get; }
        public int PendingNames { get; }
        public bool ShenLiPresent { get; }
        public bool QiDebtPreviouslyKnown { get; }
        public bool OfficialRegistrationEffective { get; }
        // Read-only snapshot of the verified M07 record for the ledger row.
        // It never changes berth counts; M07 facts stay the authority.
        public M07RouteCostFlags M07RouteCosts { get; }
        public int AddedBerths { get; private set; }
        public M09BerthExchangeFlags NegotiatedExchanges { get; private set; }
        public bool OfficialLivingRegistrationRequired =>
            (NegotiatedExchanges & M09BerthExchangeFlags.HanQiaoCivilianVoyage) != 0;
        public bool ShenLiTwoDayApprenticeLeave =>
            ShenLiPresent && !ShipwrightFeePaid &&
            (NegotiatedExchanges & M09BerthExchangeFlags.ShipwrightExtraBerths) != 0;
        public bool ShipwrightFeePaid { get; private set; }
        public bool QiDebtDisclosedHere { get; private set; }
        public bool ShenReconciled { get; private set; }
        public bool IsSettled { get; private set; }

        public int TotalBerths => BaseBerths + AddedBerths;
        public int CurrentShortfall => Math.Max(0, PendingNames - TotalBerths);
        public int AssignedNames => Math.Min(TotalBerths, PendingNames);

        public M09BerthTableSession(
            int baseBerths = M09BerthTableFacts.DefaultBaseBerths,
            int pendingNames = M09BerthTableFacts.DefaultPendingNames,
            bool shenLiPresent = true,
            bool qiDebtPreviouslyKnown = false,
            bool officialRegistrationEffective = false,
            M07RouteCostFlags m07RouteCosts = M07RouteCostFlags.None)
        {
            if (baseBerths <= 0)
                throw new ArgumentOutOfRangeException(nameof(baseBerths));
            if (pendingNames <= 0)
                throw new ArgumentOutOfRangeException(nameof(pendingNames));

            BaseBerths = baseBerths;
            PendingNames = pendingNames;
            ShenLiPresent = shenLiPresent;
            QiDebtPreviouslyKnown = qiDebtPreviouslyKnown;
            OfficialRegistrationEffective = officialRegistrationEffective;
            M07RouteCosts = m07RouteCosts;
        }

        public bool TryNegotiateExchange(M09BerthExchangeFlags exchange,
            int berthsGained, bool shipwrightFeePaid = false)
        {
            if (IsSettled || berthsGained <= 0)
                return false;

            if (exchange != M09BerthExchangeFlags.HanQiaoCivilianVoyage &&
                exchange != M09BerthExchangeFlags.ShipwrightExtraBerths &&
                exchange != M09BerthExchangeFlags.QiQueCargoVoyage)
                throw new ArgumentOutOfRangeException(nameof(exchange),
                    "Negotiate one authored M09 exchange at a time.");

            if ((NegotiatedExchanges & exchange) != 0)
                return false;
            if (exchange == M09BerthExchangeFlags.HanQiaoCivilianVoyage &&
                !OfficialRegistrationEffective)
                return false;
            // Never accept a payment flag on an unrelated voyage or overflow
            // the combined berth count into a fictitious negative capacity.
            if ((shipwrightFeePaid && exchange != M09BerthExchangeFlags.ShipwrightExtraBerths) ||
                berthsGained > int.MaxValue - BaseBerths - AddedBerths)
                return false;

            // When Shen Li has parted ways, a real shipyard fee replaces
            // her two-day apprenticeship commitment. Do not speak for her.
            if (exchange == M09BerthExchangeFlags.ShipwrightExtraBerths &&
                !ShenLiPresent && !shipwrightFeePaid)
                return false;

            NegotiatedExchanges |= exchange;
            AddedBerths += berthsGained;
            if (exchange == M09BerthExchangeFlags.ShipwrightExtraBerths)
                ShipwrightFeePaid = shipwrightFeePaid;

            if (exchange == M09BerthExchangeFlags.QiQueCargoVoyage && !QiDebtPreviouslyKnown)
                QiDebtDisclosedHere = true;

            return true;
        }

        public bool TryPlayShenReconciliation()
        {
            if (IsSettled || !ShenLiPresent || ShenReconciled)
                return false;
            ShenReconciled = true;
            return true;
        }

        // Ruiya's outcome is not settled here: the table leaves her line
        // open until the east-shore night crossing asks her in person.
        public bool TrySettleBerthTable(
            Func<string, int> getInt,
            Action<string, int> setInt)
        {
            if (IsSettled)
                return false;

            var record = new M09BerthTableRecord(
                TotalBerths,
                PendingNames,
                NegotiatedExchanges,
                QiDebtDisclosedHere,
                ShenReconciled,
                ShipwrightFeePaid);

            if (!M09BerthTableFacts.TryRecord(record, getInt, setInt))
                return false;

            IsSettled = true;
            return true;
        }
    }
}
