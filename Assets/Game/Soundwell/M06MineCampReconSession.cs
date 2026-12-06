using System;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Tracks player inspection of the four M06 mine-camp leads (押运、看守、
    /// 物资账、矿道与主泵) that inform the rescue plan decision. Persists every
    /// observed lead to Makinom before reporting it as complete.
    /// </summary>
    public sealed class M06MineCampReconSession
    {
        // A map dialogue can remain open across a new voyage. The same
        // landing numbers on two confirmed arrivals do not mean the same
        // inspection happened. M05 is the sole owner of this identity.
        private readonly int arrivalSequence;
        public int ObservedMask { get; private set; }
        public int ObservedCount => M06MineCampReconFacts.CountObserved(ObservedMask);
        public bool AllLeadsObserved => ObservedMask == M06MineCampReconFacts.AllLeadsMask;

        private M06MineCampReconSession(int observedMask, int arrivalSequence)
        {
            ObservedMask = observedMask;
            this.arrivalSequence = arrivalSequence;
        }

        public static bool TryLoad(Func<string, int> getInt, out M06MineCampReconSession session)
        {
            session = null;
            if (getInt == null)
                return false;
            if (!M05LandingFacts.TryRead(getInt, out M05LandingReport? landing) ||
                !landing.HasValue)
                return false;
            if (!M06MineCampReconFacts.TryRead(getInt, out int mask))
                return false;

            session = new M06MineCampReconSession(
                mask, getInt(M05LandingFacts.ArrivalSequenceKey));
            return true;
        }

        public bool IsLeadObserved(M06MineCampLead lead)
        {
            return M06MineCampReconFacts.Contains(ObservedMask, lead);
        }

        public bool TryInspectLead(
            M06MineCampLead lead,
            Func<string, int> getInt,
            Action<string, int> setInt)
        {
            if (IsLeadObserved(lead) || getInt == null ||
                !M05LandingFacts.TryRead(getInt, out M05LandingReport? landing) ||
                !landing.HasValue ||
                getInt(M05LandingFacts.ArrivalSequenceKey) != arrivalSequence)
                return false;

            if (!M06MineCampReconFacts.TryRecord(lead, getInt, setInt))
                return false;

            if (!M06MineCampReconFacts.TryRead(getInt, out int refreshed))
                return false;

            ObservedMask = refreshed;
            return true;
        }

        public static string FormatLeadTitle(M06MineCampLead lead, bool zh)
        {
            switch (lead)
            {
                case M06MineCampLead.EscortSchedule:
                    return zh ? "押运处" : "Escort Checkpost";
                case M06MineCampLead.GuardPatrol:
                    return zh ? "看守与巡逻艇" : "Guards & Patrol Boat";
                case M06MineCampLead.SupplyLedger:
                    return zh ? "物资账与盐箱" : "Supply Ledger & Salt Crates";
                case M06MineCampLead.MineTunnelAndPump:
                    return zh ? "矿道与主排水泵" : "Mine Tunnels & Main Drainage Pump";
                default:
                    throw new ArgumentOutOfRangeException(nameof(lead));
            }
        }

        // What the camp shows you, and what the people who know it say.
        public static string FormatLeadFindings(M06MineCampLead lead, bool zh)
        {
            switch (lead)
            {
                case M06MineCampLead.EscortSchedule:
                    return zh
                        ? "押运处的木板上钉着下一班的押运时刻，旁边一张公文：监察登岛核验，可分批放行。\n押运处的老兵：“伊蕾那份副本要是递得上去，人能一批一批合法地走。就是慢。船在港里多停一天，补给的账就多滚一天。”"
                        : "The next escort times are nailed to a board at the checkpost. Beside them hangs a notice: inspection landing, release in batches. An old guard keeps the checkpost.\nThe old guard: \"If Yi Lei's copy gets through, people walk out legally, one batch at a time. Slow, though. Every day the boat sits in harbor, the supply bill grows.\"";
                case M06MineCampLead.GuardPatrol:
                    return zh
                        ? "你蹲在盐堆后面数。巡逻艇的灯贴着水面扫过石堤，扫过栈桥，又扫回来。\n煎鱼的老头（压低嗓子）：“二十分钟一趟，准得很。东头那个看守爱吃我的鱼。”\n老头：“真要硬抢栈桥，先把不打仗的人藏好。码头打烂了，可是要人修的。”"
                        : "You crouch behind a salt heap and count. The patrol boat's lamp skims the water, sweeps the breakwater and the pier, then swings back. An old man frying fish beside you keeps his voice low.\nThe old man: \"Every 20 minutes, regular as a bell. The guard on the east end likes my fish.\"\nThe old man: \"If you mean to take the pier by force, hide the ones who don't fight first. And a wrecked dock needs someone to fix it.\"";
                case M06MineCampLead.SupplyLedger:
                    return zh
                        ? "物资账一页一页翻过去：口粮单价，损耗，盐箱的装运单。夜里的货单从来没人细看。\n一个瘦小的少年：“盐箱我钻过，能藏一个人，腿得蜷着。”\n押运处的老兵：“货给人让了位，这一趟的运费就没了。好处是主泵不用停。”"
                        : "You leaf through the supply ledger: ration prices, losses, salt-crate shipping slips. Nobody ever checks the night manifests closely.\nA skinny boy: \"I've been inside a salt crate. One person fits, if you keep your knees up.\"\nThe old guard: \"Give the cargo space to people and this run's freight money is gone. But the main pump keeps running.\"";
                case M06MineCampLead.MineTunnelAndPump:
                    return zh
                        ? "你们沿着矿道往下走，脚下的水越来越深。一个瘦小的少年指着一段石壁说，这儿夜里漏水。\n一个泵工：“主泵要是没准备就停，下层五百人，三天水漫。真要停，得先把人引到上层，教会接手的人，接通手摇备用泵。那样才能停三个小时。”"
                        : "You follow the tunnel down, the water deeper at every step. A skinny boy points at a stretch of rock: it leaks here at night.\nA pump hand: \"Stop the main pump unprepared and in three days the water's over the five hundred below. If we stop it, everyone goes up first, someone learns to run it, and the hand pumps get hooked up. Then it can stand still for three hours.\"";
                default:
                    throw new ArgumentOutOfRangeException(nameof(lead));
            }
        }
    }
}
