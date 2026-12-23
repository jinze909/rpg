using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapCacheAndShortcutPortraitTouchTargetTests
    {
        [Test]
        public void CacheAndShortcutHudPanel_PortraitTouchTargets_Meet44PxFloorAcrossTabsFiltersAndLocales()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("CacheShortcutPortraitTouchTargetRoot");
            try
            {
                var viewports = new[]
                {
                    new Vector2(320f, 568f),
                    new Vector2(320f, 800f),
                    new Vector2(390f, 844f)
                };
                var locales = new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English };
                var tabs = new[] { RpgMapCacheShortcutTab.HiddenCaches, RpgMapCacheShortcutTab.Shortcuts };
                var filterStates = new[] { false, true };

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapCacheAndShortcutHudPanel(root.transform, boot))
                {
                    var canvas = root.transform.Find("MapCacheAndShortcutHudPanel").GetComponent<Canvas>();
                    var scaler = canvas.GetComponent<CanvasScaler>();
                    var modal = canvas.transform.Find("CacheShortcutModalBox").GetComponent<RectTransform>();
                    var header = modal.Find("HeaderLabel").GetComponent<RectTransform>();
                    var summary = modal.Find("SummaryLabel").GetComponent<RectTransform>();
                    var rowsRect = modal.Find("CacheShortcutRows").GetComponent<RectTransform>();
                    var cachesBtn = modal.Find("Tab_HiddenCaches").GetComponent<Button>();
                    var shortcutsBtn = modal.Find("Tab_Shortcuts").GetComponent<Button>();
                    var filterBtn = modal.Find("IncompleteFilter").GetComponent<Button>();
                    var cachesRect = (RectTransform)cachesBtn.transform;
                    var shortcutsRect = (RectTransform)shortcutsBtn.transform;
                    var filterRect = (RectTransform)filterBtn.transform;

                    Assert.IsTrue(panel.Show(RpgMapCacheShortcutTab.HiddenCaches));

                    foreach (string locale in locales)
                    {
                        RpgUiLocalization.SetLanguage(locale);
                        foreach (RpgMapCacheShortcutTab tab in tabs)
                        {
                            Assert.IsTrue(panel.TrySelectTab(tab));
                            foreach (bool incompleteOnly in filterStates)
                            {
                                Assert.IsTrue(panel.TrySetIncompleteOnly(incompleteOnly));
                                foreach (Vector2 viewport in viewports)
                                {
                                    panel.ApplyLayoutForViewportAspect(viewport.x / viewport.y);
                                    Canvas.ForceUpdateCanvases();

                                    float scale = Mathf.Min(
                                        viewport.x / scaler.referenceResolution.x,
                                        viewport.y / scaler.referenceResolution.y);
                                    string ctx = $"{tab} incomplete={incompleteOnly} {locale} {viewport.x:0}x{viewport.y:0}";

                                    AssertTouchTarget(cachesRect, scale, "Tab_HiddenCaches", ctx);
                                    AssertTouchTarget(shortcutsRect, scale, "Tab_Shortcuts", ctx);
                                    AssertTouchTarget(filterRect, scale, "IncompleteFilter", ctx);

                                    Assert.Greater(header.anchorMin.y, cachesRect.anchorMax.y, $"Header overlaps tabs ({ctx})");
                                    Assert.Greater(cachesRect.anchorMin.y, filterRect.anchorMax.y, $"Tabs overlap filter ({ctx})");
                                    Assert.Greater(filterRect.anchorMin.y, summary.anchorMax.y, $"Filter overlaps summary ({ctx})");
                                    Assert.Greater(summary.anchorMin.y, rowsRect.anchorMax.y, $"Summary overlaps rows ({ctx})");

                                    AssertTabCaptionsFit(cachesRect, ctx);
                                    AssertTabCaptionsFit(shortcutsRect, ctx);
                                    AssertLabelFits(filterBtn.GetComponentInChildren<Text>(true), ctx);

                                    int activeRows = 0;
                                    float rowsHeight = rowsRect.rect.height;
                                    for (int i = 0; i < rowsRect.childCount; i++)
                                    {
                                        var rowRect = rowsRect.GetChild(i).GetComponent<RectTransform>();
                                        if (!rowRect.gameObject.activeInHierarchy)
                                        {
                                            continue;
                                        }

                                        activeRows++;
                                        Assert.LessOrEqual(-rowRect.anchoredPosition.y + rowRect.sizeDelta.y, rowsHeight + 1f,
                                            $"Row {i} overflows CacheShortcutRows ({ctx})");
                                    }

                                    Assert.Greater(activeRows, 0, ctx);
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

        private static void AssertTouchTarget(RectTransform rect, float scale, string name, string ctx)
        {
            Assert.GreaterOrEqual(rect.rect.width * scale, 44f, $"{name} width < 44px ({ctx})");
            Assert.GreaterOrEqual(rect.rect.height * scale, 44f, $"{name} height < 44px ({ctx})");
        }

        private static void AssertTabCaptionsFit(RectTransform tabRect, string ctx)
        {
            AssertLabelFits(tabRect.Find("Text").GetComponent<Text>(), ctx);
            AssertLabelFits(tabRect.Find("CountLabel").GetComponent<Text>(), ctx);
        }

        private static void AssertLabelFits(Text text, string ctx)
        {
            var size = text.rectTransform.rect.size;
            Assert.That(size.x, Is.Positive, $"{text.text} ({ctx})");
            Assert.That(size.y, Is.Positive, $"{text.text} ({ctx})");
            Assert.That(text.preferredWidth, Is.LessThanOrEqualTo(size.x + 1f), $"{text.text} ({ctx})");
            Assert.That(text.preferredHeight, Is.LessThanOrEqualTo(size.y + 1f), $"{text.text} ({ctx})");
        }
    }
}
