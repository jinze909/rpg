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
            try
            {
                RpgExpandedMapSpec spec = RpgExpandedWorldScale.GetSpec(RpgWorldMapId.RedSaltHarbor);
                foreach (bool useEnglish in new[] { false, true })
                {
                    RpgUiLocalization.SetLanguage(useEnglish ? RpgUiLocalization.English : RpgUiLocalization.Chinese);
                    var root = new GameObject("MinimapCompassLargeTextSizeRoot_" + (useEnglish ? "En" : "Zh"));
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

                        var banner = hud.RootObject.transform
                            .Find("CompassBannerBounds/CompassBanner")
                            .GetComponent<RpgCjkText>();
                        Assert.IsNotNull(banner, "CompassBanner must use RpgCjkText.");
                        Assert.That(banner.FollowsTextSize, Is.True, "CompassBanner must follow RpgTextSize.");

                        foreach (float aspect in new[] { 16f / 9f, 320f / 800f })
                        {
                            bool portrait = aspect <= 0.60f;
                            int expectedBase = portrait ? 44 : 16;
                            hud.LayoutCompassForViewportAspect(aspect);

                            RpgTextSize.SetLarge(false);
                            Canvas.ForceUpdateCanvases();
                            Assert.That(banner.DrawnFontSize, Is.EqualTo(expectedBase),
                                $"CompassBanner standard size (useEnglish={useEnglish}, aspect={aspect:F2}).");

                            RpgTextSize.SetLarge(true);
                            Canvas.ForceUpdateCanvases();
                            Assert.That(banner.DrawnFontSize,
                                Is.InRange(expectedBase, RpgTextSize.Scale(expectedBase)),
                                $"CompassBanner large size (useEnglish={useEnglish}, aspect={aspect:F2}).");
                            Assert.That(banner.rectTransform.rect.height + 1f,
                                Is.GreaterThanOrEqualTo(banner.preferredHeight),
                                $"CompassBanner preferredHeight must fit (useEnglish={useEnglish}, aspect={aspect:F2}).");
                            RequireFullVisibleText(banner, useEnglish, aspect);
                        }
                    }
                    finally
                    {
                        hud?.Dispose();
                        Object.DestroyImmediate(root);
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

        private static void RequireFullVisibleText(RpgCjkText label, bool useEnglish, float aspect)
        {
            var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
            if (settings.resizeTextForBestFit)
                settings.resizeTextMaxSize = label.DrawnFontSize;
            else
                settings.fontSize = label.DrawnFontSize;

            string drawn = RpgCjkText.DrawnTextOf(label);
            Assert.That(label.cachedTextGenerator.Populate(drawn, settings), Is.True,
                $"CompassBanner must populate in large text (useEnglish={useEnglish}, aspect={aspect:F2}).");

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
                    $"CompassBanner must keep all text visible under large text size (useEnglish={useEnglish}, aspect={aspect:F2}).");
            }
        }
    }
}
