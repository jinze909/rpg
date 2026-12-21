using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M15 二·对白: when Shen Li is still with you, she sits by
    /// you at the dock fire the night after the passage home and says nobody
    /// crossed out a name today; otherwise the lines are left out.
    /// </summary>
    public sealed class M15ShenLiFireTests
    {
        [Test]
        public void HostReadsWhetherShenLiStayedWithYou()
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = key => values.TryGetValue(key, out int v) ? v : 0;
            Assert.That(M16AfternoonArrival.ShenLiStillAround(read), Is.False, "no M08 record");
            Assert.That(new M15FinalRollCallSession(false, 0).ShenLiAtTheFire, Is.False);
            Assert.That(new M15FinalRollCallSession(false, 0, null, 0, null, true).ShenLiAtTheFire, Is.True);
        }

        [Test]
        public void ShenLiSpeaksAtTheFireOnlyWhenSheIsThere()
        {
            AssertFire(true, "m15-shen-li-fire");
            AssertFire(false, null);
        }

        private static void RevealVisibleLine(RpgDialoguePager pager, string speaker, string target)
        {
            pager.Sync();
            for (int turn = 0; turn < pager.PageCount; turn++)
            {
                pager.RevealPage();
                if (pager.PageText.text.Contains(target))
                {
                    Canvas.ForceUpdateCanvases();
                    Assert.That(pager.CurrentSpeaker, Is.EqualTo(speaker));
                    Assert.That(pager.PageText.preferredHeight,
                        Is.LessThanOrEqualTo(pager.PageText.rectTransform.rect.height + 1f),
                        "The target line must fit on the actual captured page.");
                    return;
                }
                if (!pager.HasMorePages)
                    break;
                Assert.That(pager.NextButton.gameObject.activeInHierarchy, Is.True);
                pager.NextButton.onClick.Invoke();
            }
            Assert.Fail("The captured page must actually show: " + target);
        }

        private static void AssertFire(bool present, string capture)
        {
            var root = new GameObject("M15 Shen Li fire");
            string language = RpgUiLocalization.Language;
            M15FinalRollCallView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new M15FinalRollCallSession(false, 2, null, 0, null, present);
                view = new M15FinalRollCallView(root.transform, session, (r, i, s) => { });
                string zh = view.Pager.FullText;
                Assert.That(zh.Contains("沈砾：“今天没有人划名字。”"), Is.EqualTo(present));
                Assert.That(zh.Contains("沈砾：“挺好。”"), Is.EqualTo(present));
                if (present)
                {
                    int fire = zh.IndexOf("你没有看他们", StringComparison.Ordinal);
                    int shen = zh.IndexOf("今天没有人划名字", StringComparison.Ordinal);
                    int year = zh.IndexOf("又是一年纪念日", StringComparison.Ordinal);
                    Assert.That(fire, Is.GreaterThanOrEqualTo(0));
                    Assert.That(shen, Is.GreaterThan(fire));
                    Assert.That(year, Is.GreaterThan(shen));
                }
                Assert.That(zh, Does.Not.Contain("\n\n"));
                var canvas = view.Panel.GetComponentInParent<Canvas>();
                if (capture != null)
                {
                    RevealVisibleLine(view.Pager, "沈砾", "今天没有人划名字");
                    RpgFrameCapture.CaptureStoryCanvas(canvas, capture + "-zh");
                }
                // A language switch may preserve a later page. Start a fresh
                // rendering so the English capture can actually find its first line.
                view.Dispose();
                view = null;
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view = new M15FinalRollCallView(root.transform,
                    new M15FinalRollCallSession(false, 2, null, 0, null, present), (r, i, s) => { });
                canvas = view.Panel.GetComponentInParent<Canvas>();
                string en = view.Pager.FullText;
                Assert.That(en.Contains("Shen Li: \"Nobody crossed out a name today.\""), Is.EqualTo(present));
                if (capture != null)
                {
                    RevealVisibleLine(view.Pager, "Shen Li", "Nobody crossed out a name today.");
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
