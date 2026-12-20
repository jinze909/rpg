using System;

namespace Rpg.Runtime
{
    /// <summary>
    /// Authoritative ST-06 Tao Ji homecoming session: requires Tao Ji rescued
    /// in M07 and the return voyage recorded with her on the player vessel or the receiver vessel, tracks
    /// broken-chair resolution (preserving unremediated cover-up
    /// trust loss unless explicitly compensated), welcome dinner occurrence,
    /// and actual letter/ticket delivery state.
    /// </summary>
    public sealed class ST06TaoJiHomecomingSession
    {
        public ST06ChairResolution? ChairResolution { get; private set; }
        public bool CoverUpRemediated { get; private set; }
        public bool WelcomeDinnerHeld { get; private set; }
        public bool TaoJiTraveledFar { get; private set; }
        public ST06LetterStatus LetterStatus { get; private set; }
        public bool MarketTicketEnclosed { get; private set; }
        public ST06PlaneKeeper PlaneKeeper { get; private set; }
        public ST06PavilionRepair PavilionRepair { get; private set; }
        public ST06Livelihood Livelihood { get; private set; }
        public bool IsSettled { get; private set; }

        public bool HasUnremediatedCoverUpTrustLoss =>
            ChairResolution == ST06ChairResolution.CoverUp && !CoverUpRemediated;

        public static bool TryCreateFromSavedFacts(
            Func<string, int> getInt,
            out ST06TaoJiHomecomingSession session)
        {
            session = null;
            if (getInt == null)
                return false;
            if (!M07ExtractionFacts.TryReadReturnVoyage(
                    getInt, out M07ReturnVoyageOutcome returnVoyage) ||
                (returnVoyage != M07ReturnVoyageOutcome.PlayedWithTaoJiAtRudder &&
                 returnVoyage != M07ReturnVoyageOutcome.PlayedWithTaoJiOnReceiverVessel))
                return false;

            session = new ST06TaoJiHomecomingSession();
            return true;
        }

        public void ResolveBrokenChair(ST06ChairResolution resolution)
        {
            if (IsSettled)
                throw new InvalidOperationException("ST-06 homecoming is already settled.");
            if (!Enum.IsDefined(typeof(ST06ChairResolution), resolution))
                throw new ArgumentOutOfRangeException(nameof(resolution));

            ChairResolution = resolution;
            CoverUpRemediated = false;
        }

        public bool TryRemediateCoverUp()
        {
            if (IsSettled || ChairResolution != ST06ChairResolution.CoverUp || CoverUpRemediated)
                return false;
            CoverUpRemediated = true;
            return true;
        }

        public void RecordWelcomeDinner()
        {
            if (IsSettled)
                throw new InvalidOperationException("ST-06 homecoming is already settled.");
            WelcomeDinnerHeld = true;
        }

        /// <summary>
        /// 三·柜里的刨子: the night of the welcome supper, who keeps the plane.
        /// Decided once; only after the supper.
        /// </summary>
        public bool TryKeepPlane(ST06PlaneKeeper keeper)
        {
            if (IsSettled || !WelcomeDinnerHeld ||
                PlaneKeeper != ST06PlaneKeeper.NotDecided ||
                keeper == ST06PlaneKeeper.NotDecided ||
                !Enum.IsDefined(typeof(ST06PlaneKeeper), keeper))
                return false;
            PlaneKeeper = keeper;
            return true;
        }

        /// <summary>
        /// 五·渡亭: how the old ferry pavilion is repaired on market day.
        /// Decided once.
        /// </summary>
        public bool TryRepairPavilion(ST06PavilionRepair repair)
        {
            if (IsSettled || PavilionRepair != ST06PavilionRepair.NotDecided ||
                repair == ST06PavilionRepair.NotDecided ||
                !Enum.IsDefined(typeof(ST06PavilionRepair), repair))
                return false;
            PavilionRepair = repair;
            return true;
        }

        /// <summary>
        /// 六·回访: Tao Ji settles her own work and lodging after hearing
        /// what you think. Decided once. Only the traveling mender goes far
        /// and writes home; her letter reaches you before the epilogue, with
        /// a ticket back for the market if you were there on market day.
        /// </summary>
        public bool TryChooseLivelihood(ST06Livelihood livelihood)
        {
            if (IsSettled || Livelihood != ST06Livelihood.NotDecided ||
                livelihood == ST06Livelihood.NotDecided ||
                !Enum.IsDefined(typeof(ST06Livelihood), livelihood))
                return false;
            Livelihood = livelihood;
            bool traveled = livelihood == ST06Livelihood.TravelingMender;
            TaoJiTraveledFar = traveled;
            LetterStatus = traveled ? ST06LetterStatus.Delivered : ST06LetterStatus.NotSent;
            MarketTicketEnclosed = traveled && PavilionRepair != ST06PavilionRepair.NotDecided;
            return true;
        }

        public void SetPostReturnLetterProgress(
            bool taoJiTraveledFar,
            ST06LetterStatus letterStatus,
            bool marketTicketEnclosed)
        {
            if (IsSettled)
                throw new InvalidOperationException("ST-06 homecoming is already settled.");
            if (!Enum.IsDefined(typeof(ST06LetterStatus), letterStatus))
                throw new ArgumentOutOfRangeException(nameof(letterStatus));
            if (marketTicketEnclosed && (!taoJiTraveledFar || letterStatus != ST06LetterStatus.Delivered))
                throw new ArgumentException(
                    "Market ticket can only be enclosed when Tao Ji traveled far and the letter is delivered.");

            TaoJiTraveledFar = taoJiTraveledFar;
            LetterStatus = letterStatus;
            MarketTicketEnclosed = marketTicketEnclosed;
        }

        public bool TrySettle(Func<string, int> getInt, Action<string, int> setInt)
        {
            if (IsSettled || !ChairResolution.HasValue)
                return false;

            var record = new ST06HomecomingRecord(
                ChairResolution.Value,
                CoverUpRemediated,
                WelcomeDinnerHeld,
                TaoJiTraveledFar,
                LetterStatus,
                MarketTicketEnclosed,
                PlaneKeeper,
                PavilionRepair,
                Livelihood);

            if (!ST06TaoJiHomecomingFacts.TryRecord(record, getInt, setInt))
                return false;

            IsSettled = true;
            return true;
        }
    }
}
