using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapBestiaryPortraitTouchTargetTests
    {
        [Test]
        public void BestiaryHudPanel_PortraitTouchTargets_Meet44PxFloorAcrossViewportsAndLocales()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("BestiaryPortraitTouchTargetRoot");
            try
            {
                var viewports = new[]
                {
                    new Vector2(320f, 568f),
                    new Vector2(320f, 800f),
                    new Vector2(390f, 844f)
                };
                var locales = new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English };

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapBestiaryHudPanel(root.transform, boot))
                {
                    var canvas = root.transform.Find("MapBestiaryHudPanel").GetComponent<Canvas>();
                    var scaler = canvas.GetComponent<CanvasScaler>();
                    var modal = canvas.transform.Find("BestiaryModalBox").GetComponent<RectTransform>();
                    var detail = modal.Find("DetailLabel").GetComponent<RectTransform>();
                    var rowsRect = modal.Find("DossierRows").GetComponent<RectTransform>();
                    var filterBtn = modal.Find("ToggleUnstudiedFilterButton").GetComponent<Button>();
                    var tierBtn = modal.Find("CycleDossierTierButton").GetComponent<Button>();
                    var closeBtn = modal.Find("CloseBestiaryButton").GetComponent<Button>();
                    var filterRect = (RectTransform)filterBtn.transform;
                    var tierRect = (RectTransform)tierBtn.transform;
                    var closeRect = (RectTransform)closeBtn.transform;

                    Assert.IsTrue(panel.Show());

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
                            string ctx = $"{locale} {viewport.x:0}x{viewport.y:0}";

                            AssertTouchTarget(filterRect, scale, "ToggleUnstudiedFilterButton", ctx);
                            AssertTouchTarget(tierRect, scale, "CycleDossierTierButton", ctx);
                            AssertTouchTarget(closeRect, scale, "CloseBestiaryButton", ctx);

                            Assert.Greater(detail.anchorMin.y, rowsRect.anchorMax.y, $"Detail overlaps rows ({ctx})");
                            Assert.Greater(rowsRect.anchorMin.y, filterRect.anchorMax.y, $"Rows overlap filter ({ctx})");
                            Assert.Greater(filterRect.anchorMin.y, closeRect.anchorMax.y, $"Filter overlaps close ({ctx})");

                            AssertCaptionFits(filterBtn, ctx, requireSingleLineWidth: true);
                            AssertCaptionFits(tierBtn, ctx, requireSingleLineWidth: true);
                            AssertCaptionFits(closeBtn, ctx, requireSingleLineWidth: true);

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
                                var studyBtn = rowRect.Find("StudyButton").GetComponent<Button>();
                                var studyRect = (RectTransform)studyBtn.transform;
                                AssertTouchTarget(studyRect, scale, $"Row {i} StudyButton", ctx);
                                Assert.LessOrEqual(-rowRect.anchoredPosition.y + rowRect.sizeDelta.y, rowsHeight + 1f,
                                    $"Row {i} overflows DossierRows ({ctx})");
                                AssertCaptionFits(studyBtn, ctx, requireSingleLineWidth: false);
                            }

                            Assert.Greater(activeRows, 0, ctx);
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
