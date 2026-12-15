using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RedSaltHarborPhoneHudTests
    {
        [Test]
        public void ExplorationHudScalesForPhonePortraitWithoutOverlappingMinimap()
        {
            var root = new GameObject("Red Salt phone HUD test");
            var values = new Dictionary<string, int>();
            RedSaltHarborExplorationHost host = null;
            try
            {
                host = new RedSaltHarborExplorationHost(root.transform,
                    key => values.TryGetValue(key, out int value) ? value : 0,
                    (key, value) => values[key] = value,
                    observedLanding: null);

                RectTransform badge = root.GetComponentsInChildren<RectTransform>(true)
                    .Single(rect => rect.gameObject.name == "District badge");
                Text districtLabel = badge.GetComponentInChildren<Text>(true);
                RectTransform prompt = root.GetComponentsInChildren<RectTransform>(true)
                    .Single(rect => rect.gameObject.name == "Interact prompt");
                Text promptLabel = prompt.GetComponentInChildren<Text>(true);
                RectTransform minimap = root.GetComponentsInChildren<RectTransform>(true)
                    .Single(rect => rect.gameObject.name == "Minimap panel");

                foreach (float aspect in new[] { 320f / 800f, 9f / 16f })
                {
                    Assert.That(RedSaltHarborExplorationHost.IsNarrowPortrait(aspect), Is.True);
                    host.LayoutForViewportAspect(aspect);
                    Assert.That(districtLabel.fontSize,
                        Is.EqualTo(RedSaltHarborExplorationHost.NarrowPortraitHudTextSize));
                    Assert.That(promptLabel.fontSize,
                        Is.EqualTo(RedSaltHarborExplorationHost.NarrowPortraitPromptTextSize));
                    Assert.That(promptLabel.resizeTextMinSize, Is.EqualTo(32),
                        "The previously accepted interaction prompt is unchanged.");
                    Assert.That(districtLabel.resizeTextForBestFit, Is.False);
                    Assert.That(districtLabel.fontSize * 320f / 960f, Is.GreaterThanOrEqualTo(13f));
                    string actualDistrict = districtLabel.text;
                    try
                    {
                        foreach (var zone in host.Layout.Districts)
                        {
                            foreach (string name in new[] { zone.DisplayNameEn, zone.DisplayNameZh })
                            {
                                districtLabel.text = name;
                                Assert.That(districtLabel.preferredWidth,
                                    Is.LessThanOrEqualTo(districtLabel.rectTransform.rect.width), name);
                                Assert.That(districtLabel.preferredHeight,
                                    Is.LessThanOrEqualTo(districtLabel.rectTransform.rect.height), name);
                            }
                        }
                    }
                    finally { districtLabel.text = actualDistrict; }
                    Assert.That(promptLabel.rectTransform.rect.height, Is.GreaterThanOrEqualTo(128f),
                        "The binding line and localized action need usable space without shrinking to the badge size.");

                    Vector2 canvasSize = RpgUiTheme.LogicalCanvasSize(aspect);
                    var screen = new Rect(Vector2.zero, canvasSize);
                    Rect badgeRect = CanvasRect(badge, canvasSize);
                    Rect promptRect = CanvasRect(prompt, canvasSize);
                    Rect minimapRect = CanvasRect(minimap, canvasSize);

                    Assert.That(ContainsRect(screen, badgeRect), Is.True,
                        "District badge must stay inside the portrait canvas at " + aspect);
                    Assert.That(promptRect.yMin, Is.EqualTo(28f).Within(0.01f),
                        "Portrait prompt keeps the same bottom edge as the original.");
                    Assert.That(ContainsRect(screen, promptRect), Is.True,
                        "Interact prompt must stay inside the portrait canvas at " + aspect);
                    Assert.That(badgeRect.Overlaps(minimapRect), Is.False,
                        "District badge must stay clear of the minimap at " + aspect);
                    Assert.That(badgeRect.Overlaps(promptRect), Is.False,
                        "District badge must stay clear of the interact prompt at " + aspect);
                }

                foreach (float aspect in new[] { 16f / 9f, 21f / 9f, 4f / 3f })
                {
                    Assert.That(RedSaltHarborExplorationHost.IsNarrowPortrait(aspect), Is.False);
                    host.LayoutForViewportAspect(aspect);
                    Assert.That(districtLabel.fontSize,
                        Is.EqualTo(RedSaltHarborExplorationHost.LandscapeHudTextSize));
                    Assert.That(promptLabel.fontSize,
                        Is.EqualTo(RedSaltHarborExplorationHost.LandscapeHudTextSize));
                    Assert.That(badge.sizeDelta, Is.EqualTo(new Vector2(240f, 34f)));
                    Assert.That(prompt.sizeDelta, Is.EqualTo(new Vector2(400f, 44f)));
                    Assert.That(promptLabel.resizeTextMinSize, Is.EqualTo(12));
                }
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static Rect CanvasRect(RectTransform rect, Vector2 canvasSize)
        {
            Vector2 anchorPos = Vector2.Scale(rect.anchorMin, canvasSize) + rect.anchoredPosition;
            Vector2 min = anchorPos - Vector2.Scale(rect.pivot, rect.sizeDelta);
            return new Rect(min, rect.sizeDelta);
        }

        private static bool ContainsRect(Rect outer, Rect inner) =>
            inner.xMin >= outer.xMin - 0.01f && inner.xMax <= outer.xMax + 0.01f &&
            inner.yMin >= outer.yMin - 0.01f && inner.yMax <= outer.yMax + 0.01f;
    }
}
