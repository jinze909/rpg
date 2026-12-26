using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLargeMapMinimapAndBeaconHudTextSizeTests
    {
        [Test]
        public void LargeMapMinimapTitle_FollowsLargeTextSizeAndStaysInsideBounds()
        {
            bool hadSizePref = PlayerPrefs.HasKey(RpgTextSize.PreferenceKey);
            bool previousLarge = RpgTextSize.Large;
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("LargeMapMinimapLargeTextSizeRoot");
            RpgLargeMapMinimapAndBeaconHud echoWell = null;
            RpgLargeMapMinimapAndBeaconHud harbor = null;
            RpgLargeMapMinimapAndBeaconHud mineCamp = null;
            try
            {
                echoWell = RpgLargeMapMinimapAndBeaconHud.BuildForEchoWell(
                    root.transform, EchoWellLargeMapLayout.Build());
                harbor = RpgLargeMapMinimapAndBeaconHud.BuildForRedSaltHarbor(
                    root.transform, RedSaltHarborMapLayout.Build());
                mineCamp = RpgLargeMapMinimapAndBeaconHud.BuildForMineCamp(
                    root.transform, M06MineCampMapLayout.Build());

                var huds = new[]
                {
                    ("EchoWell", echoWell),
                    ("RedSaltHarbor", harbor),
                    ("MineCamp", mineCamp)
                };

                foreach (var (name, hud) in huds)
                {
                    var titleLabel = hud.TitleLabel as RpgCjkText;
                    Assert.IsNotNull(titleLabel, $"{name} titleLabel must be RpgCjkText.");
                    Assert.That(titleLabel.FollowsTextSize, Is.True,
                        $"{name} titleLabel must follow RpgTextSize.");
                }

                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    foreach (float aspect in new[] { 16f / 9f, 320f / 568f })
                    {
                        foreach (var (name, hud) in huds)
                        {
                            hud.LayoutForViewportAspect(aspect);
                            var titleLabel = (RpgCjkText)hud.TitleLabel;

                            RpgTextSize.SetLarge(false);
                            Canvas.ForceUpdateCanvases();
                            Assert.That(titleLabel.DrawnFontSize, Is.EqualTo(12),
                                $"{name} standard size ({lang}, aspect={aspect:F2}).");

                            RpgTextSize.SetLarge(true);
                            Canvas.ForceUpdateCanvases();
                            Assert.That(titleLabel.DrawnFontSize, Is.EqualTo(RpgTextSize.Scale(12)),
                                $"{name} large size ({lang}, aspect={aspect:F2}).");

                            RequireFullVisibleText(titleLabel, name, lang, aspect);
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
                echoWell?.Dispose();
                harbor?.Dispose();
                mineCamp?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void RequireFullVisibleText(
            RpgCjkText label, string mapName, string lang, float aspect)
        {
            var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
            settings.resizeTextMaxSize = label.DrawnFontSize;
            string drawn = RpgCjkText.DrawnTextOf(label);
            Assert.That(label.cachedTextGenerator.Populate(drawn, settings), Is.True,
                $"{mapName} titleLabel must populate in large text ({lang}, aspect={aspect:F2}).");

            var actual = label.cachedTextGenerator;
            var fullSettings = label.GetGenerationSettings(label.rectTransform.rect.size);
            float scale = fullSettings.scaleFactor > 0f ? fullSettings.scaleFactor : 1f;
            fullSettings.resizeTextForBestFit = false;
            fullSettings.fontSize = actual.fontSizeUsedForBestFit > 0
                ? Mathf.Max(1, Mathf.RoundToInt(actual.fontSizeUsedForBestFit / scale))
                : label.fontSize;
            fullSettings.verticalOverflow = VerticalWrapMode.Overflow;
            using (var full = new TextGenerator())
            {
                Assert.That(full.Populate(drawn, fullSettings), Is.True);
                Assert.That(actual.characterCountVisible, Is.EqualTo(full.characterCountVisible),
                    $"{mapName} titleLabel must keep all text visible under large text size ({lang}, aspect={aspect:F2}).");
            }
        }
    }
}
