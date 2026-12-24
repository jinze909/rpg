using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Two provisional drafts (暂定，待 John 确认).
    /// M08 四·梁伯 / 四·分工: after the M07 roll call forced Uncle Liang
    /// aboard, Shen Li asks on the evening page whether you asked him where
    /// he wants to go. Going to ask him keeps her with you; keeping him
    /// aboard without asking is when she hands over Olin's family and goes
    /// back to her workshop (SplitPaths).
    /// M09 二·上一章代价: lost freight takes two berths and the wounded one;
    /// the other route costs are paid in rations, so the standard path
    /// (pump overhaul) keeps eighteen.
    /// </summary>
    public sealed class M08ShenSplitRouteCostTests
    {
        private GameObject root;
        private string previousLanguage;
        private readonly HashSet<EventSystem> previousEventSystems = new HashSet<EventSystem>();

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            previousEventSystems.Clear();
            previousEventSystems.UnionWith(
                UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include));
            root = new GameObject("M08 Shen split root");
        }

        [TearDown]
        public void TearDown()
        {
            if (root != null)
                UnityEngine.Object.DestroyImmediate(root);
            foreach (EventSystem system in UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include))
                if (system != null && !previousEventSystems.Contains(system))
                    UnityEngine.Object.DestroyImmediate(system.gameObject);
            previousEventSystems.Clear();
            RpgUiLocalization.SetLanguage(previousLanguage);
        }

        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            M08LinchaoNightTownTests.Reader(values);

        private static Action<string, int> Writer(Dictionary<string, int> values) => (k, v) => values[k] = v;

        [Test]
        public void KeepingUncleLiangAboardWithoutAskingIsWhenShenLiGoesHerOwnWay()
        {
            Dictionary<string, int> values = M08LinchaoNightTownTests.SeedAfterVoyage(
                payDeposit: true, M07LiangChoice.ForcedToBoard);
            Func<string, int> read = Reader(values);
            Assert.That(M08FirstWorldNoticeFacts.SplitPossible(read), Is.True);
            using (var host = new M08FirstWorldNoticeHost(root.transform, () => true, read, Writer(values)))
            {
                Assert.That(host.TryOpen(), Is.True);
                M08FirstWorldNoticeView view = host.ActiveView;
                Assert.That(view.LiangQuestionPending, Is.True);
                Assert.That(view.EveningPending, Is.True);
                Assert.That(view.KeepAboardButton.gameObject.activeSelf, Is.True);
                StringAssert.Contains("沈砾：“到了岸，你问过他想去哪儿吗？”", view.Evening.text);
                StringAssert.DoesNotContain("这一趟，我还跟你走", view.Evening.text);

                view.KeepAboardButton.onClick.Invoke();
                Assert.That(view.LiangQuestionPending, Is.False);
                Assert.That(view.ChosenDivision, Is.EqualTo(M08ShenDivision.SplitPaths));
                Assert.That(view.ShowsShenLine, Is.False);
                Assert.That(view.KeepAboardButton.gameObject.activeSelf, Is.False);
                AssertOrder(view.Evening.text, "第一轮归来，在这里完成了。", "欧林家里那几口人，我在赤盐答应过他。",
                    "下一趟，我不跟你走了。我回工坊。");
                StringAssert.DoesNotContain("这一趟，我还跟你走", view.Evening.text);
                Assert.That(read(M08FirstWorldNoticeFacts.ConfirmedKey), Is.Zero, "Nothing is written before the notice.");

                view.AskLiangButton.onClick.Invoke();
                Assert.That(view.EveningPending, Is.False);
                view.AcknowledgeButton.onClick.Invoke();
            }
            Assert.That(M08FirstWorldNoticeFacts.TryReadShenDivision(read, out M08ShenDivision division), Is.True);
            Assert.That(division, Is.EqualTo(M08ShenDivision.SplitPaths));
        }

        [Test]
        public void GoingToAskUncleLiangKeepsShenLiWithYou()
        {
            Dictionary<string, int> values = M08LinchaoNightTownTests.SeedAfterVoyage(
                payDeposit: true, M07LiangChoice.ForcedToBoard);
            Func<string, int> read = Reader(values);
            using (var host = new M08FirstWorldNoticeHost(root.transform, () => true, read, Writer(values)))
            {
                Assert.That(host.TryOpen(), Is.True);
                M08FirstWorldNoticeView view = host.ActiveView;
                view.AskLiangButton.onClick.Invoke();
                Assert.That(view.LiangQuestionPending, Is.False);
                Assert.That(view.EveningPending, Is.True, "Her evening page still follows.");
                Assert.That(view.ChosenDivision, Is.EqualTo(M08ShenDivision.ContinueTogether));
                AssertOrder(view.Evening.text, "第一轮归来，在这里完成了。", "你去码头找到梁伯",
                    "强带他上船的那一笔，也还留在册上。", "出门前，沈砾把下一班船的安排摊开", "沈砾：这一趟，我还跟你走。");
                view.AskLiangButton.onClick.Invoke();
                view.AcknowledgeButton.onClick.Invoke();
            }
            Assert.That(M08FirstWorldNoticeFacts.TryReadShenDivision(read, out M08ShenDivision division), Is.True);
            Assert.That(division, Is.EqualTo(M08ShenDivision.ContinueTogether));
        }

        [Test]
        public void WithoutAForcedBoardingThereIsNoQuestionAndNoSplit()
        {
            Dictionary<string, int> values = M08LinchaoNightTownTests.SeedAfterVoyage(payDeposit: true);
            Func<string, int> read = Reader(values);
            Assert.That(M08FirstWorldNoticeFacts.SplitPossible(read), Is.False);
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, Writer(values), M08ShenDivision.SplitPaths),
                Is.False, "A split needs its trigger.");
            using (var host = new M08FirstWorldNoticeHost(root.transform, () => true, read, Writer(values)))
            {
                Assert.That(host.TryOpen(), Is.True);
                Assert.That(host.ActiveView.LiangQuestionPending, Is.False);
                Assert.That(host.ActiveView.KeepAboardButton.gameObject.activeSelf, Is.False);
                Assert.That(host.ActiveView.ShowsShenLine, Is.True);
            }

            // A saved split without its trigger blocks the notice, as before.
            values[M08FirstWorldNoticeFacts.ShenDivisionKey] = (int)M08ShenDivision.SplitPaths;
            Assert.That(M08FirstWorldNoticeFacts.HasIncompatibleShenDivision(read), Is.True);
        }

        [Test]
        public void AnInterruptedSplitRetriesAsTheSameSplit()
        {
            Dictionary<string, int> values = M08LinchaoNightTownTests.SeedAfterVoyage(
                payDeposit: true, M07LiangChoice.ForcedToBoard);
            Func<string, int> read = Reader(values);
            values[M08FirstWorldNoticeFacts.ShenDivisionKey] = (int)M08ShenDivision.SplitPaths;
            Assert.That(M08FirstWorldNoticeFacts.HasIncompatibleShenDivision(read), Is.False);
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, Writer(values), M08ShenDivision.ContinueTogether),
                Is.False, "A torn split is not rewritten as staying.");
            using (var host = new M08FirstWorldNoticeHost(root.transform, () => true, read, Writer(values)))
            {
                Assert.That(host.TryOpen(), Is.True);
                M08FirstWorldNoticeView view = host.ActiveView;
                Assert.That(view.LiangQuestionPending, Is.False, "The question was already answered.");
                Assert.That(view.ChosenDivision, Is.EqualTo(M08ShenDivision.SplitPaths));
                StringAssert.Contains("下一趟，我不跟你走了。", view.Evening.text);
                view.AskLiangButton.onClick.Invoke();
                view.AcknowledgeButton.onClick.Invoke();
            }
            Assert.That(M08FirstWorldNoticeFacts.TryRead(read, out bool seen) && seen, Is.True);
            Assert.That(read(M08FirstWorldNoticeFacts.ShenDivisionKey), Is.EqualTo((int)M08ShenDivision.SplitPaths));
        }

        [Test]
        public void RouteCostsTakeBerthsOnlyForLostFreightAndTheWounded()
        {
            Assert.That(M09WaitingList.RouteCostBerths(M07RouteCostFlags.PumpOverhaulShiftCost), Is.Zero);
            Assert.That(M09WaitingList.RouteCostBerths(M07RouteCostFlags.HarborSupplyDebt), Is.Zero);
            Assert.That(M09WaitingList.RouteCostBerths(M07RouteCostFlags.FallbackTransferCost), Is.Zero);
            Assert.That(M09WaitingList.RouteCostBerths(M07RouteCostFlags.FreightCapacityLoss), Is.EqualTo(2));
            Assert.That(M09WaitingList.RouteCostBerths(M07RouteCostFlags.PierRepairAndInjuryCost), Is.EqualTo(1));
            Assert.That(M09WaitingList.RouteCostBerths(
                M07RouteCostFlags.FreightCapacityLoss | M07RouteCostFlags.PierRepairAndInjuryCost |
                M07RouteCostFlags.FallbackTransferCost), Is.EqualTo(3));

            Assert.That(BaseBerthsAfter(M06RescuePlan.MinerShutdown), Is.EqualTo(18), "The script's standard path.");
            Assert.That(BaseBerthsAfter(M06RescuePlan.OfficialHandover), Is.EqualTo(18));
            Assert.That(BaseBerthsAfter(M06RescuePlan.CargoCover), Is.EqualTo(16));
            Assert.That(BaseBerthsAfter(M06RescuePlan.ForceBreakout), Is.EqualTo(17));

            StringAssert.Contains("赔掉的运费和货位（占两张床）",
                RpgUiLocalization.Get("m09.berth_table.route_costs.freight_capacity_loss"));
            StringAssert.Contains("停泵检修与轮班工钱（两天口粮）",
                RpgUiLocalization.Get("m09.berth_table.route_costs.pump_overhaul_shift"));
        }

        private static int BaseBerthsAfter(M06RescuePlan plan)
        {
            Dictionary<string, int> values = ReturnStoryResumeTests.SeedRollCall(plan);
            Func<string, int> read = Reader(values);
            Assert.That(M07ExtractionFacts.TryRecordReturnVoyage(read, Writer(values)), Is.True, plan.ToString());
            return M09WaitingList.DeriveBaseBerths(read);
        }

        private static void AssertOrder(string text, params string[] inOrder)
        {
            int last = -1;
            foreach (string part in inOrder)
            {
                int at = text.IndexOf(part, StringComparison.Ordinal);
                Assert.That(at, Is.GreaterThan(last), "In order: " + part + "\n" + text);
                last = at;
            }
        }
    }
}
