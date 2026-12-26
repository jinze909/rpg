using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFastTravelBeaconHudPanelTextSizeTests
    {
        [Test]
        public void FastTravelBeaconHudPanelLabels_FollowLargeTextSizeWithoutTruncation()
        {
            bool hadSizePref = PlayerPrefs.HasKey(RpgTextSize.PreferenceKey);
            bool previousLarge = RpgTextSize.Large;
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("FastTravelBeaconHudPanelTextSizeRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapFastTravelBeaconHudPanel(root.transform, boot))
                {
                    Assert.That(panel.Show(), Is.True, "Panel must show.");

                    foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                    {
                        RpgUiLocalization.SetLanguage(lang);
                        foreach (float aspect in new[] { 16f / 9f, 320f / 568f })
                        {
                            panel.ApplyLayoutForViewportAspect(aspect);

                            var allTexts = root.GetComponentsInChildren<Text>(true);
                            Assert.That(allTexts.Length, Is.GreaterThan(0),
                                $"Panel must contain labels ({lang}, aspect={aspect:F2}).");
                            foreach (var t in allTexts)
                            {
                                Assert.That(t, Is.InstanceOf<RpgCjkText>(),
                                    $"{t.name} must use RpgCjkText ({lang}, aspect={aspect:F2}).");
                                Assert.That(((RpgCjkText)t).FollowsTextSize, Is.True,
                                    $"{t.name} must follow RpgTextSize ({lang}, aspect={aspect:F2}).");
                            }

                            var allLabels = root.GetComponentsInChildren<RpgCjkText>(true);

                            RpgTextSize.SetLarge(false);
                            Canvas.ForceUpdateCanvases();
                            foreach (var label in allLabels)
                            {
                                if (!label.gameObject.activeInHierarchy || string.IsNullOrEmpty(label.text))
                                    continue;

                                Assert.That(label.DrawnFontSize, Is.EqualTo(label.fontSize),
                                    $"{label.name} standard size ({lang}, aspect={aspect:F2}).");
                            }

                            RpgTextSize.SetLarge(true);
                            Canvas.ForceUpdateCanvases();
                            bool anyGrew = false;
                            foreach (var label in allLabels)
                            {
                                if (!label.gameObject.activeInHierarchy || string.IsNullOrEmpty(label.text))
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
                                $"At least one label must grow under large text ({lang}, aspect={aspect:F2}).");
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
            settings.fontSize = label.DrawnFontSize;
            string drawn = RpgCjkText.DrawnTextOf(label);

            using (var actual = new TextGenerator())
            using (var full = new TextGenerator())
            {
                Assert.That(actual.Populate(drawn, settings), Is.True,
                    $"{label.name} must populate in large text ({lang}, aspect={aspect:F2}).");

                var fullSettings = settings;
                fullSettings.verticalOverflow = VerticalWrapMode.Overflow;
                Assert.That(full.Populate(drawn, fullSettings), Is.True);
                Assert.That(actual.characterCountVisible, Is.EqualTo(full.characterCountVisible),
                    $"{label.name} must keep all text visible under large text size ({lang}, aspect={aspect:F2}).");
            }
        }
    }
}
