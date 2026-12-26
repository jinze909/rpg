using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapReconPulseHudBarTextSizeTests
    {
        [Test]
        public void ReconPulseLabels_FollowLargeTextSizeAndStayInsideBounds()
        {
            bool hadSizePref = PlayerPrefs.HasKey(RpgTextSize.PreferenceKey);
            bool previousLarge = RpgTextSize.Large;
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("ReconPulseLargeTextSizeRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var bar = new RpgMapReconPulseHudBar(root.transform, boot, cooldownSeconds: 4f))
                {
                    Assert.IsTrue(bar.TryClickPulseScan(10f));
                    Assert.Greater(bar.LastPingCount, 0);

                    var allLabels = root.GetComponentsInChildren<RpgCjkText>(true);
                    Assert.That(allLabels.Length, Is.EqualTo(3));

                    RpgCjkText scanLabel = null;
                    RpgCjkText bannerLabel = null;
                    RpgCjkText pingsLabel = null;
                    foreach (var label in allLabels)
                    {
                        Assert.That(label.FollowsTextSize, Is.True, label.name + " must follow RpgTextSize.");
                        if (label.name == "Text") scanLabel = label;
                        else if (label.name == "BannerLabel") bannerLabel = label;
                        else if (label.name == "PingsLabel") pingsLabel = label;
                    }

                    Assert.IsNotNull(scanLabel);
                    Assert.IsNotNull(bannerLabel);
                    Assert.IsNotNull(pingsLabel);

                    var layoutMethod = typeof(RpgMapReconPulseHudBar).GetMethod(
                        "LayoutForBottomHud",
                        BindingFlags.Instance | BindingFlags.NonPublic);
                    Assert.IsNotNull(layoutMethod, "LayoutForBottomHud method must exist.");

                    foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                    {
                        RpgUiLocalization.SetLanguage(lang);
                        bar.UpdateCooldownDisplay(10f);
                        foreach (bool portrait in new[] { false, true })
                        {
                            layoutMethod.Invoke(bar, new object[] { portrait });

                            int scanBase = portrait ? 44 : 14;
                            int bannerBase = portrait ? 44 : 14;
                            int pingsBase = portrait ? 44 : 16;

                            RpgTextSize.SetLarge(false);
                            Canvas.ForceUpdateCanvases();
                            Assert.That(scanLabel.DrawnFontSize, Is.EqualTo(scanBase),
                                $"ScanButton standard size ({lang}, portrait={portrait}).");
                            Assert.That(bannerLabel.DrawnFontSize, Is.EqualTo(bannerBase),
                                $"BannerLabel standard size ({lang}, portrait={portrait}).");
                            Assert.That(pingsLabel.DrawnFontSize, Is.EqualTo(pingsBase),
                                $"PingsLabel standard size ({lang}, portrait={portrait}).");

                            RpgTextSize.SetLarge(true);
                            Canvas.ForceUpdateCanvases();
                            Assert.That(scanLabel.DrawnFontSize, Is.EqualTo(RpgTextSize.Scale(scanBase)),
                                $"ScanButton large size ({lang}, portrait={portrait}).");
                            Assert.That(bannerLabel.DrawnFontSize,
                                Is.InRange(bannerBase, RpgTextSize.Scale(bannerBase)),
                                $"BannerLabel large size ({lang}, portrait={portrait}).");
                            Assert.That(pingsLabel.DrawnFontSize,
                                Is.InRange(pingsBase, RpgTextSize.Scale(pingsBase)),
                                $"PingsLabel large size ({lang}, portrait={portrait}).");

                            foreach (var label in allLabels)
                            {
                                Assert.That(label.rectTransform.rect.height + 1f,
                                    Is.GreaterThanOrEqualTo(label.preferredHeight),
                                    $"{label.name} preferredHeight must fit ({lang}, portrait={portrait}).");
                                RequireFullVisibleText(label, lang, portrait);
                            }
                        }
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                RpgTextSize.SetLarge(previousLarge);
                if (!hadSizePref)
                    PlayerPrefs.DeleteKey(RpgTextSize.PreferenceKey);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void RequireFullVisibleText(RpgCjkText label, string lang, bool portrait)
        {
            var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
            if (settings.resizeTextForBestFit)
                settings.resizeTextMaxSize = label.DrawnFontSize;
            else
                settings.fontSize = label.DrawnFontSize;

            string drawn = RpgCjkText.DrawnTextOf(label);
            Assert.That(label.cachedTextGenerator.Populate(drawn, settings), Is.True,
                $"{label.name} must populate in large text ({lang}, portrait={portrait}).");

            var actual = label.cachedTextGenerator;
            var fullSettings = label.GetGenerationSettings(label.rectTransform.rect.size);
            fullSettings.resizeTextForBestFit = false;
            fullSettings.fontSize = actual.fontSizeUsedForBestFit > 0
                ? actual.fontSizeUsedForBestFit
                : label.DrawnFontSize;
            fullSettings.verticalOverflow = VerticalWrapMode.Overflow;
            using (var full = new TextGenerator())
            {
                Assert.That(full.Populate(drawn, fullSettings), Is.True);
                Assert.That(actual.characterCountVisible, Is.EqualTo(full.characterCountVisible),
                    $"{label.name} must keep all text visible under large text size ({lang}, portrait={portrait}).");
            }
        }
    }
}
