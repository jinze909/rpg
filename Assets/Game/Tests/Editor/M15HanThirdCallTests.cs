using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M15 四·对白: when Han Qiao reads and you answer in public,
    /// he notes you did not wait for three this time, but only when the M00
    /// memorial roll call was answered on the third call.
    /// </summary>
    public sealed class M15HanThirdCallTests
    {
        [Test]
        public void SessionReadsTheM00Answer()
        {
            foreach (M00RollCallOutcome outcome in new[]
            {
                M00RollCallOutcome.AnsweredFirst, M00RollCallOutcome.AnsweredSecond,
                M00RollCallOutcome.AnsweredThird, M00RollCallOutcome.Silent, M00RollCallOutcome.LeftCrowd
            })
            {
                var values = new Dictionary<string, int>
                {
                    [M00RollCallFacts.IdentityRevealKey] = M00RollCallFacts.Encode(outcome)
                };
                Assert.That(M15FinalRollCallSession.ReadAnsweredOnThirdCallAtM00(
                        key => values.TryGetValue(key, out int v) ? v : 0),
                    Is.EqualTo(outcome == M00RollCallOutcome.AnsweredThird), outcome.ToString());
            }
            Assert.That(M15FinalRollCallSession.ReadAnsweredOnThirdCallAtM00(_ => 0), Is.False);
            Assert.That(M15FinalRollCallSession.ReadAnsweredOnThirdCallAtM00(null), Is.False);
        }

        [Test]
        public void HanQiaoNotesYouDidNotWaitThisTime()
        {
            AssertAnswer(thirdCall: true, hanReads: true, expected: true, capture: "m15-han-third-call");
            AssertAnswer(thirdCall: false, hanReads: true, expected: false, capture: null);
            AssertAnswer(thirdCall: true, hanReads: false, expected: false, capture: null);
        }

        private static void AssertAnswer(bool thirdCall, bool hanReads, bool expected, string capture)
        {
            var root = new GameObject("M15 Han third call");
            string language = RpgUiLocalization.Language;
            M15FinalRollCallView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new M15FinalRollCallSession(false, 2, null, 0, null, false, thirdCall);
                Assert.That(session.AnsweredOnThirdCallAtM00, Is.EqualTo(thirdCall));
                view = new M15FinalRollCallView(root.transform, session, (r, i, s) => { });
                if (hanReads)
                    view.HanQiaoReaderButton.onClick.Invoke();
                else
                    view.ProtagonistReaderButton.onClick.Invoke();
                view.PublicTrueNameButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectSteleInscription));
                string zh = view.Pager.FullText;
                Assert.That(zh.Contains("韩峤：“你这次没有等三遍。”"), Is.EqualTo(expected));
                Assert.That(zh.Contains("你：“这次我知道该怎么答了。”"), Is.EqualTo(expected));
                if (expected)
                    Assert.That(zh.IndexOf("没有等三遍", StringComparison.Ordinal),
                        Is.GreaterThan(zh.IndexOf("写了一个字：在", StringComparison.Ordinal)));
                var canvas = view.Panel.GetComponentInParent<Canvas>();
                if (capture != null)
                {
                    while (view.Pager.HasMorePages && !view.Pager.CurrentPage.Contains("没有等三遍"))
                    {
                        view.Pager.RevealPage();
                        view.Pager.Continue();
                    }
                    view.Pager.RevealPage();
                    RpgFrameCapture.CaptureStoryCanvas(canvas, capture + "-zh");
                }
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(view.Pager.FullText.Contains("You didn't wait for three this time."),
                    Is.EqualTo(expected));
                if (capture != null)
                {
                    while (view.Pager.HasMorePages && !view.Pager.CurrentPage.Contains("wait for three"))
                    {
                        view.Pager.RevealPage();
                        view.Pager.Continue();
                    }
                    view.Pager.RevealPage();
                    RpgFrameCapture.CaptureStoryCanvas(canvas, capture + "-en");
                }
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
