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
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("ExpeditionReadinessNarrowPortraitLayout");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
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
                    Assert.AreEqual(34, header.fontSize);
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
                    AssertChineseActionCopy(refreshBtn, closeBtn);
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
                    AssertChineseActionCopy(refreshBtn, closeBtn);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-readiness-portrait-short-zh", 320, 568);

                    panel.ApplyLayoutForViewportAspect(320f / 800f);
                    Assert.IsTrue(panel.TryPreviewTargetMap(RpgWorldMapId.RedSaltHarbor));
                    Canvas.ForceUpdateCanvases();
                    Assert.IsTrue(panel.IsPreviewingRemoteMap);
                    AssertRowsFit(rows, 38);
                    AssertChineseActionCopy(refreshBtn, closeBtn);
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
                    AssertChineseActionCopy(refreshBtn, closeBtn);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-readiness-legacy-restored-zh", 960, 540);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertChineseActionCopy(Transform refreshButton, Transform closeButton)
        {
            Assert.AreEqual("刷新评估", refreshButton.GetComponentInChildren<Text>(true).text);
            Assert.AreEqual("关闭整备单", closeButton.GetComponentInChildren<Text>(true).text);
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

        [Test]
        public void ExpeditionReadinessLiveLocale_TranslatesRefreshAndCloseWithoutResettingPreviewOrRows()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("ExpeditionReadinessLiveLocale");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    using (var panel = new RpgMapExpeditionReadinessHudPanel(root.transform, boot))
                    {
                        var canvas = root.transform.Find("MapExpeditionReadinessHudPanel").GetComponent<Canvas>();
                        var modal = canvas.transform.Find("ReadinessModalBox").GetComponent<RectTransform>();
                        var rows = modal.Find("ReadinessRows").GetComponent<RectTransform>();
                        var buyBtn = modal.Find("BuyRecommendedSuppliesButton").GetComponent<Button>();
                        var refreshBtn = modal.Find("RefreshReadinessButton").GetComponent<Button>();
                        var closeBtn = modal.Find("CloseReadinessButton").GetComponent<Button>();

                        Assert.IsTrue(panel.Show(0f));
                        Assert.IsTrue(panel.TryPreviewTargetMap(RpgWorldMapId.RedSaltHarbor));
                        panel.ApplyLayoutForViewportAspect(320f / 568f);
                        Canvas.ForceUpdateCanvases();
                        Assert.Greater(rows.childCount, 0);
                        var firstRow = rows.GetChild(0);
                        var originalReport = panel.LastReport;
                        var refreshAction = refreshBtn.onClick;
                        var closeAction = closeBtn.onClick;
                        int wallet = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;

                        AssertActionButtonCopy(buyBtn, "一键补购欠缺补给", 40);
                        AssertActionButtonCopy(refreshBtn, "刷新评估", 40);
                        AssertActionButtonCopy(closeBtn, "关闭整备单", 40);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Canvas.ForceUpdateCanvases();
                        AssertActionButtonCopy(buyBtn, "Buy missing supplies", 40);
                        AssertActionButtonCopy(refreshBtn, "Re-check", 40);
                        AssertActionButtonCopy(closeBtn, "Close checklist", 40);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-readiness-actions-320x568-en", 320, 568);

                        Assert.IsTrue(panel.IsVisible);
                        Assert.IsTrue(panel.IsPreviewingRemoteMap);
                        Assert.AreEqual(RpgWorldMapId.RedSaltHarbor, panel.EvaluatedMapId);
                        Assert.AreEqual(originalReport, panel.LastReport);
                        Assert.AreSame(firstRow, rows.GetChild(0));
                        Assert.AreSame(refreshAction, refreshBtn.onClick);
                        Assert.AreSame(closeAction, closeBtn.onClick);
                        Assert.AreEqual(wallet, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        Canvas.ForceUpdateCanvases();
                        AssertActionButtonCopy(buyBtn, "一键补购欠缺补给", 40);
                        AssertActionButtonCopy(refreshBtn, "刷新评估", 40);
                        AssertActionButtonCopy(closeBtn, "关闭整备单", 40);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-readiness-actions-320x568-zh", 320, 568);
                        Assert.AreSame(firstRow, rows.GetChild(0));

                        foreach (var (aspect, fontSize) in new[] { (320f / 800f, 40), (16f / 9f, 12) })
                        {
                            panel.ApplyLayoutForViewportAspect(aspect);
                            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                            Canvas.ForceUpdateCanvases();
                            AssertActionButtonCopy(buyBtn, "Buy missing supplies", fontSize);
                            AssertActionButtonCopy(refreshBtn, "Re-check", fontSize);
                            AssertActionButtonCopy(closeBtn, "Close checklist", fontSize);

                            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                            Canvas.ForceUpdateCanvases();
                            AssertActionButtonCopy(buyBtn, "一键补购欠缺补给", fontSize);
                            AssertActionButtonCopy(refreshBtn, "刷新评估", fontSize);
                            AssertActionButtonCopy(closeBtn, "关闭整备单", fontSize);
                        }

                        closeBtn.onClick.Invoke();
                        Assert.IsFalse(panel.IsVisible);
                    }

                    // Disposed panel must stay unsubscribed from live locale changes.
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertActionButtonCopy(
            Button button,
            string expectedText,
            int expectedFontSize)
        {
            var label = button.GetComponentInChildren<Text>(true);
            Assert.IsNotNull(label, button.name);
            Assert.AreEqual(expectedText, label.text, button.name);
            Assert.AreEqual(expectedFontSize, label.fontSize, button.name);
            Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 1f, button.name + ":" + label.text);
            Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f, button.name + ":" + label.text);
        }
    }
}
