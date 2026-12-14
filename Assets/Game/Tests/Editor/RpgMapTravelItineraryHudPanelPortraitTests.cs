using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapTravelItineraryHudPanelPortraitTests
    {
        [Test]
        public void TravelItineraryHudPanel_NarrowPortraitLayout_FitsDestinationsBannerLegsAndRestoresLegacy()
        {
            var root = new GameObject("TravelItineraryNarrowPortraitLayout");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapTravelItineraryHudPanel(root.transform, boot))
                {
                    var canvas = root.transform.Find("MapTravelItineraryHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("ItineraryModalBox").GetComponent<RectTransform>();
                    var header = modal.Find("HeaderLabel").GetComponent<Text>();
                    var banner = modal.Find("SummaryBannerBox").GetComponent<RectTransform>();
                    var bannerText = banner.Find("SummaryBannerLabel").GetComponent<Text>();
                    var feedback = modal.Find("FeedbackLabel").GetComponent<Text>();
                    var rows = modal.Find("ItineraryLegRows").GetComponent<RectTransform>();
                    var provisionBtn = modal.Find("AutoProvisionItineraryButton").GetComponent<RectTransform>();
                    var departBtn = modal.Find("DepartFirstLegButton").GetComponent<RectTransform>();
                    var closeBtn = modal.Find("CloseItineraryButton").GetComponent<RectTransform>();
                    var destinationBtn = modal.Find("Dest_MineCamp").GetComponent<Button>();

                    Assert.IsTrue(panel.Show(RpgWorldMapId.MineCamp));
                    panel.ApplyLayoutForViewportAspect(320f / 800f);
                    Canvas.ForceUpdateCanvases();

                    Assert.IsTrue(panel.IsNarrowPortraitLayout);
                    Assert.AreEqual(new Vector2(1220f, 2800f), modal.sizeDelta);
                    Assert.AreEqual(52, header.fontSize);
                    Assert.AreEqual(42, bannerText.fontSize);
                    Assert.AreEqual(40, feedback.fontSize);
                    var scaler = canvas.GetComponent<CanvasScaler>();
                    Assert.AreEqual(new Vector2(1280f, 720f), scaler.referenceResolution);
                    float phoneScale = Mathf.Min(320f / scaler.referenceResolution.x, 800f / scaler.referenceResolution.y);
                    Assert.GreaterOrEqual(header.fontSize * phoneScale, 13f);
                    Assert.GreaterOrEqual(bannerText.fontSize * phoneScale, 10.5f);
                    Assert.GreaterOrEqual(feedback.fontSize * phoneScale, 10f);
                    Assert.AreEqual(44, destinationBtn.GetComponentInChildren<Text>().fontSize);
                    Assert.AreEqual(44, provisionBtn.GetComponentInChildren<Text>().fontSize);
                    Assert.AreEqual(44, departBtn.GetComponentInChildren<Text>().fontSize);
                    Assert.AreEqual(44, closeBtn.GetComponentInChildren<Text>().fontSize);
                    Assert.Greater(provisionBtn.anchorMin.y, departBtn.anchorMax.y);
                    Assert.Less(departBtn.anchorMax.x, closeBtn.anchorMin.x);
                    Assert.AreEqual(0.04f, provisionBtn.anchorMin.x, 0.001f);
                    Assert.AreEqual(0.96f, provisionBtn.anchorMax.x, 0.001f);
                    Assert.LessOrEqual(bannerText.preferredHeight, bannerText.rectTransform.rect.height + 1f, bannerText.text);
                    Assert.LessOrEqual(feedback.preferredHeight, feedback.rectTransform.rect.height + 1f, feedback.text);

                    Assert.Greater(panel.DisplayedLegRowCount, 0);
                    AssertRowsFit(rows, 42);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-itinerary-portrait-minecamp-zh", 320, 800);

                    // Switch to another destination (multi-hop route) and verify portrait fit.
                    Assert.IsTrue(panel.TrySelectDestination(RpgWorldMapId.RedSaltHarbor));
                    Canvas.ForceUpdateCanvases();
                    Assert.Greater(panel.DisplayedLegRowCount, 0);
                    AssertRowsFit(rows, 42);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-itinerary-portrait-redsalt-zh", 320, 800);

                    // Recompute the modal height when the aspect changes but
                    // remains portrait; the route rows must be reflowed too.
                    panel.ApplyLayoutForViewportAspect(320f / 568f);
                    Canvas.ForceUpdateCanvases();
                    float shortHeight = (1280f / (320f / 568f)) * 0.90f;
                    Assert.AreEqual(shortHeight, modal.sizeDelta.y, 0.1f);
                    float shortScale = Mathf.Min(320f / scaler.referenceResolution.x, 568f / scaler.referenceResolution.y);
                    Assert.LessOrEqual(modal.sizeDelta.y * shortScale, 568f * 0.91f);
                    AssertRowsFit(rows, 42);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-itinerary-portrait-short-redsalt-zh", 320, 568);

                    panel.ApplyLayoutForViewportAspect(390f / 844f);
                    Canvas.ForceUpdateCanvases();
                    float tallDeviceHeight = Mathf.Min(2800f, (1280f / (390f / 844f)) * 0.90f);
                    Assert.AreEqual(tallDeviceHeight, modal.sizeDelta.y, 0.1f);
                    float tallDeviceScale = Mathf.Min(390f / scaler.referenceResolution.x, 844f / scaler.referenceResolution.y);
                    Assert.LessOrEqual(modal.sizeDelta.y * tallDeviceScale, 844f * 0.91f);
                    AssertRowsFit(rows, 42);

                    // Invalid aspect values must not disturb active narrow-portrait state.
                    panel.ApplyLayoutForViewportAspect(float.NaN);
                    panel.ApplyLayoutForViewportAspect(float.PositiveInfinity);
                    panel.ApplyLayoutForViewportAspect(0f);
                    panel.ApplyLayoutForViewportAspect(-0.4f);
                    Assert.IsTrue(panel.IsNarrowPortraitLayout);

                    // Restoring 16:9 returns legacy geometry and font sizes cleanly.
                    panel.ApplyLayoutForViewportAspect(16f / 9f);
                    Canvas.ForceUpdateCanvases();
                    Assert.IsFalse(panel.IsNarrowPortraitLayout);
                    Assert.AreEqual(new Vector2(940f, 560f), modal.sizeDelta);
                    Assert.AreEqual(20, header.fontSize);
                    Assert.AreEqual(16, bannerText.fontSize);
                    Assert.AreEqual(16, feedback.fontSize);
                    AssertRowsFit(rows, 16);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-itinerary-legacy-restored-zh", 960, 540);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertRowsFit(RectTransform rows, int expectedFontSize)
        {
            float previousBottom = 0f;
            foreach (Transform child in rows)
            {
                if (!child.gameObject.activeInHierarchy)
                    continue;
                var rect = child.GetComponent<RectTransform>();
                Assert.LessOrEqual(rect.anchoredPosition.y, previousBottom + 0.1f, child.name);
                previousBottom = rect.anchoredPosition.y - rect.rect.height;
                Assert.GreaterOrEqual(previousBottom, -rows.rect.height - 0.1f, child.name);
                var label = child.Find("Label").GetComponent<Text>();
                Assert.AreEqual(expectedFontSize, label.fontSize, child.name);
                Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f, label.text);
            }
        }
    }
}
