using System;

namespace Rpg.Runtime
{
    /// <summary>
    /// Aggregate dock capacity derived from the M04 first-batch berth reserve
    /// and the M05 berths actually ready at the outer harbor. This snapshot
    /// exposes only additional aggregate berths; it does not assign people
    /// or berths to individual vessels.
    /// </summary>
    public readonly struct M07AggregateDockCapacity
    {
        private M07AggregateDockCapacity(int plannedFirstBatchBerths, int readyBerths)
        {
            IsKnown = true;
            PlannedFirstBatchBerths = plannedFirstBatchBerths;
            ReadyBerths = readyBerths;
        }

        public bool IsKnown { get; }
        public int PlannedFirstBatchBerths { get; }
        public int ReadyBerths { get; }

        /// <summary>Ready berths beyond the M04 first-batch reserve.</summary>
        public int AdditionalBerths => IsKnown && ReadyBerths > PlannedFirstBatchBerths
            ? ReadyBerths - PlannedFirstBatchBerths
            : 0;

        /// <summary>Reserved first-batch berths that M05 could not make ready.</summary>
        public int BerthShortfall => IsKnown && PlannedFirstBatchBerths > ReadyBerths
            ? PlannedFirstBatchBerths - ReadyBerths
            : 0;

        public int RemainingAdditionalBerths(int alreadyAssigned)
        {
            if (!IsKnown || alreadyAssigned < 0 || alreadyAssigned >= AdditionalBerths)
                return 0;
            return AdditionalBerths - alreadyAssigned;
        }

        public bool CanAssignAdditionalBerth(int alreadyAssigned) =>
            IsKnown && alreadyAssigned >= 0 && alreadyAssigned < AdditionalBerths;

        /// <summary>
        /// Read only a confirmed M04 departure and a verified M05 landing.
        /// M05's read path also validates the sailed crossing and fog record.
        /// Missing legacy landing facts return false and leave the default
        /// snapshot unknown rather than inventing free capacity.
        /// </summary>
        public static bool TryRead(
            Func<string, int> getInt, out M07AggregateDockCapacity capacity)
        {
            capacity = default;
            if (getInt == null ||
                !M04DepartureFacts.TryRead(getInt, out M04DepartureRecord? departure) ||
                !departure.HasValue ||
                !M05LandingFacts.TryRead(getInt, out M05LandingReport? landing) ||
                !landing.HasValue)
                return false;

            capacity = new M07AggregateDockCapacity(
                departure.Value.ReturneesToBook, landing.Value.ReadyRescueBerths);
            return true;
        }
    }
}
