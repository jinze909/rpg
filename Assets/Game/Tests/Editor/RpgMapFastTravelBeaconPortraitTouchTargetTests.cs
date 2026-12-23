using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFastTravelBeaconPortraitTouchTargetTests
    {
        [Test]
        public void FastTravelBeaconHudPanel_PortraitTouchTargets_Meet44PxFloorAcrossAllRegionsAndLocales()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("BeaconPortraitTouchTargetRoot");
            try
            {
                var viewports = new[]
                {
                    new Vector2(320f, 568f),
                    new Vector2(320f, 800f),
                    new Vector2(390f, 844f)
                };
                var locales = new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English };

                foreach (var spec in RpgExpandedWorldScale.AllSpecs)
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId,
                        overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapFastTravelBeaconHudPanel(root.transform, boot))
                    {
                        Assert.IsTrue(panel.Show());
                        var canvas = root.transform.Find("MapFastTravelBeaconHudPanel").GetComponent<Canvas>();
                        var scaler = canvas.GetComponent<CanvasScaler>();
                        var modal = canvas.transform.Find("BeaconWarpModalBox").GetComponent<RectTransform>();
                        var rowsRect = modal.Find("BeaconRows").GetComponent<RectTransform>();
                        var closeBtn = modal.Find("CloseBeaconPanelButton").GetComponent<Button>();
                        var closeRect = (RectTransform)closeBtn.transform;

                        foreach (string locale in locales)
                        {
                            RpgUiLocalization.SetLanguage(locale);
                            foreach (Vector2 viewport in viewports)
                            {
                                panel.ApplyLayoutForViewportAspect(viewport.x / viewport.y);
                                Canvas.ForceUpdateCanvases();

                                float scale = Mathf.Min(
                                    viewport.x / scaler.referenceResolution.x,
                                    viewport.y / scaler.referenceResolution.y);
                                string ctx = $"{spec.MapId} {locale} {viewport.x:0}x{viewport.y:0}";

                                Assert.GreaterOrEqual(closeRect.rect.width * scale, 44f, $"Close width < 44px ({ctx})");
                                Assert.GreaterOrEqual(closeRect.rect.height * scale, 44f, $"Close height < 44px ({ctx})");
                                Assert.Greater(rowsRect.anchorMin.y, closeRect.anchorMax.y, $"Rows overlap Close ({ctx})");
                                AssertCaptionFits(closeBtn, ctx);

                                Assert.Greater(rowsRect.childCount, 0, ctx);
                                float rowsHeight = rowsRect.rect.height;
                                for (int i = 0; i < rowsRect.childCount; i++)
                                {
                                    var rowRect = rowsRect.GetChild(i).GetComponent<RectTransform>();
                                    var warpBtn = rowRect.Find("WarpButton").GetComponent<Button>();
                                    var warpRect = (RectTransform)warpBtn.transform;

                                    Assert.GreaterOrEqual(warpRect.rect.width * scale, 44f, $"Row {i} warp width < 44px ({ctx})");
                                    Assert.GreaterOrEqual(warpRect.rect.height * scale, 44f, $"Row {i} warp height < 44px ({ctx})");
                                    Assert.LessOrEqual(-rowRect.anchoredPosition.y + rowRect.sizeDelta.y, rowsHeight + 1f,
                                        $"Row {i} overflows BeaconRows ({ctx})");
                                    AssertCaptionFits(warpBtn, ctx);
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

        private static void AssertCaptionFits(Button button, string ctx)
        {
            var text = button.GetComponentInChildren<Text>(true);
            var size = text.rectTransform.rect.size;
            Assert.That(size.x, Is.Positive, $"{text.text} ({ctx})");
            Assert.That(size.y, Is.Positive, $"{text.text} ({ctx})");
            Assert.That(text.preferredWidth, Is.LessThanOrEqualTo(size.x + 1f), $"{text.text} ({ctx})");
            Assert.That(text.preferredHeight, Is.LessThanOrEqualTo(size.y + 1f), $"{text.text} ({ctx})");
        }
    }
}
