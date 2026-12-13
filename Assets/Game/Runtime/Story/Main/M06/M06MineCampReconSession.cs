using System;

namespace Rpg.Runtime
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

        // M9: copy lives in tools/localization/strings/m06_recon.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        public static string FormatLeadTitle(M06MineCampLead lead, bool zh)
        {
            switch (lead)
            {
                case M06MineCampLead.EscortSchedule:
                    return Copy("m06.recon.title.escort_schedule", zh);
                case M06MineCampLead.GuardPatrol:
                    return Copy("m06.recon.title.guard_patrol", zh);
                case M06MineCampLead.SupplyLedger:
                    return Copy("m06.recon.title.supply_ledger", zh);
                case M06MineCampLead.MineTunnelAndPump:
                    return Copy("m06.recon.title.mine_tunnel_pump", zh);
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
                    return Copy("m06.recon.findings.escort_schedule", zh);
                case M06MineCampLead.GuardPatrol:
                    return Copy("m06.recon.findings.guard_patrol", zh);
                case M06MineCampLead.SupplyLedger:
                    return Copy("m06.recon.findings.supply_ledger", zh);
                case M06MineCampLead.MineTunnelAndPump:
                    return Copy("m06.recon.findings.mine_tunnel_pump", zh);
                default:
                    throw new ArgumentOutOfRangeException(nameof(lead));
            }
        }
    }
}
