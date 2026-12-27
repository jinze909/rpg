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
                    string liveEnvText = envLabel.text;
                    string liveWpText = wpLabel.text;
                    Assert.That(liveEnvText, Is.Not.Empty);
                    Assert.That(liveWpText, Is.Not.Empty);

                    foreach (float aspect in new[] { 16f / 9f, 320f / 568f })
                    {
                        hud.LayoutForViewportAspect(aspect);
                        int expectedBase = aspect <= 0.60f ? 44 : 18;
                        int expectedMin = aspect <= 0.60f ? 36 : 12;
                        int expectedLarge = RpgTextSize.Scale(expectedBase);

                        envLabel.text = liveEnvText;
                        wpLabel.text = liveWpText;

                        RpgTextSize.SetLarge(false);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(envLabel.DrawnFontSize, Is.InRange(expectedMin, expectedBase),
                            $"EnvironmentLabel standard size ({lang}, aspect={aspect:F2}).");
                        Assert.That(wpLabel.DrawnFontSize, Is.InRange(expectedMin, expectedBase),
                            $"WaypointEconomyLabel standard size ({lang}, aspect={aspect:F2}).");

                        RpgTextSize.SetLarge(true);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(envLabel.DrawnFontSize, Is.InRange(expectedMin, expectedLarge),
                            $"EnvironmentLabel large size ({lang}, aspect={aspect:F2}).");
                        Assert.That(wpLabel.DrawnFontSize, Is.InRange(expectedMin, expectedLarge),
                            $"WaypointEconomyLabel large size ({lang}, aspect={aspect:F2}).");
                        Assert.That(RpgCjkText.DrawnTextOf(envLabel), Is.Not.Empty);
                        Assert.That(RpgCjkText.DrawnTextOf(wpLabel), Is.Not.Empty);

                        // Concise readout without kinsoku punctuation must reach full scaled max size.
                        envLabel.text = lang == RpgUiLocalization.Chinese ? "回音井" : "Echo Well";
                        Canvas.ForceUpdateCanvases();
                        Assert.That(envLabel.DrawnFontSize, Is.EqualTo(expectedLarge),
                            $"Concise EnvironmentLabel must scale to full large max size ({lang}, aspect={aspect:F2}).");
                        Assert.That(RpgCjkText.DrawnTextOf(envLabel), Is.Not.Empty);

                        RpgTextSize.SetLarge(false);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(envLabel.DrawnFontSize, Is.EqualTo(expectedBase),
                            $"Concise EnvironmentLabel must restore standard size ({lang}, aspect={aspect:F2}).");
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
    }
}
