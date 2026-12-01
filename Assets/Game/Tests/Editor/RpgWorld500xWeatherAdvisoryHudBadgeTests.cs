using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xWeatherAdvisoryHudBadgeTests
    {
        [Test]
        public void AllFourRegions_WeatherAdvisoryTextFitsAndDoesNotInterceptInput()
        {
            var font = Resources.Load<Font>("Soundwell/Fonts/SoundwellChinese");
            Assert.IsNotNull(font);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var host = new GameObject("ReadableWeather_" + spec.MapId);
                var ctrl = host.AddComponent<RpgWorld500xPlayModeController>();
                try
                {
                    ctrl.Initialize(overrideMap: spec.MapId,
                        saveStorage: new RpgWorld500xInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });
                    var hud = host.transform.Find(
                        "World500xPlayModeUiRoot/World500xWeatherAdvisoryHudBadge");
                    Assert.IsNotNull(hud);
                    var canvas = hud.GetComponent<Canvas>();
                    Assert.IsNotNull(canvas.GetComponent<GraphicRaycaster>());
                    var card = hud.Find("WeatherAdvisoryCard");
                    Assert.IsNotNull(card);
                    var labels = card.GetComponentsInChildren<Text>();
                    Assert.AreEqual(3, labels.Length);
                    foreach (var graphic in card.GetComponentsInChildren<Graphic>())
                        Assert.IsFalse(graphic.raycastTarget, graphic.name);

                    var atmosphere = ctrl.Bootstrapper.Driver.Facade.Atmosphere;
                    foreach (var weather in new[] { RpgWorld500xWeatherKind.Clear, RpgWorld500xWeatherKind.GaleStorm })
                    {
                        atmosphere.SetWeather(spec.MapId, weather);
                        ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.25f);
                        Canvas.ForceUpdateCanvases();
                        foreach (var label in labels)
                        {
                            Assert.AreSame(font, label.font, label.name);
                            Assert.AreEqual(14, label.fontSize, label.name);
                            Assert.IsNotEmpty(label.text, label.name);
                            Assert.Greater(label.rectTransform.rect.width, 0f, label.name);
                            Assert.GreaterOrEqual(label.rectTransform.rect.height + 1f,
                                label.preferredHeight, spec.MapId + ":" + weather + ":" + label.name + ":" + label.text);
                        }
                        SoundwellSmokeHost.CaptureStoryCanvas(canvas,
                            "world500x-weather-advisory-" + spec.MapId + "-" + weather + "-zh");
                    }
                }
                finally
                {
                    ctrl.Shutdown();
                    Object.DestroyImmediate(host);
                }
            }
        }

        [Test]
        public void WeatherAdvisoryHudBadge_ReflectsWeatherRiskAmbientForecastAndDisposesWithZeroLeak()
        {
            var root = new GameObject("World500xWeatherAdvisoryHudBadgeTestRoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: RpgWorldMapId.Soundwell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupBadge = new RpgWorld500xWeatherAdvisoryHudBadge(root.transform, warmupBoot))
                {
                    warmupBadge.Refresh(5f);
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                using (var boot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: RpgWorldMapId.RedSaltHarbor,
                    overrideTileSlices: new Sprite[] { null }))
                using (var badge = new RpgWorld500xWeatherAdvisoryHudBadge(root.transform, boot))
                {
                    boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.Soundwell, RpgWorld500xWeatherKind.Clear);
                    boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgWorld500xWeatherKind.Clear);
                    boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.WhitewaterCrossing, RpgWorld500xWeatherKind.Clear);
                    boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgWorld500xWeatherKind.Clear);
                    badge.Refresh(5f);
                    Assert.AreEqual(RpgWorld500xTravelRiskLevel.Safe, badge.LastRiskLevel);
                    Assert.IsFalse(badge.LastRecommendCampfireRest);
                    Assert.AreEqual(0, badge.HazardousRegionCount);
                    Assert.AreEqual(4, badge.LastWorldDigest.RegionReports.Count);
                    StringAssert.Contains("【四境气象速报】", badge.WorldBulletinText);
                    Assert.IsTrue(badge.RiskLabelText.Contains("行路平稳"));
                    Assert.IsTrue(badge.AmbientForecastText.Contains("异象激活中"));

                    boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgWorld500xWeatherKind.GaleStorm);
                    badge.Refresh(25f);
                    Assert.AreEqual(RpgWorld500xTravelRiskLevel.Hazardous, badge.LastRiskLevel);
                    Assert.IsTrue(badge.LastRecommendCampfireRest);
                    Assert.AreEqual(1, badge.HazardousRegionCount);
                    Assert.AreNotEqual(RpgWorldMapId.RedSaltHarbor, badge.SafestRegionMapId);
                    StringAssert.Contains("高危预警", badge.WorldBulletinText);
                    Assert.IsTrue(badge.RiskLabelText.Contains("高危预警"));
                    Assert.IsTrue(badge.AdvisoryText.Contains("营火休整"));
                    Assert.IsTrue(badge.AmbientForecastText.Contains("下次异象"));
                }

                Assert.AreEqual(0, root.transform.childCount);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Texture2D>().Length, texBefore);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}