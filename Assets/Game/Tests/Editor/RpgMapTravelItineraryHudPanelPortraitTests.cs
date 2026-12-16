using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapTravelItineraryHudPanelPortraitTests
    {
        [Test]
        public void ItineraryLiveLocaleChangesDepartAndCloseWithoutRequotingOrTravel()
        {
            string originalLanguage = RpgUiLocalization.Language;
            var root = new GameObject("Itinerary live action locale", typeof(EventSystem));
            var events = root.GetComponent<EventSystem>();
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell, overrideTileSlices: new Sprite[] { null });
                using var panel = new RpgMapTravelItineraryHudPanel(root.transform, boot);
                Assert.IsTrue(panel.Show(RpgWorldMapId.RedSaltHarbor));
                panel.ApplyLayoutForViewportAspect(320f / 568f);
                var canvas = root.transform.Find("MapTravelItineraryHudPanel").GetComponent<Canvas>();
                var modal = canvas.transform.Find("ItineraryModalBox");
                var depart = modal.Find("DepartFirstLegButton").GetComponent<Button>();
                var close = modal.Find("CloseItineraryButton").GetComponent<Button>();
                var rows = modal.Find("ItineraryLegRows");
                Assert.Greater(rows.childCount, 0);
                var displayedLeg = rows.GetChild(0);
                var quote = panel.LastProvisioningPlan;
                var provision = modal.Find("AutoProvisionItineraryButton").GetComponent<Button>();
                Assert.IsTrue(provision.interactable, "Test with a real cost-bearing provisioning quote.");
                var provisionText = provision.GetComponentInChildren<Text>();
                var provisionAction = provision.onClick;
                int silver = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                Assert.AreEqual($"一键整备({quote.TotalRequiredSaltSilver}盐银)", provisionText.text);
                var route = panel.LastItinerary;
                var originalMap = boot.Driver.Facade.CurrentMapId;
                bool couldDepart = depart.interactable;
                events.SetSelectedGameObject(close.gameObject);
                AssertTravelActionCopy(depart, "沿首段路线启程");
                AssertTravelActionCopy(close, "关闭行程规划");

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                AssertTravelActionCopy(depart, "Set off on the first leg");
                AssertTravelActionCopy(close, "Close itinerary");
                Assert.AreEqual(quote, panel.LastProvisioningPlan);
                Assert.AreSame(provisionAction, provision.onClick);
                Assert.IsTrue(provision.interactable);
                Assert.AreEqual(silver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                Assert.AreEqual($"Provision ({quote.TotalRequiredSaltSilver} salt silver)", provisionText.text);
                Assert.LessOrEqual(provisionText.preferredHeight, provisionText.rectTransform.rect.height + 1f);
                Assert.AreEqual(route, panel.LastItinerary);
                Assert.AreSame(displayedLeg, rows.GetChild(0));
                Assert.AreEqual(RpgWorldMapId.RedSaltHarbor, panel.SelectedDestination);
                Assert.AreEqual(couldDepart, depart.interactable);
                Assert.AreSame(close.gameObject, events.currentSelectedGameObject);
                Assert.AreEqual(originalMap, boot.Driver.Facade.CurrentMapId);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-itinerary-actions-320x568-en", 320, 568);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.AreEqual($"一键整备({quote.TotalRequiredSaltSilver}盐银)", provisionText.text);
                AssertTravelActionCopy(depart, "沿首段路线启程");
                AssertTravelActionCopy(close, "关闭行程规划");
                Assert.AreSame(displayedLeg, rows.GetChild(0));
                Assert.AreSame(close.gameObject, events.currentSelectedGameObject);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-itinerary-actions-320x568-zh", 320, 568);

                panel.ApplyLayoutForViewportAspect(16f / 9f);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                AssertTravelActionCopy(depart, "Set off on the first leg");
                AssertTravelActionCopy(close, "Close itinerary");
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-itinerary-actions-960x540-en", 960, 540);
                Assert.That(ExecuteEvents.Execute(close.gameObject,
                    new BaseEventData(events), ExecuteEvents.submitHandler), Is.True);
                Assert.IsFalse(panel.IsVisible);
                Assert.AreEqual(originalMap, boot.Driver.Facade.CurrentMapId);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertTravelActionCopy(Button button, string expected)
        {
            Canvas.ForceUpdateCanvases();
            var label = button.GetComponentInChildren<Text>();
            Assert.AreEqual(expected, label.text);
            Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 1f, expected);
            Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f, expected);
        }

        [Test]
        public void TravelItineraryHudPanel_NarrowPortraitLayout_FitsDestinationsBannerLegsAndRestoresLegacy()
        {
            string originalLanguage = RpgUiLocalization.Language;
            var root = new GameObject("TravelItineraryNarrowPortraitLayout");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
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
                RpgUiLocalization.SetLanguage(originalLanguage);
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
