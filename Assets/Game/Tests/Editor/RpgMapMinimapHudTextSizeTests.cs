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
                        string liveTrackedCopy = compassLabel.text;
                        Assert.That(liveTrackedCopy, Is.Not.Empty);

                        foreach (float aspect in new[] { 16f / 9f, 320f / 568f })
                        {
                            hud.LayoutCompassForViewportAspect(aspect);
                            bool portrait = aspect <= 0.60f;
                            int expectedBase = portrait ? 44 : 16;
                            int expectedLarge = RpgTextSize.Scale(expectedBase);

                            // Live tracked-quest readout: grows only when the larger size fits the reserved box.
                            compassLabel.text = liveTrackedCopy;
                            RpgTextSize.SetLarge(false);
                            Canvas.ForceUpdateCanvases();
                            Assert.That(compassLabel.DrawnFontSize, Is.EqualTo(expectedBase),
                                $"CompassBanner standard size (en={useEnglish}, aspect={aspect:F2}).");

                            RpgTextSize.SetLarge(true);
                            Canvas.ForceUpdateCanvases();
                            int liveLargeSize = compassLabel.DrawnFontSize;
                            Assert.That(liveLargeSize, Is.InRange(expectedBase, expectedLarge),
                                $"CompassBanner live large size (en={useEnglish}, aspect={aspect:F2}).");
                            Assert.That(RpgCjkText.DrawnTextOf(compassLabel), Is.Not.Empty);
                            if (liveLargeSize > expectedBase)
                            {
                                Assert.That(compassLabel.preferredHeight,
                                    Is.LessThanOrEqualTo(compassLabel.rectTransform.rect.height + 1f),
                                    $"CompassBanner must fit its box when enlarged (en={useEnglish}, aspect={aspect:F2}).");
                            }

                            // Concise single-line readout: must scale up to full large text size and stay inside bounds.
                            compassLabel.text = useEnglish ? "Red Salt Harbor" : "外港浅水泊位";
                            RpgTextSize.SetLarge(false);
                            Canvas.ForceUpdateCanvases();
                            Assert.That(compassLabel.DrawnFontSize, Is.EqualTo(expectedBase),
                                $"Concise CompassBanner standard size (en={useEnglish}, aspect={aspect:F2}).");

                            RpgTextSize.SetLarge(true);
                            Canvas.ForceUpdateCanvases();
                            Assert.That(compassLabel.DrawnFontSize, Is.EqualTo(expectedLarge),
                                $"Concise CompassBanner must grow to full large size (en={useEnglish}, aspect={aspect:F2}).");
                            Assert.That(compassLabel.preferredHeight,
                                Is.LessThanOrEqualTo(compassLabel.rectTransform.rect.height + 1f),
                                $"Concise CompassBanner must stay inside bounds (en={useEnglish}, aspect={aspect:F2}).");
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
    }
}
