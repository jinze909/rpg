using System;

namespace Rpg.Runtime
{
    /// <summary>
    /// CHARACTERS.md 祁雀·藏着的事: her ship is mortgaged to the harbor office
    /// on the ledger Han Qiao keeps, and she is the first pressed if you fall
    /// out with him. Derived from saved facts, never stored.
    /// </summary>
    public static class M09QiQueLoan
    {
        /// <summary>You asked in M02, or she told you over the M09 cargo run.</summary>
        public static bool Known(Func<string, int> getInt) =>
            getInt != null &&
            ((M02QiQueDebtFacts.TryRead(getInt, out bool asked) && asked) ||
             (TryTable(getInt, out M09BerthTableRecord table) && table.QiDebtDisclosedHere));

        /// <summary>She gave up a cargo run in M09, which meant paying late.</summary>
        public static bool PaidLate(Func<string, int> getInt) =>
            TryTable(getInt, out M09BerthTableRecord table) &&
            (table.Exchanges & M09BerthExchangeFlags.QiQueCargoVoyage) != 0;

        /// <summary>
        /// Han Qiao lost his post through what you published, and you know
        /// about the loan: whoever took over the ledger wrote to her first.
        /// </summary>
        public static bool CalledIn(Func<string, int> getInt) =>
            Known(getInt) &&
            M12BridgeTruthFacts.TryRead(getInt, out M12BridgeTruthRecord? m12) &&
            m12.HasValue && m12.Value.HanQiaoAlreadyOutOfOffice;

        private static bool TryTable(Func<string, int> getInt, out M09BerthTableRecord table)
        {
            table = default;
            if (!M09BerthTableFacts.TryRead(getInt, out M09BerthTableRecord? saved) || !saved.HasValue)
                return false;
            table = saved.Value;
            return true;
        }
    }
}
