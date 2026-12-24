using System;
using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Two lines that hang on whether Shen Li still travels with you.
    /// SCENE_SCRIPT_M09 二·修船匠加铺: when the berth table took the
    /// shipwright's bunks, the night run first recalls how they were paid
    /// for: Shen Li staying two days to teach his apprentice, or his fee at
    /// the yard's rate once she had gone her own way.
    /// SCENE_SCRIPT_RC03 四·改会章: Shen Li pats Pump Two's casing, "the
    /// drawings are all here", only while she is still with you.
    /// </summary>
    public sealed class M09ShipwrightRC03DrawingsTests
    {
        [Test]
        public void TheShipwrightIsRecalledTheWayHisBunksWerePaidFor()
        {
            string shen = M09EastShoreNightCrossingView.ShipwrightRecapText(M09ShipwrightRecap.ShenLiTaught, true);
            AssertOrder(shen, "你先去找修船匠", "听说是沈砾介绍来的", "沈砾：“我留下教你徒弟两天。检修那份工钱，就抵了。”",
                "船舱两侧多出了几张窄铺");

            string paid = M09EastShoreNightCrossingView.ShipwrightRecapText(M09ShipwrightRecap.FeePaid, true);
            StringAssert.Contains("照修船铺的价码报了工钱，你如数付了", paid);
            StringAssert.DoesNotContain("沈砾", paid);

            Assert.That(M09EastShoreNightCrossingView.ShipwrightRecapText(M09ShipwrightRecap.None, true), Is.Empty);
            StringAssert.Contains("I'll stay two days and teach your apprentice",
                M09EastShoreNightCrossingView.ShipwrightRecapText(M09ShipwrightRecap.ShenLiTaught, false));
        }

        [Test]
        public void ShenLiPatsThePumpOnlyWhileSheIsWithYou()
        {
            string with = RC03BaijiMineView.TrainingStepText(true, true, true);
            AssertOrder(with, "沈砾拍了拍二号泵的机壳。", "沈砾：“图纸都在这儿，结构不难。”", "小七挤到前面来");

            string without = RC03BaijiMineView.TrainingStepText(true, false, true);
            StringAssert.DoesNotContain("沈砾拍了拍", without);
            StringAssert.StartsWith("小七挤到前面来", without);

            StringAssert.DoesNotContain("图纸都在这儿", RC03BaijiMineView.TrainingStepText(false, true, true));
            StringAssert.Contains("The drawings are all here", RC03BaijiMineView.TrainingStepText(true, true, false));
        }

        private static void AssertOrder(string text, params string[] inOrder)
        {
            int last = -1;
            foreach (string part in inOrder)
            {
                int at = text.IndexOf(part, StringComparison.Ordinal);
                Assert.That(at, Is.GreaterThan(last), "In script order: " + part + "\n" + text);
                last = at;
            }
        }
    }
}
