using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapCampMerchantHudPanelPortraitTests
    {
        [Test]
        public void CampMerchantHudPanel_NarrowPortraitLayout_FitsSuppliesBountiesAndRestoresLegacy()
        {
            var root = new GameObject("CampMerchantNarrowPortraitLayout");
            try
            {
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
                        var modal = canvas.transform.Find("MerchantModalBox").GetComponent<RectTransform>();
                        var header = modal.Find("HeaderLabel").GetComponent<Text>();
                        var feedback = modal.Find("FeedbackLabel").GetComponent<Text>();
                        var rows = modal.Find("MerchantRows").GetComponent<RectTransform>();
                        var suppliesTab = modal.Find("SuppliesTabButton").GetComponent<RectTransform>();
                        var bountiesTab = modal.Find("BountiesTabButton").GetComponent<RectTransform>();

                        Assert.IsTrue(panel.Show(RpgCampMerchantTab.Supplies));
                        panel.ApplyLayoutForViewportAspect(320f / 800f);
                        Canvas.ForceUpdateCanvases();

                        Assert.IsTrue(panel.IsNarrowPortraitLayout);
                        Assert.AreEqual(new Vector2(916f, 2160f), modal.sizeDelta);
                        Assert.AreEqual(34, header.fontSize);
                        Assert.AreEqual(28, feedback.fontSize);
                        Assert.AreEqual(30, suppliesTab.Find("Text").GetComponent<Text>().fontSize);
                        Assert.AreEqual(30, bountiesTab.Find("Text").GetComponent<Text>().fontSize);
                        Assert.Less(suppliesTab.anchorMax.x, bountiesTab.anchorMin.x);
                        Assert.AreEqual(0.04f, suppliesTab.anchorMin.x, 0.001f);
                        Assert.AreEqual(0.96f, bountiesTab.anchorMax.x, 0.001f);

                        Assert.Greater(panel.DisplayedRowCount, 0);
                        AssertRowsFit(rows, 30);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-camp-merchant-portrait-supplies-zh", 320, 800);

                        Assert.IsTrue(panel.SetTab(RpgCampMerchantTab.Bounties));
                        Canvas.ForceUpdateCanvases();
                        Assert.AreEqual(4, panel.DisplayedRowCount);
                        AssertRowsFit(rows, 30);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-camp-merchant-portrait-bounties-zh", 320, 800);

                        // Short phone portrait (320x568) adapts height to 90% of viewport without clipping rows.
                        panel.ApplyLayoutForViewportAspect(320f / 568f);
                        Canvas.ForceUpdateCanvases();
                        Assert.IsTrue(panel.IsNarrowPortraitLayout);
                        Assert.AreEqual(new Vector2(916f, 1534f), modal.sizeDelta);
                        AssertRowsFit(rows, 30);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-camp-merchant-portrait-short-bounties-zh", 320, 568);

                        Assert.IsTrue(panel.SetTab(RpgCampMerchantTab.Supplies));
                        Canvas.ForceUpdateCanvases();
                        AssertRowsFit(rows, 30);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-camp-merchant-portrait-short-supplies-zh", 320, 568);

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
                        Assert.AreEqual(new Vector2(900f, 510f), modal.sizeDelta);
                        Assert.AreEqual(18, header.fontSize);
                        Assert.AreEqual(16, feedback.fontSize);
                        AssertRowsFit(rows, 16);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-camp-merchant-legacy-restored-zh", 960, 540);
                    }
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
                var btnText = child.Find("ActionButton/Text").GetComponent<Text>();
                Assert.AreEqual(expectedFontSize, label.fontSize, child.name);
                Assert.AreEqual(expectedFontSize, btnText.fontSize, child.name);
                Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f, label.text);
            }
        }
    }
}
