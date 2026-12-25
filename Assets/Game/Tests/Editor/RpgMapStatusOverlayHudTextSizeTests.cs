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
                    Assert.IsTrue(hud.SyncFromDriver(driver));
                    foreach (float aspect in new[] { 16f / 9f, 320f / 568f })
                    {
                        hud.LayoutForViewportAspect(aspect);
                        int expectedBase = aspect <= 0.60f ? 44 : 18;
                        int expectedMin = aspect <= 0.60f ? 36 : 12;
                        int expectedLarge = RpgTextSize.Scale(expectedBase);

                        RpgTextSize.SetLarge(false);
                        Canvas.ForceUpdateCanvases();
                        int envStandard = envLabel.DrawnFontSize;
                        int wpStandard = wpLabel.DrawnFontSize;
                        if (lang == RpgUiLocalization.English)
                        {
                            Assert.That(envStandard, Is.EqualTo(expectedBase),
                                $"EnvironmentLabel standard size ({lang}, aspect={aspect:F2}).");
                            Assert.That(wpStandard, Is.EqualTo(expectedBase),
                                $"WaypointEconomyLabel standard size ({lang}, aspect={aspect:F2}).");
                        }
                        else
                        {
                            // CJK punctuation hanging may lock a best-fit label to its fitted size within [min, max].
                            Assert.That(envStandard, Is.InRange(expectedMin, expectedBase),
                                $"EnvironmentLabel standard size ({lang}, aspect={aspect:F2}).");
                            Assert.That(wpStandard, Is.InRange(expectedMin, expectedBase),
                                $"WaypointEconomyLabel standard size ({lang}, aspect={aspect:F2}).");
                        }

                        RpgTextSize.SetLarge(true);
                        Canvas.ForceUpdateCanvases();
                        int envLarge = envLabel.DrawnFontSize;
                        int wpLarge = wpLabel.DrawnFontSize;
                        if (lang == RpgUiLocalization.English)
                        {
                            Assert.That(envLarge, Is.EqualTo(expectedLarge),
                                $"EnvironmentLabel large size ({lang}, aspect={aspect:F2}).");
                            Assert.That(wpLarge, Is.EqualTo(expectedLarge),
                                $"WaypointEconomyLabel large size ({lang}, aspect={aspect:F2}).");
                        }
                        else
                        {
                            Assert.That(envLarge, Is.InRange(envStandard, expectedLarge),
                                $"EnvironmentLabel large size ({lang}, aspect={aspect:F2}).");
                            Assert.That(wpLarge, Is.InRange(wpStandard, expectedLarge),
                                $"WaypointEconomyLabel large size ({lang}, aspect={aspect:F2}).");
                        }

                        foreach (var label in new[] { envLabel, wpLabel })
                        {
                            RequireFullVisibleText(label, lang, aspect);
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

        private static void RequireFullVisibleText(RpgCjkText label, string lang, float aspect)
        {
            var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
            if (settings.resizeTextForBestFit)
                settings.resizeTextMaxSize = RpgTextSize.Scale(label.resizeTextMaxSize);
            else
                settings.fontSize = label.DrawnFontSize;

            TextGenerator probe = null;
            string drawn = RpgCjkText.ResolveDrawnText(label.text, settings, ref probe, out TextGenerationSettings drawnSettings);
            Assert.That(label.cachedTextGenerator.Populate(drawn, drawnSettings), Is.True,
                $"{label.name} must populate in large text ({lang}, aspect={aspect:F2}).");

            var actual = label.cachedTextGenerator;
            var fullSettings = drawnSettings;
            float scale = fullSettings.scaleFactor > 0f ? fullSettings.scaleFactor : 1f;
            fullSettings.resizeTextForBestFit = false;
            fullSettings.fontSize = actual.fontSizeUsedForBestFit > 0
                ? Mathf.Max(1, Mathf.RoundToInt(actual.fontSizeUsedForBestFit / scale))
                : drawnSettings.fontSize;
            fullSettings.verticalOverflow = VerticalWrapMode.Overflow;
            using (var full = new TextGenerator())
            {
                Assert.That(full.Populate(drawn, fullSettings), Is.True);
                Assert.That(actual.characterCountVisible, Is.EqualTo(full.characterCountVisible),
                    $"{label.name} must keep all text visible under large text size ({lang}, aspect={aspect:F2}).");
            }
        }
    }
}
