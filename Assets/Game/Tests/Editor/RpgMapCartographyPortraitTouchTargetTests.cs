using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapCartographyPortraitTouchTargetTests
    {
        [Test]
        public void NarrowPortraitRegionTabsMeet44PxTouchTargetOnShortAndTallPhonesInBothLanguages()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("CartographyPortrait44PxRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapCartographyReputationHudPanel(root.transform, boot))
                {
                    Assert.IsTrue(panel.Show());
                    var canvas = root.transform.Find("MapCartographyReputationHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("CartographyReputationModalBox").GetComponent<RectTransform>();
                    var tabs = modal.Find("RegionTabs").GetComponent<RectTransform>();

                    foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                    {
                        RpgUiLocalization.SetLanguage(language);
                        foreach (float aspect in new[] { 320f / 568f, 320f / 800f })
                        {
                            panel.LayoutForViewportAspect(aspect);
                            Canvas.ForceUpdateCanvases();

                            const float scaleAt320 = 320f / 960f;
                            Assert.AreEqual(5, tabs.childCount);
                            foreach (Transform child in tabs)
                            {
                                var tabRect = child.GetComponent<RectTransform>();
                                Assert.GreaterOrEqual(tabRect.rect.height * scaleAt320, 44f,
                                    child.name + " must meet 44px touch target in " + language + " at aspect " + aspect);
                                var label = child.GetComponentInChildren<Text>(true);
                                Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f,
                                    child.name + " clips label in " + language + " at aspect " + aspect);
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
    }
}
