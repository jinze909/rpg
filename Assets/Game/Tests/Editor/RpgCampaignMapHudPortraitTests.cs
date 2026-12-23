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
    }
}
