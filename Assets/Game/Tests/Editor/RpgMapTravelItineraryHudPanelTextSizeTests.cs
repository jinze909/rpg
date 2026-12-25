using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapTravelItineraryHudPanelTextSizeTests
    {
        [Test]
        public void TravelItineraryLabels_FollowLargeTextSizeAndStayInsideBounds()
        {
            bool hadSizePref = PlayerPrefs.HasKey(RpgTextSize.PreferenceKey);
            bool previousLarge = RpgTextSize.Large;
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("TravelItineraryTextSizeRoot");
            try
            {
                using var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null });
                using var panel = new RpgMapTravelItineraryHudPanel(root.transform, boot);
                Assert.IsTrue(panel.Show(RpgWorldMapId.RedSaltHarbor));

                Transform panelRoot = root.transform.Find("MapTravelItineraryHudPanel");
                Assert.IsNotNull(panelRoot, "MapTravelItineraryHudPanel root must exist.");

                var allTexts = panelRoot.GetComponentsInChildren<Text>(true);
                Assert.That(allTexts.Length, Is.GreaterThanOrEqualTo(10));
                foreach (Text label in allTexts)
                {
                    var cjk = label as RpgCjkText;
                    Assert.IsNotNull(cjk, label.name + " must use RpgCjkText.");
                    Assert.That(cjk.FollowsTextSize, Is.True, label.name + " must follow RpgTextSize.");
                }

                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    foreach (float aspect in new[] { 16f / 9f, 320f / 568f })
                    {
                        panel.ApplyLayoutForViewportAspect(aspect);
                        var labels = panelRoot.GetComponentsInChildren<RpgCjkText>(true);
                        var baseSizes = new int[labels.Length];

                        RpgTextSize.SetLarge(false);
                        Canvas.ForceUpdateCanvases();
                        for (int i = 0; i < labels.Length; i++)
                        {
                            baseSizes[i] = labels[i].DrawnFontSize;
                            Assert.That(baseSizes[i], Is.EqualTo(labels[i].fontSize),
                                $"{labels[i].name} standard size ({lang}, aspect={aspect:F2}).");
                        }

                        RpgTextSize.SetLarge(true);
                        Canvas.ForceUpdateCanvases();
                        bool anyGrew = false;
                        for (int i = 0; i < labels.Length; i++)
                        {
                            RpgCjkText label = labels[i];
                            if (!label.gameObject.activeInHierarchy || string.IsNullOrEmpty(label.text))
                                continue;

                            int expectedLarge = RpgTextSize.Scale(baseSizes[i]);
                            int drawnSize = label.DrawnFontSize;
                            Assert.That(drawnSize, Is.InRange(baseSizes[i], expectedLarge),
                                $"{label.name} large size ({lang}, aspect={aspect:F2}).");
                            Assert.That(RpgCjkText.DrawnTextOf(label), Is.Not.Empty,
                                $"{label.name} drawn text must stay non-empty ({lang}, aspect={aspect:F2}).");

                            if (drawnSize > baseSizes[i])
                            {
                                anyGrew = true;
                                Assert.That(label.preferredHeight,
                                    Is.LessThanOrEqualTo(label.rectTransform.rect.height + 1f),
                                    $"{label.name} must fit its box when enlarged ({lang}, aspect={aspect:F2}).");
                            }
                        }

                        Assert.That(anyGrew, Is.True,
                            $"At least one travel itinerary label must grow under large text ({lang}, aspect={aspect:F2}).");
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                RpgTextSize.SetLarge(previousLarge);
                if (!hadSizePref)
                    PlayerPrefs.DeleteKey(RpgTextSize.PreferenceKey);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
