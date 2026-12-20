using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M15 五·小豆的问题: after the consented names are carved,
    /// Xiaodou asks which of the two lines is true; your answer follows how
    /// M12 handled the bridge truth (no M12 record reads as sealed).
    /// </summary>
    public sealed class M15XiaodouQuestionTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        [Test]
        public void SessionTakesTheM12AnswerOrDefaultsToSealed()
        {
            Assert.That(new M15FinalRollCallSession(false, 2).TruthDisclosure,
                Is.EqualTo(M12TruthDisclosure.SealTruth));
            Assert.That(new M15FinalRollCallSession(false, 2, null, 0, M12TruthDisclosure.PublishTruth)
                .TruthDisclosure, Is.EqualTo(M12TruthDisclosure.PublishTruth));
            Assert.That(new M15FinalRollCallSession(true, 2, null, 0, M12TruthDisclosure.PublishTruth)
                .TruthDisclosure, Is.EqualTo(M12TruthDisclosure.SealTruth), "a sealed truth stays sealed");
            Assert.That(M15FinalRollCallSession.ReadTruthDisclosure(null), Is.Null);
            Assert.That(M15FinalRollCallSession.ReadTruthDisclosure(Reader(new Dictionary<string, int>())),
                Is.Null);
        }

        [Test]
        public void XiaodouAsksAfterTheNamesAreCarved()
        {
            AssertQuestion(M12TruthDisclosure.WillingKnowersLedger, "你想知道的时候，来问我。",
                "When you want to know, come and ask me.");
            AssertQuestion(M12TruthDisclosure.PublishTruth, "下面这行是真的。上面那行，当年写错了。",
                "The line below is true.");
            AssertQuestion(M12TruthDisclosure.SealTruth, "等你长大再来问。",
                "Come and ask me when you're older.");
        }

        [Test]
        public void NoQuestionWithoutCarvedNames()
        {
            var root = new GameObject("M15 Xiaodou no names");
            var values = new Dictionary<string, int>();
            string language = RpgUiLocalization.Language;
            M15FinalRollCallView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new M15FinalRollCallSession(false, 2, null, 0,
                    M12TruthDisclosure.WillingKnowersLedger);
                view = new M15FinalRollCallView(root.transform, session, (r, i, s) =>
                    Assert.That(session.TryCompleteRollCall(r, i, s, Reader(values),
                        (k, v) => values[k] = v), Is.True));
                view.HanQiaoReaderButton.onClick.Invoke();
                view.PublicTrueNameButton.onClick.Invoke();
                view.LeaveBlankSteleButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.Completed));
                Assert.That(view.Pager.FullText.Contains("哪一行是真的"), Is.False);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EvidenceShowsTheVisibleQuestionAndAnswer()
        {
            foreach (string locale in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
            {
                CaptureQuestionAndAnswer(locale, 960, 540);
                CaptureQuestionAndAnswer(locale, 320, 568);
            }
        }

        private static void CaptureQuestionAndAnswer(string locale, int width, int height)
        {
            var root = new GameObject("M15 Xiaodou visible passage");
            var values = new Dictionary<string, int>();
            string language = RpgUiLocalization.Language;
            M15FinalRollCallView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(locale);
                var session = new M15FinalRollCallSession(false, 4, null, 0,
                    M12TruthDisclosure.WillingKnowersLedger);
                view = new M15FinalRollCallView(root.transform, session, (r, i, s) =>
                    Assert.That(session.TryCompleteRollCall(r, i, s, Reader(values),
                        (k, v) => values[k] = v), Is.True));
                view.LayoutForViewportAspect((float)width / height);
                view.HanQiaoReaderButton.onClick.Invoke();
                view.PublicTrueNameButton.onClick.Invoke();
                view.CarveNamesSteleButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.Completed));

                bool chinese = locale == RpgUiLocalization.Chinese;
                string suffix = chinese ? "zh" : "en";
                var canvas = view.Panel.GetComponentInParent<Canvas>();
                int questionPage = CaptureVisiblePhrase(view.Pager, canvas,
                    chinese ? "哪一行是真的" : "Which one is true?",
                    $"m15-xiaodou-visible-question-{suffix}-{width}x{height}", width, height);
                int answerPage = CaptureVisiblePhrase(view.Pager, canvas,
                    chinese ? "你想知道的时候，来问我。" : "When you want to know, come and ask me.",
                    $"m15-xiaodou-visible-answer-{suffix}-{width}x{height}", width, height);
                Assert.That(answerPage, Is.GreaterThanOrEqualTo(questionPage));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static int CaptureVisiblePhrase(RpgDialoguePager pager, Canvas canvas, string phrase,
            string frame, int width, int height)
        {
            pager.Sync();
            string compactPhrase = Regex.Replace(phrase, @"\s+", string.Empty);
            for (int i = 0; i < pager.PageCount; i++)
            {
                pager.RevealPage();
                string visible = Regex.Replace(pager.PageText.text, @"\s+", string.Empty);
                if (visible.Contains(compactPhrase, StringComparison.Ordinal))
                {
                    Assert.That(pager.PageText.preferredHeight,
                        Is.LessThanOrEqualTo(pager.PageText.rectTransform.rect.height + 1f),
                        "The visible dialogue page must fit the actual text area.");
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, frame, width, height);
                    return pager.PageIndex;
                }
                if (!pager.HasMorePages)
                    break;
                Assert.That(pager.NextButton.gameObject.activeInHierarchy, Is.True);
                pager.NextButton.onClick.Invoke();
            }
            Assert.Fail($"'{phrase}' was not visible on any dialogue page in {frame}.");
            return -1;
        }

        private static void AssertQuestion(M12TruthDisclosure disclosure, string zhAnswer, string enAnswer)
        {
            var root = new GameObject("M15 Xiaodou question");
            var values = new Dictionary<string, int>();
            string language = RpgUiLocalization.Language;
            M15FinalRollCallView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new M15FinalRollCallSession(false, 4, null, 0, disclosure);
                view = new M15FinalRollCallView(root.transform, session, (r, i, s) =>
                    Assert.That(session.TryCompleteRollCall(r, i, s, Reader(values),
                        (k, v) => values[k] = v), Is.True));
                view.HanQiaoReaderButton.onClick.Invoke();
                view.PublicTrueNameButton.onClick.Invoke();
                view.CarveNamesSteleButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.Completed));
                string zh = view.Pager.FullText.Replace("\n", "");
                StringAssert.Contains("小豆：“这两行，哪一行是真的？”", zh);
                StringAssert.Contains(zhAnswer, zh);
                Assert.That(zh.IndexOf("哪一行是真的", StringComparison.Ordinal),
                    Is.GreaterThan(zh.IndexOf("他们自己商量的", StringComparison.Ordinal)));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                string en = view.Pager.FullText.Replace("\n", " ");
                StringAssert.Contains("Which one is true?", en);
                StringAssert.Contains(enAnswer, en);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
