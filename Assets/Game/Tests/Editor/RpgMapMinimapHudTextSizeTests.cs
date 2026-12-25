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
                bool anyGrew = false;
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

                        foreach (float aspect in new[] { 16f / 9f, 320f / 568f })
                        {
                            hud.LayoutCompassForViewportAspect(aspect);
                            bool portrait = aspect <= 0.60f;
                            int expectedBase = portrait ? 44 : 16;
                            int expectedLarge = RpgTextSize.Scale(expectedBase);

                            RpgTextSize.SetLarge(false);
                            Canvas.ForceUpdateCanvases();
                            int standardSize = compassLabel.DrawnFontSize;
                            Assert.That(standardSize, Is.EqualTo(expectedBase),
                                $"CompassBanner standard size (en={useEnglish}, aspect={aspect:F2}).");
                            int standardVisible = CountVisibleCharacters(compassLabel, out int standardTotal);
                            if (!useEnglish)
                            {
                                Assert.That(standardVisible, Is.EqualTo(standardTotal),
                                    $"Chinese CompassBanner must keep all text visible at standard size (aspect={aspect:F2}).");
                            }

                            RpgTextSize.SetLarge(true);
                            Canvas.ForceUpdateCanvases();
                            int largeSize = compassLabel.DrawnFontSize;
                            Assert.That(largeSize, Is.InRange(expectedBase, expectedLarge),
                                $"CompassBanner large size (en={useEnglish}, aspect={aspect:F2}).");
                            if (largeSize > expectedBase)
                                anyGrew = true;

                            int largeVisible = CountVisibleCharacters(compassLabel, out int largeTotal);
                            if (largeSize > expectedBase || !useEnglish)
                            {
                                Assert.That(largeVisible, Is.EqualTo(largeTotal),
                                    $"CompassBanner must keep all text visible under large text (en={useEnglish}, aspect={aspect:F2}).");
                            }
                            else
                            {
                                Assert.That(largeVisible, Is.GreaterThanOrEqualTo(standardVisible),
                                    $"CompassBanner must not lose visibility when large text falls back (en={useEnglish}, aspect={aspect:F2}).");
                            }
                        }
                    }
                    finally
                    {
                        hud?.Dispose();
                        UnityEngine.Object.DestroyImmediate(root);
                    }
                }

                Assert.That(anyGrew, Is.True, "CompassBanner should grow in at least one viewport when room allows.");
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                RpgTextSize.SetLarge(previousLarge);
                if (!hadSizePref)
                    PlayerPrefs.DeleteKey(RpgTextSize.PreferenceKey);
            }
        }

        private static int CountVisibleCharacters(RpgCjkText label, out int totalVisible)
        {
            var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
            settings.fontSize = label.DrawnFontSize;
            string drawn = RpgCjkText.DrawnTextOf(label);

            var fullSettings = settings;
            fullSettings.resizeTextForBestFit = false;
            fullSettings.verticalOverflow = VerticalWrapMode.Overflow;

            using (var actual = new TextGenerator())
            using (var full = new TextGenerator())
            {
                Assert.That(actual.Populate(drawn, settings), Is.True, "CompassBanner must populate.");
                Assert.That(full.Populate(drawn, fullSettings), Is.True, "CompassBanner unclipped measurement must populate.");
                totalVisible = full.characterCountVisible;
                return actual.characterCountVisible;
            }
        }
    }
}
