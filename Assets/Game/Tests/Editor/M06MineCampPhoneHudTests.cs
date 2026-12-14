using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M06MineCampPhoneHudTests
    {
        [Test]
        public void ExplorationHudScalesForPhonePortraitWithoutOverlappingMinimap()
        {
            var root = new GameObject("M06 mine camp phone HUD test");
            var values = new Dictionary<string, int>();
            M06MineCampExplorationHost host = null;
            try
            {
                host = new M06MineCampExplorationHost(root.transform,
                    key => values.TryGetValue(key, out int value) ? value : 0,
                    (key, value) => values[key] = value);

                RectTransform badge = root.GetComponentsInChildren<RectTransform>(true)
                    .Single(rect => rect.gameObject.name == "M06 district badge");
                Text districtLabel = host.DistrictBanner;
                RectTransform prompt = root.GetComponentsInChildren<RectTransform>(true)
                    .Single(rect => rect.gameObject.name == "M06 interact prompt");
                Text promptLabel = host.PromptBanner;
                RectTransform minimap = root.GetComponentsInChildren<RectTransform>(true)
                    .Single(rect => rect.gameObject.name == "Minimap panel");

                foreach (float aspect in new[] { 320f / 800f, 9f / 16f })
                {
                    Assert.That(M06MineCampExplorationHost.IsNarrowPortrait(aspect), Is.True);
                    host.LayoutForViewportAspect(aspect);
                    Assert.That(districtLabel.fontSize,
                        Is.EqualTo(M06MineCampExplorationHost.NarrowPortraitHudTextSize));
                    Assert.That(promptLabel.fontSize,
                        Is.EqualTo(M06MineCampExplorationHost.NarrowPortraitPromptTextSize));
                    Assert.That(promptLabel.resizeTextMinSize, Is.GreaterThan(30),
                        "The action remains larger than the old phone maximum even on a long binding label.");
                    Assert.That(promptLabel.rectTransform.rect.height,
                        Is.GreaterThan(2 * promptLabel.fontSize),
                        "Leave room for the action to wrap without clipping.");

                    Vector2 canvasSize = RpgUiTheme.LogicalCanvasSize(aspect);
                    var screen = new Rect(Vector2.zero, canvasSize);
                    Rect badgeRect = CanvasRect(badge, canvasSize);
                    Rect promptRect = CanvasRect(prompt, canvasSize);
                    Rect minimapRect = CanvasRect(minimap, canvasSize);

                    Assert.That(ContainsRect(screen, badgeRect), Is.True,
                        "District badge must stay inside the portrait canvas at " + aspect);
                    Assert.That(promptRect.yMin, Is.EqualTo(32f).Within(0.01f),
                        "Extending the action plate cannot move its lower edge or overlap the frame.");
                    Assert.That(ContainsRect(screen, promptRect), Is.True,
                        "Interact prompt must stay inside the portrait canvas at " + aspect);
                    Assert.That(badgeRect.Overlaps(minimapRect), Is.False,
                        "District badge must stay clear of the minimap at " + aspect);
                    Assert.That(badgeRect.Overlaps(promptRect), Is.False,
                        "District badge must stay clear of the interact prompt at " + aspect);
                }

                foreach (float aspect in new[] { 16f / 9f, 21f / 9f, 4f / 3f })
                {
                    Assert.That(M06MineCampExplorationHost.IsNarrowPortrait(aspect), Is.False);
                    host.LayoutForViewportAspect(aspect);
                    Assert.That(districtLabel.fontSize,
                        Is.EqualTo(M06MineCampExplorationHost.LandscapeDistrictTextSize));
                    Assert.That(promptLabel.fontSize,
                        Is.EqualTo(M06MineCampExplorationHost.LandscapePromptTextSize));
                    Assert.That(badge.sizeDelta, Is.EqualTo(new Vector2(380f, 34f)));
                    Assert.That(prompt.sizeDelta, Is.EqualTo(new Vector2(440f, 32f)));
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
