using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M15 一: on the dock, between the cold egg and the
    /// registration table, the craftsmen look for work, the doctor in the
    /// medical tent writes down who should answer for each wound, and the
    /// settlement ledger is read out with your name among the debts.
    /// </summary>
    public sealed class M15DocksideTests
    {
        [Test]
        public void DocksideLinesSitBetweenTheEggAndTheRegistrationTable()
        {
            AssertDockside(shenLiAtTheFire: false, capture: "m15-dockside");
            AssertDockside(shenLiAtTheFire: true, capture: null);
        }

        private static void AssertDockside(bool shenLiAtTheFire, string capture)
        {
            var root = new GameObject("M15 dockside");
            string language = RpgUiLocalization.Language;
            M15FinalRollCallView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new M15FinalRollCallSession(false, 2, null, 0, null, shenLiAtTheFire);
                view = new M15FinalRollCallView(root.transform, session, (r, i, s) => { });
                string zh = view.Pager.FullText;
                int egg = zh.IndexOf("拆掉蓝布以后留下的针眼", StringComparison.Ordinal);
                int craftsmen = zh.IndexOf("这儿缺不缺手？", StringComparison.Ordinal);
                int tent = zh.IndexOf("医棚里躺着几个在关城里受了伤的人。大夫一边换药，一边在本子上记：在哪里伤的，谁该担这笔账。", StringComparison.Ordinal);
                int ledger = zh.IndexOf("有的是别人，有的是你。你站住，听完了。", StringComparison.Ordinal);
                int desk = zh.IndexOf("登记桌前", StringComparison.Ordinal);
                Assert.That(egg, Is.GreaterThanOrEqualTo(0));
                Assert.That(craftsmen, Is.GreaterThan(egg));
                Assert.That(tent, Is.GreaterThan(craftsmen));
                Assert.That(ledger, Is.GreaterThan(tent));
                Assert.That(desk, Is.GreaterThan(ledger));
                Assert.That(zh, Does.Not.Contain("\n\n"));
                if (shenLiAtTheFire)
                {
                    int fire = zh.IndexOf("你没有看他们", StringComparison.Ordinal);
                    int shen = zh.IndexOf("今天没有人划名字", StringComparison.Ordinal);
                    int year = zh.IndexOf("又是一年纪念日", StringComparison.Ordinal);
                    Assert.That(shen, Is.GreaterThan(fire));
                    Assert.That(year, Is.GreaterThan(shen));
                }
                else
                {
                    Assert.That(zh, Does.Not.Contain("今天没有人划名字"));
                }

                var canvas = view.Panel.GetComponentInParent<Canvas>();
                if (capture != null)
                {
                    RevealLine(view.Pager, "医棚");
                    RpgFrameCapture.CaptureStoryCanvas(canvas, capture + "-zh");
                }
                view.Dispose();
                view = null;
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view = new M15FinalRollCallView(root.transform,
                    new M15FinalRollCallSession(false, 2, null, 0, null, shenLiAtTheFire), (r, i, s) => { });
                string en = view.Pager.FullText;
                Assert.That(en, Does.Contain("In the medical tent lie a few people hurt inside the pass."));
                Assert.That(en, Does.Contain("Some are yours. You stop and hear it to the end."));
                if (capture != null)
                {
                    RevealLine(view.Pager, "medical tent");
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

        private static void RevealLine(RpgDialoguePager pager, string target)
        {
            pager.Sync();
            for (int turn = 0; turn < pager.PageCount; turn++)
            {
                pager.RevealPage();
                if (pager.PageText.text.Contains(target))
                {
                    Canvas.ForceUpdateCanvases();
                    Assert.That(pager.PageText.preferredHeight,
                        Is.LessThanOrEqualTo(pager.PageText.rectTransform.rect.height + 1f),
                        "The target line must fit on the actual captured page.");
                    return;
                }
                if (!pager.HasMorePages)
                    break;
                pager.NextButton.onClick.Invoke();
            }
            Assert.Fail("The captured page must actually show: " + target);
        }
    }
}
