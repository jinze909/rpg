using System;

namespace Rpg.Runtime
{
    /// <summary>
    /// The second-batch berth table's live inputs that come from saved facts
    /// (ReturnMidgameFlowContext.BaseBerths and PendingNames). Both fail
    /// closed to 0, so M09BerthTableHost does not open, unless the verified
    /// M07 extraction and its voyage home read back. Reads only; Makinom
    /// stays the single store and nothing here is saved.
    /// </summary>
    public static class M09WaitingList
    {
        /// <summary>
        /// The authored base list: twenty-three people who still want to go
        /// and are waiting. SCENE_SCRIPT_M09.md line 3 ("默认十八床、二十三人")
        /// and line 177 ("一·名单基数 | 默认案例 | ……二十三个待安排的名字；这是
        /// 基础案例"); STORY_OUTLINE.md line 243 (M09 "默认十八个铺位、二十三个
        /// 待安排的名字"). Who the 23 rows are is not authored yet. The same
        /// number as M09BerthTableFacts.DefaultPendingNames, defined once.
        /// </summary>
        public const int AuthoredBaseRows = M09BerthTableFacts.DefaultPendingNames;

        /// <summary>
        /// Lan Ruo, when RC-03 settled before the table with her queued for
        /// the next batch (SCENE_SCRIPT_M09.md line 192: roster cases closed
        /// before this boat leaves join this list, "rc03_baiji 同理").
        /// </summary>
        public const int LanRuoRows = 1;

        /// <summary>
        /// The berths this boat has before any exchange: the script's
        /// standard eighteen (M09BerthTableFacts.DefaultBaseBerths) less the
        /// berths the M07 route costs take (SCENE_SCRIPT_M09.md
        /// "二·上一章代价", amounts provisional, 暂定待 John 确认), or 0
        /// without the verified M07 record and voyage home.
        /// </summary>
        public static int DeriveBaseBerths(Func<string, int> read)
        {
            if (!HasVerifiedFirstBatch(read) ||
                !M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? m07) || !m07.HasValue)
                return 0;
            return Math.Max(1, M09BerthTableFacts.DefaultBaseBerths - RouteCostBerths(m07.Value.RouteCosts));
        }

        /// <summary>
        /// Provisional (2026-12-24, 暂定，待 John 确认): what each M07 route
        /// cost takes from this boat. Lost freight is owed cargo that rides
        /// in the hold this run (2 berths); the pier fight's wounded need a
        /// bunk to lie on (1 berth). The harbor supply debt, the pump
        /// overhaul and shift wages, and the switch to batched handover are
        /// paid in rations and money, not berths. The standard path (pump
        /// overhaul) keeps the script's eighteen.
        /// </summary>
        public static int RouteCostBerths(M07RouteCostFlags costs)
        {
            int berths = 0;
            if ((costs & M07RouteCostFlags.FreightCapacityLoss) != 0) berths += FreightLossBerths;
            if ((costs & M07RouteCostFlags.PierRepairAndInjuryCost) != 0) berths += WoundedBerths;
            return berths;
        }

        public const int FreightLossBerths = 2;
        public const int WoundedBerths = 1;

        /// <summary>
        /// The names waiting for the second batch. 0 (the table stays
        /// closed) without the verified M07 record and voyage home, or while
        /// an RC-03 record is torn or unreadable. Otherwise the authored
        /// base, plus Lan Ruo when RC-03 queued her for the next batch.
        ///
        /// M07's own choices add nothing here: the 23 already leave out the
        /// people M07 took off the island and those who chose to stay
        /// (SCENE_SCRIPT_M09.md line 31, "赤盐首批已经离岛的人，名单上没有；
        /// 自己愿意留在岛上的，也没有", and line 178), so Liang, Tao Ji and Yida
        /// add 0. The M07 route costs take berths and stores, not names
        /// (line 202, "二·上一章代价"), and add 0 too.
        /// </summary>
        public static int Derive(Func<string, int> read)
        {
            if (!HasVerifiedFirstBatch(read))
                return 0;
            if (!RC03BaijiMineFacts.TryRead(read, out RC03BaijiMineRecord? baiji))
                return 0;
            // A confirmed but unreadable RC-03 record cannot say whether
            // Lan Ruo is waiting: never guess her row.
            if (!baiji.HasValue && read(RC03BaijiMineFacts.ConfirmedKey) != 0)
                return 0;
            int rows = AuthoredBaseRows;
            if (baiji.HasValue && baiji.Value.LanRuoQueuedForNextBatch)
                rows += LanRuoRows;
            return rows;
        }

        /// <summary>
        /// Lan Ruo reached Linchao: the charter was amended, her row was on
        /// the confirmed berth table, and that table left nobody without a
        /// berth. A table that ran short does not say who stayed behind, and
        /// one settled before RC-03 never had her row, so both read false.
        /// </summary>
        public static bool LanRuoCameOver(Func<string, int> read) =>
            read != null &&
            RC03BaijiMineFacts.TryRead(read, out RC03BaijiMineRecord? baiji) && baiji.HasValue &&
            baiji.Value.Resolution == RC03Resolution.AmendCharterWithSuccessors &&
            M09BerthTableFacts.TryRead(read, out M09BerthTableRecord? table) && table.HasValue &&
            table.Value.PendingNames >= AuthoredBaseRows + LanRuoRows &&
            table.Value.RemainingUnassigned == 0;

        private static bool HasVerifiedFirstBatch(Func<string, int> read)
        {
            return read != null &&
                M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? m07) && m07.HasValue &&
                M07ExtractionFacts.TryReadReturnVoyage(read, out M07ReturnVoyageOutcome voyage) &&
                voyage != M07ReturnVoyageOutcome.NotPlayed;
        }
    }
}
