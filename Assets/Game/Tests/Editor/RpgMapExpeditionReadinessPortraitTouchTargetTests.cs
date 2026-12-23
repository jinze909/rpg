using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapExpeditionReadinessPortraitTouchTargetTests
    {
        private const float MinTouchTargetPx = 44f;

        [Test]
        public void ExpeditionReadinessHudPanel_NarrowPortraitButtons_Meet44PxTouchTargetWithoutOverlap()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("ExpeditionReadinessTouchTargetRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapExpeditionReadinessHudPanel(root.transform, boot))
                {
                    var canvas = root.transform.Find("MapExpeditionReadinessHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("ReadinessModalBox").GetComponent<RectTransform>();
                    var feedback = modal.Find("FeedbackLabel").GetComponent<RectTransform>();
                    var rows = modal.Find("ReadinessRows").GetComponent<RectTransform>();
                    var buyBtn = modal.Find("BuyRecommendedSuppliesButton").GetComponent<RectTransform>();
                    var refreshBtn = modal.Find("RefreshReadinessButton").GetComponent<RectTransform>();
                    var closeBtn = modal.Find("CloseReadinessButton").GetComponent<RectTransform>();

                    RectTransform[] buttons = { buyBtn, refreshBtn, closeBtn };
                    var viewports = new[]
                    {
                        (width: 320f, height: 568f),
                        (width: 320f, height: 800f),
                        (width: 390f, height: 844f)
                    };
                    string[] languages = { RpgUiLocalization.Chinese, RpgUiLocalization.English };

                    Assert.IsTrue(panel.Show(0f));

                    foreach (string language in languages)
                    {
                        RpgUiLocalization.SetLanguage(language);
                        foreach ((float width, float height) vp in viewports)
                        {
                            panel.ApplyLayoutForViewportAspect(vp.width / vp.height);
                            Assert.IsTrue(panel.IsNarrowPortraitLayout, $"{language} {vp.width}x{vp.height}");
                            Canvas.ForceUpdateCanvases();

                            float scale = Mathf.Min(vp.width / 1280f, vp.height / 720f);
                            foreach (RectTransform btn in buttons)
                            {
                                float screenW = btn.rect.width * scale;
                                float screenH = btn.rect.height * scale;
                                Assert.GreaterOrEqual(screenW, MinTouchTargetPx, $"{language} {vp.width}x{vp.height} {btn.name} width={screenW:F1}px");
                                Assert.GreaterOrEqual(screenH, MinTouchTargetPx, $"{language} {vp.width}x{vp.height} {btn.name} height={screenH:F1}px");

                                Text label = btn.GetComponentInChildren<Text>(true);
                                Assert.IsNotNull(label, btn.name);
                                Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 1f, $"{language} {vp.width}x{vp.height} {btn.name}: {label.text}");
                                Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f, $"{language} {vp.width}x{vp.height} {btn.name}: {label.text}");
                            }

                            Assert.GreaterOrEqual(feedback.anchorMin.y, rows.anchorMax.y, $"{language} {vp.width}x{vp.height} feedback vs rows");
                            Assert.GreaterOrEqual(rows.anchorMin.y, buyBtn.anchorMax.y, $"{language} {vp.width}x{vp.height} rows vs buy button");
                            Assert.GreaterOrEqual(buyBtn.anchorMin.y, refreshBtn.anchorMax.y, $"{language} {vp.width}x{vp.height} buy vs footer");
                            Assert.GreaterOrEqual(buyBtn.anchorMin.y, closeBtn.anchorMax.y, $"{language} {vp.width}x{vp.height} buy vs close");
                            Assert.GreaterOrEqual(refreshBtn.anchorMin.y, 0f, $"{language} {vp.width}x{vp.height} footer inside modal");

                            for (int i = 0; i < rows.childCount; i++)
                            {
                                var rowRect = rows.GetChild(i).GetComponent<RectTransform>();
                                float bottomExtent = -rowRect.anchoredPosition.y + rowRect.sizeDelta.y;
                                Assert.LessOrEqual(bottomExtent, rows.rect.height + 1f, $"{language} {vp.width}x{vp.height} row {i}");
                                var rowLabel = rowRect.Find("Label").GetComponent<Text>();
                                Assert.LessOrEqual(rowLabel.preferredHeight, rowLabel.rectTransform.rect.height + 1f, $"{language} {vp.width}x{vp.height} row {i}: {rowLabel.text}");
                            }
                        }
                    }

                    panel.ApplyLayoutForViewportAspect(16f / 9f);
                    Assert.IsFalse(panel.IsNarrowPortraitLayout);
                    Assert.AreEqual(new Vector2(760f, 500f), modal.sizeDelta);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(root);
            }
        }
    }
}
