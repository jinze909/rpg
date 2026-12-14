using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapExpeditionReadinessHudPanelPortraitTests
    {
        [Test]
        public void ExpeditionReadinessHudPanel_NarrowPortraitLayout_FitsBannerChecksAndRestoresLegacy()
        {
            var root = new GameObject("ExpeditionReadinessNarrowPortraitLayout");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapExpeditionReadinessHudPanel(root.transform, boot))
                {
                    var canvas = root.transform.Find("MapExpeditionReadinessHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("ReadinessModalBox").GetComponent<RectTransform>();
                    var header = modal.Find("HeaderLabel").GetComponent<Text>();
                    var gradeBanner = modal.Find("GradeBannerBox/GradeBannerLabel").GetComponent<Text>();
                    var feedback = modal.Find("FeedbackLabel").GetComponent<Text>();
                    var rows = modal.Find("ReadinessRows").GetComponent<RectTransform>();
                    var buyBtn = modal.Find("BuyRecommendedSuppliesButton").GetComponent<RectTransform>();
                    var refreshBtn = modal.Find("RefreshReadinessButton").GetComponent<RectTransform>();
                    var closeBtn = modal.Find("CloseReadinessButton").GetComponent<RectTransform>();

                    Assert.IsTrue(panel.Show(0f));
                    panel.ApplyLayoutForViewportAspect(320f / 800f);
                    Canvas.ForceUpdateCanvases();

                    Assert.IsTrue(panel.IsNarrowPortraitLayout);
                    Assert.AreEqual(1220f, modal.sizeDelta.x, 0.01f);
                    Assert.AreEqual(2800f, modal.sizeDelta.y, 0.5f);
                    Assert.AreEqual(42, header.fontSize);
                    Assert.AreEqual(38, gradeBanner.fontSize);
                    Assert.AreEqual(36, feedback.fontSize);
                    Assert.AreEqual(40, buyBtn.GetComponentInChildren<Text>(true).fontSize);
                    Assert.AreEqual(40, refreshBtn.GetComponentInChildren<Text>(true).fontSize);
                    Assert.AreEqual(40, closeBtn.GetComponentInChildren<Text>(true).fontSize);
                    Assert.Greater(buyBtn.anchorMin.y, refreshBtn.anchorMax.y);
                    Assert.Greater(buyBtn.anchorMin.y, closeBtn.anchorMax.y);
                    Assert.Less(refreshBtn.anchorMax.x, closeBtn.anchorMin.x);
                    Assert.AreEqual(0.04f, buyBtn.anchorMin.x, 0.001f);
                    Assert.AreEqual(0.96f, buyBtn.anchorMax.x, 0.001f);
                    Assert.AreEqual(4, panel.DisplayedRowCount);
                    AssertRowsFit(rows, 38);
                    Assert.LessOrEqual(header.preferredHeight, header.rectTransform.rect.height + 1f, header.text);
                    Assert.LessOrEqual(gradeBanner.preferredHeight, gradeBanner.rectTransform.rect.height + 1f, gradeBanner.text);
                    Assert.LessOrEqual(feedback.preferredHeight, feedback.rectTransform.rect.height + 1f, feedback.text);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-readiness-portrait-current-zh", 320, 800);

                    const float shortAspect = 320f / 568f;
                    panel.ApplyLayoutForViewportAspect(shortAspect);
                    Canvas.ForceUpdateCanvases();
                    Assert.IsTrue(panel.IsNarrowPortraitLayout);
                    Assert.AreEqual(1220f, modal.sizeDelta.x, 0.01f);
                    Assert.AreEqual(Mathf.Min(2800f, (1280f / shortAspect) * 0.90f), modal.sizeDelta.y, 0.5f);
                    AssertRowsFit(rows, 38);
                    Assert.LessOrEqual(header.preferredHeight, header.rectTransform.rect.height + 1f, header.text);
                    Assert.LessOrEqual(gradeBanner.preferredHeight, gradeBanner.rectTransform.rect.height + 1f, gradeBanner.text);
                    Assert.LessOrEqual(feedback.preferredHeight, feedback.rectTransform.rect.height + 1f, feedback.text);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-readiness-portrait-short-zh", 320, 568);

                    panel.ApplyLayoutForViewportAspect(320f / 800f);
                    Assert.IsTrue(panel.TryPreviewTargetMap(RpgWorldMapId.RedSaltHarbor));
                    Canvas.ForceUpdateCanvases();
                    Assert.IsTrue(panel.IsPreviewingRemoteMap);
                    AssertRowsFit(rows, 38);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-readiness-portrait-preview-zh", 320, 800);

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
                    Assert.AreEqual(new Vector2(760f, 500f), modal.sizeDelta);
                    Assert.AreEqual(15, header.fontSize);
                    Assert.AreEqual(13, gradeBanner.fontSize);
                    Assert.AreEqual(12, feedback.fontSize);
                    AssertRowsFit(rows, 12);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-readiness-legacy-restored-zh", 960, 540);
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
