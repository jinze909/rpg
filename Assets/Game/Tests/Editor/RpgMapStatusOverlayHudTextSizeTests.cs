using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapStatusOverlayHudTextSizeTests
    {
        [Test]
        public void StatusOverlayLabels_FollowLargeTextSizeAndStayInsideBounds()
        {
            bool hadSizePref = PlayerPrefs.HasKey(RpgTextSize.PreferenceKey);
            bool previousLarge = RpgTextSize.Large;
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("StatusOverlayLargeTextSizeRoot");
            RpgMapRuntimeDriver driver = null;
            RpgMapStatusOverlayHud hud = null;
            try
            {
                var driverGo = new GameObject("StatusOverlayLargeTextDriver");
                driverGo.transform.SetParent(root.transform, false);
                driver = driverGo.AddComponent<RpgMapRuntimeDriver>();
                driver.AutomaticFrameUpdates = false;
                driver.Initialize(overrideMap: RpgWorldMapId.EchoWell, overrideTileSlices: new Sprite[] { null });
                driver.Facade.BountyAndSupply.AddSaltSilver(45);

                hud = new RpgMapStatusOverlayHud(root.transform);
                Assert.IsTrue(hud.SyncFromDriver(driver));

                // The real map driver also creates canvases under this test root;
                // scope assertions to MapStatusOverlayHud specifically.
                Transform statusRoot = root.transform.Find("MapStatusOverlayHud");
                Assert.IsNotNull(statusRoot, "MapStatusOverlayHud root must exist.");

                var allLabels = statusRoot.GetComponentsInChildren<RpgCjkText>(true);
                Assert.That(allLabels.Length, Is.EqualTo(3));
                foreach (var label in allLabels)
                    Assert.That(label.FollowsTextSize, Is.True, label.name + " must follow RpgTextSize.");

                var envLabel = statusRoot.Find("EnvironmentStatusPanel").GetComponentInChildren<RpgCjkText>();
                var wpLabel = statusRoot.Find("WaypointEconomyPanel").GetComponentInChildren<RpgCjkText>();
                Assert.IsNotNull(envLabel);
                Assert.IsNotNull(wpLabel);

                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    foreach (float aspect in new[] { 16f / 9f, 320f / 568f })
                    {
                        hud.LayoutForViewportAspect(aspect);
                        int expectedBase = aspect <= 0.60f ? 44 : 18;
                        int expectedLarge = RpgTextSize.Scale(expectedBase);

                        RpgTextSize.SetLarge(false);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(envLabel.DrawnFontSize, Is.EqualTo(expectedBase),
                            $"EnvironmentLabel standard size ({lang}, aspect={aspect:F2}).");
                        Assert.That(wpLabel.DrawnFontSize, Is.EqualTo(expectedBase),
                            $"WaypointEconomyLabel standard size ({lang}, aspect={aspect:F2}).");

                        RpgTextSize.SetLarge(true);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(envLabel.DrawnFontSize, Is.EqualTo(expectedLarge),
                            $"EnvironmentLabel large size ({lang}, aspect={aspect:F2}).");
                        Assert.That(wpLabel.DrawnFontSize, Is.EqualTo(expectedLarge),
                            $"WaypointEconomyLabel large size ({lang}, aspect={aspect:F2}).");

                        foreach (var label in new[] { envLabel, wpLabel })
                        {
                            var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
                            settings.resizeTextMaxSize = label.DrawnFontSize;
                            string drawn = RpgCjkText.DrawnTextOf(label);
                            Assert.That(label.cachedTextGenerator.Populate(drawn, settings), Is.True,
                                $"{label.name} must populate in large text ({lang}, aspect={aspect:F2}).");
                            RequireFullVisibleText(label);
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
                hud?.Dispose();
                if (driver != null)
                    driver.Shutdown();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void RequireFullVisibleText(Text label)
        {
            var actual = label.cachedTextGenerator;
            var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
            float scale = settings.scaleFactor > 0f ? settings.scaleFactor : 1f;
            settings.resizeTextForBestFit = false;
            settings.fontSize = actual.fontSizeUsedForBestFit > 0
                ? Mathf.Max(1, Mathf.RoundToInt(actual.fontSizeUsedForBestFit / scale))
                : label.fontSize;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            using (var full = new TextGenerator())
            {
                Assert.That(full.Populate(RpgCjkText.DrawnTextOf(label), settings), Is.True);
                Assert.That(actual.characterCountVisible, Is.EqualTo(full.characterCountVisible),
                    label.name + " must keep all text visible under large text size.");
            }
        }
    }
}
