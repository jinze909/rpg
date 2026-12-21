using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M15 三·阿鸢 and 五·家属的问题: A Yuan answers the roll
    /// call with a strum when he came back; when he didn't, nobody answers,
    /// Qi Que speaks for him and his crew sing the song with all its words.
    /// Once the false report or the bridge truth is public, a mother at the
    /// stele asks which line to look at.
    /// </summary>
    public sealed class M15AyuanAnswerTests
    {
        [Test]
        public void SessionReadsWhetherTheFalseReportIsPublic()
        {
            Assert.That(M15FinalRollCallSession.ReadFalseReportPublic(null), Is.False);
            Assert.That(M15FinalRollCallSession.ReadFalseReportPublic(_ => 0), Is.False);
        }

        [Test]
        public void AYuanAnswersByHowHeCameBack()
        {
            AssertRollCall(M14AyuanOutcome.Safe, "阿鸢：“在，换个调。”", "拄着拐", null);
            AssertRollCall(M14AyuanOutcome.SeverelyInjuredRetired, "阿鸢拄着拐站起来，拨了一下弦。", null, null);
            AssertRollCall(M14AyuanOutcome.Lost, "祁雀：“他在。只是答不了。”", "换个调", "m15-ayuan-answer-lost");
            AssertRollCall(null, null, "阿鸢", null);
        }

        [Test]
        public void AMotherAsksWhichLineOnlyOnceTheReportIsPublic()
        {
            Assert.That(SteleText(true), Does.Contain("老妇人：“我儿子的名字还在这儿。要是另添一行，该去看哪一行？”"));
            Assert.That(SteleText(false), Does.Not.Contain("我儿子的名字还在这儿"));
            string zh = SteleText(true);
            Assert.That(zh.IndexOf("我儿子的名字", StringComparison.Ordinal),
                Is.GreaterThan(zh.IndexOf("全员殉国", StringComparison.Ordinal)));
        }

        private static void AssertRollCall(M14AyuanOutcome? outcome, string present, string absent, string capture)
        {
            var root = new GameObject("M15 A Yuan answer");
            string language = RpgUiLocalization.Language;
            M15FinalRollCallView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new M15FinalRollCallSession(false, 2, null, 0, null, false, false,
                    null, false, outcome, false);
                view = new M15FinalRollCallView(root.transform, session, (r, i, s) => { });
                view.HanQiaoReaderButton.onClick.Invoke();
                string zh = view.Pager.FullText;
                if (present != null)
                    StringAssert.Contains(present, zh);
                if (absent != null)
                    Assert.That(zh, Does.Not.Contain(absent));
                if (outcome.HasValue)
                    Assert.That(zh.IndexOf("下一个名字是阿鸢", StringComparison.Ordinal),
                        Is.GreaterThan(zh.IndexOf("七十二", StringComparison.Ordinal)));
                if (outcome == M14AyuanOutcome.Lost)
                    StringAssert.Contains("这一次，词是完整的。", zh);
                if (capture != null)
                {
                    RevealLine(view.Pager, "只是答不了");
                    RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture + "-zh");
                }
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                string en = view.Pager.FullText;
                if (outcome == M14AyuanOutcome.Lost)
                    StringAssert.Contains("Qi Que: \"He's here. He just can't answer.\"", en);
                if (outcome == M14AyuanOutcome.Safe)
                    StringAssert.Contains("A Yuan: \"Here. Different tune.\"", en);
                if (capture != null)
                {
                    RevealLine(view.Pager, "just can't answer");
                    RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture + "-en");
                }
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static string SteleText(bool falseReportPublic)
        {
            var root = new GameObject("M15 family question");
            string language = RpgUiLocalization.Language;
            M15FinalRollCallView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new M15FinalRollCallSession(false, 2, null, 0, null, false, false,
                    null, false, null, false, falseReportPublic);
                Assert.That(session.FalseReportPublic, Is.EqualTo(falseReportPublic));
                view = new M15FinalRollCallView(root.transform, session, (r, i, s) => { });
                view.HanQiaoReaderButton.onClick.Invoke();
                view.PublicTrueNameButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectSteleInscription));
                return view.Pager.FullText;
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
