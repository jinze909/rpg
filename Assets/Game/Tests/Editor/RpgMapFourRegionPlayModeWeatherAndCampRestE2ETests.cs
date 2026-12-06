using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionPlayModeWeatherAndCampRestE2ETests
    {
        [Test]
        public void CoastalDrizzleUsesLiveMapWeatherAndDoesNotLeaveSplashOrRainOnDryMaps()
        {
            var host = new GameObject("live coastal weather");
            var cameraHost = new GameObject("map camera");
            var fxHost = new GameObject("rain effect");
            var ctrl = host.AddComponent<RpgMapPlayModeController>();
            var camera = cameraHost.AddComponent<Camera>();
            camera.orthographic = true;
            var fx = fxHost.AddComponent<RpgLiveCoastalRainAndPuddleSplashOverhaul>();
            var sync = typeof(RpgMapPlayModeController).GetMethod("SyncCoastalDrizzle",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.That(sync, Is.Not.Null);
            try
            {
                const RpgWorldMapId coast = RpgWorldMapId.RedSaltHarbor;
                ctrl.Initialize(overrideMap: coast, followCamera: camera,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                var driver = ctrl.Bootstrapper.Driver;
                var weather = driver.Facade.Atmosphere;
                weather.SetWeather(coast, RpgMapWeatherKind.RainDrizzle);
                sync.Invoke(ctrl, new object[] { fx });
                Assert.That(fx.RainIntensity, Is.GreaterThan(0f));
                fx.AdvanceRain(0.1f, camera.transform.position, 8f, 5f);
                bool sawStreak = false;
                foreach (var renderer in fxHost.GetComponentsInChildren<SpriteRenderer>())
                {
                    if (renderer.name.Contains("Streak") && renderer.enabled)
                        sawStreak = true;
                    if (renderer.name.Contains("Splash"))
                        Assert.That(renderer.enabled, Is.False);
                }
                Assert.That(sawStreak, Is.True);

                weather.SetWeather(coast, RpgMapWeatherKind.Clear);
                sync.Invoke(ctrl, new object[] { fx });
                Assert.That(fx.RainIntensity, Is.Zero);
                foreach (var renderer in fxHost.GetComponentsInChildren<SpriteRenderer>())
                    Assert.That(renderer.enabled, Is.False);

                weather.SetWeather(coast, RpgMapWeatherKind.RainDrizzle);
                sync.Invoke(ctrl, new object[] { fx });
                Assert.That(fx.RainIntensity, Is.GreaterThan(0f));
                Assert.That(driver.SwitchMap(RpgWorldMapId.MineCamp), Is.True);
                weather.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.GaleStorm);
                sync.Invoke(ctrl, new object[] { fx });
                Assert.That(fx.RainIntensity, Is.Zero, "A mine gale is not coastal drizzle.");
            }
            finally
            {
                ctrl.Shutdown();
                Object.DestroyImmediate(fxHost);
                Object.DestroyImmediate(cameraHost);
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void AllFourRegions_AmbientForecastRejectsInvalidClockAndRecoversInHud()
        {
            VerifyInvalidClockRecovery(chinese: true);
            VerifyInvalidClockRecovery(chinese: false);
        }

        private static void VerifyInvalidClockRecovery(bool chinese)
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var host = new GameObject("AmbientClock_" + spec.MapId);
                var ctrl = host.AddComponent<RpgMapPlayModeController>();
                string previousLanguage = SoundwellUiLocalization.Language;
                try
                {
                    SoundwellUiLocalization.SetLanguage(chinese
                        ? SoundwellUiLocalization.Chinese : SoundwellUiLocalization.English);
                    ctrl.Initialize(overrideMap: spec.MapId,
                        saveStorage: new RpgMapInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });
                    var facade = ctrl.Bootstrapper.Driver.Facade;
                    var hud = ctrl.WeatherAdvisoryHud;
                    hud.Refresh(0f);
                    var initial = RpgMapWeatherTravelAdvisoryService.ForecastAmbientWindows(spec.MapId, 0f);
                    Assert.IsNotEmpty(initial);
                    Assert.IsTrue(initial[0].IsCurrentlyActive);
                    StringAssert.Contains(chinese ? "异象激活中" : "Active (", hud.AmbientForecastText);
                    string validText = hud.AmbientForecastText;
                    string validRisk = hud.RiskLabelText;

                    foreach (float invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1f })
                    {
                        Assert.IsEmpty(RpgMapWeatherTravelAdvisoryService.ForecastAmbientWindows(spec.MapId, invalid));
                        var report = RpgMapWeatherTravelAdvisoryService.BuildAdvisory(
                            facade.Atmosphere.GetSnapshot(spec.MapId), invalid);
                        Assert.IsEmpty(report.AmbientWindows);
                        hud.Refresh(invalid);
                        Assert.AreEqual(chinese ? "异象预测暂不可用" : "Event forecast unavailable", hud.AmbientForecastText);
                        Assert.AreEqual(validRisk, hud.RiskLabelText);
                        Assert.AreEqual(4, hud.LastWorldDigest.RegionReports.Count);
                        foreach (var region in hud.LastWorldDigest.RegionReports)
                            Assert.IsEmpty(region.AmbientWindows);
                    }

                    hud.Refresh(0f);
                    Assert.AreEqual(validText, hud.AmbientForecastText);
                    Assert.AreEqual(validRisk, hud.RiskLabelText);
                }
                finally
                {
                    ctrl.Shutdown();
                    Object.DestroyImmediate(host);
                    SoundwellUiLocalization.SetLanguage(previousLanguage);
                }
            }
        }

        [Test]
        public void AllFourRegions_PlayModeControllerWeatherOverrideAndCampRestAutosavePersist()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var host = new GameObject("FourRegionWeatherCampRest_" + spec.MapId);
                var ctrl = host.AddComponent<RpgMapPlayModeController>();
                try
                {
                    ctrl.Initialize(
                        overrideMap: spec.MapId,
                        saveStorage: new RpgMapInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });

                    var facade = ctrl.Bootstrapper.Driver.Facade;
                    Assert.IsFalse(
                        ctrl.SaveSlotManager.InspectSlot(RpgMapSaveSlotId.AutoSave).IsOccupied,
                        spec.MapId.ToString());

                    // 1. Set GaleStorm on active map and tick controller to synchronize weather HUD.
                    facade.Atmosphere.SetWeather(spec.MapId, RpgMapWeatherKind.GaleStorm);
                    ctrl.ProcessInputFrame(new RpgMapInputFrame(), 0.1f);
                    Assert.IsNotNull(ctrl.WeatherAdvisoryHud, spec.MapId.ToString());

                    // 2. Open WorldAtlas modal and invoke CampRestButton to rest and trigger AutoSave.
                    Assert.IsTrue(ctrl.MenuRouter.OpenModal(RpgMapModalKind.WorldAtlas), spec.MapId.ToString());
                    var restBtn = host.transform
                        .Find("MapPlayModeUiRoot/MapAtlasHudPanel/AtlasModalBox/CampRestButton")
                        .GetComponent<Button>();
                    Assert.IsNotNull(restBtn, spec.MapId.ToString());
                    Assert.IsTrue(restBtn.IsInteractable(), spec.MapId.ToString());

                    int dayBefore = facade.Atmosphere.DayCount;
                    float minutesBefore = facade.Atmosphere.TimeOfDayMinutes;
                    restBtn.onClick.Invoke();

                    Assert.IsTrue(
                        ctrl.SaveSlotManager.InspectSlot(RpgMapSaveSlotId.AutoSave).IsOccupied,
                        spec.MapId.ToString());
                    bool clockAdvanced = facade.Atmosphere.DayCount > dayBefore ||
                        !Mathf.Approximately(facade.Atmosphere.TimeOfDayMinutes, minutesBefore);
                    Assert.IsTrue(clockAdvanced, spec.MapId.ToString());

                    // 3. Verify AutoSave snapshot loads cleanly back into the same region.
                    Assert.IsTrue(
                        ctrl.SaveSlotManager.TryLoadSlot(
                            ctrl.Bootstrapper,
                            RpgMapSaveSlotId.AutoSave,
                            out _,
                            out string loadErr),
                        loadErr);
                    Assert.AreEqual(spec.MapId, facade.CurrentMapId, spec.MapId.ToString());

                    ctrl.Shutdown();
                    Assert.AreEqual(0, host.transform.childCount, spec.MapId.ToString());
                }
                finally
                {
                    ctrl.Shutdown();
                    Object.DestroyImmediate(host);
                }
            }
        }
    }
}
