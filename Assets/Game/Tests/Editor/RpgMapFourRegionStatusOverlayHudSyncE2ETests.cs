using System;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    [TestFixture]
    public sealed class RpgMapFourRegionStatusOverlayHudSyncE2ETests
    {
        [Test]
        public void AllFourRegions_StatusOverlayReadsLiveAtmosphereWithoutAdvancingWorldFrames()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);
            using (var boot = new RpgMapSceneBootstrapper(
                initialMapId: specs[0].MapId, overrideTileSlices: new Sprite[] { null }))
            {
                var driver = boot.Driver;
                foreach (var spec in specs)
                {
                    // Populate the previous-frame cache before switching or changing weather.
                    driver.TickFrame(Vector2.zero, 0.1f);
                    Assert.IsTrue(boot.SwitchMap(spec.MapId));
                    var atmosphere = driver.Facade.Atmosphere;
                    atmosphere.SetWeather(spec.MapId, RpgMapWeatherKind.GaleStorm);
                    atmosphere.AdvanceRealSeconds(75f, spec.MapId);
                    AssertLiveCaption(boot);

                    string save = boot.ExportSaveJson();
                    atmosphere.RestAtCampfire(spec.MapId);
                    AssertLiveCaption(boot);

                    Assert.IsTrue(boot.TryImportSaveJson(save, out string error), error);
                    AssertLiveCaption(boot);
                }
            }
        }

        private static void AssertLiveCaption(RpgMapSceneBootstrapper boot)
        {
            var facade = boot.Driver.Facade;
            var before = facade.Atmosphere.GetSnapshot(facade.CurrentMapId);
            string expected = before.FormattedClock + " " + before.PhaseDisplayName + " · " + before.WeatherDisplayName;
            string locale = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.IsTrue(boot.StatusHud.SyncFromDriver(boot.Driver));
                StringAssert.Contains(expected, boot.StatusHud.EnvironmentReadout);
                string authoredEnvironment = AuthoredLines(boot.StatusHud.EnvironmentReadout, before.FormattedClock);
                string waypoint = boot.Driver.LastNearestWaypointReadoutZh;

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.IsTrue(boot.StatusHud.SyncFromDriver(boot.Driver));
                string environment = boot.StatusHud.EnvironmentReadout;
                StringAssert.Contains(before.FormattedClock + " ", environment);
                StringAssert.DoesNotContain(expected, environment);
                Assert.AreEqual(authoredEnvironment, AuthoredLines(environment, before.FormattedClock),
                    "Weather localization must leave authored district and ambient copy in place.");
                Assert.AreEqual(waypoint, boot.Driver.LastNearestWaypointReadoutZh);
            }
            finally { RpgUiLocalization.SetLanguage(locale); }
            Assert.IsTrue(boot.StatusHud.SyncFromDriver(boot.Driver));
            var after = facade.Atmosphere.GetSnapshot(facade.CurrentMapId);
            Assert.AreEqual(before.DayCount, after.DayCount);
            Assert.AreEqual(before.TimeOfDayMinutes, after.TimeOfDayMinutes);
            Assert.AreEqual(before.Phase, after.Phase);
            Assert.AreEqual(before.Weather, after.Weather);
            Assert.AreEqual(before.WeatherDisplayName, after.WeatherDisplayName);
            Assert.AreEqual(before.AmbientTint, after.AmbientTint);
            Assert.AreEqual(before.EncounterTensionMultiplier, after.EncounterTensionMultiplier);
        }

        private static string AuthoredLines(string caption, string clock) => string.Join("\n",
            caption.Split(new[] { '\n', '｜' }).Where(line => !line.StartsWith(clock + " ", StringComparison.Ordinal)));

        [Test]
        public void AllFourRegions_StatusOverlayHud_SyncsDistrictEconomyAndMapSwitchesWithZeroLeak()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count, "Expected exactly 4 regions at world-map scale.");

            var root = new GameObject("FourRegionStatusOverlayHudSyncRoot");
            RpgMapRuntimeDriver driver = null;
            RpgMapStatusOverlayHud hud = null;
            try
            {
                driver = root.AddComponent<RpgMapRuntimeDriver>();
                hud = new RpgMapStatusOverlayHud(root.transform);

                Assert.IsFalse(hud.SyncFromDriver(null), "SyncFromDriver(null) must return false.");
                Assert.IsFalse(hud.SyncFromDriver(driver), "SyncFromDriver on uninitialized driver must return false.");

                driver.Initialize(overrideMap: specs[0].MapId, overrideTileSlices: new Sprite[] { null });

                int expectedSilver = 0;
                foreach (RpgExpandedMapSpec spec in specs)
                {
                    if (driver.Facade.CurrentMapId != spec.MapId)
                    {
                        Assert.IsTrue(driver.SwitchMap(spec.MapId), $"SwitchMap to {spec.MapId} should succeed.");
                    }

                    driver.TickFrame(Vector2.zero, 0.1f);
                    driver.Facade.BountyAndSupply.AddSaltSilver(25);
                    expectedSilver += 25;

                    Assert.IsTrue(hud.SyncFromDriver(driver), $"SyncFromDriver should succeed in {spec.MapId}.");
                    Assert.IsFalse(string.IsNullOrEmpty(hud.EnvironmentReadout), $"EnvironmentReadout should be populated in {spec.MapId}.");
                    StringAssert.Contains(StatusHudExpectedCopy.SaltSilver + " " + expectedSilver, hud.WaypointAndEconomyReadout);
                    StringAssert.Contains(StatusHudExpectedCopy.Explored, hud.WaypointAndEconomyReadout);
                }

                hud.Dispose();
                hud.Dispose();
                Assert.IsTrue(hud.IsDisposed);
                Assert.IsFalse(hud.SyncFromDriver(driver), "Disposed HUD must reject SyncFromDriver.");
                hud = null;

                driver.Shutdown();
                Assert.AreEqual(0, root.transform.childCount, "Shutting down driver and HUD must leave zero children.");
            }
            finally
            {
                hud?.Dispose();
                if (driver != null)
                {
                    driver.Shutdown();
                }

                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
