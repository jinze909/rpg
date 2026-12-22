using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M12 三, after the choice: the reactions at the table follow
    /// the willing-knowers ledger and who was actually there; every choice
    /// ends on the same dawn. The bell-tower panel closes on save, so these
    /// lines open the boatyard card.
    /// </summary>
    public sealed class M12BridgeTruthAftermathTests
    {
        private static Func<string, int> Saved(
            M12TruthDisclosure disclosure, bool shenLi, M12JiangShenPresence jiang, bool yiLei)
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = key => values.TryGetValue(key, out int value) ? value : 0;
            Action<string, int> write = (k, v) => values[k] = v;
            ReturnFinaleFlowHostTests.SeedThroughM09(values);
            ReturnFinaleFlowHostTests.WriteM03Camp(write, M03LuConfession.NotAsked, M03SecrecyAnswer.NotTriggered);
            ReturnFinaleFlowHostTests.RecordM10AndM11(read, write, shenLi);
            Assert.That(M12BridgeTruthFacts.TryRecord(new M12BridgeTruthRecord(
                false, false, M12LuConfrontationReply.YouTookTheirRoad, shenLi,
                shenLi ? M12StatementFlags.AllWithShenLi : M12StatementFlags.RequiredBase,
                false, false, disclosure, jiang, yiLei), read, write), Is.True);
            return read;
        }

        private static string[] Keys(Func<string, int> read) =>
            M12BridgeTruthAftermath.BodyKeys(read).Split(RpgStoryChoiceCardView.BodyKeySeparator);

        [Test]
        public void StandardLedgerPathHasEveryoneThenDawn()
        {
            Assert.That(Keys(Saved(M12TruthDisclosure.WillingKnowersLedger, true, M12JiangShenPresence.InPerson, true)),
                Is.EqualTo(new[]
                {
                    M12BridgeTruthAftermath.YiLeiDatesTheLedgerKey,
                    M12BridgeTruthAftermath.ShenLiGoesBackKey,
                    M12BridgeTruthAftermath.JiangLetsGoKey,
                    M12BridgeTruthAftermath.DawnKey,
                }));
        }

        [Test]
        public void LedgerWithoutYiLeiShenLiOrAuntJiangInPerson()
        {
            Assert.That(Keys(Saved(M12TruthDisclosure.WillingKnowersLedger, false, M12JiangShenPresence.LetterDelivered, false)),
                Is.EqualTo(new[] { M12BridgeTruthAftermath.HanBorrowsAPenKey, M12BridgeTruthAftermath.DawnKey }));
        }

        [Test]
        public void PublishOrSealGoesStraightToDawn()
        {
            Assert.That(Keys(Saved(M12TruthDisclosure.PublishTruth, true, M12JiangShenPresence.InPerson, true)),
                Is.EqualTo(new[] { M12BridgeTruthAftermath.DawnKey }));
            Assert.That(Keys(Saved(M12TruthDisclosure.SealTruth, true, M12JiangShenPresence.InPerson, true)),
                Is.EqualTo(new[] { M12BridgeTruthAftermath.DawnKey }));
        }

        [Test]
        public void EveryKeyHasBothLanguages()
        {
            foreach (string key in new[]
            {
                M12BridgeTruthAftermath.YiLeiDatesTheLedgerKey, M12BridgeTruthAftermath.HanBorrowsAPenKey,
                M12BridgeTruthAftermath.ShenLiGoesBackKey, M12BridgeTruthAftermath.JiangLetsGoKey,
                M12BridgeTruthAftermath.DawnKey, "m13.dock_eve.continue",
            })
            {
                string previous = RpgUiLocalization.Language;
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    string zh = RpgUiLocalization.Get(key);
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    string en = RpgUiLocalization.Get(key);
                    Assert.That(zh, Is.Not.Empty.And.Not.EqualTo(key), key);
                    Assert.That(en, Is.Not.Empty.And.Not.EqualTo(key), key);
                    Assert.That(en, Is.Not.EqualTo(zh), key);
                }
                finally
                {
                    RpgUiLocalization.SetLanguage(previous);
                }
            }
        }
    }
}
