using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M09 三·改船（第二次）: while Shen Li still takes part,
    /// the boat pulls away from the east-shore jetty on Qi Que's and her four
    /// lines over the berth table ("我按实有的床位划了线……"). Otherwise the
    /// crossing ends as before.
    /// </summary>
    public sealed class M09QiQueBerthLineTests
    {
        private static string CompletedText(bool shenLiPresent)
        {
            var root = new GameObject("M09 Qi Que berth line");
            var session = new M09EastShoreNightCrossingSession(2);
            M09EastShoreNightCrossingView view = null;
            try
            {
                view = new M09EastShoreNightCrossingView(root.transform, session, 2,
                    count => true, _ => { }, shenLiPresent);
                for (int i = 0; i < 6 && session.Stage != M09NightCrossingStage.Completed; i++)
                    view.ListenOrProceedButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M09NightCrossingStage.Completed));
                Assert.That(session.Outcome, Is.EqualTo(M09RuiyaOutcome.Rescued));
                return view.Body.text;
            }
            finally
            {
                view?.Dispose();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void QiQueAndShenLiTalkOverTheBerthTableOnlyWhileSheIsAboard()
        {
            string departure = RpgUiLocalization.Get("m09.east_shore.departure.shen_li");
            Assert.That(CompletedText(true), Does.EndWith(departure),
                "The exchange closes the crossing, after the recruiter's skiff.");
            Assert.That(CompletedText(false), Does.Not.Contain(departure));
        }

        [Test]
        public void TheExchangeIsTheScriptsFourLines()
        {
            string zh = RpgUiLocalization.Get("m09.east_shore.departure.shen_li", RpgUiLocalization.Chinese);
            Assert.That(zh, Does.Contain("祁雀：“我按实有的床位划了线。你每多一个名字，我就得再算一碗饭。”"));
            Assert.That(zh, Does.Contain("沈砾：“那我少吃。”"));
            Assert.That(zh, Does.Contain("祁雀：“你少吃，我的船工就看着你吃。你觉得谁更难受？”"));
            Assert.That(zh, Does.EndWith("沈砾没有答。她把那张表拿过去，看了很久，又还了回来。"));
            Assert.That(RpgUiLocalization.Get("m09.east_shore.departure.shen_li", RpgUiLocalization.English),
                Does.Contain("Shen Li: \"Then I'll eat less.\""));
        }
        [Test]
        public void ShortEnglishFerryDepartureReadsBeforeLeaving()
        {
            AssertDepartureAtShortPortrait(false);
        }

        [Test]
        public void ShortChineseFerryDepartureReadsBeforeLeaving()
        {
            AssertDepartureAtShortPortrait(true);
        }

        private static void AssertDepartureAtShortPortrait(bool zh)
        {
            string originalLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(zh ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
            try
            {
                foreach (bool aboard in new[] { true, false })
                {
                    int completions = 0;
                    var root = new GameObject("M09 actual short departure");
                    var session = new M09EastShoreNightCrossingSession(2);
                    try
                    {
                        using (var view = new M09EastShoreNightCrossingView(root.transform, session,
                            2, _ => true, _ => completions++, aboard))
                        {
                            view.LayoutForViewportAspect(320f / 568f);
                            for (int i = 0; i < 6 && !session.IsComplete; i++)
                            {
                                view.Pager.FinishAll();
                                Assert.That(view.ListenOrProceedButton.IsInteractable(), Is.True);
                                view.ListenOrProceedButton.onClick.Invoke();
                            }
                            Assert.That(session.Outcome, Is.EqualTo(M09RuiyaOutcome.Rescued));
                            var pager = view.Pager;
                            var canvas = view.Body.GetComponentInParent<Canvas>();
                            var read = new System.Text.StringBuilder();
                            string locale = zh ? "zh" : "en";
                            string stage = aboard ? "aboard" : "absent";
                            if (aboard)
                                Assert.That(pager.PageCount, Is.GreaterThan(1),
                                    "The added departure dialogue must actually be paged.");
                            var finishHitArea = view.FinishButton.GetComponent<CanvasGroup>();
                            Assert.That(finishHitArea, Is.Not.Null);
                            for (int i = 0, count = pager.PageCount; i < count; i++)
                            {
                                pager.RevealPage();
                                Assert.That(pager.PageIndex, Is.EqualTo(i));
                                Canvas.ForceUpdateCanvases();
                                var page = pager.PageText;
                                Assert.That(page.preferredHeight, Is.LessThanOrEqualTo(page.rectTransform.rect.height + 1f));
                                read.Append(page.text);
                                RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                                    $"m09-berth-departure-{locale}-{stage}-320x568-p{i + 1}", 320, 568);
                                if (!pager.HasMorePages)
                                    break;
                                // EditMode intentionally keeps hidden Selectables directly invokable.
                                // Verify the pointer gate used by a player rather than IsInteractable here.
                                Assert.That(finishHitArea.alpha, Is.Zero);
                                Assert.That(finishHitArea.blocksRaycasts, Is.False);
                                Assert.That(pager.NextButton.IsInteractable(), Is.True);
                                pager.NextButton.onClick.Invoke();
                            }
                            string text = CompactDeparture(read.ToString());
                            int rice = text.IndexOf(CompactDeparture(zh ? "再算一碗饭" : "one more bowl of rice"),
                                System.StringComparison.Ordinal);
                            int less = text.IndexOf(CompactDeparture(zh ? "那我少吃" : "Then I'll eat less"),
                                System.StringComparison.Ordinal);
                            Assert.That(rice >= 0, Is.EqualTo(aboard));
                            Assert.That(less >= 0, Is.EqualTo(aboard));
                            if (aboard) Assert.That(less, Is.GreaterThan(rice));
                            Assert.That(completions, Is.Zero);
                            Assert.That(finishHitArea.alpha, Is.EqualTo(1f));
                            Assert.That(finishHitArea.blocksRaycasts, Is.True);
                            Assert.That(view.FinishButton.IsInteractable(), Is.True);
                            view.FinishButton.onClick.Invoke();
                            view.FinishButton.onClick.Invoke();
                            Assert.That(completions, Is.EqualTo(1));
                        }
                    }
                    finally
                    {
                        Object.DestroyImmediate(root);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLanguage);
            }
        }

        private static string CompactDeparture(string text) =>
            System.Text.RegularExpressions.Regex.Replace(text, @"\s+", "");

    }
}
