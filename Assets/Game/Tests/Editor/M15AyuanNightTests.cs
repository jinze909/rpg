using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M15 二 (crew_ayuan): the night after the landing follows
    /// what happened to A Yuan. Safe keeps the celebration; lost means nobody
    /// sings and Qi Que speaks of his rudder; badly hurt means the crew sit
    /// with him in the medical tent and no all-unhurt celebration is shown.
    /// </summary>
    public sealed class M15AyuanNightTests
    {
        [Test]
        public void SessionReadsTheSavedOutcome()
        {
            Assert.That(M15FinalRollCallSession.ReadAyuanOutcome(_ => 0).HasValue, Is.False);
            Assert.That(M15FinalRollCallSession.ReadAyuanOutcome(null).HasValue, Is.False);
        }

        [Test]
        public void NoRecordKeepsTheSummaryNight()
        {
            string zh = Harbor(null, oulin: true, shenLi: true, capture: null);
            Assert.That(zh, Does.Contain("有人举碗，也有人背过身"));
            Assert.That(zh, Does.Not.Contain("没有人唱歌"));
            Assert.That(zh, Does.Not.Contain("阿鸢坐在缆桩上"));
            Assert.That(zh, Does.Not.Contain("阿鸢躺在医棚里"));
        }

        [Test]
        public void SafeNightSingsAndScoresTheSoup()
        {
            string zh = Harbor(M14AyuanOutcome.Safe, oulin: true, shenLi: true, capture: "m15-ayuan-night-safe");
            Assert.That(zh, Does.Contain("欧林煮了一锅很难吃的汤：咸鱼头，冷饭"));
            Assert.That(zh, Does.Contain("阿鸢坐在缆桩上，拨了拨弦，又唱起那首没人知道原词的歌。"));
            Assert.That(zh, Does.Contain("她靠着箱子，闭着眼睛听。"));
            Assert.That(zh, Does.Contain("小七喝了一口汤，皱着脸问：“这是几分？”"));
            Assert.That(zh, Does.Contain("欧林：“三分。”"));
            Assert.That(zh, Does.Contain("欧林没有理他。"));
            Assert.That(zh, Does.Not.Contain("没有人唱歌"));
            Assert.That(zh, Does.Not.Contain("有人举碗，也有人背过身"));
            Assert.That(zh.IndexOf("阿鸢坐在缆桩上", StringComparison.Ordinal),
                Is.LessThan(zh.IndexOf("这是几分", StringComparison.Ordinal)));
            AssertShenAfterNight(zh);

            string noOulin = Harbor(M14AyuanOutcome.Safe, oulin: false, shenLi: false, capture: null);
            Assert.That(noOulin, Does.Not.Contain("欧林"));
            Assert.That(noOulin, Does.Not.Contain("这是几分"));
            Assert.That(noOulin, Does.Contain("阿鸢坐在缆桩上"));
            Assert.That(noOulin, Does.Contain("有人举碗，有人碰杯。"));
            Assert.That(noOulin, Does.Contain("你没有看他们。"));
        }

        [Test]
        public void LostNightHasNoSongAndQiQueSpeaks()
        {
            string zh = Harbor(M14AyuanOutcome.Lost, oulin: true, shenLi: true, capture: "m15-ayuan-night-lost");
            Assert.That(zh, Does.Contain("跟阿鸢同船的船工们坐在码头上。有人点了一堆火，没有人唱歌。"));
            Assert.That(zh, Does.Contain("欧林煮了一锅很难吃的汤"));
            Assert.That(zh, Does.Contain("祁雀：“他校的舵偏左半格。我现在也没改。”"));
            Assert.That(zh, Does.Not.Contain("有人举碗"));
            AssertShenAfterNight(zh);

            string noOulin = Harbor(M14AyuanOutcome.Lost, oulin: false, shenLi: false, capture: null);
            Assert.That(noOulin, Does.Not.Contain("欧林"));
            Assert.That(noOulin, Does.Contain("有人端来一锅饭和咸鱼"));
        }

        [Test]
        public void InjuredNightStaysWithHimInTheTent()
        {
            string zh = Harbor(M14AyuanOutcome.SeverelyInjuredRetired, oulin: true, shenLi: true,
                capture: "m15-ayuan-night-injured");
            Assert.That(zh, Does.Contain("阿鸢躺在医棚里"));
            Assert.That(zh, Does.Contain("祁雀把舵手的班次表摊在膝盖上"));
            Assert.That(zh, Does.Contain("有人低声说，活下来就好；也有人在夜里哭。"));
            Assert.That(zh, Does.Not.Contain("有人举碗"));
            Assert.That(zh, Does.Not.Contain("所有人都喝完了"));
            AssertShenAfterNight(zh);
        }

        private static void AssertShenAfterNight(string zh)
        {
            int registration = zh.IndexOf("登记桌前", StringComparison.Ordinal);
            int night = zh.IndexOf("那天夜里", StringComparison.Ordinal);
            int look = zh.IndexOf("你没有看他们", StringComparison.Ordinal);
            int shen = zh.IndexOf("今天没有人划名字", StringComparison.Ordinal);
            int year = zh.IndexOf("又是一年纪念日", StringComparison.Ordinal);
            Assert.That(night, Is.GreaterThan(registration));
            Assert.That(look, Is.GreaterThan(night));
            Assert.That(shen, Is.GreaterThan(look));
            Assert.That(year, Is.GreaterThan(shen));
            Assert.That(zh, Does.Not.Contain("\n\n"));
        }

        private static string Harbor(M14AyuanOutcome? outcome, bool oulin, bool shenLi, string capture)
        {
            var root = new GameObject("M15 A Yuan night");
            string language = RpgUiLocalization.Language;
            M15FinalRollCallView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view = new M15FinalRollCallView(root.transform, Session(outcome, oulin, shenLi), (r, i, s) => { });
                string zh = view.Pager.FullText;
                if (capture != null)
                {
                    RevealLine(view.Pager, outcome == M14AyuanOutcome.Lost ? "偏左半格"
                        : outcome == M14AyuanOutcome.Safe ? "这是几分" : "阿鸢躺在医棚里");
                    RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture + "-zh");
                }
                view.Dispose();
                view = null;
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view = new M15FinalRollCallView(root.transform, Session(outcome, oulin, shenLi), (r, i, s) => { });
                string en = view.Pager.FullText;
                if (outcome == M14AyuanOutcome.Lost)
                    Assert.That(en, Does.Contain("Qi Que: \"He set the rudder half a notch to the left."));
                if (outcome == M14AyuanOutcome.Safe && oulin)
                    Assert.That(en, Does.Contain("Oulin: \"Three.\""));
                if (outcome == M14AyuanOutcome.SeverelyInjuredRetired)
                    Assert.That(en, Does.Contain("That night A Yuan lies in the medical tent."));
                if (capture != null)
                {
                    RevealLine(view.Pager, outcome == M14AyuanOutcome.Lost ? "half a notch"
                        : outcome == M14AyuanOutcome.Safe ? "What score is this?" : "medical tent.");
                    RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture + "-en");
                }
                return zh;
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static M15FinalRollCallSession Session(M14AyuanOutcome? outcome, bool oulin, bool shenLi) =>
            new M15FinalRollCallSession(false, 2, null, 0, null, shenLi, false, null, false, outcome, oulin);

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
