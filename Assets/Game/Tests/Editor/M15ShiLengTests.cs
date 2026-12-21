using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M15 三·石棱 and RC-02 六·M15: when RC-02 adopted him under
    /// his own name, Shi Leng answers after the third squad, beside the old
    /// woman, who taps her cane once. A pass still pending, an exposed impostor
    /// or an open case adds no line.
    /// </summary>
    public sealed class M15ShiLengTests
    {
        [Test]
        public void AdoptedHeAnswersInHisOwnName()
        {
            string zh = RollCall(RC02Resolution.AdoptAsShiLeng, "m15-shi-leng");
            string[] order =
            {
                "到齐", "下一个名字是石棱。", "石棱：“在。”", "拿拐杖在石板上敲了一下", "下次"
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
            Assert.That(RollCall(RC02Resolution.AllowByException, null), Does.Not.Contain("石棱"));
            Assert.That(RollCall(RC02Resolution.ExposeImpostor, null), Does.Not.Contain("石棱"));
            Assert.That(RollCall(null, null), Does.Not.Contain("石棱"));
        }

        private static string RollCall(RC02Resolution? shiLeng, string capture)
        {
            var root = new GameObject("M15 Shi Leng");
            string language = RpgUiLocalization.Language;
            M15FinalRollCallView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new M15FinalRollCallSession(false, 2, null, 0, null, false, false,
                    RC05Resolution.CivilianPardon, false, M14AyuanOutcome.Safe,
                    shiLengResolution: shiLeng);
                view = new M15FinalRollCallView(root.transform, session, (r, i, s) => { });
                view.AuntJiangReaderButton.onClick.Invoke();
                string zh = view.Pager.FullText;
                if (capture != null)
                {
                    RevealLine(view.Pager, "用的是自己的名字");
                    RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture + "-zh");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    StringAssert.Contains("Shi Leng: \"Here.\"", view.Pager.FullText);
                    RevealLine(view.Pager, "answers quietly");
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
