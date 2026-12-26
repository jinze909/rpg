using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapCartographyReputationHudPanelTextSizeTests
    {
        [Test]
        public void CartographyReputationHudPanelLabels_FollowLargeTextSizeWithoutTruncation()
        {
            bool hadSizePref = PlayerPrefs.HasKey(RpgTextSize.PreferenceKey);
            bool previousLarge = RpgTextSize.Large;
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("CartographyReputationTextSizeRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapCartographyReputationHudPanel(root.transform, boot))
                {
                    Assert.That(panel.Show(), Is.True);

                    foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                    {
                        RpgUiLocalization.SetLanguage(lang);
                        foreach (float aspect in new[] { 16f / 9f, 320f / 568f })
                        {
                            panel.LayoutForViewportAspect(aspect);

                            var allTexts = root.GetComponentsInChildren<Text>(true);
                            Assert.That(allTexts.Length, Is.GreaterThanOrEqualTo(8),
                                $"Expected cartography reputation labels ({lang}, aspect={aspect:F2}).");
                            foreach (var txt in allTexts)
                            {
                                var cjk = txt as RpgCjkText;
                                Assert.That(cjk, Is.Not.Null, txt.name + " must be RpgCjkText.");
                                Assert.That(cjk.FollowsTextSize, Is.True, txt.name + " must follow RpgTextSize.");
                            }

                            var allLabels = root.GetComponentsInChildren<RpgCjkText>(false);
                            Assert.That(allLabels.Length, Is.GreaterThanOrEqualTo(8));

                            RpgTextSize.SetLarge(false);
                            Canvas.ForceUpdateCanvases();
                            foreach (var label in allLabels)
                            {
                                if (string.IsNullOrEmpty(label.text))
                                    continue;
                                Assert.That(label.DrawnFontSize, Is.EqualTo(label.fontSize),
                                    $"{label.name} standard size ({lang}, aspect={aspect:F2}).");
                            }

                            RpgTextSize.SetLarge(true);
                            Canvas.ForceUpdateCanvases();
                            bool anyGrew = false;
                            foreach (var label in allLabels)
                            {
                                if (string.IsNullOrEmpty(label.text))
                                    continue;
                                int baseSize = label.fontSize;
                                int expectedLarge = RpgTextSize.Scale(baseSize);
                                Assert.That(label.DrawnFontSize, Is.InRange(baseSize, expectedLarge),
                                    $"{label.name} large size ({lang}, aspect={aspect:F2}).");
                                if (label.DrawnFontSize > baseSize)
                                {
                                    anyGrew = true;
                                    RequireFullVisibleText(label, lang, aspect);
                                }
                            }

                            Assert.That(anyGrew, Is.True,
                                $"At least one label should grow under Large text ({lang}, aspect={aspect:F2}).");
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
            var baseSettings = label.GetGenerationSettings(label.rectTransform.rect.size);
            TextGenerator probe = null;
            string drawn = RpgCjkText.ResolveDrawnText(label.text, baseSettings, ref probe, out var drawnSettings);
            Assert.That(label.cachedTextGenerator.Populate(drawn, drawnSettings), Is.True,
                $"{label.name} must populate in large text ({lang}, aspect={aspect:F2}).");

            var actual = label.cachedTextGenerator;
            var fullSettings = drawnSettings;
            fullSettings.resizeTextForBestFit = false;
            fullSettings.fontSize = actual.fontSizeUsedForBestFit > 0
                ? actual.fontSizeUsedForBestFit
                : drawnSettings.fontSize;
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
