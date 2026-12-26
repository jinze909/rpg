using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapQuickMenuDockHudTextSizeTests
    {
        [Test]
        public void QuickMenuDockLabels_FollowLargeTextSizeAndStayInsideBounds()
        {
            bool hadSizePref = PlayerPrefs.HasKey(RpgTextSize.PreferenceKey);
            bool previousLarge = RpgTextSize.Large;
            string previousLanguage = RpgUiLocalization.Language;
            var host = new GameObject("QuickMenuDockLargeTextSizeRoot");
            var ctrl = host.AddComponent<RpgMapPlayModeController>();
            try
            {
                ctrl.Initialize(overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });

                var dock = host.transform.Find("MapPlayModeUiRoot/MapQuickMenuDockHud/QuickMenuDockPanel");
                Assert.IsNotNull(dock);
                var labels = dock.GetComponentsInChildren<RpgCjkText>(true);
                Assert.That(labels.Length, Is.EqualTo(16));
                foreach (var label in labels)
                    Assert.That(label.FollowsTextSize, Is.True, label.transform.parent.name + " must follow RpgTextSize.");

                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    foreach (float aspect in new[] { 16f / 9f, 320f / 568f })
                    {
                        bool portrait = aspect <= 0.75f;
                        ctrl.QuickMenuDockHud.LayoutForViewportAspect(aspect);

                        RpgTextSize.SetLarge(false);
                        Canvas.ForceUpdateCanvases();
                        foreach (var label in labels)
                        {
                            int expectedBase = portrait ? RpgMapQuickMenuDockHud.PortraitLabelSize : 16;
                            Assert.That(label.DrawnFontSize, Is.EqualTo(expectedBase),
                                $"{label.transform.parent.name} standard size ({lang}, aspect={aspect:F2}).");
                        }

                        RpgTextSize.SetLarge(true);
                        Canvas.ForceUpdateCanvases();
                        foreach (var label in labels)
                        {
                            if (portrait)
                            {
                                Assert.That(label.DrawnFontSize,
                                    Is.EqualTo(RpgTextSize.Scale(RpgMapQuickMenuDockHud.PortraitLabelSize)),
                                    $"{label.transform.parent.name} portrait large size ({lang}).");
                            }
                            else
                            {
                                Assert.That(label.DrawnFontSize, Is.GreaterThanOrEqualTo(16),
                                    $"{label.transform.parent.name} landscape large size must not shrink ({lang}).");
                            }

                            var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
                            if (settings.resizeTextForBestFit)
                                settings.resizeTextMaxSize = label.DrawnFontSize;
                            else
                                settings.fontSize = label.DrawnFontSize;
                            string drawn = RpgCjkText.DrawnTextOf(label);
                            Assert.That(label.cachedTextGenerator.Populate(drawn, settings), Is.True,
                                $"{label.transform.parent.name} must populate in large text ({lang}, aspect={aspect:F2}).");

                            var fullSettings = label.GetGenerationSettings(label.rectTransform.rect.size);
                            fullSettings.resizeTextForBestFit = false;
                            fullSettings.fontSize = label.cachedTextGenerator.fontSizeUsedForBestFit > 0
                                ? label.cachedTextGenerator.fontSizeUsedForBestFit
                                : label.DrawnFontSize;
                            fullSettings.verticalOverflow = VerticalWrapMode.Overflow;
                            using (var full = new TextGenerator())
                            {
                                Assert.That(full.Populate(drawn, fullSettings), Is.True);
                                Assert.That(label.cachedTextGenerator.characterCountVisible,
                                    Is.EqualTo(full.characterCountVisible),
                                    $"{label.transform.parent.name} must keep all text visible ({lang}, aspect={aspect:F2}).");
                            }
                        }
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                RpgTextSize.SetLarge(previousLarge);
                if (!hadSizePref)
                    PlayerPrefs.DeleteKey(RpgTextSize.PreferenceKey);
                ctrl.Shutdown();
                Object.DestroyImmediate(host);
            }
        }
    }
}
