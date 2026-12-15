using System;

namespace Rpg.Runtime
{
    [Flags]
    public enum M02BridgeEvidence
    {
        None = 0,
        CleanCableCut = 1,
        FerrymanLog = 2,
        ThirdBellSignal = 4,
        WarReportDraft = 8
    }

    public enum M02EvidenceLocation
    {
        NotStarted,
        FerryWarehouse,
        HarborArchive,
        Finished
    }

    /// <summary>
    /// An optional M02 investigation. Each clue is distinct, can be missed,
    /// and can only be acquired at its authored location. Makinom remains
    /// responsible for persisting the actual facts when the host confirms them.
    /// These clues do not identify who ordered the bridge cut.
    /// </summary>
    public sealed class M02BridgeInquiry
    {
        public M02EvidenceLocation Location { get; private set; }
        public M02BridgeEvidence Found { get; private set; }
        public M02BridgeEvidence? LastExamined { get; private set; }

        public bool Has(M02BridgeEvidence clue)
        {
            ValidateSingleClue(clue);
            return (Found & clue) == clue;
        }

        public void Begin()
        {
            Require(M02EvidenceLocation.NotStarted);
            Location = M02EvidenceLocation.FerryWarehouse;
        }

        public bool Examine(M02BridgeEvidence clue)
        {
            ValidateSingleClue(clue);
            bool archive = clue == M02BridgeEvidence.WarReportDraft;
            Require(archive ? M02EvidenceLocation.HarborArchive : M02EvidenceLocation.FerryWarehouse);
            bool fresh = !Has(clue);
            Found |= clue;
            LastExamined = clue;
            return fresh;
        }

        public void LeaveWarehouse()
        {
            Require(M02EvidenceLocation.FerryWarehouse);
            LastExamined = null;
            Location = M02EvidenceLocation.HarborArchive;
        }

        public void LeaveArchive()
        {
            Require(M02EvidenceLocation.HarborArchive);
            LastExamined = null;
            Location = M02EvidenceLocation.Finished;
        }

        // Host persists/hands off observed evidence only when leaving the
        // archive. When that callback fails, restore HarborArchive and the
        // last examined clue so the player can safely retry finishing.
        public void LeaveArchive(Action<M02BridgeEvidence> recordWithHost)
        {
            if (recordWithHost == null)
                throw new ArgumentNullException(nameof(recordWithHost));
            M02EvidenceLocation beforeLocation = Location;
            M02BridgeEvidence? beforeExamined = LastExamined;
            LeaveArchive();
            try
            {
                recordWithHost(Found);
            }
            catch
            {
                Location = beforeLocation;
                LastExamined = beforeExamined;
                throw;
            }
        }

        public static void ValidateSingleClue(M02BridgeEvidence clue)
        {
            if (clue != M02BridgeEvidence.CleanCableCut &&
                clue != M02BridgeEvidence.FerrymanLog &&
                clue != M02BridgeEvidence.ThirdBellSignal &&
                clue != M02BridgeEvidence.WarReportDraft)
                throw new ArgumentOutOfRangeException(nameof(clue), clue,
                    "Each recorded bridge evidence item must be one authored clue.");
        }

        private void Require(M02EvidenceLocation expected)
        {
            if (Location != expected)
                throw new InvalidOperationException("M02 investigation is not at " + expected + ".");
        }
    }

    public static class M02BridgeInquiryCopy
    {
        // M9: copy lives in tools/localization/strings/m02_bridge_inquiry.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        public static string Intro(M02EvidenceLocation location, bool chinese)
        {
            switch (location)
            {
                case M02EvidenceLocation.FerryWarehouse:
                    return Copy("m02.bridge_inquiry.intro.ferry_warehouse", chinese);
                case M02EvidenceLocation.HarborArchive:
                    return Copy("m02.bridge_inquiry.intro.harbor_archive", chinese);
                case M02EvidenceLocation.Finished:
                    return Copy("m02.bridge_inquiry.intro.finished", chinese);
                default:
                    throw new InvalidOperationException("Begin the M02 bridge inquiry first.");
            }
        }

        public static string ClueText(M02BridgeEvidence clue, bool chinese)
        {
            M02BridgeInquiry.ValidateSingleClue(clue);
            switch (clue)
            {
                case M02BridgeEvidence.CleanCableCut:
                    return Copy("m02.bridge_inquiry.clue.clean_cable_cut", chinese);
                case M02BridgeEvidence.FerrymanLog:
                    return Copy("m02.bridge_inquiry.clue.ferryman_log", chinese);
                case M02BridgeEvidence.ThirdBellSignal:
                    return Copy("m02.bridge_inquiry.clue.third_bell_signal", chinese);
                case M02BridgeEvidence.WarReportDraft:
                    return Copy("m02.bridge_inquiry.clue.war_report_draft", chinese);
                default:
                    throw new ArgumentOutOfRangeException(nameof(clue), clue, null);
            }
        }
    }
}
