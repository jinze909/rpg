using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapDiscoveryBannerHudTextSizeTests
    {
        [Test]
        public void DiscoveryBannerLabels_FollowLargeTextSize()
        {
            bool hadSizePref = PlayerPrefs.HasKey(RpgTextSize.PreferenceKey);
            bool previousLarge = RpgTextSize.Large;
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    var root = new GameObject("DiscoveryBannerTextSize_" + lang);
                    try
                    {
                        using (var hud = new RpgMapDiscoveryBannerHud(root.transform))
                        {
                            Assert.That(
                                hud.Enqueue(
                                    lang == RpgUiLocalization.Chinese ? "发现新地标 · 下井主入口" : "New Landmark · Main Shaft",
                                    lang == RpgUiLocalization.Chinese ? "已标记至大地图 · 坐标 (12,8)" : "Marked on World Map · (12,8)"),
                                Is.True);

                            Transform panel = hud.RootObject.transform.Find("BannerPanel");
                            Assert.IsNotNull(panel, "BannerPanel must exist.");

                            var headline = panel.Find("Headline").GetComponent<RpgCjkText>();
                            var subtitle = panel.Find("Subtitle").GetComponent<RpgCjkText>();
                            Assert.IsNotNull(headline, "Headline must use RpgCjkText.");
                            Assert.IsNotNull(subtitle, "Subtitle must use RpgCjkText.");
                            Assert.That(headline.FollowsTextSize, Is.True, "Headline must follow RpgTextSize.");
                            Assert.That(subtitle.FollowsTextSize, Is.True, "Subtitle must follow RpgTextSize.");

                            RpgTextSize.SetLarge(false);
                            Canvas.ForceUpdateCanvases();
                            Assert.That(headline.DrawnFontSize, Is.EqualTo(15), $"Headline standard size ({lang}).");
                            Assert.That(subtitle.DrawnFontSize, Is.EqualTo(12), $"Subtitle standard size ({lang}).");

                            RpgTextSize.SetLarge(true);
                            Canvas.ForceUpdateCanvases();
                            int headlineLarge = headline.DrawnFontSize;
                            int subtitleLarge = subtitle.DrawnFontSize;
                            Assert.That(headlineLarge, Is.InRange(15, RpgTextSize.Scale(15)),
                                $"Headline large size ({lang}).");
                            Assert.That(subtitleLarge, Is.InRange(12, RpgTextSize.Scale(12)),
                                $"Subtitle large size ({lang}).");
                            Assert.That(headlineLarge > 15 || subtitleLarge > 12, Is.True,
                                $"At least one discovery banner label must enlarge under large text ({lang}).");
                            Assert.That(RpgCjkText.DrawnTextOf(headline), Is.Not.Empty);
                            Assert.That(RpgCjkText.DrawnTextOf(subtitle), Is.Not.Empty);

                            RpgTextSize.SetLarge(false);
                            Canvas.ForceUpdateCanvases();
                            Assert.That(headline.DrawnFontSize, Is.EqualTo(15), $"Headline restored size ({lang}).");
                            Assert.That(subtitle.DrawnFontSize, Is.EqualTo(12), $"Subtitle restored size ({lang}).");
                        }
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(root);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                RpgTextSize.SetLarge(previousLarge);
                if (!hadSizePref)
                    PlayerPrefs.DeleteKey(RpgTextSize.PreferenceKey);
            }
        }
    }
}
