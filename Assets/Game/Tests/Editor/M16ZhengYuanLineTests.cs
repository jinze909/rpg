using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M16 四·RC-02 收养: when RC-05 also verified the real
    /// Zheng Yuan and brought him under the same roof, Shi Leng's letter ends
    /// with a line Zheng Yuan added left-handed. Without that verification the
    /// letter stays as it was.
    /// </summary>
    public sealed class M16ZhengYuanLineTests
    {
        [Test]
        public void ShiLengsLetterEndsWithZhengYuansLeftHandedLine()
        {
            string zh = ReadShiLengLetter(true, "m16-shi-leng-zheng-yuan", out string en);
            StringAssert.Contains("一滴雨也没漏", zh);
            StringAssert.Contains("是用左手写的：“屋顶我也上去看过了。郑沅。”", zh);
            Assert.That(zh.IndexOf("一滴雨也没漏", System.StringComparison.Ordinal),
                Is.LessThan(zh.IndexOf("屋顶我也上去看过了", System.StringComparison.Ordinal)));
            StringAssert.Contains("I've been up on the roof too. Zheng Yuan.", en);
        }

        [Test]
        public void WithoutTheVerifiedZhengYuanTheLetterIsUnchanged()
        {
            string zh = ReadShiLengLetter(false, null, out string en);
            StringAssert.Contains("一滴雨也没漏", zh);
            Assert.That(zh, Does.Not.Contain("郑沅"));
            Assert.That(en, Does.Not.Contain("Zheng Yuan"));
        }

        private static void RevealLine(RpgDialoguePager pager, string target)
        {
            pager.Sync();
            pager.RevealPage();
            while (!pager.PageText.text.Contains(target) && pager.HasMorePages)
            {
                pager.NextButton.onClick.Invoke();
                pager.RevealPage();
            }
            Assert.That(pager.PageText.text.Contains(target), Is.True,
                "The captured page must actually show: " + target);
        }

        private static string ReadShiLengLetter(bool zhengYuanVerified, string capture, out string en)
        {
            var root = new GameObject("M16 Zheng Yuan line");
            string originalLanguage = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values,
                    borrowedName: RC02Resolution.AdoptAsShiLeng,
                    thirdSquad: RC05Resolution.CivilianPardon,
                    zhengYuanVerified: zhengYuanVerified);
                using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                    () => M16RespectAgencyTone.RespectedOthersChoices,
                    key => values.TryGetValue(key, out int value) ? value : 0,
                    (key, value) => values[key] = value))
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.IsTrue(host.TryOpen());
                    var view = host.ActiveView;
                    view.ProceedToDeskButton.onClick.Invoke();
                    view.ReadNextLetterButton.onClick.Invoke();
                    view.ReadNextLetterButton.onClick.Invoke();
                    Assert.AreEqual(M16DeliveredLettersFlags.RC02ZhengYuan, view.LastReadLetter);
                    string zh = view.Body.text;
                    var canvas = view.Body.GetComponentInParent<Canvas>();
                    if (capture != null)
                    {
                        RevealLine(view.Pager, "屋顶我也上去看过了");
                        RpgFrameCapture.CaptureStoryCanvas(canvas, capture + "-zh");
                    }
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    en = view.Body.text;
                    if (capture != null)
                    {
                        RevealLine(view.Pager, "roof too");
                        RpgFrameCapture.CaptureStoryCanvas(canvas, capture + "-en");
                    }
                    return zh;
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLanguage);
                Object.DestroyImmediate(root);
            }
        }
    }
}
