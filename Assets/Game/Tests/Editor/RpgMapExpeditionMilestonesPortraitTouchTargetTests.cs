using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapExpeditionMilestonesPortraitTouchTargetTests
    {
        [Test]
        public void ExpeditionMilestonesHudPanel_PortraitButtons_Meet44PxFloorWithoutOverlapAcrossLocales()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MilestonesPortraitTouchTargetRoot");
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var region in RpgExpandedWorldScale.AllSpecs)
            {
                store[RpgMapRegionalReputationService.ReputationKey(region.MapId)] =
                    RpgMapRegionalReputationService.SwornThreshold;
            }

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
                using (var panel = new RpgMapExpeditionMilestonesHudPanel(
                    root.transform,
                    boot,
                    k => store.TryGetValue(k, out int value) ? value : 0,
                    (k, v) => store[k] = v))
                {
                    var canvas = root.transform.Find("MapExpeditionMilestonesHudPanel").GetComponent<Canvas>();
                    var scaler = canvas.GetComponent<CanvasScaler>();
                    var modal = canvas.transform.Find("MilestonesModalBox").GetComponent<RectTransform>();
                    var header = modal.Find("HeaderLabel").GetComponent<RectTransform>();
                    var summary = modal.Find("SummaryLabel").GetComponent<RectTransform>();
                    var status = modal.Find("StatusLabel").GetComponent<RectTransform>();
                    var rowsRect = modal.Find("MilestoneRows").GetComponent<RectTransform>();
                    var claimBtn = modal.Find("ClaimAllButton").GetComponent<Button>();
                    var filterBtn = modal.Find("ToggleUnclaimedFilterButton").GetComponent<Button>();
                    var claimRect = (RectTransform)claimBtn.transform;
                    var filterRect = (RectTransform)filterBtn.transform;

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

                            Assert.GreaterOrEqual(claimRect.rect.width * scale, 44f, $"Claim width < 44px ({ctx})");
                            Assert.GreaterOrEqual(claimRect.rect.height * scale, 44f, $"Claim height < 44px ({ctx})");
                            Assert.GreaterOrEqual(filterRect.rect.width * scale, 44f, $"Filter width < 44px ({ctx})");
                            Assert.GreaterOrEqual(filterRect.rect.height * scale, 44f, $"Filter height < 44px ({ctx})");
                            Assert.Greater(header.anchorMin.y, claimRect.anchorMax.y, $"Header overlaps buttons ({ctx})");
                            Assert.Greater(claimRect.anchorMin.y, summary.anchorMax.y, $"Buttons overlap summary ({ctx})");
                            Assert.Greater(summary.anchorMin.y, status.anchorMax.y, $"Summary overlaps status ({ctx})");
                            Assert.Greater(status.anchorMin.y, rowsRect.anchorMax.y, $"Status overlaps rows ({ctx})");
                            AssertCaptionFits(claimBtn, ctx);
                            AssertCaptionFits(filterBtn, ctx);

                            float rowsHeight = rowsRect.rect.height;
                            for (int i = 0; i < rowsRect.childCount; i++)
                            {
                                var rowRect = rowsRect.GetChild(i).GetComponent<RectTransform>();
                                Assert.LessOrEqual(-rowRect.anchoredPosition.y + rowRect.sizeDelta.y, rowsHeight + 1f,
                                    $"Row {i} overflows MilestoneRows ({ctx})");
                            }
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
