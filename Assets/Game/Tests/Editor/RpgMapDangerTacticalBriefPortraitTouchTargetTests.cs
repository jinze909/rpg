using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapDangerTacticalBriefPortraitTouchTargetTests
    {
        private const float MinTouchTargetPx = 44f;

        [Test]
        public void DangerTacticalBriefHudPanel_NarrowPortraitControls_Meet44PxTouchTargetWithoutOverlap()
        {
            var root = new GameObject("DangerBriefPortraitTouchTargetRoot");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapDangerTacticalBriefHudPanel(root.transform, boot))
                {
                    var canvas = root.transform.Find("MapDangerTacticalBriefHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("DangerBriefModalBox").GetComponent<RectTransform>();
                    var header = modal.Find("HeaderLabel").GetComponent<RectTransform>();
                    var unclearedTab = modal.Find("Tab_UnclearedOnly").GetComponent<RectTransform>();
                    var allZonesTab = modal.Find("Tab_AllZones").GetComponent<RectTransform>();
                    var ribbon = modal.Find("SummaryRibbonBox").GetComponent<RectTransform>();
                    var rowsRect = modal.Find("DangerZoneRows").GetComponent<RectTransform>();
                    var levelBtn = modal.Find("CycleThreatLevelButton").GetComponent<RectTransform>();
                    var tierBtn = modal.Find("CycleThreatTierButton").GetComponent<RectTransform>();
                    var refreshBtn = modal.Find("RefreshDangerBriefButton").GetComponent<RectTransform>();
                    var closeBtn = modal.Find("CloseDangerBriefButton").GetComponent<RectTransform>();

                    RectTransform[] buttons =
                    {
                        unclearedTab,
                        allZonesTab,
                        levelBtn,
                        tierBtn,
                        refreshBtn,
                        closeBtn
                    };

                    var viewports = new[]
                    {
                        (width: 320f, height: 568f),
                        (width: 320f, height: 800f),
                        (width: 390f, height: 844f)
                    };

                    string[] languages = { RpgUiLocalization.Chinese, RpgUiLocalization.English };

                    Assert.IsTrue(panel.Show(RpgMapDangerBriefFilter.AllZones));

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

                            Assert.GreaterOrEqual(header.anchorMin.y, unclearedTab.anchorMax.y, $"{language} {vp.width}x{vp.height} header vs tabs");
                            Assert.GreaterOrEqual(unclearedTab.anchorMin.y, ribbon.anchorMax.y, $"{language} {vp.width}x{vp.height} tabs vs ribbon");
                            Assert.GreaterOrEqual(ribbon.anchorMin.y, rowsRect.anchorMax.y, $"{language} {vp.width}x{vp.height} ribbon vs rows");
                            Assert.GreaterOrEqual(rowsRect.anchorMin.y, levelBtn.anchorMax.y, $"{language} {vp.width}x{vp.height} rows vs filter buttons");
                            Assert.GreaterOrEqual(levelBtn.anchorMin.y, refreshBtn.anchorMax.y, $"{language} {vp.width}x{vp.height} filter vs footer buttons");
                            Assert.GreaterOrEqual(refreshBtn.anchorMin.y, 0f, $"{language} {vp.width}x{vp.height} footer inside modal");

                            for (int i = 0; i < rowsRect.childCount; i++)
                            {
                                var rowRect = rowsRect.GetChild(i).GetComponent<RectTransform>();
                                float bottomExtent = -rowRect.anchoredPosition.y + rowRect.sizeDelta.y;
                                Assert.LessOrEqual(bottomExtent, rowsRect.rect.height + 1f, $"{language} {vp.width}x{vp.height} row {i}");
                            }
                        }
                    }

                    panel.ApplyLayoutForViewportAspect(16f / 9f);
                    Assert.IsFalse(panel.IsNarrowPortraitLayout);
                    Assert.AreEqual(760f, modal.sizeDelta.x, 0.01f);
                    Assert.AreEqual(500f, modal.sizeDelta.y, 0.01f);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                if (root != null)
                {
                    Object.DestroyImmediate(root);
                }
            }
        }
    }
}
