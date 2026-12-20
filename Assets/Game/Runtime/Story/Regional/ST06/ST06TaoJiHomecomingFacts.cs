using System;
using GamingIsLove.Makinom;

namespace Rpg.Runtime
{
    public enum ST06ChairResolution
    {
        RefundAndRebuild = 1,
        TeachJointTogether = 2,
        TaoJiExplainsHerself = 3,
        CoverUp = 4
    }

    /// <summary>
    /// SCENE_SCRIPT_ST06 三·柜里的刨子: who keeps Tao Ji's old plane after the
    /// welcome supper. NotDecided covers saves from before the scene existed
    /// and visits that left without looking in at the shop that night.
    /// </summary>
    public enum ST06PlaneKeeper
    {
        NotDecided = 0,
        SharedOnWorkbench = 1,
        FatherKeepsIt = 2,
        BackToTaoJi = 3
    }

    /// <summary>
    /// SCENE_SCRIPT_ST06 五·渡亭: how the old ferry pavilion was repaired on
    /// market day. NotDecided covers older saves and visits that never went.
    /// </summary>
    public enum ST06PavilionRepair
    {
        NotDecided = 0,
        KeepOldOpenPassage = 1,
        RebuildMoveSignInside = 2,
        TheirOwnCall = 3
    }

    /// <summary>
    /// SCENE_SCRIPT_ST06 六·回访: the work and lodging Tao Ji settles for
    /// herself after you tell her what you think. NotDecided covers older
    /// saves and visits that left before going back to see her.
    /// </summary>
    public enum ST06Livelihood
    {
        NotDecided = 0,
        PartnerWithXiaoman = 1,
        RepairStallAcrossTheStreet = 2,
        TravelingMender = 3
    }

    public enum ST06LetterStatus
    {
        NotSent = 0,
        InTransit = 1,
        Delivered = 2
    }

    /// <summary>
    /// Immutable ST-06 ("陶霁返乡") outcome persisted in Makinom.
    /// Enforces SCENE_SCRIPT_ST06.md, SCENE_SCRIPT_M15.md &amp; SCENE_SCRIPT_M16.md:
    /// - Strictly requires Tao Ji rescued in M07 AND the M07 return voyage recorded
    ///   with her on the player vessel or receiver vessel (PlayedWithTaoJiAtRudder
    ///   or PlayedWithTaoJiOnReceiverVessel); waiting or absent outcomes are rejected.
    /// - CoverUp retains UnremediatedTrustLoss until explicitly remediated
    ///   (hanging a new shop sign never erases it).
    /// - M16 desk letter appears only when LetterStatus == Delivered.
    /// - A settled livelihood fixes TaoJiTraveledFar: only the traveling mender is away.
    /// - MarketTicketEnclosed is valid only when Delivered AND TaoJiTraveledFar.
    /// </summary>
    public readonly struct ST06HomecomingRecord
    {
        public ST06HomecomingRecord(
            ST06ChairResolution chairResolution,
            bool coverUpRemediated,
            bool welcomeDinnerHeld,
            bool taoJiTraveledFar,
            ST06LetterStatus letterStatus,
            bool marketTicketEnclosed,
            ST06PlaneKeeper planeKeeper = ST06PlaneKeeper.NotDecided,
            ST06PavilionRepair pavilionRepair = ST06PavilionRepair.NotDecided,
            ST06Livelihood livelihood = ST06Livelihood.NotDecided)
        {
            ChairResolution = chairResolution;
            CoverUpRemediated = coverUpRemediated;
            WelcomeDinnerHeld = welcomeDinnerHeld;
            TaoJiTraveledFar = taoJiTraveledFar;
            LetterStatus = letterStatus;
            MarketTicketEnclosed = marketTicketEnclosed;
            PlaneKeeper = planeKeeper;
            PavilionRepair = pavilionRepair;
            Livelihood = livelihood;
        }

        public ST06ChairResolution ChairResolution { get; }
        public bool CoverUpRemediated { get; }
        public bool WelcomeDinnerHeld { get; }
        public bool TaoJiTraveledFar { get; }
        public ST06LetterStatus LetterStatus { get; }
        public bool MarketTicketEnclosed { get; }
        public ST06PlaneKeeper PlaneKeeper { get; }
        public ST06PavilionRepair PavilionRepair { get; }
        public ST06Livelihood Livelihood { get; }

        public bool HasUnremediatedCoverUpTrustLoss =>
            ChairResolution == ST06ChairResolution.CoverUp && !CoverUpRemediated;

        public bool ShouldPlaceLetterOnM16Desk =>
            LetterStatus == ST06LetterStatus.Delivered;
    }

    public static class ST06TaoJiHomecomingFacts
    {
        public const string ConfirmedKey = "rpg.story.st06.homecoming-confirmed";
        public const string ChairResolutionKey = "rpg.story.st06.chair-resolution";
        public const string CoverUpRemediatedKey = "rpg.story.st06.coverup-remediated";
        public const string WelcomeDinnerKey = "rpg.story.st06.welcome-dinner-held";
        public const string TraveledFarKey = "rpg.story.st06.traveled-far";
        public const string LetterStatusKey = "rpg.story.st06.letter-status";
        public const string MarketTicketKey = "rpg.story.st06.market-ticket-enclosed";
        public const string PlaneKeeperKey = "rpg.story.st06.plane-keeper";
        public const string PavilionRepairKey = "rpg.story.st06.pavilion-repair";
        public const string LivelihoodKey = "rpg.story.st06.livelihood";

        /// <summary>True when any ST-06 fact, settled or torn, is in the save.</summary>
        public static bool HasAnyPersistedFacts(Func<string, int> getInt)
        {
            return getInt != null && (
                getInt(ConfirmedKey) != 0 ||
                getInt(ChairResolutionKey) != 0 ||
                getInt(CoverUpRemediatedKey) != 0 ||
                getInt(WelcomeDinnerKey) != 0 ||
                getInt(TraveledFarKey) != 0 ||
                getInt(LetterStatusKey) != 0 ||
                getInt(MarketTicketKey) != 0 ||
                getInt(PlaneKeeperKey) != 0 ||
                getInt(PavilionRepairKey) != 0 ||
                getInt(LivelihoodKey) != 0);
        }

        public static bool HasOrphanedDownstreamFacts(Func<string, int> getInt)
        {
            return getInt == null ||
                M15FinalRollCallFacts.HasAnyPersistedFacts(getInt) ||
                M16EpilogueFacts.HasAnyPersistedFacts(getInt);
        }

        private static bool CompatiblePending(Func<string, int> getInt, string key, int expected)
        {
            int raw = getInt(key);
            return raw == 0 || raw == expected;
        }

        public static bool CanRecord(ST06HomecomingRecord record, Func<string, int> getInt)
        {
            if (getInt == null || getInt(ConfirmedKey) != 0 ||
                HasOrphanedDownstreamFacts(getInt))
                return false;
            return IsValidRecord(record, getInt) &&
                CompatiblePending(getInt, ChairResolutionKey, (int)record.ChairResolution) &&
                CompatiblePending(getInt, CoverUpRemediatedKey, record.CoverUpRemediated ? 1 : 0) &&
                CompatiblePending(getInt, WelcomeDinnerKey, record.WelcomeDinnerHeld ? 1 : 0) &&
                CompatiblePending(getInt, TraveledFarKey, record.TaoJiTraveledFar ? 1 : 0) &&
                CompatiblePending(getInt, LetterStatusKey, (int)record.LetterStatus) &&
                CompatiblePending(getInt, MarketTicketKey, record.MarketTicketEnclosed ? 1 : 0) &&
                CompatiblePending(getInt, PlaneKeeperKey, (int)record.PlaneKeeper) &&
                CompatiblePending(getInt, PavilionRepairKey, (int)record.PavilionRepair) &&
                CompatiblePending(getInt, LivelihoodKey, (int)record.Livelihood);
        }

        public static bool TryRecord(ST06HomecomingRecord record)
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryRecord(
                record,
                key => variables.GetInt(key),
                (key, value) => variables.Set(key, value));
        }

        public static bool TryRecord(
            ST06HomecomingRecord record,
            Func<string, int> getInt,
            Action<string, int> setInt)
        {
            if (getInt == null || setInt == null || !CanRecord(record, getInt))
                return false;

            // Write primary chair resolution and letter status first so an
            // interrupted save locks out competing choices while allowing retries.
            setInt(ChairResolutionKey, (int)record.ChairResolution);
            setInt(LetterStatusKey, (int)record.LetterStatus);
            setInt(CoverUpRemediatedKey, record.CoverUpRemediated ? 1 : 0);
            setInt(WelcomeDinnerKey, record.WelcomeDinnerHeld ? 1 : 0);
            setInt(TraveledFarKey, record.TaoJiTraveledFar ? 1 : 0);
            setInt(MarketTicketKey, record.MarketTicketEnclosed ? 1 : 0);
            setInt(PlaneKeeperKey, (int)record.PlaneKeeper);
            setInt(PavilionRepairKey, (int)record.PavilionRepair);
            setInt(LivelihoodKey, (int)record.Livelihood);
            setInt(ConfirmedKey, 1);
            return true;
        }

        public static bool TryRead(out ST06HomecomingRecord? record)
        {
            record = null;
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryRead(key => variables.GetInt(key), out record);
        }

        public static bool TryRead(Func<string, int> getInt, out ST06HomecomingRecord? record)
        {
            record = null;
            if (getInt == null)
                return false;
            if (getInt(ConfirmedKey) != 1)
                return true;

            int rawChair = getInt(ChairResolutionKey);
            int rawRemediated = getInt(CoverUpRemediatedKey);
            int rawDinner = getInt(WelcomeDinnerKey);
            int rawTraveled = getInt(TraveledFarKey);
            int rawLetter = getInt(LetterStatusKey);
            int rawTicket = getInt(MarketTicketKey);
            int rawPlane = getInt(PlaneKeeperKey);
            int rawPavilion = getInt(PavilionRepairKey);
            int rawLivelihood = getInt(LivelihoodKey);

            if (!Enum.IsDefined(typeof(ST06ChairResolution), rawChair) ||
                !Enum.IsDefined(typeof(ST06LetterStatus), rawLetter) ||
                (rawRemediated != 0 && rawRemediated != 1) ||
                (rawDinner != 0 && rawDinner != 1) ||
                (rawTraveled != 0 && rawTraveled != 1) ||
                (rawTicket != 0 && rawTicket != 1) ||
                !Enum.IsDefined(typeof(ST06PlaneKeeper), rawPlane) ||
                !Enum.IsDefined(typeof(ST06PavilionRepair), rawPavilion) ||
                !Enum.IsDefined(typeof(ST06Livelihood), rawLivelihood))
                return true;

            var saved = new ST06HomecomingRecord(
                (ST06ChairResolution)rawChair,
                rawRemediated == 1,
                rawDinner == 1,
                rawTraveled == 1,
                (ST06LetterStatus)rawLetter,
                rawTicket == 1,
                (ST06PlaneKeeper)rawPlane,
                (ST06PavilionRepair)rawPavilion,
                (ST06Livelihood)rawLivelihood);
            if (IsValidRecord(saved, getInt))
                record = saved;
            return true;
        }

        public static bool TryResetForNewVoyage(Action<string, int> setInt)
        {
            if (setInt == null)
                return false;
            setInt(ConfirmedKey, 0);
            setInt(ChairResolutionKey, 0);
            setInt(CoverUpRemediatedKey, 0);
            setInt(WelcomeDinnerKey, 0);
            setInt(TraveledFarKey, 0);
            setInt(LetterStatusKey, 0);
            setInt(MarketTicketKey, 0);
            setInt(PlaneKeeperKey, 0);
            setInt(PavilionRepairKey, 0);
            setInt(LivelihoodKey, 0);
            return true;
        }

        private static bool IsValidRecord(ST06HomecomingRecord record, Func<string, int> getInt)
        {
            if (!Enum.IsDefined(typeof(ST06ChairResolution), record.ChairResolution) ||
                !Enum.IsDefined(typeof(ST06LetterStatus), record.LetterStatus) ||
                !Enum.IsDefined(typeof(ST06PlaneKeeper), record.PlaneKeeper) ||
                !Enum.IsDefined(typeof(ST06PavilionRepair), record.PavilionRepair) ||
                !Enum.IsDefined(typeof(ST06Livelihood), record.Livelihood))
                return false;

            // Once she has settled her work, only the traveling mender is
            // away from home; the other two stay in Qiaoxi.
            if (record.Livelihood != ST06Livelihood.NotDecided &&
                record.TaoJiTraveledFar != (record.Livelihood == ST06Livelihood.TravelingMender))
                return false;

            // The plane comes out of the cabinet the night of the supper.
            if (record.PlaneKeeper != ST06PlaneKeeper.NotDecided && !record.WelcomeDinnerHeld)
                return false;

            if (record.CoverUpRemediated &&
                record.ChairResolution != ST06ChairResolution.CoverUp)
                return false;

            if (record.MarketTicketEnclosed &&
                (!record.TaoJiTraveledFar || record.LetterStatus != ST06LetterStatus.Delivered))
                return false;

            if (!M07ExtractionFacts.TryReadReturnVoyage(
                    getInt, out M07ReturnVoyageOutcome returnVoyage) ||
                (returnVoyage != M07ReturnVoyageOutcome.PlayedWithTaoJiAtRudder &&
                 returnVoyage != M07ReturnVoyageOutcome.PlayedWithTaoJiOnReceiverVessel))
                return false;

            return true;
        }
    }
}
