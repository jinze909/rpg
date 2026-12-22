using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_ST06 六·M15 她未到场: when ST-06 settled Tao Ji as the
    /// traveling mender, her name is read after Qi Que and the roster records
    /// where she is; she does not answer. When she answered before, her
    /// answering line wins; without the away record her name is not read.
    /// </summary>
    public sealed class M15TaoJiAwayTests
    {
        [Test]
        public void AwayAsTheTravelingMenderTheRosterRecordsWhereSheIs()
        {
            string zh = RollCall(0, true, "m15-tao-ji-away");
            string[] order =
            {
                "祁雀：“在，账上记着。”", "下一个名字是陶霁。她不在。册子上记着她的去向：在外地，做流动修补匠。", "七十二"
            };
            int last = -1;
            foreach (string line in order)
            {
                int index = zh.IndexOf(line, StringComparison.Ordinal);
                Assert.That(index, Is.GreaterThan(last), line);
                last = index;
            }
            Assert.That(zh, Does.Not.Contain("陶霁：“在。”"));
        }

        [Test]
        public void HerAnswerOrNothingOtherwise()
        {
            string answered = RollCall(1, true, null);
            StringAssert.Contains("陶霁：“在。”", answered);
            Assert.That(answered, Does.Not.Contain("流动修补匠"));
            Assert.That(RollCall(0, false, null), Does.Not.Contain("陶霁"));
        }

        private static string RollCall(int earlierAnswers, bool away, string capture)
        {
            var root = new GameObject("M15 Tao Ji away");
            string language = RpgUiLocalization.Language;
            M15FinalRollCallView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new M15FinalRollCallSession(false, 2, null, earlierAnswers, null, false, false,
                    RC05Resolution.CivilianPardon, false, M14AyuanOutcome.Safe,
                    taoJiAway: away);
                view = new M15FinalRollCallView(root.transform, session, (r, i, s) => { });
                view.AuntJiangReaderButton.onClick.Invoke();
                string zh = view.Pager.FullText;
                if (capture != null)
                {
                    RevealLine(view.Pager, "流动修补匠");
                    RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture + "-zh");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    StringAssert.Contains("working as a traveling mender", view.Pager.FullText);
                    RevealLine(view.Pager, "traveling mender");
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
