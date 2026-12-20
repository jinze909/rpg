using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M16 二·小七写名: when M15 read out the name Xiaoqi chose
    /// himself, he is at the open workshop looking up at it on the wall and
    /// trades lines with Shen Li; with no name of his own, nobody writes one
    /// for him.
    /// </summary>
    public sealed class M16XiaoqiWallTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        [Test]
        public void XiaoqiWritesOnTheWallOnlyWhenHeChoseAName()
        {
            AssertWorkshop(false, true, "m16-workshop-xiaoqi");
            AssertWorkshop(true, false, null);
        }

        private static void AssertWorkshop(bool byNumber, bool named, string capture)
        {
            var root = new GameObject("M16 Xiaoqi wall");
            string language = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values, xiaoqiByNumber: byNumber);
                using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                    () => M16RespectAgencyTone.RespectedOthersChoices, Reader(values),
                    (key, value) => values[key] = value))
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(host.TryOpen(), Is.True);
                    Assert.That(host.Session.XiaoqiChoseHisName, Is.EqualTo(named));
                    var view = host.ActiveView;
                    view.VisitWorkshopButton.onClick.Invoke();
                    string zh = view.Pager.FullText;
                    Assert.That(zh.Contains("小七：“我把名字写在墙上了。”"), Is.EqualTo(named));
                    Assert.That(zh.Contains("小七：“那是我的歪。”"), Is.EqualTo(named));
                    Assert.That(zh.Contains("用粉笔写了一个名字"), Is.False, "nobody else writes his name");
                    StringAssert.Contains("沈砾擦着手出来", zh);
                    Assert.That(zh.IndexOf("沈砾擦着手出来", StringComparison.Ordinal),
                        Is.GreaterThan(zh.IndexOf("债主", StringComparison.Ordinal)));
                    Assert.That(zh, Does.Not.Contain("\n\n"));
                    var canvas = view.Body.GetComponentInParent<Canvas>();
                    view.Pager.FinishAll();
                    if (capture != null)
                        RpgFrameCapture.CaptureStoryCanvas(canvas, capture + "-zh");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    string en = view.Pager.FullText;
                    Assert.That(en.Contains("Xiaoqi: \"That's my crooked.\""), Is.EqualTo(named));
                    Assert.That(en.Contains("someone has chalked a name"), Is.False);
                    view.Pager.FinishAll();
                    if (capture != null)
                        RpgFrameCapture.CaptureStoryCanvas(canvas, capture + "-en");
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
