using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M15 三 and RC-01 六·M15: kept marked dead, Chen Yan's
    /// name is read after A Yuan, three times, with no answer, and it is not
    /// struck out. A restored or new name adds no line until something records
    /// him there and willing; an open case adds none either.
    /// </summary>
    public sealed class M15ChenYanTests
    {
        [Test]
        public void KeptMarkedDeadHisNameIsReadAndNobodyAnswers()
        {
            string zh = RollCall(RC01ChenYanOutcome.KeepMarkedDead, "m15-chen-yan");
            string[] order =
            {
                "阿鸢：“在，换个调。”", "下一个名字是陈砚。念了三遍，没有人答。那个名字没有划去。",
                "丁岳：“在。”", "到齐"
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
        public void OtherwiseHisNameIsNotRead()
        {
            Assert.That(RollCall(RC01ChenYanOutcome.RestoreLivingName, null), Does.Not.Contain("陈砚"));
            Assert.That(RollCall(RC01ChenYanOutcome.IssueNewReturneeName, null), Does.Not.Contain("陈砚"));
            Assert.That(RollCall(null, null), Does.Not.Contain("陈砚"));
        }

        private static string RollCall(RC01ChenYanOutcome? chenYan, string capture)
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
                    RevealLine(view.Pager, "没有划去");
                    RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture + "-zh");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    StringAssert.Contains("The name is not struck out.", view.Pager.FullText);
                    RevealLine(view.Pager, "not struck out");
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
