using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapCampMerchantPortraitTouchTargetTests
    {
        [Test]
        public void CampMerchantHudPanel_PortraitTouchTargets_Meet44PxFloorAcrossTabsAndLocales()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("CampMerchantPortraitTouchTargetRoot");
            try
            {
                var viewports = new[]
                {
                    new Vector2(320f, 568f),
                    new Vector2(320f, 800f),
                    new Vector2(390f, 844f)
                };
                var locales = new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English };
                var tabs = new[] { RpgCampMerchantTab.Supplies, RpgCampMerchantTab.Bounties };

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    var store = (IDictionary<string, int>)boot.Store;
                    var haven = new RpgMapCampHavenService(
                        k => store.TryGetValue(k, out int v) ? v : 0,
                        (k, v) => store[k] = v);

                    using (var panel = new RpgMapCampMerchantHudPanel(root.transform, boot, haven))
                    {
                        var canvas = root.transform.Find("MapCampMerchantHudPanel").GetComponent<Canvas>();
                        var scaler = canvas.GetComponent<CanvasScaler>();
                        var modal = canvas.transform.Find("MerchantModalBox").GetComponent<RectTransform>();
                        var header = modal.Find("HeaderLabel").GetComponent<RectTransform>();
                        var feedback = modal.Find("FeedbackLabel").GetComponent<RectTransform>();
                        var rowsRect = modal.Find("MerchantRows").GetComponent<RectTransform>();
                        var suppliesBtn = modal.Find("SuppliesTabButton").GetComponent<Button>();
                        var bountiesBtn = modal.Find("BountiesTabButton").GetComponent<Button>();
                        var suppliesRect = (RectTransform)suppliesBtn.transform;
                        var bountiesRect = (RectTransform)bountiesBtn.transform;

                        Assert.IsTrue(panel.Show(RpgCampMerchantTab.Supplies));

                        foreach (string locale in locales)
                        {
                            RpgUiLocalization.SetLanguage(locale);
                            foreach (RpgCampMerchantTab tab in tabs)
                            {
                                Assert.IsTrue(panel.SetTab(tab));
                                foreach (Vector2 viewport in viewports)
                                {
                                    panel.ApplyLayoutForViewportAspect(viewport.x / viewport.y);
                                    Canvas.ForceUpdateCanvases();

                                    float scale = Mathf.Min(
                                        viewport.x / scaler.referenceResolution.x,
                                        viewport.y / scaler.referenceResolution.y);
                                    string ctx = $"{tab} {locale} {viewport.x:0}x{viewport.y:0}";

                                    Assert.GreaterOrEqual(suppliesRect.rect.width * scale, 44f, $"Supplies tab width < 44px ({ctx})");
                                    Assert.GreaterOrEqual(suppliesRect.rect.height * scale, 44f, $"Supplies tab height < 44px ({ctx})");
                                    Assert.GreaterOrEqual(bountiesRect.rect.width * scale, 44f, $"Bounties tab width < 44px ({ctx})");
                                    Assert.GreaterOrEqual(bountiesRect.rect.height * scale, 44f, $"Bounties tab height < 44px ({ctx})");
                                    Assert.Greater(header.anchorMin.y, suppliesRect.anchorMax.y, $"Header overlaps tabs ({ctx})");
                                    Assert.Greater(suppliesRect.anchorMin.y, feedback.anchorMax.y, $"Tabs overlap feedback ({ctx})");
                                    Assert.Greater(feedback.anchorMin.y, rowsRect.anchorMax.y, $"Feedback overlaps rows ({ctx})");
                                    AssertCaptionFits(suppliesBtn, ctx, requireSingleLineWidth: true);
                                    AssertCaptionFits(bountiesBtn, ctx, requireSingleLineWidth: true);

                                    int activeRowCount = 0;
                                    float rowsHeight = rowsRect.rect.height;
                                    for (int i = 0; i < rowsRect.childCount; i++)
                                    {
                                        var rowRect = rowsRect.GetChild(i).GetComponent<RectTransform>();
                                        if (!rowRect.gameObject.activeInHierarchy)
                                        {
                                            continue;
                                        }

                                        activeRowCount++;
                                        var actionBtn = rowRect.Find("ActionButton").GetComponent<Button>();
                                        var actionRect = (RectTransform)actionBtn.transform;

                                        Assert.GreaterOrEqual(actionRect.rect.width * scale, 44f, $"Row {i} action width < 44px ({ctx})");
                                        Assert.GreaterOrEqual(actionRect.rect.height * scale, 44f, $"Row {i} action height < 44px ({ctx})");
                                        Assert.LessOrEqual(-rowRect.anchoredPosition.y + rowRect.sizeDelta.y, rowsHeight + 1f,
                                            $"Row {i} overflows MerchantRows ({ctx})");
                                        AssertCaptionFits(actionBtn, ctx, requireSingleLineWidth: false);
                                    }

                                    Assert.Greater(activeRowCount, 0, ctx);
                                }
                            }
                        }
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(root);
            }
        }

        private static void AssertCaptionFits(Button button, string ctx, bool requireSingleLineWidth)
        {
            var text = button.GetComponentInChildren<Text>(true);
            var size = text.rectTransform.rect.size;
            Assert.That(size.x, Is.Positive, $"{text.text} ({ctx})");
            Assert.That(size.y, Is.Positive, $"{text.text} ({ctx})");
            if (requireSingleLineWidth)
            {
                Assert.That(text.preferredWidth, Is.LessThanOrEqualTo(size.x + 1f), $"{text.text} ({ctx})");
            }

            Assert.That(text.preferredHeight, Is.LessThanOrEqualTo(size.y + 1f), $"{text.text} ({ctx})");
        }
    }
}
