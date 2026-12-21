using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M10 三·开口: when the M00 roll call was answered on the
    /// third call (identity_reveal = 应声第3遍), Han Qiao speaks first in
    /// the back corridor: "你等了三遍。我数了。" Otherwise you speak first.
    /// </summary>
    public sealed class M10HanWaitedThreeTests
    {
        private static string CorridorText(bool waitedForThirdCall, bool passReader = true)
        {
            var root = new GameObject("M10 Han Qiao counted the calls");
            M10AssemblyView view = null;
            try
            {
                M10AssemblySession session = M10AssemblyViewLifecycleTests.CreateVerifiedSession();
                view = new M10AssemblyView(root.transform, session,
                    () => true, () => true, () => false, () => false, () => { },
                    waitedForThirdCall: passReader ? () => waitedForThirdCall : (System.Func<bool>)null);
                view.ObserveNoticeButton.onClick.Invoke();
                view.ReconcileRecordsButton.onClick.Invoke();
                Assert.That(session.Phase, Is.EqualTo(M10AssemblyPhase.HanQiaoConfrontation));
                return view.Body.text;
            }
            finally
            {
                view?.Dispose();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void HanQiaoSaysHeCountedOnlyWhenYouAnsweredOnTheThirdCall()
        {
            string waited = RpgUiLocalization.Get("m10.assembly.corridor.waited_three");
            string opening = RpgUiLocalization.Get("m10.assembly.corridor.opening");
            string carries = RpgUiLocalization.Get("m10.assembly.corridor.carries_copy");

            Assert.That(CorridorText(true), Is.EqualTo(opening + waited + carries),
                "He speaks first, then you lay out the copy.");
            Assert.That(CorridorText(false), Is.EqualTo(opening + carries));
            Assert.That(CorridorText(true, passReader: false), Is.EqualTo(opening + carries),
                "Without the M00 reading nothing is assumed.");
        }

        [Test]
        public void SavedM00CallReachesM10CorridorInShortPortrait()
        {
            const int width = 320;
            const int height = 568;
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("M10 corridor on a short portrait");
            try
            {
                foreach (bool zh in new[] { true, false })
                {
                    RpgUiLocalization.SetLanguage(zh ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                    foreach (bool waited in new[] { true, false })
                    {
                        var facts = new System.Collections.Generic.Dictionary<string, int>();
                        System.Func<string, int> read = k => facts.TryGetValue(k, out int v) ? v : 0;
                        System.Action<string, int> write = (k, v) => facts[k] = v;
                        var calls = new M00RollCallSequence();
                        calls.Begin();
                        int answerAt = waited ? 3 : 2;
                        for (int i = 1; i < answerAt; i++)
                        {
                            calls.Respond(M00RollCallChoice.RemainSilent);
                            Assert.That(calls.AdvanceAfterUnansweredCall(), Is.True);
                        }
                        calls.Respond(M00RollCallChoice.Answer);
                        Assert.That(M00RollCallFacts.TryRecord(calls, read, write), Is.True);
                        M10WorldNoticeThreeTests.SeedThroughM09BerthTable(facts);
                        Assert.That(M10WorldNoticeThreeFacts.TryRecord(read, write), Is.True);
                        var before = new System.Collections.Generic.Dictionary<string, int>(facts);
                        using (var host = new M10AssemblyHost(root.transform,
                            () => true, () => true, () => true, read, write))
                        {
                            Assert.That(host.TryOpen(), Is.True);
                            var view = host.ActiveView;
                            var session = host.Session;
                            Assert.That(session.Phase, Is.EqualTo(M10AssemblyPhase.ThreeRecordReconciliation));
                            view.ReconcileRecordsButton.onClick.Invoke();
                            Assert.That(session.Phase, Is.EqualTo(M10AssemblyPhase.HanQiaoConfrontation));
                            view.LayoutForViewportAspect((float)width / height);
                            var pager = view.Pager;
                            var canvas = view.Body.GetComponentInParent<Canvas>();
                            Assert.That(canvas, Is.Not.Null);
                            var actual = new System.Text.StringBuilder();
                            var authoredPages = new System.Text.StringBuilder();
                            var marker = Compact(zh ? "你等了三遍。我数了。" : "You waited for the third call. I counted.");
                            int visibleMarkerPages = 0;
                            var variant = waited ? "third-call" : "second-call";
                            var lang = zh ? "zh" : "en";
                            for (int page = 0, count = pager.PageCount; page < count; page++)
                            {
                                pager.RevealPage();
                                Assert.That(pager.PageIndex, Is.EqualTo(page));
                                Canvas.ForceUpdateCanvases();
                                var shown = pager.PageText;
                                Assert.That(shown.text, Is.Not.Empty);
                                Assert.That(shown.preferredHeight,
                                    Is.LessThanOrEqualTo(shown.rectTransform.rect.height + 1f));
                                // The nameplate owns the speaker; the rendered body intentionally omits the prefix.
                                Assert.That(Compact(shown.text), Is.EqualTo(Compact(
                                    RpgDialoguePager.Spoken(pager.CurrentPage, pager.Speakers))));
                                authoredPages.Append(pager.CurrentPage);
                                actual.Append(shown.text);
                                if (Compact(shown.text).Contains(marker))
                                {
                                    visibleMarkerPages++;
                                    Assert.That(pager.CurrentSpeaker, Is.EqualTo(zh ? "韩峤" : "Han Qiao"));
                                    Assert.That(view.Heading.text, Is.EqualTo(pager.CurrentSpeaker));
                                }
                                RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                                    "m10-corridor-" + variant + "-" + lang + "-320x568-p" + (page + 1),
                                    width, height);
                                if (!pager.HasMorePages)
                                    break;
                                Assert.That(pager.NextButton.IsInteractable(), Is.True);
                                pager.NextButton.onClick.Invoke();
                            }
                            var text = Compact(actual.ToString());
                            Assert.That(Compact(authoredPages.ToString()), Is.EqualTo(Compact(pager.FullText)),
                                "No canonical pagination glyph can be omitted or repeated.");
                            Assert.That(text.Contains(marker), Is.EqualTo(waited));
                            Assert.That(visibleMarkerPages, Is.EqualTo(waited ? 1 : 0));
                            Assert.That(session.Phase, Is.EqualTo(M10AssemblyPhase.HanQiaoConfrontation),
                                "Reading the corridor has not chosen a response.");
                            CollectionAssert.AreEquivalent(before, facts,
                                "Looking at this passage must not write a new assembly fact.");
                        }
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(root);
            }
        }

        private static string Compact(string s) =>
            System.Text.RegularExpressions.Regex.Replace(s, @"\s+", "");

        [Test]
        public void TheLineIsTheScriptsInBothLanguages()
        {
            Assert.That(RpgUiLocalization.Get("m10.assembly.corridor.waited_three", RpgUiLocalization.Chinese),
                Does.Contain("韩峤：“你等了三遍。我数了。”"));
            Assert.That(RpgUiLocalization.Get("m10.assembly.corridor.waited_three", RpgUiLocalization.English),
                Does.Contain("Han Qiao: \"You waited for the third call. I counted.\""));
        }
    }
}
