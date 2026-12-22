using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M15 三: the companions answer the roll call in the
    /// script's order, each only when actually there (Shen Li still with you,
    /// Oulin joined in M11, Ruiya rescued in M09, Yida taken along in M07),
    /// and Uncle Liang by what M07 settled for him.
    /// </summary>
    public sealed class M15CompanionAnswerTests
    {
        [Test]
        public void EveryoneWhoIsThereAnswersInScriptOrder()
        {
            string zh = RollCall(true, true, M09RuiyaOutcome.Rescued, M07YidaChoice.TakeAlong,
                M07LiangChoice.StayOnIsland, M14AyuanOutcome.Safe, RC05Resolution.CivilianPardon,
                "m15-companion-answers");
            string[] order =
            {
                "沈砾：“在。修着呢。”", "祁雀：“在，账上记着。”", "欧林：“在。别搜身。”",
                "下一个名字是陶霁", "蕊亚：“在。”", "易达：“在。”", "七十二",
                "梁伯，在世，留居。", "在，换个调。", "到齐", "下次"
            };
            int last = -1;
            foreach (string line in order)
            {
                int index = zh.IndexOf(line, StringComparison.Ordinal);
                Assert.That(index, Is.GreaterThan(last), line);
                last = index;
            }
        }

        [Test]
        public void OnlyThoseActuallyThereAnswer()
        {
            string zh = RollCall(false, false, M09RuiyaOutcome.Deferred, M07YidaChoice.HandToInspector,
                M07LiangChoice.ForcedToBoard, null, null, null);
            Assert.That(zh, Does.Not.Contain("修着呢"));
            Assert.That(zh, Does.Not.Contain("别搜身"));
            StringAssert.Contains("祁雀：“在，账上记着。”", zh);
            StringAssert.Contains("下一个名字是蕊亚。念了三遍，没有人答。", zh);
            Assert.That(zh, Does.Not.Contain("易达：“在。”"));
            StringAssert.Contains("下一个名字是易达。他不在。册子上记着他的去向：由监察看管。", zh);
            StringAssert.Contains("册子上记着他是被强带离岛的", zh);
            Assert.That(zh, Does.Not.Contain("留居"));

            string island = RollCall(false, false, null, M07YidaChoice.LeaveBehind, null, null, null, null);
            StringAssert.Contains("下一个名字是易达。他不在。册子上记着他的去向：还在岛上。", island);
            Assert.That(island, Does.Not.Contain("易达：“在。”"));

            string none = RollCall(false, false, null, null, null, null, null, null);
            Assert.That(none, Does.Not.Contain("蕊亚"));
            Assert.That(none, Does.Not.Contain("梁伯"));
            Assert.That(none, Does.Not.Contain("易达"));
        }

        private static string RollCall(bool shenLi, bool oulin, M09RuiyaOutcome? ruiya, M07YidaChoice? yida,
            M07LiangChoice? liang, M14AyuanOutcome? ayuan, RC05Resolution? thirdSquad, string capture)
        {
            var root = new GameObject("M15 companion answers");
            string language = RpgUiLocalization.Language;
            M15FinalRollCallView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                // Tao Ji answered once before (Red Salt), so she answers here too.
                var session = new M15FinalRollCallSession(false, 2, null, 1, null, shenLi, false,
                    thirdSquad, false, ayuan, oulin, false, ruiya, yida, liang);
                view = new M15FinalRollCallView(root.transform, session, (r, i, s) => { });
                view.AuntJiangReaderButton.onClick.Invoke();
                string zh = view.Pager.FullText;
                if (capture != null)
                {
                    RevealLine(view.Pager, "别搜身");
                    RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture + "-zh");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    StringAssert.Contains("Oulin: \"Here. Don't search me.\"", view.Pager.FullText);
                    RevealLine(view.Pager, "Don't search me");
                    RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture + "-en");
                }
                return zh;
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void RevealLine(RpgDialoguePager pager, string target)
        {
            pager.Sync();
            pager.RevealPage();
            while (!pager.PageText.text.Contains(target) && pager.HasMorePages)
            {
                pager.NextButton.onClick.Invoke();
                pager.RevealPage();
            }
            Assert.That(pager.PageText.text.Contains(target), Is.True,
                "The captured page must actually show: " + target);
        }
    }
}
