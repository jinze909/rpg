using System;
using System.Collections.Generic;

namespace Rpg.Runtime
{
    /// <summary>
    /// The six preparations as they stand on Qi Que's chart table
    /// (SCENE_SCRIPT_M13 二), read once from facts earlier chapters
    /// confirmed: what the player decided about Han Qiao's ledger, the roster
    /// cases, Ruiya, the supply contract, the allies' credentials and Aunt
    /// Jiang's account. Read-only, and it gates nothing: every preparation has
    /// a way through, only the way differs.
    /// </summary>
    public readonly struct M13PreparationTable
    {
        private const string Prefix = "m13.departure_risk.prep.";
        public const string IntroKey = Prefix + "intro";
        public const string BerthsKey = Prefix + "berths";
        public const string BerthsHanOutKey = Prefix + "berths_han_out";
        public const string BerthsHanEarlyKey = Prefix + "berths_han_early";
        public const string ContactsKey = Prefix + "contacts";
        public const string ContactsNoneKey = Prefix + "contacts_none";
        public const string PeopleKey = Prefix + "people";
        public const string PeopleRuiyaWaitingKey = Prefix + "people_ruiya_waiting";
        public const string SupplyKey = Prefix + "supply";
        public const string SupplyGapKey = Prefix + "supply_gap";
        public const string AlliesKey = Prefix + "allies";
        public const string AlliesHanOutKey = Prefix + "allies_han_out";
        public const string AlliesYiLeiAwayKey = Prefix + "allies_yi_lei_away";
        public const string AlliesNeitherKey = Prefix + "allies_neither";
        public const string AccountKey = Prefix + "account";
        public const string AccountOpenKey = Prefix + "account_open";
        public const string ClosingKey = Prefix + "closing";

        public M13PreparationTable(bool hanQiaoInOffice, bool yiLeiWithAuthority,
            bool supplyFullySigned, bool ruiyaRescued, bool anyCaseClosed, bool registrationEffective,
            bool berthsTradedInM10 = false)
        {
            HanQiaoInOffice = hanQiaoInOffice;
            YiLeiWithAuthority = yiLeiWithAuthority;
            SupplyFullySigned = supplyFullySigned;
            RuiyaRescued = ruiyaRescued;
            AnyCaseClosed = anyCaseClosed;
            RegistrationEffective = registrationEffective;
            BerthsTradedInM10 = berthsTradedInM10;
        }

        public bool HanQiaoInOffice { get; }
        public bool YiLeiWithAuthority { get; }
        public bool SupplyFullySigned { get; }
        public bool RuiyaRescued { get; }
        /// <summary>At least one roster case or regional story left a mark on the chart.</summary>
        public bool AnyCaseClosed { get; }
        /// <summary>The player's own registration was stamped in M02, so the instalments run.</summary>
        public bool RegistrationEffective { get; }
        /// <summary>M10 traded the battle-report draft for berths, which Han Qiao then set aside early.</summary>
        public bool BerthsTradedInM10 { get; }

        /// <summary>
        /// Null when the assembly or the bell-tower record is missing or torn:
        /// the table then says nothing item by item rather than guess.
        /// </summary>
        public static M13PreparationTable? Read(Func<string, int> getInt)
        {
            if (getInt == null ||
                !M10AssemblyFacts.TryRead(getInt, out M10AssemblyRecord? m10) || !m10.HasValue ||
                !M12BridgeTruthFacts.TryRead(getInt, out M12BridgeTruthRecord? m12) || !m12.HasValue)
                return null;
            return new M13PreparationTable(
                !m12.Value.HanQiaoAlreadyOutOfOffice,
                m12.Value.YiLeiPresentWithAuthority,
                !m10.Value.CarriesSupplyGapToM13,
                M09BerthTableFacts.ReadRuiyaOutcomeOrDeferred(getInt) == M09RuiyaOutcome.Rescued,
                ReadAnyCaseClosed(getInt),
                M02OfficialDockFacts.TryReadEffective(getInt, out bool effective) && effective,
                m10.Value.SecuredHanQiaoEarlyConcessions);
        }

        private static bool ReadAnyCaseClosed(Func<string, int> getInt) =>
            (RC01ChenYanFacts.TryRead(getInt, out RC01ChenYanRecord? rc01) && rc01.HasValue) ||
            (RC02ZhengYuanFacts.TryRead(getInt, out RC02ZhengYuanRecord? rc02) && rc02.HasValue) ||
            (RC03BaijiMineFacts.TryRead(getInt, out RC03BaijiMineRecord? rc03) && rc03.HasValue) ||
            (RC04DingYueReefFacts.TryRead(getInt, out RC04ReefRecord? rc04) && rc04.HasValue) ||
            (RC05ThirdSquadFacts.TryRead(getInt, out RC05ThirdSquadRecord? rc05) && rc05.HasValue) ||
            (ST01RegionalStoryFacts.TryRead(getInt, out ST01RegionalOutcome st01) &&
                (st01.Departure.HasValue || st01.Theater.HasValue)) ||
            (ST02RiverLanternsFacts.TryRead(getInt, out ST02RiverLanternsRecord? st02) && st02.HasValue) ||
            (ST03BathhouseFacts.TryRead(getInt, out ST03BathhouseRecord? st03) && st03.HasValue) ||
            (ST04EchoValleyFacts.TryRead(getInt, out ST04EchoValleyOutcome? st04) && st04.HasValue) ||
            (ST05TwoDoorsFacts.TryRead(getInt, out ST05TwoDoorsOutcome? st05) && st05.HasValue) ||
            (ST06TaoJiHomecomingFacts.TryRead(getInt, out ST06HomecomingRecord? st06) && st06.HasValue);

        /// <summary>The six items in script order, opened and closed by the table's own lines.</summary>
        public IReadOnlyList<string> LineKeys => new[]
        {
            IntroKey,
            !HanQiaoInOffice ? BerthsHanOutKey : BerthsTradedInM10 ? BerthsHanEarlyKey : BerthsKey,
            AnyCaseClosed ? ContactsKey : ContactsNoneKey,
            RuiyaRescued ? PeopleKey : PeopleRuiyaWaitingKey,
            SupplyFullySigned ? SupplyKey : SupplyGapKey,
            HanQiaoInOffice
                ? YiLeiWithAuthority ? AlliesKey : AlliesYiLeiAwayKey
                : YiLeiWithAuthority ? AlliesHanOutKey : AlliesNeitherKey,
            RegistrationEffective ? AccountKey : AccountOpenKey,
            ClosingKey
        };
    }
}
