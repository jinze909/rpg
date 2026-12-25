using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapExpeditionDigestHudPanelTextSizeTests
    {
        [Test]
        public void ExpeditionDigestLabels_FollowLargeTextSizeAndStayInsideBounds()
        {
            bool hadSizePref = PlayerPrefs.HasKey(RpgTextSize.PreferenceKey);
            bool previousLarge = RpgTextSize.Large;
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("ExpeditionDigestLargeTextSizeRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapExpeditionDigestHudPanel(root.transform, boot))
                {
                    Assert.That(panel.Show(3f), Is.True);
                    Transform panelRoot = root.transform.Find("MapExpeditionDigestHudPanel");
                    Assert.IsNotNull(panelRoot, "MapExpeditionDigestHudPanel root must exist.");

                    var allLabels = panelRoot.GetComponentsInChildren<RpgCjkText>(true);
                    Assert.That(allLabels.Length, Is.EqualTo(6),
                        "Expedition digest panel must have 6 RpgCjkText labels.");
                    foreach (var label in allLabels)
                        Assert.That(label.FollowsTextSize, Is.True, label.name + " must follow RpgTextSize.");

                    foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                    {
                        RpgUiLocalization.SetLanguage(lang);
                        foreach (float aspect in new[] { 16f / 9f, 320f / 800f, 320f / 568f })
                        {
                            panel.LayoutForViewportAspect(aspect);

                            RpgTextSize.SetLarge(false);
                            Canvas.ForceUpdateCanvases();
                            foreach (var label in allLabels)
                            {
                                Assert.That(label.DrawnFontSize, Is.EqualTo(label.fontSize),
                                    $"{label.name} standard size ({lang}, aspect={aspect:F2}).");
                            }

                            RpgTextSize.SetLarge(true);
                            Canvas.ForceUpdateCanvases();
                            int scaledCount = 0;
                            foreach (var label in allLabels)
                            {
                                int expectedBase = label.fontSize;
                                int expectedLarge = RpgTextSize.Scale(expectedBase);
                                Assert.That(label.DrawnFontSize, Is.InRange(expectedBase, expectedLarge),
                                    $"{label.name} large size ({lang}, aspect={aspect:F2}).");
                                if (label.DrawnFontSize > expectedBase)
                                    scaledCount++;

                                RequireFullVisibleText(label, lang, aspect);
                            }

                            Assert.That(scaledCount, Is.GreaterThan(0),
                                $"At least one expedition digest label must scale up under large text ({lang}, aspect={aspect:F2}).");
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
            float scale = fullSettings.scaleFactor > 0f ? fullSettings.scaleFactor : 1f;
            fullSettings.resizeTextForBestFit = false;
            fullSettings.fontSize = actual.fontSizeUsedForBestFit > 0
                ? Mathf.Max(1, Mathf.RoundToInt(actual.fontSizeUsedForBestFit / scale))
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
