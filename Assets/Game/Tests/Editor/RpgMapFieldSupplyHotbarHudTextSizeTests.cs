using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFieldSupplyHotbarHudTextSizeTests
    {
        [Test]
        public void FieldSupplyHotbarLabels_FollowLargeTextSizeAndStayInsideBounds()
        {
            bool hadSizePref = PlayerPrefs.HasKey(RpgTextSize.PreferenceKey);
            bool previousLarge = RpgTextSize.Large;
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("FieldSupplyHotbarLargeTextSizeRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var hotbar = new RpgMapFieldSupplyHotbarHud(root.transform, boot))
                {
                    int expectedCount = 2 + RpgMapBountyAndSupplyCatalog.GetCampSupplies().Count;
                    var allLabels = root.GetComponentsInChildren<RpgCjkText>(true);
                    Assert.That(allLabels.Length, Is.EqualTo(expectedCount));
                    foreach (var label in allLabels)
                        Assert.That(label.FollowsTextSize, Is.True, label.name + " must follow RpgTextSize.");

                    foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                    {
                        RpgUiLocalization.SetLanguage(lang);
                        foreach (float aspect in new[] { 16f / 9f, 320f / 568f })
                        {
                            hotbar.LayoutForViewportAspect(aspect);
                            bool portrait = aspect <= 0.60f;

                            RpgTextSize.SetLarge(false);
                            Canvas.ForceUpdateCanvases();
                            foreach (var label in allLabels)
                            {
                                bool isHeader = label.name == "ActiveBuffsLabel" || label.name == "FeedbackLabel";
                                int expectedBase = portrait ? (isHeader ? 40 : 48) : (isHeader ? 18 : 16);
                                Assert.That(label.DrawnFontSize, Is.EqualTo(expectedBase),
                                    $"{label.name} standard size ({lang}, aspect={aspect:F2}).");
                            }

                            RpgTextSize.SetLarge(true);
                            Canvas.ForceUpdateCanvases();
                            foreach (var label in allLabels)
                            {
                                bool isHeader = label.name == "ActiveBuffsLabel" || label.name == "FeedbackLabel";
                                int expectedBase = portrait ? (isHeader ? 40 : 48) : (isHeader ? 18 : 16);
                                int expectedLarge = RpgTextSize.Scale(expectedBase);
                                if (portrait)
                                {
                                    Assert.That(label.DrawnFontSize, Is.EqualTo(expectedLarge),
                                        $"{label.name} portrait large size ({lang}, aspect={aspect:F2}).");
                                }
                                else
                                {
                                    Assert.That(label.DrawnFontSize, Is.InRange(expectedBase, expectedLarge),
                                        $"{label.name} desktop large size ({lang}, aspect={aspect:F2}).");
                                }

                                RequireFullVisibleText(label, lang, aspect);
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

        private static void RequireFullVisibleText(RpgCjkText label, string lang, float aspect)
        {
            var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
            if (settings.resizeTextForBestFit)
                settings.resizeTextMaxSize = label.DrawnFontSize;
            else
                settings.fontSize = label.DrawnFontSize;

            string drawn = RpgCjkText.DrawnTextOf(label);
            Assert.That(label.cachedTextGenerator.Populate(drawn, settings), Is.True,
                $"{label.name} must populate in large text ({lang}, aspect={aspect:F2}).");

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
                    $"{label.name} must keep all text visible under large text size ({lang}, aspect={aspect:F2}).");
            }
        }
    }
}
