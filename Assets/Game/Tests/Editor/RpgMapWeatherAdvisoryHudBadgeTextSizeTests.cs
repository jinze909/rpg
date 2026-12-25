using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapWeatherAdvisoryHudBadgeTextSizeTests
    {
        [Test]
        public void WeatherAdvisoryLabels_FollowLargeTextSizeAndStayInsideBounds()
        {
            bool hadSizePref = PlayerPrefs.HasKey(RpgTextSize.PreferenceKey);
            bool previousLarge = RpgTextSize.Large;
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("WeatherAdvisoryLargeTextSizeRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.RedSaltHarbor,
                    overrideTileSlices: new Sprite[] { null }))
                using (var badge = new RpgMapWeatherAdvisoryHudBadge(root.transform, boot))
                {
                    var allLabels = root.GetComponentsInChildren<RpgCjkText>(true);
                    Assert.That(allLabels.Length, Is.EqualTo(3));

                    RpgCjkText riskLabel = null;
                    RpgCjkText advisoryLabel = null;
                    RpgCjkText ambientLabel = null;
                    foreach (var label in allLabels)
                    {
                        Assert.That(label.FollowsTextSize, Is.True, label.name + " must follow RpgTextSize.");
                        if (label.name == "RiskLabel") riskLabel = label;
                        else if (label.name == "AdvisoryLabel") advisoryLabel = label;
                        else if (label.name == "AmbientForecastLabel") ambientLabel = label;
                    }

                    Assert.IsNotNull(riskLabel);
                    Assert.IsNotNull(advisoryLabel);
                    Assert.IsNotNull(ambientLabel);

                    var layoutMethod = typeof(RpgMapWeatherAdvisoryHudBadge).GetMethod(
                        "LayoutForBottomHud",
                        BindingFlags.Instance | BindingFlags.NonPublic);
                    Assert.IsNotNull(layoutMethod, "LayoutForBottomHud method must exist.");

                    foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                    {
                        RpgUiLocalization.SetLanguage(lang);
                        foreach (bool portrait in new[] { false, true })
                        {
                            layoutMethod.Invoke(badge, new object[] { portrait, 16f });
                            badge.Refresh(5.5f);

                            int expectedBase = portrait ? 48 : 14;
                            int expectedLarge = RpgTextSize.Scale(expectedBase);

                            RpgTextSize.SetLarge(false);
                            Canvas.ForceUpdateCanvases();
                            foreach (var label in allLabels)
                            {
                                Assert.That(label.DrawnFontSize, Is.EqualTo(expectedBase),
                                    $"{label.name} standard size ({lang}, portrait={portrait}).");
                            }

                            RpgTextSize.SetLarge(true);
                            Canvas.ForceUpdateCanvases();
                            if (portrait || lang == RpgUiLocalization.Chinese)
                            {
                                Assert.That(riskLabel.DrawnFontSize, Is.EqualTo(expectedLarge),
                                    $"RiskLabel large size ({lang}, portrait={portrait}).");
                            }
                            else
                            {
                                Assert.That(riskLabel.DrawnFontSize, Is.InRange(expectedBase, expectedLarge),
                                    $"RiskLabel large size ({lang}, portrait={portrait}).");
                            }
                            Assert.That(advisoryLabel.DrawnFontSize, Is.InRange(expectedBase, expectedLarge),
                                $"AdvisoryLabel large size ({lang}, portrait={portrait}).");
                            Assert.That(ambientLabel.DrawnFontSize, Is.InRange(expectedBase, expectedLarge),
                                $"AmbientForecastLabel large size ({lang}, portrait={portrait}).");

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
            float scale = settings.scaleFactor > 0f ? settings.scaleFactor : 1f;
            fullSettings.fontSize = actual.fontSizeUsedForBestFit > 0
                ? Mathf.Max(1, Mathf.RoundToInt(actual.fontSizeUsedForBestFit / scale))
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
