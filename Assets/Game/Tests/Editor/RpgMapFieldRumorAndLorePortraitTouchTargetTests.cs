using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFieldRumorAndLorePortraitTouchTargetTests
    {
        private const float MinTouchTargetPx = 44f;

        [Test]
        public void FieldRumorAndLoreHudPanel_NarrowPortraitButtons_Meet44PxTouchTargets_Chinese()
        {
            AssertNarrowPortraitTouchTargets(RpgUiLocalization.Chinese);
        }

        [Test]
        public void FieldRumorAndLoreHudPanel_NarrowPortraitButtons_Meet44PxTouchTargets_English()
        {
            AssertNarrowPortraitTouchTargets(RpgUiLocalization.English);
        }

        private static void AssertNarrowPortraitTouchTargets(string language)
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("FieldRumorLorePortraitTouchTargets_" + language);
            try
            {
                RpgUiLocalization.SetLanguage(language);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapFieldRumorAndLoreHudPanel(root.transform, boot))
                {
                    var canvas = root.transform.Find("MapFieldRumorAndLoreHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("RumorLoreModalBox").GetComponent<RectTransform>();
                    var header = modal.Find("HeaderLabel").GetComponent<RectTransform>();
                    var rumorsTab = modal.Find("Tab_FieldRumors").GetComponent<RectTransform>();
                    var loreTab = modal.Find("Tab_StorySpots").GetComponent<RectTransform>();
                    var progress = modal.Find("ProgressLabel").GetComponent<RectTransform>();
                    var status = modal.Find("StatusLabel").GetComponent<RectTransform>();
                    var rows = modal.Find("RumorLoreRows").GetComponent<RectTransform>();

                    Assert.IsTrue(panel.Show(RpgMapRumorLoreTab.FieldRumors));

                    var viewports = new[]
                    {
                        (320, 568),
                        (320, 800),
                        (390, 844)
                    };

                    foreach (var (width, height) in viewports)
                    {
                        float scale = Mathf.Min(width / 960f, height / 540f);
                        float canvasWidth = width / scale;
                        float canvasHeight = height / scale;

                        panel.ApplyLayoutForViewportAspect((float)width / height);
                        Canvas.ForceUpdateCanvases();

                        Assert.IsTrue(panel.IsNarrowPortraitLayout, $"{width}x{height}");
                        Assert.LessOrEqual(modal.sizeDelta.x, canvasWidth + 0.5f, $"{width}x{height} modal width");
                        Assert.LessOrEqual(modal.sizeDelta.y, canvasHeight + 0.5f, $"{width}x{height} modal height");

                        Assert.Greater(header.anchorMin.y, rumorsTab.anchorMax.y, $"{width}x{height} header/tabs");
                        Assert.Greater(rumorsTab.anchorMin.y, progress.anchorMax.y, $"{width}x{height} tabs/progress");
                        Assert.Greater(progress.anchorMin.y, status.anchorMax.y, $"{width}x{height} progress/status");
                        Assert.Greater(status.anchorMin.y, rows.anchorMax.y, $"{width}x{height} status/rows");
                        Assert.Less(rumorsTab.anchorMax.x, loreTab.anchorMin.x, $"{width}x{height} tab pair");

                        AssertButtonMeetsTouchTarget(rumorsTab, scale, $"{width}x{height} Tab_FieldRumors");
                        AssertButtonMeetsTouchTarget(loreTab, scale, $"{width}x{height} Tab_StorySpots");

                        Assert.Greater(panel.DisplayedRowCount, 0, $"{width}x{height} rumor rows");
                        foreach (Transform child in rows)
                        {
                            if (!child.gameObject.activeInHierarchy)
                                continue;

                            var title = child.Find("Title").GetComponent<RectTransform>();
                            var trackBtn = child.Find("TrackButton").GetComponent<RectTransform>();
                            AssertButtonMeetsTouchTarget(trackBtn, scale, $"{width}x{height} {child.name}/TrackButton");
                            Assert.Less(title.anchorMax.x, trackBtn.anchorMin.x, $"{width}x{height} {child.name} text/button");
                        }

                        if (width == 320 && height == 568)
                        {
                            string tag = language == RpgUiLocalization.Chinese ? "zh" : "en";
                            RpgFrameCapture.CaptureOverlayCanvasAt(
                                canvas,
                                "map-rumor-lore-actions-320x568-" + tag,
                                320,
                                568);
                        }
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertButtonMeetsTouchTarget(RectTransform buttonRect, float scale, string label)
        {
            float screenWidth = buttonRect.rect.width * scale;
            float screenHeight = buttonRect.rect.height * scale;
            Assert.GreaterOrEqual(screenWidth, MinTouchTargetPx, $"{label} width={screenWidth:F2}px");
            Assert.GreaterOrEqual(screenHeight, MinTouchTargetPx, $"{label} height={screenHeight:F2}px");
        }
    }
}
