using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M15 三·丁岳 and RC-04 五·M15: Ding Yue is read after
    /// A Yuan and before the third squad. Only when RC-04 brought him ashore
    /// does he answer, and this time there is no echo. Left on the reef, the
    /// name is read three times with no answer; with no RC-04 record the line
    /// is not read at all.
    /// </summary>
    public sealed class M15DingYueTests
    {
        [Test]
        public void BroughtAshoreHeAnswersWithoutAnEcho()
        {
            string zh = RollCall(RC04Resolution.BringDingYueBack, "m15-ding-yue");
            string[] order =
            {
                "阿鸢：“在，换个调。”", "下一个名字是丁岳。", "丁岳：“在。”",
                "这一次，声音没有回声。", "到齐"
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
        public void LeftOnTheReefNobodyAnswers()
        {
            string beacon = RollCall(RC04Resolution.LeaveWithSignalBeacon, null);
            StringAssert.Contains("下一个名字是丁岳。念了三遍，没有人答。", beacon);
            StringAssert.Contains("夜里还对着雾喊名字", beacon);
            Assert.That(beacon, Does.Not.Contain("丁岳：“在。”"));

            foreach (RC04Resolution kill in new[]
                     {
                         RC04Resolution.KillMimicBeastWithAyuanSong,
                         RC04Resolution.KillMimicBeastWithPreparedDecoy
                     })
            {
                string dead = RollCall(kill, null);
                StringAssert.Contains("只是夜里不再喊名字了", dead);
                Assert.That(dead, Does.Not.Contain("丁岳：“在。”"));
            }

            Assert.That(RollCall(null, null), Does.Not.Contain("丁岳"));
        }

        private static string RollCall(RC04Resolution? dingYue, string capture)
        {
            var root = new GameObject("M15 Ding Yue");
            string language = RpgUiLocalization.Language;
            M15FinalRollCallView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new M15FinalRollCallSession(false, 2, null, 0, null, false, false,
                    RC05Resolution.CivilianPardon, false, M14AyuanOutcome.Safe,
                    dingYueResolution: dingYue);
                view = new M15FinalRollCallView(root.transform, session, (r, i, s) => { });
                view.AuntJiangReaderButton.onClick.Invoke();
                string zh = view.Pager.FullText;
                if (capture != null)
                {
                    RevealLine(view.Pager, "没有回声");
                    RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture + "-zh");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    StringAssert.Contains("Ding Yue: \"Here.\"", view.Pager.FullText);
                    RevealLine(view.Pager, "no echo");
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
