using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapCacheAndShortcutHudPanelPortraitTests
    {
        [Test]
        public void CacheAndShortcutHudPanel_NarrowPortraitLayout_FitsCachesShortcutsAndRestoresLegacy()
        {
            var root = new GameObject("CacheShortcutNarrowPortraitLayout");
            string oldLocale = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapCacheAndShortcutHudPanel(root.transform, boot))
                {
                    var canvas = root.transform.Find("MapCacheAndShortcutHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("CacheShortcutModalBox").GetComponent<RectTransform>();
                    var header = modal.Find("HeaderLabel").GetComponent<Text>();
                    var summary = modal.Find("SummaryLabel").GetComponent<Text>();
                    var rows = modal.Find("CacheShortcutRows").GetComponent<RectTransform>();
                    var cachesTab = modal.Find("Tab_HiddenCaches").GetComponent<RectTransform>();
                    var shortcutsTab = modal.Find("Tab_Shortcuts").GetComponent<RectTransform>();
                    var filterBtn = modal.Find("IncompleteFilter").GetComponent<RectTransform>();
                    var cachesCount = cachesTab.Find("CountLabel").GetComponent<Text>();
                    var shortcutsCount = shortcutsTab.Find("CountLabel").GetComponent<Text>();

                    Assert.IsTrue(panel.Show(RpgMapCacheShortcutTab.HiddenCaches));
                    panel.ApplyLayoutForViewportAspect(320f / 800f);
                    Canvas.ForceUpdateCanvases();

                    Assert.IsTrue(panel.IsNarrowPortraitLayout);
                    Assert.AreEqual(1220f, modal.sizeDelta.x, 0.1f);
                    Assert.AreEqual(2800f, modal.sizeDelta.y, 0.5f);
                    Assert.AreEqual(44, header.fontSize);
                    Assert.AreEqual(boot.Driver.Facade.Session.Host.Layout.Spec.DisplayNameZh, header.text);
                    StringAssert.Contains("0/12", panel.HeaderText);
                    StringAssert.Contains("0/4", panel.HeaderText);
                    AssertTabCountFits(cachesTab, cachesCount, "0/12");
                    AssertTabCountFits(shortcutsTab, shortcutsCount, "0/4");
                    Assert.AreEqual(38, summary.fontSize);
                    Assert.Less(cachesTab.anchorMax.x, shortcutsTab.anchorMin.x);
                    Assert.Greater(cachesTab.anchorMin.y, filterBtn.anchorMax.y);
                    Assert.AreEqual(0.04f, filterBtn.anchorMin.x, 0.001f);
                    Assert.AreEqual(0.96f, filterBtn.anchorMax.x, 0.001f);

                    Assert.Greater(panel.DisplayedRowCount, 0);
                    AssertRowsFit(rows, 36);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-cache-shortcut-portrait-caches-zh", 320, 800);

                    const float shortAspect = 320f / 568f;
                    panel.ApplyLayoutForViewportAspect(shortAspect);
                    Canvas.ForceUpdateCanvases();
                    Assert.AreEqual(Mathf.Min(2800f, (1280f / shortAspect) * 0.90f), modal.sizeDelta.y, 0.5f);
                    AssertRowsFit(rows, 32);
                    AssertTabCountFits(cachesTab, cachesCount, "0/12", inline: true);
                    AssertTabCountFits(shortcutsTab, shortcutsCount, "0/4", inline: true);
                    CaptureAndCheckShortTabs(canvas, "map-cache-shortcut-portrait-short-caches-zh");
                    Assert.IsTrue(panel.TrySelectTab(RpgMapCacheShortcutTab.Shortcuts));
                    Canvas.ForceUpdateCanvases();
                    Assert.Greater(panel.DisplayedRowCount, 0);
                    CaptureAndCheckShortTabs(canvas, "map-cache-shortcut-portrait-short-shortcuts-zh");

                    const float phoneAspect = 390f / 844f;
                    panel.ApplyLayoutForViewportAspect(phoneAspect);
                    Canvas.ForceUpdateCanvases();
                    Assert.AreEqual(Mathf.Min(2800f, (1280f / phoneAspect) * 0.90f), modal.sizeDelta.y, 0.5f);
                    Assert.IsTrue(panel.TrySelectTab(RpgMapCacheShortcutTab.HiddenCaches));
                    Canvas.ForceUpdateCanvases();
                    AssertRowsFit(rows, 36);
                    AssertTabCountFits(cachesTab, cachesCount, "0/12");
                    AssertTabCountFits(shortcutsTab, shortcutsCount, "0/4");

                    panel.ApplyLayoutForViewportAspect(320f / 800f);
                    Assert.IsTrue(panel.TrySelectTab(RpgMapCacheShortcutTab.Shortcuts));
                    Canvas.ForceUpdateCanvases();
                    Assert.Greater(panel.DisplayedRowCount, 0);
                    AssertRowsFit(rows, 40);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-cache-shortcut-portrait-shortcuts-zh", 320, 800);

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
                    Assert.AreEqual(new Vector2(740f, 490f), modal.sizeDelta);
                    Assert.AreEqual(15, header.fontSize);
                    Assert.AreEqual(panel.HeaderText, header.text);
                    Assert.IsFalse(cachesCount.gameObject.activeSelf);
                    Assert.IsFalse(shortcutsCount.gameObject.activeSelf);
                    Assert.AreEqual(12, summary.fontSize);
                    AssertRowsFit(rows, 11);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-cache-shortcut-legacy-restored-zh", 960, 540);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(oldLocale);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertTabCountFits(RectTransform tab, Text count, string expected, bool inline = false)
        {
            var caption = tab.Find("Text").GetComponent<Text>();
            Assert.IsTrue(count.gameObject.activeInHierarchy);
            Assert.AreEqual(expected, count.text);
            Assert.IsFalse(count.raycastTarget);
            if (inline)
                Assert.Less(caption.rectTransform.anchorMax.x, count.rectTransform.anchorMin.x);
            else
                Assert.Less(count.rectTransform.anchorMax.y, caption.rectTransform.anchorMin.y);
            Assert.IsNotEmpty(caption.text);
            Assert.LessOrEqual(caption.preferredWidth, caption.rectTransform.rect.width + 1f);
            Assert.LessOrEqual(count.preferredWidth, count.rectTransform.rect.width + 1f);
            Assert.LessOrEqual(count.preferredHeight, count.rectTransform.rect.height + 1f);
            Assert.LessOrEqual(caption.preferredHeight, caption.rectTransform.rect.height + 1f);
        }

        private static void CaptureAndCheckShortTabs(Canvas canvas, string stage)
        {
            RpgFrameCapture.CaptureOverlayCanvasAt(canvas, stage, 320, 568);
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            // Preferred height passed even when both visible captions disappeared.
            // Assert visible pale label ink and separate golden progress ink in the
            // actual one-to-one render, not in an enlarged canvas or a text model.
            var texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            try
            {
                Assert.IsTrue(texture.LoadImage(System.IO.File.ReadAllBytes(
                    System.IO.Path.Combine("artifacts", "p0", "story", stage + ".png"))));
                Assert.AreEqual(320, texture.width);
                Assert.AreEqual(568, texture.height);
                var pixels = texture.GetPixels32();
                foreach (int left in new[] { 20, 163 })
                {
                    int captionInk = 0;
                    int countInk = 0;
                    // Sample inset backing: selected blue and inactive charcoal
                    // blend the same glyphs to different absolute RGB values.
                    var backing = pixels[(567 - 90) * 320 + left + 8];
                    for (int y = 85; y < 108; y++)
                    for (int x = left + 4; x < left + 133; x++)
                    {
                        var ink = pixels[(567 - y) * 320 + x];
                        int red = ink.r - backing.r;
                        int green = ink.g - backing.g;
                        int blue = ink.b - backing.b;
                        if (x < left + 96 && red >= 50 && green >= 50 && blue >= 50)
                            captionInk++;
                        if (x >= left + 96 && red >= 30 && red - blue >= 30 && green - blue >= 16)
                            countInk++;
                    }
                    Assert.GreaterOrEqual(captionInk, 35, "Visible caption in " + stage + " tab at " + left);
                    Assert.GreaterOrEqual(countInk, 10, "Visible count in " + stage + " tab at " + left);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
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
