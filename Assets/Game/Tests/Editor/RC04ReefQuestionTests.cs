using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_RC04 三·揭: on Qi Que's own boat Ding Yue is asked one of
    /// two questions before the three ways open, and Qi Que does the sums
    /// herself. The question is presentation only and writes nothing.
    /// </summary>
    public sealed class RC04ReefQuestionTests
    {
        private static RC04DingYueReefSession AfterListening()
        {
            var session = new RC04DingYueReefSession();
            for (int i = 0; i < 3; i++)
                Assert.That(session.SubmitEchoDiscrimination(RC04EchoChoice.SlowHumanEcho), Is.True);
            return session;
        }

        private static string Copy(string key) => RpgUiLocalization.Get(key);

        private static void Press(RC04ReefResolutionView view, Button button)
        {
            view.Pager.FinishAll();
            view.Pager.Sync();
            button.onClick.Invoke();
        }

        [Test]
        public void DingYueIsAskedAboutTheBeastBeforeTheThreeWaysOpen()
        {
            var root = new GameObject("RC04 reef question: the beast");
            RC04ReefResolutionView view = null;
            int calls = 0;
            try
            {
                view = new RC04ReefResolutionView(root.transform, AfterListening(),
                    _ => true, _ => { calls++; return true; });
                view.AskBeforeChoosing();

                Assert.That(view.AwaitingQuestion, Is.True);
                Assert.That(view.Story.text, Is.EqualTo(Copy("rc04.reef_resolution.reef.arrival")));
                Assert.That(view.AskAboutTheBeastButton.gameObject.activeSelf, Is.True);
                Assert.That(view.AskAboutTheNamesButton.gameObject.activeSelf, Is.True);
                foreach (Button way in new[] { view.SongKillButton, view.DecoyKillButton,
                             view.BringDingYueButton, view.BeaconButton })
                    Assert.That(way.gameObject.activeSelf, Is.False, way.name + " waits for the question.");
                Assert.That(view.CanChoose(RC04Resolution.BringDingYueBack), Is.False);
                Assert.That(view.CanChoose(RC04Resolution.LeaveWithSignalBeacon), Is.False);
                view.BringDingYueButton.onClick.Invoke();
                Assert.That(calls, Is.Zero);

                Press(view, view.AskAboutTheBeastButton);

                Assert.That(view.AwaitingQuestion, Is.False);
                Assert.That(view.AskAboutTheBeastButton.gameObject.activeSelf, Is.False);
                Assert.That(view.AskAboutTheNamesButton.gameObject.activeSelf, Is.False);
                Assert.That(view.Story.text, Is.EqualTo(
                    Copy("rc04.reef_resolution.answer.beast") +
                    Copy("rc04.reef_resolution.accusation") +
                    Copy("rc04.reef_resolution.reckoning.qi_que")));
                Assert.That(view.CanChoose(RC04Resolution.BringDingYueBack), Is.True);
                Assert.That(view.CanChoose(RC04Resolution.LeaveWithSignalBeacon), Is.True);

                // A second question cannot be asked once one has been.
                view.AskAboutTheNamesButton.onClick.Invoke();
                Assert.That(view.Story.text, Does.StartWith(Copy("rc04.reef_resolution.answer.beast")));

                Press(view, view.BringDingYueButton);
                Assert.That(calls, Is.EqualTo(1));
                Assert.That(view.ResolutionDelivered, Is.True);
            }
            finally
            {
                view?.Dispose();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void TheNamesQuestionGetsItsOwnAnswer()
        {
            var root = new GameObject("RC04 reef question: the names");
            RC04ReefResolutionView view = null;
            try
            {
                view = new RC04ReefResolutionView(root.transform, AfterListening(),
                    _ => true, _ => true);
                view.AskBeforeChoosing();
                Press(view, view.AskAboutTheNamesButton);

                Assert.That(view.AwaitingQuestion, Is.False);
                Assert.That(view.Story.text, Does.StartWith(Copy("rc04.reef_resolution.answer.names")));
                Assert.That(view.Story.text, Does.Not.Contain(Copy("rc04.reef_resolution.answer.beast")));
                Assert.That(view.Story.text, Does.EndWith(Copy("rc04.reef_resolution.reckoning.qi_que")));
            }
            finally
            {
                view?.Dispose();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void BothLanguagesHaveTheQuestionAndQiQueSpeaksForHerself()
        {
            foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
            {
                foreach (string key in new[]
                         {
                             "rc04.reef_resolution.reef.arrival",
                             "rc04.reef_resolution.ask.beast",
                             "rc04.reef_resolution.ask.names",
                             "rc04.reef_resolution.answer.beast",
                             "rc04.reef_resolution.answer.names",
                             "rc04.reef_resolution.accusation",
                             "rc04.reef_resolution.reckoning.qi_que"
                         })
                    Assert.That(RpgUiLocalization.Get(key, language), Is.Not.Empty.And.Not.EqualTo(key),
                        key + " in " + language);
            }
            Assert.That(RpgUiLocalization.Get("rc04.reef_resolution.reckoning.qi_que", RpgUiLocalization.Chinese),
                Does.Contain("祁雀：“这只兽留着，我的商船每次过海峡都得绕三十里外海"));
            Assert.That(RpgUiLocalization.Get("rc04.reef_resolution.answer.beast", RpgUiLocalization.Chinese),
                Does.Contain("丁岳：“我不是要诱他们。我只是怕雾忘了他们的名字。”"));
        }

        [Test]
        public void WithoutTheQuestionTheReefKeepsItsCondensedPage()
        {
            var root = new GameObject("RC04 reef without the question");
            RC04ReefResolutionView view = null;
            try
            {
                view = new RC04ReefResolutionView(root.transform, AfterListening(),
                    _ => true, _ => true);
                Assert.That(view.AwaitingQuestion, Is.False);
                Assert.That(view.AskAboutTheBeastButton.gameObject.activeSelf, Is.False);
                Assert.That(view.Story.text, Is.EqualTo(Copy("rc04.reef_resolution.reef.body")));
                Assert.That(view.CanChoose(RC04Resolution.BringDingYueBack), Is.True);
            }
            finally
            {
                view?.Dispose();
                Object.DestroyImmediate(root);
            }
        }
    }
}
