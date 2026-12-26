using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M15 三 and RC-01 六·M15: kept marked dead, Chen Yan's
    /// name is read after A Yuan, three times, with no answer, and it is not
    /// struck out. Restored, he answers to his own name; under the approved
    /// new name he answers to that. An open case adds no line.
    /// </summary>
    public sealed class M15ChenYanTests
    {
        [Test]
        public void KeptMarkedDeadHisNameIsReadAndNobodyAnswers()
        {
            string zh = RollCall(RC01ChenYanOutcome.KeepMarkedDead, "m15-chen-yan");
            AssertInOrder(zh, "阿鸢：“在，换个调。”",
                "下一个名字是陈砚。念了三遍，没有人答。那个名字没有划去。", "丁岳：“在。”", "到齐");
        }

        [Test]
        public void RestoredHeAnswersToHisOwnName()
        {
            string zh = RollCall(RC01ChenYanOutcome.RestoreLivingName, "m15-chen-yan-restored",
                "已经划掉了", "already struck through");
            AssertInOrder(zh, "阿鸢：“在，换个调。”", "下一个名字是陈砚。\n人群后面，一个男人答了一声。",
                "陈砚：“在。”", "“战死”两个字已经划掉了。", "丁岳：“在。”");
            Assert.That(zh, Does.Not.Contain("那个名字没有划去"));
        }

        [Test]
        public void UnderTheNewNameHeAnswersAndTheOldNameIsNotCalled()
        {
            string zh = RollCall(RC01ChenYanOutcome.IssueNewReturneeName, "m15-chen-yan-new-name",
                "谁都没有走近", "Neither walks over");
            AssertInOrder(zh, "阿鸢：“在，换个调。”", "下一个名字，是陈砚批下来的新名字",
                "人群后面，一个男人答了一声。", "谁都没有走近。", "丁岳：“在。”");
            Assert.That(zh, Does.Not.Contain("下一个名字是陈砚"));
            Assert.That(zh, Does.Not.Contain("陈砚：“在。”"));
        }

        [Test]
        public void WithoutTheCaseHisNameIsNotRead() =>
            Assert.That(RollCall(null, null), Does.Not.Contain("陈砚"));

        private static void AssertInOrder(string text, params string[] order)
        {
            int last = -1;
            foreach (string line in order)
            {
                int index = text.IndexOf(line, StringComparison.Ordinal);
                Assert.That(index, Is.GreaterThan(last), line);
                last = index;
            }
        }

        private static string RollCall(RC01ChenYanOutcome? chenYan, string capture,
            string zhLine = "没有划去", string enLine = "not struck out")
        {
            var root = new GameObject("M15 Chen Yan");
            string language = RpgUiLocalization.Language;
            M15FinalRollCallView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new M15FinalRollCallSession(false, 2, null, 0, null, false, false,
                    RC05Resolution.CivilianPardon, false, M14AyuanOutcome.Safe,
                    dingYueResolution: RC04Resolution.BringDingYueBack, chenYanOutcome: chenYan);
                view = new M15FinalRollCallView(root.transform, session, (r, i, s) => { });
                view.AuntJiangReaderButton.onClick.Invoke();
                string zh = view.Pager.FullText;
                if (capture != null)
                {
                    RevealLine(view.Pager, zhLine);
                    RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture + "-zh");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    RevealLine(view.Pager, enLine);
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

        // The pager may break a Chinese line inside the target.
        private static bool Shows(RpgDialoguePager pager, string target) =>
            pager.PageText.text.Replace("\n", string.Empty).Contains(target);

        private static void RevealLine(RpgDialoguePager pager, string target)
        {
            pager.Sync();
            pager.RevealPage();
            while (!Shows(pager, target) && pager.HasMorePages)
            {
                pager.NextButton.onClick.Invoke();
                pager.RevealPage();
            }
            Assert.That(Shows(pager, target), Is.True,
                "The captured page must actually show: " + target);
        }
    }
}
