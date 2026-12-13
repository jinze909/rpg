using System;
using GamingIsLove.Makinom;

namespace Rpg.Runtime
{
    /// <summary>
    /// What the player actually verified after reaching the Red Salt outer
    /// harbor. Ready rescue berths are accessible now, not merely the berths
    /// reserved on the M04 departure manifest. Missing tender or receiver
    /// therefore leaves zero usable berths for this landing.
    /// </summary>
    public readonly struct M05LandingReport
    {
        public M05LandingReport(int crewArrived, int readyRescueBerths,
            bool tenderArrived, bool receiverMet, int receiverVesselReadyBerths = 0)
        {
            CrewArrived = crewArrived;
            ReadyRescueBerths = readyRescueBerths;
            ReceiverVesselReadyBerths = receiverVesselReadyBerths;
            TenderArrived = tenderArrived;
            ReceiverMet = receiverMet;
        }

        public int CrewArrived { get; }
        public int ReadyRescueBerths { get; }
        public int ReceiverVesselReadyBerths { get; }
        public int TotalReadyRescueBerths => ReadyRescueBerths + ReceiverVesselReadyBerths;
        public bool TenderArrived { get; }
        public bool ReceiverMet { get; }
        public bool HasUsableLandingCapacity =>
            TenderArrived && ReceiverMet && TotalReadyRescueBerths > 0;
    }

    /// <summary>
    /// One confirmed M05 arrival snapshot per voyage, stored in the existing
    /// Makinom variable authority. The host must call TryRecord only after
    /// actual arrival and checking the crew, tender, receiver and available
    /// rescue berths. A M03 route selection, M04 readiness confirmation or
    /// completed fog mini-game never creates an arrival automatically.
    /// </summary>
    public static class M05LandingFacts
    {
        public const string ConfirmedKey = "rpg.story.m05.landing-confirmed";
        // Monotonic identity: two voyages with equal crews and berth counts
        // must not accept callbacks from each other's open dialogues.
        // Pre-existing saves without this key read as sequence zero.
        public const string ArrivalSequenceKey = "rpg.story.m05.landing-sequence";
        public const string PendingSignatureKey = "rpg.story.m05.pending-landing-signature";
        public const string PendingArrivalSequenceKey = "rpg.story.m05.pending-landing-sequence";
        public const string CrewArrivedKey = "rpg.story.m05.landing-crew-arrived";
        public const string ReadyBerthsKey = "rpg.story.m05.landing-ready-berths";
        public const string ReceiverVesselReadyBerthsKey = "rpg.story.m05.landing-receiver-vessel-ready-berths";
        public const string TenderArrivedKey = "rpg.story.m05.landing-tender-arrived";
        public const string ReceiverMetKey = "rpg.story.m05.landing-receiver-met";

        public static bool TryRecord(M05LandingReport report)
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryRecord(report,
                key => variables.GetInt(key),
                (key, value) => variables.Set(key, value));
        }

        // Persist the precise port observation and its original voyage before
        // touching any of the public arrival fields. A torn write may only
        // resume this same report and the same reserved arrival identity.
        private static uint Mix(uint hash, int value)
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

        private static int Signature(M05LandingReport report,
            int sailingSequence, int nextArrivalSequence)
        {
            unchecked
            {
                uint hash = 2166136261u;
                hash = Mix(hash, sailingSequence);
                hash = Mix(hash, nextArrivalSequence);
                hash = Mix(hash, report.CrewArrived);
                hash = Mix(hash, report.ReadyRescueBerths);
                hash = Mix(hash, report.ReceiverVesselReadyBerths);
                hash = Mix(hash, report.TenderArrived ? 1 : 0);
                hash = Mix(hash, report.ReceiverMet ? 1 : 0);
                int result = (int)hash;
                return result == 0 ? 1 : result;
            }
        }

        private static int LegacySignature(M05LandingReport report,
            int sailingSequence, int nextArrivalSequence)
        {
            unchecked
            {
                uint hash = 2166136261u;
                hash = Mix(hash, sailingSequence);
                hash = Mix(hash, nextArrivalSequence);
                hash = Mix(hash, report.CrewArrived);
                hash = Mix(hash, report.ReadyRescueBerths);
                hash = Mix(hash, report.TenderArrived ? 1 : 0);
                hash = Mix(hash, report.ReceiverMet ? 1 : 0);
                int result = (int)hash;
                return result == 0 ? 1 : result;
            }
        }

        private static bool SignatureMatches(int signature, M05LandingReport report,
            int sailingSequence, int nextArrivalSequence)
        {
            return signature == Signature(report, sailingSequence, nextArrivalSequence) ||
                (report.ReceiverVesselReadyBerths == 0 &&
                 signature == LegacySignature(report, sailingSequence, nextArrivalSequence));
        }

        private static bool CompatiblePending(Func<string, int> read,
            string key, int expected)
        {
            int actual = read(key);
            return actual == 0 || actual == expected;
        }

        // An interrupted new-voyage reset must not let a fresh landing
        // overwrite M06 or later story facts from the previous voyage.
        // This is read-only; the existing reset path owns clearing them.
        private static bool HasUnresetSuccessorFacts(Func<string, int> getInt)
        {
            return M06RescuePlanFacts.HasOrphanedDownstreamFacts(getInt) ||
                getInt(M06RescuePlanFacts.ConfirmedKey) != 0 ||
                getInt(M06RescuePlanFacts.PendingSignatureKey) != 0 ||
                getInt(M06RescuePlanFacts.PlanKey) != 0 ||
                getInt(M06RescuePlanFacts.UsableCapacityKey) != 0 ||
                getInt(M06RescuePlanFacts.LetterDeliveryKey) != 0 ||
                getInt(M06RescuePlanFacts.RetaliationHeardKey) != 0 ||
                getInt(M06RescuePlanFacts.ShenResponseKey) != 0;
        }

        // Shared, read-only eligibility check. The playable map should never
        // offer a landing confirmation that this same save authority will reject.
        public static bool CanRecord(M05LandingReport report, Func<string, int> getInt)
        {
            if (getInt == null || getInt(ConfirmedKey) != 0 ||
                HasUnresetSuccessorFacts(getInt) ||
                !TryReadCompletedCrossing(getInt, out M04DepartureRecord departure) ||
                !IsValidReport(report, departure))
                return false;

            int current = getInt(ArrivalSequenceKey);
            int pendingArrival = getInt(PendingArrivalSequenceKey);
            int sailing = getInt(M04DepartureFacts.SailingSequenceKey);
            if (current < 0 || sailing < 0 || pendingArrival < 0)
                return false;

            // An interrupted commit may have advanced ArrivalSequenceKey
            // already; it must not advance a second time when retried.
            if (pendingArrival == 0 && current == int.MaxValue)
                return false;
            int target = pendingArrival == 0 ? current + 1 : pendingArrival;
            if (target <= 0 || (pendingArrival != 0 &&
                current != target - 1 && current != target))
                return false;

            int signature = getInt(PendingSignatureKey);
            if (signature == 0)
            {
                // Old unsigned orphan fields must be explicitly reset, never
                // overwritten by a different crew/berth observation.
                return pendingArrival == 0 &&
                    getInt(CrewArrivedKey) == 0 &&
                    getInt(ReadyBerthsKey) == 0 &&
                    getInt(ReceiverVesselReadyBerthsKey) == 0 &&
                    getInt(TenderArrivedKey) == 0 &&
                    getInt(ReceiverMetKey) == 0;
            }

            return SignatureMatches(signature, report, sailing, target) &&
                CompatiblePending(getInt, CrewArrivedKey, report.CrewArrived) &&
                CompatiblePending(getInt, ReadyBerthsKey, report.ReadyRescueBerths) &&
                CompatiblePending(getInt, ReceiverVesselReadyBerthsKey, report.ReceiverVesselReadyBerths) &&
                CompatiblePending(getInt, TenderArrivedKey,
                    report.TenderArrived ? 1 : 0) &&
                CompatiblePending(getInt, ReceiverMetKey,
                    report.ReceiverMet ? 1 : 0);
        }

        public static bool TryRecord(M05LandingReport report,
            Func<string, int> getInt, Action<string, int> setInt)
        {
            if (setInt == null || !CanRecord(report, getInt))
                return false;

            int nextSequence = getInt(PendingArrivalSequenceKey);
            if (nextSequence == 0)
                nextSequence = getInt(ArrivalSequenceKey) + 1;
            int signature = Signature(report,
                getInt(M04DepartureFacts.SailingSequenceKey), nextSequence);

            // The intent goes first; target sequence follows immediately.
            // Resume with the same target, even if the sequence was already
            // written before an interrupted completion marker.
            setInt(PendingSignatureKey, signature);
            setInt(PendingArrivalSequenceKey, nextSequence);
            setInt(CrewArrivedKey, report.CrewArrived);
            setInt(ReadyBerthsKey, report.ReadyRescueBerths);
            setInt(ReceiverVesselReadyBerthsKey, report.ReceiverVesselReadyBerths);
            setInt(TenderArrivedKey, report.TenderArrived ? 1 : 0);
            setInt(ReceiverMetKey, report.ReceiverMet ? 1 : 0);
            setInt(ArrivalSequenceKey, nextSequence);
            setInt(ConfirmedKey, 1);
            return true;
        }

        public static bool TryRead(out M05LandingReport? report)
        {
            report = null;
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryRead(
                key => variables.GetInt(key), out report);
        }

        public static bool TryRead(Func<string, int> getInt,
            out M05LandingReport? report)
        {
            report = null;
            if (getInt == null) return false;
            int confirmed = getInt(ConfirmedKey);
            // Only 0 means unconfirmed. A corrupted nonzero marker must
            // reject the read so the flow host cannot show an arrival UI
            // whose confirm callback would be permanently refused.
            if (confirmed != 0 && confirmed != 1)
                return false;
            if (getInt(ArrivalSequenceKey) < 0)
                return false;
            if (confirmed == 0 ||
                !TryReadCompletedCrossing(getInt, out M04DepartureRecord departure))
                return true;

            int tender = getInt(TenderArrivedKey);
            int receiver = getInt(ReceiverMetKey);
            if ((tender != 0 && tender != 1) ||
                (receiver != 0 && receiver != 1))
                return true;

            var saved = new M05LandingReport(getInt(CrewArrivedKey),
                getInt(ReadyBerthsKey), tender == 1, receiver == 1,
                getInt(ReceiverVesselReadyBerthsKey));
            if (!IsValidReport(saved, departure))
                return true;

            // Existing confirmed saves predate the signed intent. New records
            // are readable only with the original report/arrival/voyage.
            int signature = getInt(PendingSignatureKey);
            int pendingArrival = getInt(PendingArrivalSequenceKey);
            if (signature == 0 && pendingArrival == 0)
                report = saved;
            else if (signature != 0 &&
                pendingArrival == getInt(ArrivalSequenceKey) &&
                SignatureMatches(signature, saved,
                    getInt(M04DepartureFacts.SailingSequenceKey),
                    pendingArrival))
                report = saved;
            return true;
        }

        public static bool TryResetForNewVisit()
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryResetForNewVisit(
                (key, value) => variables.Set(key, value));
        }

        public static bool TryResetForNewVisit(Action<string, int> setInt)
        {
            if (setInt == null) return false;
            setInt(ConfirmedKey, 0);
            setInt(PendingSignatureKey, 0);
            setInt(PendingArrivalSequenceKey, 0);
            setInt(CrewArrivedKey, 0);
            setInt(ReadyBerthsKey, 0);
            setInt(ReceiverVesselReadyBerthsKey, 0);
            setInt(TenderArrivedKey, 0);
            setInt(ReceiverMetKey, 0);
            setInt(M05LastFerry.PassengerKey, 0);
            // Only the outer harbor is visited on this leg. Never reset the
            // other regions or the monotonic arrival identity here.
            foreach (var marker in RpgWorldLandmarkCatalog.GetMarkers(RpgWorldMapId.RedSaltHarbor))
                setInt(RpgMapExplorationTracker.MarkerDiscoveryKey(marker.Id), 0);
            foreach (var quest in RpgWorldLandmarkCatalog.GetQuests(RpgWorldMapId.RedSaltHarbor))
            {
                setInt(RpgMapExplorationTracker.QuestProgressKey(quest.QuestId), 0);
                setInt(RpgWorldOrkExplorationBridge.QuestRewardedKey(quest.QuestId), 0);
            }
            return true;
        }

        private static bool TryReadCompletedCrossing(Func<string, int> getInt,
            out M04DepartureRecord departure)
        {
            departure = default;
            if (!M04DepartureFacts.TryRead(getInt, out M04DepartureRecord? ready) ||
                !ready.HasValue ||
                !M04DepartureFacts.TryReadSailed(getInt, out bool sailed) ||
                !sailed ||
                !FogListeningFacts.TryRead(getInt, out FogListeningRecord? fog) ||
                !fog.HasValue || !fog.Value.Succeeded)
                return false;

            // Existing saves may predate the M03 route key, but a current
            // recorded M03 choice must agree with the ship that actually
            // crossed the fog. Otherwise an old vessel/landing can become
            // a false arrival for a different current journey.
            if (getInt(M03LuJunFacts.VoyageKey) != 0 &&
                (!M03LuJunFacts.TryRead(getInt, out _, out _,
                    out M03VoyageChoice? selectedRoute) ||
                 !selectedRoute.HasValue || selectedRoute.Value != ready.Value.Route))
                return false;

            departure = ready.Value;
            return true;
        }

        private static bool IsValidReport(M05LandingReport report,
            M04DepartureRecord departure)
        {
            if (report.CrewArrived <= 0 ||
                report.CrewArrived > departure.AssignedCrew ||
                report.ReadyRescueBerths < 0 ||
                report.ReadyRescueBerths > departure.AvailableBerths ||
                report.ReceiverVesselReadyBerths < 0 ||
                report.ReceiverVesselReadyBerths > 300)
                return false;

            // A boat still at sea or an unmet receiver is not transferable
            // rescue capacity, even if either hull has free berths.
            return report.TotalReadyRescueBerths == 0 ||
                (report.TenderArrived && report.ReceiverMet);
        }
    }
}
