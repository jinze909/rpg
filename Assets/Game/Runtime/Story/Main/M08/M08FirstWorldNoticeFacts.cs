using System;
using GamingIsLove.Makinom;

namespace Rpg.Runtime
{
    /// <summary>
    /// How Shen Li and the player divide the next run (SCENE_SCRIPT_M08.md
    /// section four, "四·分工", writes shen_relation). Saved beside the first
    /// world notice in M08FirstWorldNoticeFacts.ShenDivisionKey.
    /// The script's single shen_relation is stored as two keys: the dock
    /// reply (M08DockTruthFacts.ShenRelationResponseKey) and this division.
    /// </summary>
    public enum M08ShenDivision
    {
        Unset = 0,
        /// <summary>The standard path: "这一趟，我还跟你走。" She is at the M09 table.</summary>
        ContinueTogether = 1,
        /// <summary>She goes her own way (provisional trigger: the M08 evening, after a forced M07 boarding).</summary>
        SplitPaths = 2
    }

    /// <summary>
    /// First of the three chapter world notices: Huilan Pass's new transit
    /// tax. The five roster cases become AVAILABLE to investigate only
    /// when this actual morning notice has been read and the verified M07
    /// rescue roster exists. Availability is never case completion, berth
    /// assignment, successful mediation, or an M09/M10 notice.
    /// </summary>
    public static class M08FirstWorldNoticeFacts
    {
        public const string ConfirmedKey = "rpg.story.m08.huilan-tax-notice-read";
        /// <summary>
        /// Shen Li's division of the next run (M08ShenDivision), decided at
        /// the table the evening before the notice and written with it.
        /// </summary>
        public const string ShenDivisionKey = "rpg.story.m08.shen-division";
        /// <summary>
        /// The script's standard path (SCENE_SCRIPT_M08.md "四·分工 | 标准路径：
        /// 继续同船"). She splits up only on the evening page, after the M07
        /// forced boarding, when you answer her question about Uncle Liang
        /// by keeping him aboard (provisional, 暂定待 John 确认).
        /// </summary>
        public const M08ShenDivision DivisionOnNotice = M08ShenDivision.ContinueTogether;
        public const int FirstCase = 1;
        public const int LastCase = 5;

        public static bool HasOrphanedRosterCaseFacts(Func<string, int> getInt)
        {
            return getInt == null ||
                getInt(RC01ChenYanFacts.ConfirmedKey) != 0 ||
                getInt(RC01ChenYanFacts.PendingSignatureKey) != 0 ||
                getInt(RC01ChenYanFacts.CluesMaskKey) != 0 ||
                getInt(RC01ChenYanFacts.TalkOrderKey) != 0 ||
                getInt(RC01ChenYanFacts.OutcomeKey) != 0 ||
                getInt(RC01ChenYanFacts.LinSuNoteKey) != 0 ||
                getInt(RC02ZhengYuanFacts.ConfirmedKey) != 0 ||
                getInt(RC02ZhengYuanFacts.PendingSignatureKey) != 0 ||
                getInt(RC02ZhengYuanFacts.ChecksMaskKey) != 0 ||
                getInt(RC02ZhengYuanFacts.RoofConfessionKey) != 0 ||
                getInt(RC02ZhengYuanFacts.ResolutionKey) != 0 ||
                getInt(RC02ZhengYuanFacts.MotherCalledKey) != 0 ||
                getInt(RC02ZhengYuanFacts.ShiLengConsentedKey) != 0 ||
                getInt(RC02ZhengYuanFacts.RealZhengYuanFoundKey) != 0 ||
                getInt(RC03BaijiMineFacts.ConfirmedKey) != 0 ||
                getInt(RC03BaijiMineFacts.PendingSignatureKey) != 0 ||
                getInt(RC03BaijiMineFacts.VisitsMaskKey) != 0 ||
                getInt(RC03BaijiMineFacts.ResolutionKey) != 0 ||
                getInt(RC03BaijiMineFacts.PumpDiagramKey) != 0 ||
                getInt(RC03BaijiMineFacts.SuccessorTrainingKey) != 0 ||
                getInt(RC03BaijiMineFacts.LanRuoStayConsentKey) != 0 ||
                getInt(RC03BaijiMineFacts.ChairmanLuoNoteKey) != 0 ||
                getInt(RC04DingYueReefFacts.ConfirmedKey) != 0 ||
                getInt(RC04DingYueReefFacts.PendingSignatureKey) != 0 ||
                getInt(RC04DingYueReefFacts.RoundsCompletedKey) != 0 ||
                getInt(RC04DingYueReefFacts.AyuanSongUsedKey) != 0 ||
                getInt(RC04DingYueReefFacts.ResolutionKey) != 0 ||
                getInt(RC04DingYueReefFacts.DecoyPreparedKey) != 0 ||
                getInt(RC05ThirdSquadFacts.ConfirmedKey) != 0 ||
                getInt(RC05ThirdSquadFacts.PendingSignatureKey) != 0 ||
                getInt(RC05ThirdSquadFacts.TrialDeliveryKey) != 0 ||
                getInt(RC05ThirdSquadFacts.ResolutionKey) != 0 ||
                getInt(RC05ThirdSquadFacts.SkirmishKey) != 0 ||
                getInt(RC05ThirdSquadFacts.RealZhengYuanVerifiedKey) != 0 ||
                getInt(RC05ThirdSquadFacts.OldWomanStoneMentionedKey) != 0;
        }

        /// <summary>
        /// True when a saved division cannot belong to a notice still to be
        /// confirmed: anything but unset or the value this notice writes. The
        /// division is written first, so an interrupted confirmation leaves
        /// exactly DivisionOnNotice, which the retry writes again.
        /// </summary>
        public static bool HasIncompatibleShenDivision(Func<string, int> getInt)
        {
            if (getInt == null)
                return true;
            int raw = getInt(ShenDivisionKey);
            if (raw == 0 || raw == (int)M08ShenDivision.ContinueTogether)
                return false;
            // A split stands only where its trigger does: Uncle Liang forced aboard in M07.
            return raw != (int)M08ShenDivision.SplitPaths || !SplitPossible(getInt);
        }

        /// <summary>
        /// Provisional (暂定，待 John 确认): Shen Li can go her own way only
        /// after the M07 roll call forced Uncle Liang aboard over her
        /// objection (survivor_liang = 被强带, SCENE_SCRIPT_M08 四·梁伯).
        /// </summary>
        public static bool SplitPossible(Func<string, int> getInt) =>
            getInt != null &&
            M07ExtractionFacts.TryRead(getInt, out M07ExtractionRecord? m07) && m07.HasValue &&
            m07.Value.LiangChoice == M07LiangChoice.ForcedToBoard;

        /// <summary>
        /// A division already written for this notice by an interrupted
        /// confirmation (written first, before the notice): the retry must
        /// show and record that same division. Unset when none is saved.
        /// </summary>
        public static M08ShenDivision PendingDivision(Func<string, int> getInt)
        {
            if (getInt == null)
                return M08ShenDivision.Unset;
            switch (getInt(ShenDivisionKey))
            {
                case (int)M08ShenDivision.ContinueTogether: return M08ShenDivision.ContinueTogether;
                case (int)M08ShenDivision.SplitPaths: return M08ShenDivision.SplitPaths;
                default: return M08ShenDivision.Unset;
            }
        }

        /// <summary>
        /// A division without a valid confirmed notice is orphaned: it is
        /// never read (TryReadShenDivision fails closed), and any division
        /// value also blocks a fresh M08 deposit or M07 extraction
        /// (M08WorkshopDepositFacts.HasOrphanedDownstreamFacts).
        /// </summary>
        public static bool HasOrphanedShenDivision(Func<string, int> getInt)
        {
            if (getInt == null)
                return true;
            if (getInt(ShenDivisionKey) == 0)
                return false;
            return !TryRead(getInt, out bool seen) || !seen;
        }

        /// <summary>
        /// Shen Li's division as the M09 table and later readers see it.
        /// False (fail closed: the table does not open) without a valid
        /// confirmed notice or for an unknown value.
        ///
        /// Legacy rule: saves whose notice was confirmed before this key
        /// existed hold 0. Their notice could only ever have been the
        /// standard path, so 0 beside a valid confirmed notice always reads
        /// as ContinueTogether, before and after the M09 table (its lost-ack
        /// recovery and later chapters read the same answer). This is a
        /// read-time default only; nothing writes the key back.
        /// </summary>
        public static bool TryReadShenDivision(Func<string, int> getInt, out M08ShenDivision division)
        {
            division = M08ShenDivision.Unset;
            if (getInt == null || !TryRead(getInt, out bool seen) || !seen)
                return false;
            switch (getInt(ShenDivisionKey))
            {
                case (int)M08ShenDivision.ContinueTogether:
                    division = M08ShenDivision.ContinueTogether;
                    return true;
                case (int)M08ShenDivision.SplitPaths:
                    division = M08ShenDivision.SplitPaths;
                    return true;
                case 0:
                    division = M08ShenDivision.ContinueTogether;
                    return true;
                default:
                    return false;
            }
        }

        public static bool TryRead(out bool seen)
        {
            seen = false;
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryRead(key => variables.GetInt(key), out seen);
        }

        public static bool TryRead(Func<string, int> getInt, out bool seen)
        {
            seen = false;
            if (getInt == null)
                return false;
            if (getInt(ConfirmedKey) != 1)
                return true;
            if (!M08WorkshopDepositFacts.TryRead(getInt, out bool paid) || !paid)
                return true;
            seen = true;
            return true;
        }

        public static bool TryRecord(bool realDaybreakObserved)
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryRecord(realDaybreakObserved,
                key => variables.GetInt(key),
                (key, value) => variables.Set(key, value));
        }

        public static bool TryRecord(
            bool realDaybreakObserved,
            Func<string, int> getInt,
            Action<string, int> setInt,
            M08ShenDivision division = DivisionOnNotice)
        {
            if (division != M08ShenDivision.ContinueTogether && division != M08ShenDivision.SplitPaths)
                return false;
            if (division == M08ShenDivision.SplitPaths && !SplitPossible(getInt))
                return false;
            if (getInt != null && getInt(ShenDivisionKey) != 0 &&
                getInt(ShenDivisionKey) != (int)division)
                return false;
            if (!realDaybreakObserved || getInt == null || setInt == null ||
                getInt(ConfirmedKey) != 0 ||
                HasOrphanedRosterCaseFacts(getInt) ||
                HasIncompatibleShenDivision(getInt))
                return false;

            if (!M08WorkshopDepositFacts.TryRead(getInt, out bool paid) || !paid)
                return false;

            // Shen Li's division is settled the evening before the notice
            // (SCENE_SCRIPT_M08.md section four): written first, so the
            // confirmed notice never stands without it.
            setInt(ShenDivisionKey, (int)division);
            // Only the M08 Huilan toll notice is recorded. Never create
            // the later ship-requisition or conscription notices here.
            setInt(ConfirmedKey, 1);
            return true;
        }

        public static bool TryCaseAvailable(
            int caseNumber, Func<string, int> getInt, out bool available)
        {
            available = false;
            if (caseNumber < FirstCase || caseNumber > LastCase || getInt == null)
                return false;

            if (!TryRead(getInt, out bool noticeRead) || !noticeRead)
                return true;

            if (!M07ExtractionFacts.TryRead(getInt, out M07ExtractionRecord? roster) ||
                !roster.HasValue)
                return true;

            available = true;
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
            if (setInt == null) return false;
            setInt(ConfirmedKey, 0);
            setInt(ShenDivisionKey, 0);
            return true;
        }
    }
}
