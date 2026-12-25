using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapMinimapHudTextSizeTests
    {
        [Test]
        public void MinimapCompassBanner_FollowsLargeTextSizeAndStaysInsideBounds()
        {
            bool hadSizePref = PlayerPrefs.HasKey(RpgTextSize.PreferenceKey);
            bool previousLarge = RpgTextSize.Large;
            string previousLanguage = RpgUiLocalization.Language;
            RpgExpandedMapSpec spec = RpgExpandedWorldScale.GetSpec(RpgWorldMapId.RedSaltHarbor);
            try
            {
                foreach (bool useEnglish in new[] { false, true })
                {
                    RpgUiLocalization.SetLanguage(useEnglish ? RpgUiLocalization.English : RpgUiLocalization.Chinese);
                    var root = new GameObject(useEnglish ? "MinimapCompassTextSizeEn" : "MinimapCompassTextSizeZh");
                    RpgMapMinimapHud hud = null;
                    try
                    {
                        var tracker = new RpgMapExplorationTracker(spec.MapId);
                        Assert.That(tracker.DiscoverMarkersInRange(new Vector2(360f, 540f)), Is.EqualTo(1));
                        Assert.That(tracker.TrySetTrackedQuest("q.rsh.compare-salt-prices"), Is.True);

                        hud = new RpgMapMinimapHud(
                            root.transform,
                            spec,
                            (_, __) => (int)HarborTileKind.QuayStone,
                            useHarborPalette: true,
                            tracker: tracker,
                            useEnglish: useEnglish);

                        Assert.That(
                            hud.UpdatePlayerAndCompass(new Vector2(360f, 540f), useEnglish ? null : "外港浅水泊位"),
                            Is.True);

                        var compassLabel = hud.RootObject.transform
                            .Find("CompassBannerBounds/CompassBanner")
                            .GetComponent<RpgCjkText>();
                        Assert.IsNotNull(compassLabel, "CompassBanner must use RpgCjkText.");
                        Assert.That(compassLabel.FollowsTextSize, Is.True, "CompassBanner must follow RpgTextSize.");
                        Assert.That(compassLabel.resizeTextForBestFit, Is.True,
                            "CompassBanner must use best-fit so bilingual copy never clips in portrait or large text.");

                        foreach (float aspect in new[] { 16f / 9f, 320f / 568f })
                        {
                            hud.LayoutCompassForViewportAspect(aspect);
                            bool portrait = aspect <= 0.60f;
                            int expectedBase = portrait ? 44 : 16;
                            int expectedMin = portrait ? 24 : 10;
                            int expectedLarge = RpgTextSize.Scale(expectedBase);

                            RpgTextSize.SetLarge(false);
                            Canvas.ForceUpdateCanvases();
                            int standardDrawn = compassLabel.DrawnFontSize;
                            if (useEnglish)
                            {
                                Assert.That(standardDrawn, Is.EqualTo(expectedBase),
                                    $"CompassBanner standard size (en={useEnglish}, aspect={aspect:F2}).");
                            }
                            else
                            {
                                // CJK punctuation hanging may lock a best-fit label to its fitted size within [min, max].
                                Assert.That(standardDrawn, Is.InRange(expectedMin, expectedBase),
                                    $"CompassBanner standard size (en={useEnglish}, aspect={aspect:F2}).");
                            }
                            RequireFullVisibleText(compassLabel, useEnglish, aspect, large: false);

                            RpgTextSize.SetLarge(true);
                            Canvas.ForceUpdateCanvases();
                            int largeDrawn = compassLabel.DrawnFontSize;
                            if (useEnglish)
                            {
                                Assert.That(largeDrawn, Is.EqualTo(expectedLarge),
                                    $"CompassBanner large size (en={useEnglish}, aspect={aspect:F2}).");
                            }
                            else
                            {
                                Assert.That(largeDrawn, Is.InRange(standardDrawn, expectedLarge),
                                    $"CompassBanner large size (en={useEnglish}, aspect={aspect:F2}).");
                            }
                            RequireFullVisibleText(compassLabel, useEnglish, aspect, large: true);
                        }
                    }
                    finally
                    {
                        hud?.Dispose();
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

        private static void RequireFullVisibleText(RpgCjkText label, bool useEnglish, float aspect, bool large)
        {
            var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
            if (settings.resizeTextForBestFit)
                settings.resizeTextMaxSize = large ? RpgTextSize.Scale(label.resizeTextMaxSize) : label.resizeTextMaxSize;
            else
                settings.fontSize = label.DrawnFontSize;

            TextGenerator probe = null;
            string drawn = RpgCjkText.ResolveDrawnText(label.text, settings, ref probe, out TextGenerationSettings drawnSettings);
            Assert.That(label.cachedTextGenerator.Populate(drawn, drawnSettings), Is.True,
                $"CompassBanner must populate (en={useEnglish}, aspect={aspect:F2}, large={large}).");

            var actual = label.cachedTextGenerator;
            var fullSettings = drawnSettings;
            float scale = fullSettings.scaleFactor > 0f ? fullSettings.scaleFactor : 1f;
            fullSettings.resizeTextForBestFit = false;
            fullSettings.fontSize = actual.fontSizeUsedForBestFit > 0
                ? Mathf.Max(1, Mathf.RoundToInt(actual.fontSizeUsedForBestFit / scale))
                : drawnSettings.fontSize;
            fullSettings.verticalOverflow = VerticalWrapMode.Overflow;
            using (var full = new TextGenerator())
            {
                Assert.That(full.Populate(drawn, fullSettings), Is.True);
                Assert.That(actual.characterCountVisible, Is.EqualTo(full.characterCountVisible),
                    $"CompassBanner must keep all text visible (en={useEnglish}, aspect={aspect:F2}, large={large}).");
            }
        }
    }
}
