using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFieldRumorAndLoreHudPanelPortraitTests
    {
        [Test]
        public void FieldRumorAndLoreHudPanel_NarrowPortraitLayout_FitsRumorsLoreAndRestoresLegacy()
        {
            var root = new GameObject("FieldRumorLoreNarrowPortraitLayout");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapFieldRumorAndLoreHudPanel(root.transform, boot))
                {
                    var canvas = root.transform.Find("MapFieldRumorAndLoreHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("RumorLoreModalBox").GetComponent<RectTransform>();
                    var header = modal.Find("HeaderLabel").GetComponent<Text>();
                    var progress = modal.Find("ProgressLabel").GetComponent<Text>();
                    var status = modal.Find("StatusLabel").GetComponent<Text>();
                    var rows = modal.Find("RumorLoreRows").GetComponent<RectTransform>();
                    var rumorsTab = modal.Find("Tab_FieldRumors").GetComponent<RectTransform>();
                    var loreTab = modal.Find("Tab_StorySpots").GetComponent<RectTransform>();

                    Assert.IsTrue(panel.Show(RpgMapRumorLoreTab.FieldRumors));
                    panel.ApplyLayoutForViewportAspect(320f / 800f);
                    Canvas.ForceUpdateCanvases();

                    Assert.IsTrue(panel.IsNarrowPortraitLayout);
                    Assert.AreEqual(new Vector2(900f, 2250f), modal.sizeDelta);
                    Assert.AreEqual(66, header.fontSize);
                    Assert.AreEqual(48, progress.fontSize);
                    Assert.AreEqual(42, status.fontSize);
                    Assert.Less(rumorsTab.anchorMax.x, loreTab.anchorMin.x);
                    Assert.Greater(panel.DisplayedRowCount, 0);
                    AssertRowsFit(rows, expectedTitleFontSize: 54, expectedDetailFontSize: 36, expectedButtonFontSize: 42, expectTrackButton: true);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-rumor-lore-portrait-rumors-zh", 320, 800);

                    Assert.IsTrue(panel.TrySelectTab(RpgMapRumorLoreTab.StorySpots));
                    Canvas.ForceUpdateCanvases();
                    Assert.Greater(panel.DisplayedRowCount, 0);
                    AssertRowsFit(rows, expectedTitleFontSize: 54, expectedDetailFontSize: 36, expectedButtonFontSize: 42, expectTrackButton: false);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-rumor-lore-portrait-spots-zh", 320, 800);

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
                    Assert.AreEqual(new Vector2(900f, 500f), modal.sizeDelta);
                    Assert.AreEqual(22, header.fontSize);
                    Assert.AreEqual(16, progress.fontSize);
                    Assert.AreEqual(14, status.fontSize);
                    AssertRowsFit(rows, expectedTitleFontSize: 18, expectedDetailFontSize: 14, expectedButtonFontSize: 16, expectTrackButton: false);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-rumor-lore-legacy-restored-zh", 960, 540);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertRowsFit(
            RectTransform rows,
            int expectedTitleFontSize,
            int expectedDetailFontSize,
            int expectedButtonFontSize,
            bool expectTrackButton)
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
                var title = child.Find("Title").GetComponent<Text>();
                var detail = child.Find("Detail").GetComponent<Text>();
                Assert.AreEqual(expectedTitleFontSize, title.fontSize, child.name);
                Assert.AreEqual(expectedDetailFontSize, detail.fontSize, child.name);
                Assert.IsTrue(title.resizeTextForBestFit, child.name);
                Assert.IsTrue(detail.resizeTextForBestFit, child.name);
                Assert.IsFalse(title.raycastTarget, child.name);
                Assert.IsFalse(detail.raycastTarget, child.name);
                Assert.Greater(title.rectTransform.rect.height, 0f, child.name);
                Assert.Greater(detail.rectTransform.rect.height, 0f, child.name);
                Assert.GreaterOrEqual(title.rectTransform.anchorMin.y, detail.rectTransform.anchorMax.y, child.name);
                if (expectTrackButton)
                {
                    var btnText = child.Find("TrackButton/Text").GetComponent<Text>();
                    Assert.AreEqual(expectedButtonFontSize, btnText.fontSize, child.name);
                    Assert.IsTrue(btnText.resizeTextForBestFit, child.name);
                    Assert.IsFalse(btnText.raycastTarget, child.name);
                }
            }
        }
    }
}
