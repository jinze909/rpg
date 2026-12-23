using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapTravelItineraryPortraitTouchTargetTests
    {
        private const float MinTouchTargetPx = 44f;

        [Test]
        public void TravelItineraryHudPanel_NarrowPortraitButtons_Meet44PxTouchTargets_Chinese()
        {
            AssertNarrowPortraitTouchTargets(RpgUiLocalization.Chinese);
        }

        [Test]
        public void TravelItineraryHudPanel_NarrowPortraitButtons_Meet44PxTouchTargets_English()
        {
            AssertNarrowPortraitTouchTargets(RpgUiLocalization.English);
        }

        private static void AssertNarrowPortraitTouchTargets(string language)
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("TravelItineraryPortraitTouchTargets_" + language);
            try
            {
                RpgUiLocalization.SetLanguage(language);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapTravelItineraryHudPanel(root.transform, boot))
                {
                    var canvas = root.transform.Find("MapTravelItineraryHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("ItineraryModalBox").GetComponent<RectTransform>();
                    var header = modal.Find("HeaderLabel").GetComponent<RectTransform>();
                    var banner = modal.Find("SummaryBannerBox").GetComponent<RectTransform>();
                    var feedback = modal.Find("FeedbackLabel").GetComponent<RectTransform>();
                    var rows = modal.Find("ItineraryLegRows").GetComponent<RectTransform>();
                    var provisionBtn = modal.Find("AutoProvisionItineraryButton").GetComponent<RectTransform>();
                    var departBtn = modal.Find("DepartFirstLegButton").GetComponent<RectTransform>();
                    var closeBtn = modal.Find("CloseItineraryButton").GetComponent<RectTransform>();

                    IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
                    var destRects = new List<RectTransform>(specs.Count);
                    for (int i = 0; i < specs.Count; i++)
                    {
                        destRects.Add(modal.Find("Dest_" + specs[i].MapId).GetComponent<RectTransform>());
                    }

                    Assert.IsTrue(panel.Show(RpgWorldMapId.MineCamp));

                    var viewports = new[]
                    {
                        (320, 568),
                        (320, 800),
                        (390, 844)
                    };

                    foreach (var (width, height) in viewports)
                    {
                        float scale = Mathf.Min(width / 1280f, height / 720f);
                        float canvasWidth = width / scale;
                        float canvasHeight = height / scale;

                        panel.ApplyLayoutForViewportAspect((float)width / height);
                        Canvas.ForceUpdateCanvases();

                        Assert.IsTrue(panel.IsNarrowPortraitLayout, $"{width}x{height}");
                        Assert.LessOrEqual(modal.sizeDelta.x, canvasWidth + 0.5f, $"{width}x{height} modal width");
                        Assert.LessOrEqual(modal.sizeDelta.y, canvasHeight + 0.5f, $"{width}x{height} modal height");

                        for (int i = 0; i < destRects.Count; i++)
                        {
                            AssertButtonMeetsTouchTarget(destRects[i], scale, $"{width}x{height} {destRects[i].name}");
                        }

                        Assert.Greater(header.anchorMin.y, destRects[0].anchorMax.y, $"{width}x{height} header/dest0");
                        if (destRects.Count >= 3)
                        {
                            Assert.Greater(destRects[0].anchorMin.y, destRects[2].anchorMax.y, $"{width}x{height} dest0/dest2");
                            Assert.Greater(destRects[2].anchorMin.y, banner.anchorMax.y, $"{width}x{height} dest2/banner");
                        }

                        Assert.Greater(banner.anchorMin.y, feedback.anchorMax.y, $"{width}x{height} banner/feedback");
                        Assert.Greater(feedback.anchorMin.y, rows.anchorMax.y, $"{width}x{height} feedback/rows");
                        Assert.Greater(rows.anchorMin.y, provisionBtn.anchorMax.y, $"{width}x{height} rows/provision");
                        Assert.Greater(provisionBtn.anchorMin.y, departBtn.anchorMax.y, $"{width}x{height} provision/depart");
                        Assert.Less(departBtn.anchorMax.x, closeBtn.anchorMin.x, $"{width}x{height} depart/close");

                        AssertButtonMeetsTouchTarget(provisionBtn, scale, $"{width}x{height} AutoProvision");
                        AssertButtonMeetsTouchTarget(departBtn, scale, $"{width}x{height} DepartFirstLeg");
                        AssertButtonMeetsTouchTarget(closeBtn, scale, $"{width}x{height} CloseItinerary");

                        if (width == 320 && height == 568)
                        {
                            string tag = language == RpgUiLocalization.Chinese ? "zh" : "en";
                            RpgFrameCapture.CaptureOverlayCanvasAt(
                                canvas,
                                "map-itinerary-actions-320x568-" + tag,
                                320,
                                568);
                        }
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertButtonMeetsTouchTarget(RectTransform buttonRect, float scale, string label)
        {
            float screenWidth = buttonRect.rect.width * scale;
            float screenHeight = buttonRect.rect.height * scale;
            Assert.GreaterOrEqual(screenWidth, MinTouchTargetPx, $"{label} width={screenWidth:F2}px");
            Assert.GreaterOrEqual(screenHeight, MinTouchTargetPx, $"{label} height={screenHeight:F2}px");
        }
    }
}
