using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Short-portrait (320x568) touch-target checks for the campaign map HUD
    /// investigate and return buttons.
    /// </summary>
    public sealed class RpgCampaignMapHudPortraitTests
    {
        private GameObject root;

        [SetUp]
        public void SetUp() => root = new GameObject("Campaign map HUD portrait tests");

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.DestroyImmediate(root);
        }

        [Test]
        public void NarrowPortraitHudButtonsKeep44PxTargetsWithoutOverlap()
        {
            const float portraitAspect = 320f / 568f;
            float pixelsPerUnit = 568f / RpgUiTheme.LogicalCanvasSize(portraitAspect, new Vector2(320f, 540f)).y;
            string previous = RpgUiLocalization.Language;
            try
            {
                using (var route = new RpgCampaignRoute(root.transform, 0, () => { }))
                {
                    RpgCampaignMapHud hud = route.Hud;
                    hud.OfferStop(RC05MountainRoadVisit.HillPathLabelKey);
                    foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                    {
                        RpgUiLocalization.SetLanguage(lang);
                        hud.LayoutForViewportAspect(portraitAspect);
                        Canvas.ForceUpdateCanvases();

                        Button investigate = hud.InvestigateButton;
                        Button back = hud.ReturnButton;
                        Assert.That(investigate.gameObject.activeInHierarchy && investigate.IsInteractable(), Is.True);
                        Assert.That(back.gameObject.activeInHierarchy && back.IsInteractable(), Is.True);

                        var invRect = (RectTransform)investigate.transform;
                        var retRect = (RectTransform)back.transform;
                        Assert.That(invRect.rect.height * pixelsPerUnit, Is.GreaterThanOrEqualTo(44f - 0.01f),
                            $"Investigate button ({lang}) must meet the 44px portrait target floor.");
                        Assert.That(retRect.rect.height * pixelsPerUnit, Is.GreaterThanOrEqualTo(44f - 0.01f),
                            $"Return button ({lang}) must meet the 44px portrait target floor.");

                        float retBottom = retRect.anchoredPosition.y - retRect.rect.height * 0.5f;
                        float retTop = retRect.anchoredPosition.y + retRect.rect.height * 0.5f;
                        float invBottom = invRect.anchoredPosition.y - invRect.rect.height * 0.5f;
                        float invTop = invRect.anchoredPosition.y + invRect.rect.height * 0.5f;
                        Assert.That(retBottom, Is.GreaterThanOrEqualTo(0f));
                        Assert.That(invBottom, Is.GreaterThan(retTop),
                            $"Investigate and Return buttons ({lang}) must not overlap.");
                        Assert.That(invTop, Is.LessThanOrEqualTo(112f),
                            $"Investigate button ({lang}) must stay inside the bottom HUD rail.");

                        foreach (Button button in new[] { investigate, back })
                        {
                            Text label = button.GetComponentInChildren<Text>();
                            Assert.That(label, Is.Not.Null);
                            Assert.That(label.text, Is.Not.Empty);
                            Assert.That(label.preferredHeight,
                                Is.LessThanOrEqualTo(label.rectTransform.rect.height + 0.5f),
                                $"{button.name} ({lang}) label must fit inside its button.");
                        }

                        hud.WorldCamera.Render();
                        string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                        RpgFrameCapture.CaptureOverlayCanvasAt(hud.Canvas,
                            $"campaign-map-hud-320x568-{suffix}", 320, 568);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
            }
        }

        [Test]
        public void HudLabelsGrowWithLargeTextSizeAndStayInsideBounds()
        {
            string previousLang = RpgUiLocalization.Language;
            bool hadPref = PlayerPrefs.HasKey(RpgTextSize.PreferenceKey);
            int savedPref = PlayerPrefs.GetInt(RpgTextSize.PreferenceKey, 0);
            try
            {
                RpgTextSize.SetLarge(false);
                using (var route = new RpgCampaignRoute(root.transform, 0, () => { }))
                {
                    RpgCampaignMapHud hud = route.Hud;
                    foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                    {
                        RpgUiLocalization.SetLanguage(lang);
                        foreach (float aspect in new[] { 16f / 9f, 320f / 568f })
                        {
                            foreach (bool offerStop in new[] { false, true })
                            {
                                hud.OfferStop(offerStop ? RC05MountainRoadVisit.HillPathLabelKey : null);
                                hud.LayoutForViewportAspect(aspect);
                                int grew = 0;

                                RpgTextSize.SetLarge(false);
                                Canvas.ForceUpdateCanvases();
                                var labels = hud.Canvas.GetComponentsInChildren<RpgCjkText>(false);
                                Assert.That(labels.Length, Is.GreaterThanOrEqualTo(4),
                                    $"Expected active campaign map HUD labels ({lang}, aspect={aspect:F2}).");
                                int[] standard = new int[labels.Length];
                                for (int i = 0; i < labels.Length; i++)
                                {
                                    Assert.That(labels[i].FollowsTextSize, Is.True,
                                        $"{labels[i].name} must follow RpgTextSize.");
                                    standard[i] = DrawnSize(labels[i]);
                                }

                                RpgTextSize.SetLarge(true);
                                Canvas.ForceUpdateCanvases();
                                for (int i = 0; i < labels.Length; i++)
                                {
                                    int large = DrawnSize(labels[i]);
                                    Assert.That(large, Is.GreaterThanOrEqualTo(standard[i]),
                                        $"{labels[i].name} ({lang}, aspect={aspect:F2}) should not shrink in Large text size.");
                                    if (large > standard[i]) grew++;
                                }

                                Assert.That(grew, Is.GreaterThan(0),
                                    $"At least one campaign map HUD label must grow in Large text size ({lang}, aspect={aspect:F2}, stop={offerStop}).");

                                RpgTextSize.SetLarge(false);
                                Canvas.ForceUpdateCanvases();
                                for (int i = 0; i < labels.Length; i++)
                                {
                                    Assert.That(DrawnSize(labels[i]), Is.EqualTo(standard[i]),
                                        $"{labels[i].name} ({lang}, aspect={aspect:F2}) must restore Standard size.");
                                }
                            }
                        }
                    }
                }
            }
            finally
            {
                if (hadPref) PlayerPrefs.SetInt(RpgTextSize.PreferenceKey, savedPref);
                else PlayerPrefs.DeleteKey(RpgTextSize.PreferenceKey);
                RpgUiLocalization.SetLanguage(previousLang);
            }
        }

        private static int DrawnSize(RpgCjkText label)
        {
            if (!label.resizeTextForBestFit) return label.DrawnFontSize;
            var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
            settings.resizeTextMaxSize = label.DrawnFontSize;
            label.cachedTextGenerator.Populate(RpgCjkText.DrawnTextOf(label), settings);
            return Mathf.RoundToInt(label.cachedTextGenerator.fontSizeUsedForBestFit / Mathf.Max(0.0001f, label.pixelsPerUnit));
        }
    }
}
