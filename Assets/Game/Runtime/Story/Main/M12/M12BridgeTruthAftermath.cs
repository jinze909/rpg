using System;
using System.Collections.Generic;

namespace Rpg.Runtime
{
    // SCENE_SCRIPT_M12 三, after the choice: the bell-tower host closes its
    // panel the moment the disclosure is saved, so what the people at the
    // table did next is read on the first page of the boatyard card instead.
    // Built from the saved M12 record only: Yi Lei dates the blank ledger only
    // when she was there with authority, Shen Li goes back to the boat only if
    // she came in, and Aunt Jiang's hand lets go of her apron only when she
    // came in person. Those reactions follow the willing-knowers ledger (the
    // script's standard path); every disclosure ends on the same dawn.
    public static class M12BridgeTruthAftermath
    {
        public const string YiLeiDatesTheLedgerKey = "m12.bridge_truth.ledger.yi_lei_dates";
        public const string HanBorrowsAPenKey = "m12.bridge_truth.ledger.han_pen";
        public const string ShenLiGoesBackKey = "m12.bridge_truth.ledger.shen_back_to_boat";
        public const string JiangLetsGoKey = "m12.bridge_truth.ledger.jiang_apron";
        public const string DawnKey = "m12.bridge_truth.dawn.body";

        /// <summary>The body keys, joined by the card's separator.</summary>
        public static string BodyKeys(Func<string, int> read)
        {
            var keys = new List<string>();
            if (read != null && M12BridgeTruthFacts.TryRead(read, out M12BridgeTruthRecord? saved) &&
                saved.HasValue && saved.Value.Disclosure == M12TruthDisclosure.WillingKnowersLedger)
            {
                M12BridgeTruthRecord record = saved.Value;
                keys.Add(record.YiLeiPresentWithAuthority ? YiLeiDatesTheLedgerKey : HanBorrowsAPenKey);
                if (record.ShenLiParticipating)
                    keys.Add(ShenLiGoesBackKey);
                if (record.JiangShenPresence == M12JiangShenPresence.InPerson)
                    keys.Add(JiangLetsGoKey);
            }
            keys.Add(DawnKey);
            return string.Join(RpgStoryChoiceCardView.BodyKeySeparator.ToString(), keys);
        }
    }
}
