using System;
using GamingIsLove.Makinom;

namespace Rpg.Runtime
{
    public enum M10RosterAccuracy
    {
        DelayedRequeued = 1,
        VerifiedFirstPass = 2
    }

    public enum M10BattleReportSource
    {
        CarriedFromM02 = 1,
        RetrievedFromHanArchive = 2
    }

    public enum M10HanLedgerUse
    {
        PublishDraft = 1,
        TradeForConcessions = 2,
        KeepConfidential = 3
    }

    public enum M10SupplyContractStatus
    {
        SignedFullCoverage = 1,
        PartialGapToM13 = 2
    }

    /// <summary>
    /// Roster-case records that the M10 hall lays on Yi Lei's table or shows
    /// at the witness bench (SCENE_SCRIPT_M10.md 一·补). Read-only: derived
    /// from each case's saved outcome, never persisted, never a bargaining chip.
    /// </summary>
    [Flags]
    public enum M10RosterEvidence
    {
        None = 0,
        RC01RestoredName = 1 << 0,
        RC01NewName = 1 << 1,
        RC03RevisedCharter = 1 << 2,
        RC04DingYueStatement = 1 << 3,
        RC05EmptyWitnessBench = 1 << 4,
        RC05CountedUnderLuJun = 1 << 5,
        OnYiLeisTable = RC01RestoredName | RC01NewName | RC03RevisedCharter | RC04DingYueStatement
    }

    /// <summary>
    /// Immutable M10 ("靖湾会盟") assembly outcome persisted in Makinom.
    /// Enforces SCENE_SCRIPT_M10.md v1.2:
    /// - Strictly gated on verified M09BerthTableFacts (second-batch arrival).
    /// - Records third world notice ("桥在我在"), three-record spelling
    ///   reconciliation (re-queueable without soft-lock), actual battle-report
    ///   copy retrieval before confronting Han Qiao, supply contract coverage,
    ///   and the Huilan Pass bell-tower seizure report.
    /// - Cross-checks live RC-02 (AllowByException leverage penalty) and RC-05
    ///   (CivilianPardon mountain-family supply coverage) so downstream M12/M13
    ///   never read forged leverage or phantom supply coverage.
    /// </summary>
    public readonly struct M10AssemblyRecord
    {
        public M10AssemblyRecord(
            bool worldNoticeThreeObserved,
            M10RosterAccuracy rosterAccuracy,
            M10BattleReportSource battleReportSource,
            M10HanLedgerUse hanLedgerUse,
            M10SupplyContractStatus supplyContract,
            bool leverageWeakenedByRC02,
            bool coversRC05MountainFamilies,
            bool bellTowerSeizureHeard)
        {
            WorldNoticeThreeObserved = worldNoticeThreeObserved;
            RosterAccuracy = rosterAccuracy;
            BattleReportSource = battleReportSource;
            HanLedgerUse = hanLedgerUse;
            SupplyContract = supplyContract;
            LeverageWeakenedByRC02 = leverageWeakenedByRC02;
            CoversRC05MountainFamilies = coversRC05MountainFamilies;
            BellTowerSeizureHeard = bellTowerSeizureHeard;
        }

        public bool WorldNoticeThreeObserved { get; }
        public M10RosterAccuracy RosterAccuracy { get; }
        public M10BattleReportSource BattleReportSource { get; }
        public M10HanLedgerUse HanLedgerUse { get; }
        public M10SupplyContractStatus SupplyContract { get; }
        public bool LeverageWeakenedByRC02 { get; }
        public bool CoversRC05MountainFamilies { get; }
        public bool BellTowerSeizureHeard { get; }

        public bool CarriesSupplyGapToM13 =>
            SupplyContract == M10SupplyContractStatus.PartialGapToM13;

        public bool ExposedHanQiaoPublicly =>
            HanLedgerUse == M10HanLedgerUse.PublishDraft;

        public bool SecuredHanQiaoEarlyConcessions =>
            HanLedgerUse == M10HanLedgerUse.TradeForConcessions;

        public bool OwesJiangShenExplanation =>
            HanLedgerUse == M10HanLedgerUse.KeepConfidential;
    }

    public static class M10AssemblyFacts
    {
        /// <summary>
        /// What the player did with Han Qiao's battle-report draft, for later
        /// chapters that show what came of it. Null without a confirmed M10.
        /// </summary>
        public static M10HanLedgerUse? ReadHanLedgerUse(Func<string, int> getInt) =>
            getInt != null && TryRead(getInt, out M10AssemblyRecord? saved) && saved.HasValue
                ? saved.Value.HanLedgerUse
                : (M10HanLedgerUse?)null;

        public const string ConfirmedKey = "rpg.story.m10.assembly-confirmed";
        public const string WorldNoticeThreeKey = "rpg.story.m10.world-notice-three";
        public const string RosterAccuracyKey = "rpg.story.m10.roster-accuracy";
        public const string BattleReportSourceKey = "rpg.story.m10.battle-report-source";
        public const string HanLedgerUseKey = "rpg.story.m10.han-ledger-use";
        public const string SupplyContractKey = "rpg.story.m10.supply-contract";
        public const string LeverageWeakenedRC02Key = "rpg.story.m10.leverage-weakened-rc02";
        public const string CoversRC05FamiliesKey = "rpg.story.m10.covers-rc05-families";
        public const string BellTowerSeizureKey = "rpg.story.m10.bell-tower-seizure-heard";

        // An unplayed roster case is valid; a torn or invalid confirmed case is
        // not an absence of leverage/supply needs. Do not let M10 write a
        // misleading assembly outcome when the relevant case cannot be read.
        public static bool TryEvaluateRC02LeveragePenalty(
            Func<string, int> getInt, out bool weakened)
        {
            weakened = false;
            if (getInt == null ||
                !RC02ZhengYuanFacts.TryRead(getInt, out RC02ZhengYuanRecord? rc02))
                return false;
            if (!rc02.HasValue)
                return getInt(RC02ZhengYuanFacts.ConfirmedKey) == 0;

            weakened = rc02.Value.WeakensNegotiationCard;
            return true;
        }

        public static bool TryEvaluateRC05SupplyNeed(
            Func<string, int> getInt, out bool needed)
        {
            needed = false;
            if (getInt == null ||
                !RC05ThirdSquadFacts.TryRead(getInt, out RC05ThirdSquadRecord? rc05))
                return false;
            if (!rc05.HasValue)
                return getInt(RC05ThirdSquadFacts.ConfirmedKey) == 0;

            needed = rc05.Value.NeedsM10SupplyContract;
            return true;
        }

        /// <summary>
        /// Which roster-case records the hall shows. Each case is read only
        /// through its own TryRead; an unreadable, torn or absent record
        /// counts as not done and shows nothing. Kept-dead (RC-01), the two
        /// uncharted Baiji outcomes, the beast kills, the beacon and the
        /// pardon add no line here.
        /// </summary>
        public static M10RosterEvidence ReadRosterEvidence(Func<string, int> getInt)
        {
            var evidence = M10RosterEvidence.None;
            if (getInt == null)
                return evidence;

            if (RC01ChenYanFacts.TryRead(getInt, out RC01ChenYanRecord? rc01) && rc01.HasValue)
            {
                if (rc01.Value.Outcome == RC01ChenYanOutcome.RestoreLivingName)
                    evidence |= M10RosterEvidence.RC01RestoredName;
                else if (rc01.Value.Outcome == RC01ChenYanOutcome.IssueNewReturneeName)
                    evidence |= M10RosterEvidence.RC01NewName;
            }
            if (RC03BaijiMineFacts.TryRead(getInt, out RC03BaijiMineRecord? rc03) && rc03.HasValue &&
                rc03.Value.Resolution == RC03Resolution.AmendCharterWithSuccessors)
                evidence |= M10RosterEvidence.RC03RevisedCharter;
            if (RC04DingYueReefFacts.TryRead(getInt, out RC04ReefRecord? rc04) && rc04.HasValue &&
                rc04.Value.Resolution == RC04Resolution.BringDingYueBack)
                evidence |= M10RosterEvidence.RC04DingYueStatement;
            if (RC05ThirdSquadFacts.TryRead(getInt, out RC05ThirdSquadRecord? rc05) && rc05.HasValue)
            {
                if (rc05.Value.Resolution == RC05Resolution.ContinueSmuggling)
                    evidence |= M10RosterEvidence.RC05EmptyWitnessBench;
                else if (rc05.Value.Resolution == RC05Resolution.EnlistUnderLuJun)
                    evidence |= M10RosterEvidence.RC05CountedUnderLuJun;
            }
            return evidence;
        }

        public static bool EvaluateRC02LeveragePenalty(Func<string, int> getInt)
        {
            return TryEvaluateRC02LeveragePenalty(getInt, out bool weakened) &&
                weakened;
        }

        public static bool EvaluateRC05SupplyNeed(Func<string, int> getInt)
        {
            return TryEvaluateRC05SupplyNeed(getInt, out bool needed) && needed;
        }

        public static bool IsValidRecord(M10AssemblyRecord record, Func<string, int> getInt)
        {
            if (getInt == null ||
                !record.WorldNoticeThreeObserved ||
                !record.BellTowerSeizureHeard ||
                !Enum.IsDefined(typeof(M10RosterAccuracy), record.RosterAccuracy) ||
                !Enum.IsDefined(typeof(M10BattleReportSource), record.BattleReportSource) ||
                !Enum.IsDefined(typeof(M10HanLedgerUse), record.HanLedgerUse) ||
                !Enum.IsDefined(typeof(M10SupplyContractStatus), record.SupplyContract))
                return false;

            if (!M09BerthTableFacts.TryRead(getInt, out M09BerthTableRecord? m09) ||
                !m09.HasValue)
                return false;

            if (!TryEvaluateRC02LeveragePenalty(getInt, out bool expectedWeakened) ||
                record.LeverageWeakenedByRC02 != expectedWeakened)
                return false;

            if (!TryEvaluateRC05SupplyNeed(getInt, out bool supplyNeeded))
                return false;
            bool expectedCoversRC05 = supplyNeeded &&
                record.SupplyContract == M10SupplyContractStatus.SignedFullCoverage;
            if (record.CoversRC05MountainFamilies != expectedCoversRC05)
                return false;

            return true;
        }

        public static bool HasAnyPersistedFacts(Func<string, int> getInt)
        {
            return getInt == null ||
                getInt(ConfirmedKey) != 0 ||
                getInt(WorldNoticeThreeKey) != 0 ||
                getInt(RosterAccuracyKey) != 0 ||
                getInt(BattleReportSourceKey) != 0 ||
                getInt(HanLedgerUseKey) != 0 ||
                getInt(SupplyContractKey) != 0 ||
                getInt(LeverageWeakenedRC02Key) != 0 ||
                getInt(CoversRC05FamiliesKey) != 0 ||
                getInt(BellTowerSeizureKey) != 0;
        }

        public static bool HasOrphanedDownstreamFacts(Func<string, int> getInt)
        {
            return getInt == null ||
                M11ReverseRescueFacts.HasAnyPersistedFacts(getInt) ||
                M11ReverseRescueFacts.HasOrphanedDownstreamFacts(getInt);
        }

        private static bool CompatiblePending(Func<string, int> getInt, string key, int expected)
        {
            int raw = getInt(key);
            return raw == 0 || raw == expected;
        }

        public static bool CanRecord(M10AssemblyRecord record, Func<string, int> getInt)
        {
            return getInt != null &&
                getInt(ConfirmedKey) == 0 &&
                !HasOrphanedDownstreamFacts(getInt) &&
                IsValidRecord(record, getInt) &&
                CompatiblePending(getInt, WorldNoticeThreeKey, record.WorldNoticeThreeObserved ? 1 : 0) &&
                CompatiblePending(getInt, RosterAccuracyKey, (int)record.RosterAccuracy) &&
                CompatiblePending(getInt, BattleReportSourceKey, (int)record.BattleReportSource) &&
                CompatiblePending(getInt, HanLedgerUseKey, (int)record.HanLedgerUse) &&
                CompatiblePending(getInt, SupplyContractKey, (int)record.SupplyContract) &&
                CompatiblePending(getInt, LeverageWeakenedRC02Key, record.LeverageWeakenedByRC02 ? 1 : 0) &&
                CompatiblePending(getInt, CoversRC05FamiliesKey, record.CoversRC05MountainFamilies ? 1 : 0) &&
                CompatiblePending(getInt, BellTowerSeizureKey, record.BellTowerSeizureHeard ? 1 : 0);
        }

        public static bool TryRecord(M10AssemblyRecord record)
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryRecord(
                record,
                key => variables.GetInt(key),
                (key, value) => variables.Set(key, value));
        }

        public static bool TryRecord(
            M10AssemblyRecord record,
            Func<string, int> getInt,
            Action<string, int> setInt)
        {
            if (getInt == null || setInt == null || !CanRecord(record, getInt))
                return false;

            // Write primary assembly decisions first so an interrupted commit
            // locks out competing choices while allowing identical retries.
            setInt(HanLedgerUseKey, (int)record.HanLedgerUse);
            setInt(SupplyContractKey, (int)record.SupplyContract);
            setInt(RosterAccuracyKey, (int)record.RosterAccuracy);
            setInt(BattleReportSourceKey, (int)record.BattleReportSource);
            setInt(WorldNoticeThreeKey, record.WorldNoticeThreeObserved ? 1 : 0);
            setInt(LeverageWeakenedRC02Key, record.LeverageWeakenedByRC02 ? 1 : 0);
            setInt(CoversRC05FamiliesKey, record.CoversRC05MountainFamilies ? 1 : 0);
            setInt(BellTowerSeizureKey, record.BellTowerSeizureHeard ? 1 : 0);
            setInt(ConfirmedKey, 1);
            return true;
        }

        public static bool TryRead(out M10AssemblyRecord? record)
        {
            record = null;
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryRead(key => variables.GetInt(key), out record);
        }

        public static bool TryRead(Func<string, int> getInt, out M10AssemblyRecord? record)
        {
            record = null;
            if (getInt == null)
                return false;
            if (getInt(ConfirmedKey) != 1)
                return true;

            int rawNotice = getInt(WorldNoticeThreeKey);
            int rawRoster = getInt(RosterAccuracyKey);
            int rawReportSource = getInt(BattleReportSourceKey);
            int rawHanUse = getInt(HanLedgerUseKey);
            int rawSupply = getInt(SupplyContractKey);
            int rawWeakened = getInt(LeverageWeakenedRC02Key);
            int rawCoversRC05 = getInt(CoversRC05FamiliesKey);
            int rawBellTower = getInt(BellTowerSeizureKey);

            if ((rawNotice != 0 && rawNotice != 1) ||
                !Enum.IsDefined(typeof(M10RosterAccuracy), rawRoster) ||
                !Enum.IsDefined(typeof(M10BattleReportSource), rawReportSource) ||
                !Enum.IsDefined(typeof(M10HanLedgerUse), rawHanUse) ||
                !Enum.IsDefined(typeof(M10SupplyContractStatus), rawSupply) ||
                (rawWeakened != 0 && rawWeakened != 1) ||
                (rawCoversRC05 != 0 && rawCoversRC05 != 1) ||
                (rawBellTower != 0 && rawBellTower != 1))
                return true;

            var saved = new M10AssemblyRecord(
                rawNotice == 1,
                (M10RosterAccuracy)rawRoster,
                (M10BattleReportSource)rawReportSource,
                (M10HanLedgerUse)rawHanUse,
                (M10SupplyContractStatus)rawSupply,
                rawWeakened == 1,
                rawCoversRC05 == 1,
                rawBellTower == 1);

            if (IsValidRecord(saved, getInt))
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
            setInt(WorldNoticeThreeKey, 0);
            setInt(RosterAccuracyKey, 0);
            setInt(BattleReportSourceKey, 0);
            setInt(HanLedgerUseKey, 0);
            setInt(SupplyContractKey, 0);
            setInt(LeverageWeakenedRC02Key, 0);
            setInt(CoversRC05FamiliesKey, 0);
            setInt(BellTowerSeizureKey, 0);
            return true;
        }
    }
}
