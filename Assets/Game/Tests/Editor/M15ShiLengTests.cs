using System;
using System.Collections.Generic;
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

        [Test]
        public void AdoptedAnswerAndCaneAreShownOnShortPhoneThroughTheHost()
        {
            string language = RpgUiLocalization.Language;
            try
            {
                CheckShortHost(RpgUiLocalization.Chinese, "zh",
                    "石棱", "“在。”", "在石板上敲了一下");
                CheckShortHost(RpgUiLocalization.English, "en",
                    "Shi Leng", "\"Here.\"", "taps her cane once");
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
            }
        }

        private static void CheckShortHost(string language, string locale, string speaker, string answer, string cane)
        {
            var root = new GameObject("M15 Shi Leng short portrait");
            var facts = new Dictionary<string, int>();
            RC05ThirdSquadViewHostTests.SeedM08RosterCasesAvailable(facts);
            Func<string, int> read = key => facts.TryGetValue(key, out int value) ? value : 0;
            Action<string, int> write = (key, value) => facts[key] = value;
            M15FinalRollCallHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                Assert.That(RC02ZhengYuanFacts.TryRecord(new RC02ZhengYuanRecord(
                    RC02IntakeChecks.All, true, RC02Resolution.AdoptAsShiLeng,
                    motherCalledShiLeng: true, shiLengConsented: true, realZhengYuanFound: false),
                    read, write), Is.True, "The prerequisite roster must allow a valid RC-02 adoption.");
                host = new M15FinalRollCallHost(
                    root.transform, () => true, () => false, () => 2, null, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                const int width = 320;
                const int height = 568;
                view.LayoutForViewportAspect((float)width / height);
                view.Pager.FinishAll();
                view.AuntJiangReaderButton.onClick.Invoke();
                Canvas.ForceUpdateCanvases();
                var canvas = view.Panel.GetComponentInParent<Canvas>();
                RevealLine(view.Pager, answer, speaker);
                Assert.That(view.Heading.text, Is.EqualTo(speaker),
                    "The roll-call speaker belongs in the nameplate, not in the rendered body.");
                int answerPage = view.Pager.PageIndex;
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                    "m15-shi-leng-short-answer-" + locale, width, height);
                RevealLine(view.Pager, cane);
                Assert.That(view.Pager.PageIndex, Is.GreaterThanOrEqualTo(answerPage));
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                    "m15-shi-leng-short-cane-" + locale, width, height);
                Assert.That(host.IsCompleted, Is.False, "Reading must not submit the ceremony.");
                Assert.That(read(M15FinalRollCallFacts.ConfirmedKey), Is.Zero);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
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

        private static void RevealLine(RpgDialoguePager pager, string target, string speaker = null)
        {
            pager.Sync();
            pager.RevealPage();
            bool ShowsLine() => pager.PageText.text.Contains(target) &&
                (speaker == null || pager.CurrentSpeaker == speaker);
            while (!ShowsLine() && pager.HasMorePages)
            {
                pager.NextButton.onClick.Invoke();
                pager.RevealPage();
            }
            Assert.That(ShowsLine(), Is.True,
                "The captured page must actually show: " + target);
        }
    }
}
