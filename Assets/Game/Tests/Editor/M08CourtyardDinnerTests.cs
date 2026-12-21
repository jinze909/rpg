using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M08 一·小院饭桌: the supper reads in pages, Xiaoqi's
    /// question about a name waits for the last page, the answer is kept
    /// once, and Tao Ji and the family letter appear only when saved facts
    /// put them there.
    /// </summary>
    public sealed class M08CourtyardDinnerTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        [Test]
        public void TheAnswerIsKeptOnceAndResetForANewVoyage()
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            Assert.That(M08CourtyardDinnerFacts.IsPending(read), Is.True);
            Assert.That(M08CourtyardDinnerFacts.TryRecord(M08XiaoqiNameAdvice.None, read, write), Is.False);
            Assert.That(M08CourtyardDinnerFacts.TryRecord(M08XiaoqiNameAdvice.NoRush, read, write), Is.True);
            Assert.That(M08CourtyardDinnerFacts.TryRecord(M08XiaoqiNameAdvice.NoRush, read, write), Is.True,
                "The same answer may be retried.");
            Assert.That(M08CourtyardDinnerFacts.TryRecord(M08XiaoqiNameAdvice.OfferedSomeNames, read, write), Is.False,
                "The supper is had once.");
            Assert.That(M08CourtyardDinnerFacts.IsPending(read), Is.False);
            Assert.That(M08CourtyardDinnerFacts.TryRead(read, out M08XiaoqiNameAdvice advice), Is.True);
            Assert.That(advice, Is.EqualTo(M08XiaoqiNameAdvice.NoRush));

            values[M08CourtyardDinnerFacts.NameAdviceKey] = 9;
            Assert.That(M08CourtyardDinnerFacts.TryRead(read, out _), Is.False, "An unknown value is torn.");

            Assert.That(M08CourtyardDinnerFacts.TryResetForNewVoyage(write), Is.True);
            Assert.That(M08CourtyardDinnerFacts.IsPending(read), Is.True);
        }

        [Test]
        public void ChineseSupperWithTaoJiAndTheLetter() =>
            AssertSupper(RpgUiLocalization.Chinese, taoJi: true, letter: true,
                "姜婶", "陶霁坐在桌角", "那封写满一整页的回信", "陆钧", "m08-courtyard-dinner");

        [Test]
        public void EnglishSupperWithTaoJiAndTheLetter() =>
            AssertSupper(RpgUiLocalization.English, taoJi: true, letter: true,
                "Aunt Jiang", "Tao Ji sits at the corner", "full-page reply", "Lu Jun", "m08-courtyard-dinner");

        [Test]
        public void WithoutTaoJiOrLettersSomeoneElseLevelsTheTable()
        {
            var root = new GameObject("M08 courtyard dinner without Tao Ji");
            string previous = RpgUiLocalization.Language;
            M08CourtyardDinnerView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view = new M08CourtyardDinnerView(root.transform, false, false, _ => true, () => { });
                string table = view.Pager.FullText;
                Assert.That(table, Does.Not.Contain("陶霁"), "She is not presumed home.");
                Assert.That(table, Does.Contain("姜婶捡起沈砾锯下来的那块木片"));
                view.Pager.FinishAll();
                view.NoRushButton.onClick.Invoke();
                Assert.That(view.Answer, Is.EqualTo(M08XiaoqiNameAdvice.NoRush));
                string after = view.Pager.FullText;
                Assert.That(after, Does.Contain("小七点点头"));
                Assert.That(after, Does.Not.Contain("回信"), "No reply was carried, so none is read.");
                Assert.That(after, Does.Contain("需要人手，随时来"));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previous);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AnAnswerThatWasNotKeptLeavesTheQuestionOpen()
        {
            var root = new GameObject("M08 courtyard dinner refused answer");
            M08CourtyardDinnerView view = null;
            int finished = 0;
            try
            {
                view = new M08CourtyardDinnerView(root.transform, true, true, _ => false, () => finished++);
                view.Pager.FinishAll();
                view.OfferNamesButton.onClick.Invoke();
                Assert.That(view.Answer, Is.EqualTo(M08XiaoqiNameAdvice.None));
                Assert.That(view.FinishButton.gameObject.activeSelf, Is.False);
                Assert.That(view.OfferNamesButton.gameObject.activeSelf, Is.True);
                Assert.That(finished, Is.Zero);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertSupper(string language, bool taoJi, bool letter,
            string jiang, string taoJiLine, string letterLine, string luJun, string capture)
        {
            var root = new GameObject("M08 courtyard dinner");
            string previous = RpgUiLocalization.Language;
            M08CourtyardDinnerView view = null;
            var answers = new List<M08XiaoqiNameAdvice>();
            int finished = 0;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                view = new M08CourtyardDinnerView(root.transform, taoJi, letter,
                    a => { answers.Add(a); return true; }, () => finished++);
                Assert.That(view.Pager.ChoiceAlpha, Is.Zero, "Xiaoqi's question waits for the last page.");
                Assert.That(view.Pager.FullText, Does.Contain(taoJiLine));
                for (int i = 0; i < view.Pager.PageCount * 2 && view.Pager.CurrentSpeaker != jiang; i++)
                    view.Pager.Continue();
                Assert.That(view.Pager.CurrentSpeaker, Is.EqualTo(jiang), "Aunt Jiang speaks on her own page.");
                view.Pager.FinishAll();
                Assert.That(view.OfferNamesButton.interactable, Is.True);
                Assert.That(view.NoRushButton.interactable, Is.True);
                Assert.That(view.FinishButton.gameObject.activeSelf, Is.False);
                var canvas = view.Panel.GetComponentInParent<Canvas>();
                RpgFrameCapture.CaptureStoryCanvas(canvas, capture + "-question-" + language);

                // Preserve the actual question, and make both short-screen choices reachable.
                view.LayoutForViewportAspect(320f / 568f);
                view.Pager.FinishAll();
                Assert.That(answers, Is.Empty);
                Assert.That(view.FinishButton.gameObject.activeSelf, Is.False);
                var first = (RectTransform)view.OfferNamesButton.transform;
                var second = (RectTransform)view.NoRushButton.transform;
                Assert.That(first.rect.height / 3f, Is.EqualTo(44f));
                Assert.That(second.rect.height / 3f, Is.EqualTo(44f));
                Assert.That(first.anchoredPosition.y + first.rect.yMin -
                    second.anchoredPosition.y - second.rect.yMax, Is.EqualTo(12f));
                Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.False);
                Assert.That(view.OfferNamesButton.IsInteractable() && view.NoRushButton.IsInteractable(), Is.True);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, capture + "-question-320x568-" + language, 320, 568);

                view.OfferNamesButton.onClick.Invoke();
                Assert.That(answers, Is.EqualTo(new[] { M08XiaoqiNameAdvice.OfferedSomeNames }));
                Assert.That(view.OfferNamesButton.gameObject.activeSelf, Is.False, "He asks once.");
                Assert.That(view.Pager.FullText, Does.Contain(letterLine));
                Assert.That(view.Pager.FullText, Does.Contain(luJun));
                view.Pager.FinishAll();
                Assert.That(((RectTransform)view.FinishButton.transform).rect.height / 3f, Is.EqualTo(44f));
                Assert.That(view.NoRushButton.gameObject.activeInHierarchy, Is.False);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, capture + "-note-320x568-" + language, 320, 568);
                view.LayoutForViewportAspect(16f / 9f);
                view.Pager.FinishAll();
                RpgFrameCapture.CaptureStoryCanvas(canvas, capture + "-note-" + language);
                view.FinishButton.onClick.Invoke();
                Assert.That(finished, Is.EqualTo(1));
                view.FinishButton.onClick.Invoke();
                Assert.That(finished, Is.EqualTo(1), "The supper ends once.");
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previous);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
