using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapExpeditionMilestonesHudPanelTextSizeTests
    {
        [Test]
        public void ExpeditionMilestonesHudPanelLabels_FollowLargeTextSizeWithoutTruncation()
        {
            bool hadSizePref = PlayerPrefs.HasKey(RpgTextSize.PreferenceKey);
            bool previousLarge = RpgTextSize.Large;
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("ExpeditionMilestonesHudPanelTextSizeRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapExpeditionMilestonesHudPanel(root.transform, boot))
                {
                    Assert.That(panel.Show(), Is.True, "Panel must show.");

                    foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                    {
                        RpgUiLocalization.SetLanguage(lang);
                        foreach (bool unclaimedOnly in new[] { false, true })
                        {
                            Assert.That(panel.TrySetUnclaimedOnly(unclaimedOnly), Is.True,
                                $"Panel must switch filter ({lang}, unclaimedOnly={unclaimedOnly}).");

                            foreach (float aspect in new[] { 16f / 9f, 320f / 568f })
                            {
                                panel.ApplyLayoutForViewportAspect(aspect);

                                var allTexts = root.GetComponentsInChildren<Text>(true);
                                Assert.That(allTexts.Length, Is.GreaterThan(0),
                                    $"Panel must contain labels ({lang}, unclaimedOnly={unclaimedOnly}, aspect={aspect:F2}).");
                                foreach (var t in allTexts)
                                {
                                    Assert.That(t, Is.InstanceOf<RpgCjkText>(),
                                        $"{t.name} must use RpgCjkText ({lang}, unclaimedOnly={unclaimedOnly}, aspect={aspect:F2}).");
                                    Assert.That(((RpgCjkText)t).FollowsTextSize, Is.True,
                                        $"{t.name} must follow RpgTextSize ({lang}, unclaimedOnly={unclaimedOnly}, aspect={aspect:F2}).");
                                }

                                var allLabels = root.GetComponentsInChildren<RpgCjkText>(true);

                                RpgTextSize.SetLarge(false);
                                Canvas.ForceUpdateCanvases();
                                foreach (var label in allLabels)
                                {
                                    if (!label.gameObject.activeInHierarchy || string.IsNullOrEmpty(label.text))
                                        continue;

                                    Assert.That(label.DrawnFontSize, Is.EqualTo(label.fontSize),
                                        $"{label.name} standard size ({lang}, unclaimedOnly={unclaimedOnly}, aspect={aspect:F2}).");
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
                                        $"{label.name} large size ({lang}, unclaimedOnly={unclaimedOnly}, aspect={aspect:F2}).");

                                    if (label.DrawnFontSize > baseSize)
                                    {
                                        anyGrew = true;
                                        RequireFullVisibleText(label, lang, unclaimedOnly, aspect);
                                    }
                                }

                                Assert.That(anyGrew, Is.True,
                                    $"At least one label must grow under large text ({lang}, unclaimedOnly={unclaimedOnly}, aspect={aspect:F2}).");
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

        private static void RequireFullVisibleText(
            RpgCjkText label,
            string lang,
            bool unclaimedOnly,
            float aspect)
        {
            var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
            if (settings.resizeTextForBestFit)
                settings.resizeTextMaxSize = label.DrawnFontSize;
            else
                settings.fontSize = label.DrawnFontSize;

            string drawn = RpgCjkText.DrawnTextOf(label);
            using (var actual = new TextGenerator())
            using (var full = new TextGenerator())
            {
                Assert.That(actual.Populate(drawn, settings), Is.True,
                    $"{label.name} must populate in large text ({lang}, unclaimedOnly={unclaimedOnly}, aspect={aspect:F2}).");

                var fullSettings = settings;
                fullSettings.resizeTextForBestFit = false;
                fullSettings.fontSize = actual.fontSizeUsedForBestFit > 0
                    ? actual.fontSizeUsedForBestFit
                    : label.DrawnFontSize;
                fullSettings.verticalOverflow = VerticalWrapMode.Overflow;
                Assert.That(full.Populate(drawn, fullSettings), Is.True);
                Assert.That(actual.characterCountVisible, Is.EqualTo(full.characterCountVisible),
                    $"{label.name} must keep all text visible under large text size ({lang}, unclaimedOnly={unclaimedOnly}, aspect={aspect:F2}).");
            }
        }
    }
}
