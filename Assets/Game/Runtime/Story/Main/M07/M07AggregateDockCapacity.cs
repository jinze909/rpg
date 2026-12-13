using System;

namespace Rpg.Runtime
{
    /// <summary>
    /// Verified M07 capacity split across the player's confirmed hull and the
    /// separate outer-harbor receiving vessel. M04 reserves first-trip seats
    /// on the player's hull; M05 records the seats actually ready on each
    /// vessel. No second-vessel capacity is inferred from an aggregate surplus.
    /// </summary>
    public readonly struct M07AggregateDockCapacity
    {
        private M07AggregateDockCapacity(
            int plannedFirstBatchBerths, int playerVesselBerths, int receiverVesselBerths)
        {
            IsKnown = true;
            PlannedFirstBatchBerths = plannedFirstBatchBerths;
            ReadyBerths = playerVesselBerths;
            ReceiverVesselBerths = receiverVesselBerths;
        }

        public bool IsKnown { get; }
        public int PlannedFirstBatchBerths { get; }
        public int ReadyBerths { get; }
        public int ReceiverVesselBerths { get; }
        public int TotalReadyBerths => IsKnown ? ReadyBerths + ReceiverVesselBerths : 0;

        public int AdditionalBerths => IsKnown && TotalReadyBerths > PlannedFirstBatchBerths
            ? TotalReadyBerths - PlannedFirstBatchBerths
            : 0;

        public int BerthShortfall => IsKnown && PlannedFirstBatchBerths > TotalReadyBerths
            ? PlannedFirstBatchBerths - TotalReadyBerths
            : 0;

        public bool CanAssignTaoJiToPlayerVessel => IsKnown && ReadyBerths > 0;
        public bool CanAssignTaoJiToReceiverVessel => IsKnown && ReceiverVesselBerths > 0;
        public bool HasWaitingTaoJiOption => IsKnown && BerthShortfall > 0;

        public int TaoJiVesselOptionCount =>
            (CanAssignTaoJiToPlayerVessel ? 1 : 0) +
            (CanAssignTaoJiToReceiverVessel ? 1 : 0) +
            (HasWaitingTaoJiOption ? 1 : 0);

        public bool HasMultipleTaoJiVesselAssignments => TaoJiVesselOptionCount > 1;

        public M07TaoJiVesselAssignment DefaultTaoJiVesselAssignment
        {
            get
            {
                if (!IsKnown || CanAssignTaoJiToPlayerVessel)
                    return M07TaoJiVesselAssignment.PlayerVessel;
                if (CanAssignTaoJiToReceiverVessel)
                    return M07TaoJiVesselAssignment.ReceiverVessel;
                if (HasWaitingTaoJiOption)
                    return M07TaoJiVesselAssignment.WaitingNextRun;
                return M07TaoJiVesselAssignment.NotBoarded;
            }
        }

        public bool CanAssignTaoJi(M07TaoJiVesselAssignment assignment)
        {
            switch (assignment)
            {
                case M07TaoJiVesselAssignment.PlayerVessel:
                    return CanAssignTaoJiToPlayerVessel;
                case M07TaoJiVesselAssignment.ReceiverVessel:
                    return CanAssignTaoJiToReceiverVessel;
                case M07TaoJiVesselAssignment.WaitingNextRun:
                    return HasWaitingTaoJiOption;
                case M07TaoJiVesselAssignment.NotBoarded:
                    return true;
                default:
                    return false;
            }
        }

        public int RemainingAdditionalBerths(int alreadyAssigned)
        {
            if (!IsKnown || alreadyAssigned < 0 || alreadyAssigned >= AdditionalBerths)
                return 0;
            return AdditionalBerths - alreadyAssigned;
        }

        public bool CanAssignAdditionalBerth(int alreadyAssigned) =>
            IsKnown && alreadyAssigned >= 0 && alreadyAssigned < AdditionalBerths;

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
                departure.Value.ReturneesToBook,
                landing.Value.ReadyRescueBerths,
                landing.Value.ReceiverVesselReadyBerths);
            return true;
        }
    }
}