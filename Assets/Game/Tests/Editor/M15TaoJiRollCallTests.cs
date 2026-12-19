using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M15 三·陶霁: Tao Ji answers the memorial roll call, and
    /// the line counts only the answers that actually happened before it (the
    /// Red Salt dock in M07, her father's table in ST-06).
    /// </summary>
    public sealed class M15TaoJiRollCallTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void RecordHomecoming(Dictionary<string, int> values,
            bool welcomeDinnerHeld, bool traveledFar = false)
        {
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            Assert.That(ST06TaoJiHomecomingFacts.TryRecord(
                new ST06HomecomingRecord(
                    ST06ChairResolution.TaoJiExplainsHerself, false,
                    welcomeDinnerHeld, traveledFar,
                    ST06LetterStatus.NotSent, false),
                read, write), Is.True);
        }

        [Test]
        public void EarlierAnswersCountOnlyWhatActuallyHappened()
        {
            Assert.That(M15FinalRollCallSession.CountTaoJiEarlierAnswers(null), Is.EqualTo(0));
            Assert.That(M15FinalRollCallSession.CountTaoJiEarlierAnswers(
                Reader(new Dictionary<string, int>())), Is.EqualTo(0));

            var notRescued = new Dictionary<string, int>();
            ST06TaoJiHomecomingTests.SeedM07(notRescued, taoJiRescued: false);
            Assert.That(M15FinalRollCallSession.CountTaoJiEarlierAnswers(Reader(notRescued)),
                Is.EqualTo(0), "never brought out: she is not in the square");

            var dockOnly = new Dictionary<string, int>();
            ST06TaoJiHomecomingTests.SeedM07(dockOnly, taoJiRescued: true);
            Assert.That(M15FinalRollCallSession.CountTaoJiEarlierAnswers(Reader(dockOnly)),
                Is.EqualTo(1), "rescued, ST-06 not played: only the dock");

            var noSupper = new Dictionary<string, int>();
            ST06TaoJiHomecomingTests.SeedM07(noSupper, taoJiRescued: true);
            RecordHomecoming(noSupper, welcomeDinnerHeld: false);
            Assert.That(M15FinalRollCallSession.CountTaoJiEarlierAnswers(Reader(noSupper)),
                Is.EqualTo(1), "ST-06 without the supper adds no answer");

            var both = new Dictionary<string, int>();
            ST06TaoJiHomecomingTests.SeedM07(both, taoJiRescued: true);
            RecordHomecoming(both, welcomeDinnerHeld: true);
            Assert.That(M15FinalRollCallSession.CountTaoJiEarlierAnswers(Reader(both)),
                Is.EqualTo(2), "dock and supper: this roll call is her third");

            var away = new Dictionary<string, int>();
            ST06TaoJiHomecomingTests.SeedM07(away, taoJiRescued: true);
            RecordHomecoming(away, welcomeDinnerHeld: true, traveledFar: true);
            Assert.That(M15FinalRollCallSession.CountTaoJiEarlierAnswers(Reader(away)),
                Is.EqualTo(0), "gone travelling far: no line is invented for her");
        }

        [Test]
        public void SessionRejectsCountsThatCannotHaveHappened()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new M15FinalRollCallSession(false, 0, null, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new M15FinalRollCallSession(false, 0, null, 3));
            Assert.That(new M15FinalRollCallSession(false, 0).TaoJiEarlierAnswers, Is.EqualTo(0));
        }

        [Test]
        public void ChineseRollCallReadsTaoJiAsHerThirdAnswer() =>
            AssertRollCall(RpgUiLocalization.Chinese, 2, "陶霁", "这是第三次", "这是第二次",
                "m15-taoji-third-zh");

        [Test]
        public void EnglishRollCallReadsTaoJiAsHerThirdAnswer() =>
            AssertRollCall(RpgUiLocalization.English, 2, "Tao Ji", "This is the third time", "the second time",
                "m15-taoji-third-en");

        [Test]
        public void ChineseRollCallReadsTaoJiAsHerSecondAnswerWithoutTheSupper() =>
            AssertRollCall(RpgUiLocalization.Chinese, 1, "陶霁", "这是第二次", "这是第三次", null);

        [Test]
        public void RollCallReadsNoLineForTaoJiWhoIsNotThere()
        {
            foreach (var reader in new[] { 0, 1, 2 })
            {
                var root = new GameObject("M15 roll call without Tao Ji");
                string previousLanguage = RpgUiLocalization.Language;
                M15FinalRollCallView view = null;
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    var session = new M15FinalRollCallSession(false, 2, null, 0);
                    view = new M15FinalRollCallView(root.transform, session, (r, i, s) => { });
                    ChooseReader(view, reader);
                    Assert.That(view.Body.text, Does.Not.Contain("陶霁"));
                    Assert.That(view.Body.text, Does.Contain("七十二"));
                }
                finally
                {
                    view?.Dispose();
                    UnityEngine.Object.DestroyImmediate(root);
                    RpgUiLocalization.SetLanguage(previousLanguage);
                }
            }
        }

        private static void ChooseReader(M15FinalRollCallView view, int reader)
        {
            Button(view, reader).onClick.Invoke();
            Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectIdentityResponse));
        }

        private static UnityEngine.UI.Button Button(M15FinalRollCallView view, int reader) =>
            reader == 0 ? view.ProtagonistReaderButton
            : reader == 1 ? view.HanQiaoReaderButton
            : view.AuntJiangReaderButton;

        private static void AssertRollCall(string language, int earlierAnswers, string name,
            string expected, string notExpected, string capture)
        {
            var root = new GameObject("M15 roll call Tao Ji");
            string previousLanguage = RpgUiLocalization.Language;
            M15FinalRollCallView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                var session = new M15FinalRollCallSession(false, 2, null, earlierAnswers);
                view = new M15FinalRollCallView(root.transform, session, (r, i, s) => { });

                // Every reader names her, before Xiaoqi as on the Red Salt dock.
                for (int reader = 0; reader < 3; reader++)
                {
                    if (reader > 0)
                    {
                        view.PreviousStepButton.onClick.Invoke();
                        Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectReader));
                    }
                    ChooseReader(view, reader);
                    string text = view.Body.text;
                    Assert.That(text, Does.Contain(expected), $"reader={reader}");
                    Assert.That(text, Does.Not.Contain(notExpected), $"reader={reader}");
                    int taoJi = text.IndexOf(expected, StringComparison.Ordinal);
                    int xiaoqi = text.IndexOf(language == RpgUiLocalization.Chinese ? "七十二" : "Seventy-two",
                        StringComparison.Ordinal);
                    Assert.That(xiaoqi, Is.GreaterThan(taoJi), $"reader={reader}");
                }

                // Her answer is a page of its own, under her nameplate.
                var pager = view.Pager;
                bool found = false;
                for (int i = 0; i < 80 && !found; i++)
                {
                    pager.RevealPage();
                    if (pager.CurrentSpeaker == name)
                        found = true;
                    else if (pager.HasMorePages)
                        pager.Continue();
                    else
                        break;
                }
                Assert.That(found, Is.True, "Tao Ji's answer gets its own page");
                Assert.That(view.Heading.text, Does.Contain(name));
                if (capture != null)
                    RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }
    }
}
