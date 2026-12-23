using System;
using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M10 四·供给合同: after the debts are laid out, the table
    /// shows what the M07 night left. Rus fled: his agent bids lowest; Rus
    /// arrested: his clerk is summoned. The ledger goes to the inspectors,
    /// whole or as burned pages. Yi Da testifies only when he left Red Salt
    /// with you or the inspectors; left behind, his seat is empty. Only a
    /// fled Rus's agent "has no lower price left" once Yi Da has spoken.
    /// </summary>
    public sealed class M10SupplyWitnessTests
    {
        [Test]
        public void TheStandardNightPutsTheAgentTheLedgerAndYiDaOnTheTable()
        {
            string text = Table(Night(M07RusFate.Fled, M07LedgerState.Preserved, M07YidaChoice.TakeAlong), true);
            AssertOrder(text, "赤盐那一夜欠下的账", "桌子对面坐着鲁斯的代理人", "那本焦了边的账册",
                "易达坐在证人席上。他是随你们的船离开赤盐的。", "代理人的价开不下去了。", "都得写在纸上。");
            StringAssert.DoesNotContain("账房先生", text);

            string en = Table(Night(M07RusFate.Fled, M07LedgerState.Preserved, M07YidaChoice.TakeAlong), false);
            AssertOrder(en, "Across the table sits Rus's agent", "scorch-edged ledger",
                "Yi Da sits in the witness seat. He left Red Salt on your boat.", "no lower price left");
        }

        [Test]
        public void AnArrestedRusSendsHisClerkAndOnlyBurnedPagesRemain()
        {
            string text = Table(Night(M07RusFate.Arrested, M07LedgerState.PartiallyBurned,
                M07YidaChoice.HandToInspector), true);
            AssertOrder(text, "鲁斯在监察手里。他的账房先生被传了来", "账房那本账册烧掉了大半",
                "他是监察从赤盐带出来的。");
            StringAssert.DoesNotContain("代理人", text);
            StringAssert.DoesNotContain("焦了边", text);
        }

        [Test]
        public void YiDaLeftBehindLeavesTheSeatEmptyAndTheAgentBidding()
        {
            string text = Table(Night(M07RusFate.Fled, M07LedgerState.PartiallyBurned, M07YidaChoice.LeaveBehind), true);
            StringAssert.Contains("证人席空着。易达留在了岛上。", text);
            StringAssert.Contains("桌子对面坐着鲁斯的代理人", text);
            StringAssert.DoesNotContain("口粮怎么定价", text);
            StringAssert.DoesNotContain("开不下去", text);
        }

        [Test]
        public void WithoutAnM07RecordTheTableIsUnchanged()
        {
            string body = RpgUiLocalization.Get("m10.assembly.supply.body", RpgUiLocalization.Chinese);
            Assert.That(M10AssemblyView.SupplyTable(body, null, true), Is.EqualTo(body));
        }

        [Test]
        public void QiQueDropsThePastriesWhenTheHallFallsSilent()
        {
            // SCENE_SCRIPT_M10 四·急转直下 and 新增细节 一 (confirmed): the paper
            // of pastries she bought on the quay ends on the floor.
            string zh = RpgUiLocalization.Get("m10.assembly.bell_tower.seized", RpgUiLocalization.Chinese);
            AssertOrder(zh, "全被扣下了", "大厅里没有人说话。祁雀手里那包甜点掉在了地上。", "你们这一班");
            string en = RpgUiLocalization.Get("m10.assembly.bell_tower.seized", RpgUiLocalization.English);
            AssertOrder(en, "Nobody in the hall speaks.", "pastries slips from Qi Que's hand", "Your own people");
        }

        private static M07ExtractionRecord Night(M07RusFate rus, M07LedgerState ledger, M07YidaChoice yida) =>
            new M07ExtractionRecord(M07ExecutedRoute.OfficialHandover, M07PumpShutdownState.SafelyStoppedThreeHours,
                M07RouteCostFlags.PumpOverhaulShiftCost, 120, 380, rus, ledger,
                M07LiangChoice.PersuadedToLeave, yida, true);

        private static string Table(M07ExtractionRecord night, bool zh)
        {
            string language = zh ? RpgUiLocalization.Chinese : RpgUiLocalization.English;
            return M10AssemblyView.SupplyTable(RpgUiLocalization.Get("m10.assembly.supply.body", language), night, zh);
        }

        private static void AssertOrder(string text, params string[] inOrder)
        {
            int last = -1;
            foreach (string line in inOrder)
            {
                int at = text.IndexOf(line, StringComparison.Ordinal);
                Assert.That(at, Is.GreaterThan(last), "In script order: " + line + "\n" + text);
                last = at;
            }
        }
    }
}
