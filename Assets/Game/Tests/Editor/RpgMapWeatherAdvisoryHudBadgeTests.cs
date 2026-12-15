using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapWeatherAdvisoryHudBadgeTests
    {
        [Test]
        public void AllFourRegions_WeatherAdvisoryTextFitsAndDoesNotInterceptInput()
        {
            VerifyWeatherCardLayout(chinese: true);
            VerifyWeatherCardLayout(chinese: false);
        }

        private static void VerifyWeatherCardLayout(bool chinese)
        {
            var font = Resources.Load<Font>("Fonts/RpgCjk");
            Assert.IsNotNull(font);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var host = new GameObject("ReadableWeather_" + spec.MapId);
                var ctrl = host.AddComponent<RpgMapPlayModeController>();
                string previousLanguage = RpgUiLocalization.Language;
                try
                {
                    RpgUiLocalization.SetLanguage(chinese
                        ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                    ctrl.Initialize(overrideMap: spec.MapId,
                        saveStorage: new RpgMapInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });
                    var hud = host.transform.Find(
                        "MapPlayModeUiRoot/MapWeatherAdvisoryHudBadge");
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
                    foreach (var weather in new[] { RpgMapWeatherKind.Clear, RpgMapWeatherKind.GaleStorm })
                    {
                        atmosphere.SetWeather(spec.MapId, weather);
                        ctrl.ProcessInputFrame(new RpgMapInputFrame(), 0.25f);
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
                        RpgFrameCapture.CaptureStoryCanvas(canvas,
                            "map-weather-advisory-" + spec.MapId + "-" + weather + (chinese ? "-zh" : "-en"));
                    }
                }
                finally
                {
                    ctrl.Shutdown();
                    Object.DestroyImmediate(host);
                    RpgUiLocalization.SetLanguage(previousLanguage);
                }
            }
        }

        [Test]
        public void WeatherAdvisoryHudBadge_DeferredBulletinUsesLastRefreshAndCachesReads()
        {
            var root = new GameObject("DeferredWeatherBulletin");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.RedSaltHarbor,
                    overrideTileSlices: new Sprite[] { null }))
                using (var badge = new RpgMapWeatherAdvisoryHudBadge(root.transform, boot))
                {
                    var atmosphere = boot.Driver.Facade.Atmosphere;
                    atmosphere.SetWeather(RpgWorldMapId.EchoWell, RpgMapWeatherKind.GaleStorm);
                    atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.Clear);
                    var expected = RpgMapWeatherTravelAdvisoryService.BuildWorldWeatherDigest(atmosphere, 5.5f);
                    badge.Refresh(5.5f);

                    // Change two remote regions before the first read.
                    // A lazy read of the live service would incorrectly show the new state.
                    atmosphere.SetWeather(RpgWorldMapId.EchoWell, RpgMapWeatherKind.Clear);
                    atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.GaleStorm);
                    var actual = badge.LastWorldDigest;
                    Assert.AreEqual(expected.WorldBulletinZh, actual.WorldBulletinZh);
                    Assert.AreEqual(expected.HazardousRegionCount, actual.HazardousRegionCount);
                    Assert.AreEqual(expected.StealthWindowRegionCount, actual.StealthWindowRegionCount);
                    Assert.AreEqual(expected.SafestMapId, actual.SafestMapId);
                    Assert.AreEqual(expected.RegionReports.Count, actual.RegionReports.Count);
                    for (int i = 0; i < actual.RegionReports.Count; i++)
                    {
                        var expectedRegion = expected.RegionReports[i];
                        var region = actual.RegionReports[i];
                        Assert.AreEqual(expectedRegion.MapId, region.MapId);
                        Assert.AreEqual(expectedRegion.TacticalAdvisoryZh, region.TacticalAdvisoryZh);
                        CollectionAssert.AreEqual(expectedRegion.AmbientWindows, region.AmbientWindows);
                    }
                    Assert.AreSame(actual.RegionReports, badge.LastWorldDigest.RegionReports);

                    badge.Refresh(float.NaN);
                    Assert.AreEqual("异象预测暂不可用", badge.AmbientForecastText);
                    Assert.AreNotEqual(actual.WorldBulletinZh, badge.WorldBulletinText);
                    foreach (var region in badge.LastWorldDigest.RegionReports)
                        Assert.IsEmpty(region.AmbientWindows);
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }

        [Test]
        public void WeatherAdvisoryHudBadge_ReflectsWeatherRiskAmbientForecastAndDisposesWithZeroLeak()
        {
            var root = new GameObject("MapWeatherAdvisoryHudBadgeTestRoot");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupBadge = new RpgMapWeatherAdvisoryHudBadge(root.transform, warmupBoot))
                {
                    warmupBadge.Refresh(5f);
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.RedSaltHarbor,
                    overrideTileSlices: new Sprite[] { null }))
                using (var badge = new RpgMapWeatherAdvisoryHudBadge(root.transform, boot))
                {
                    boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.EchoWell, RpgMapWeatherKind.Clear);
                    boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.Clear);
                    boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.WhitewaterCrossing, RpgMapWeatherKind.Clear);
                    boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.Clear);
                    badge.Refresh(5f);
                    Assert.AreEqual(RpgMapTravelRiskLevel.Safe, badge.LastRiskLevel);
                    Assert.IsFalse(badge.LastRecommendCampfireRest);
                    Assert.AreEqual(0, badge.HazardousRegionCount);
                    Assert.AreEqual(4, badge.LastWorldDigest.RegionReports.Count);
                    StringAssert.Contains("【四境气象速报】", badge.WorldBulletinText);
                    Assert.IsTrue(badge.RiskLabelText.Contains("行路平稳"));
                    Assert.IsTrue(badge.AmbientForecastText.Contains("异象激活中"));

                    boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.GaleStorm);
                    badge.Refresh(25f);
                    Assert.AreEqual(RpgMapTravelRiskLevel.Hazardous, badge.LastRiskLevel);
                    Assert.IsTrue(badge.LastRecommendCampfireRest);
                    Assert.AreEqual(1, badge.HazardousRegionCount);
                    Assert.AreNotEqual(RpgWorldMapId.RedSaltHarbor, badge.SafestRegionMapId);
                    StringAssert.Contains("高危预警", badge.WorldBulletinText);
                    Assert.IsTrue(badge.RiskLabelText.Contains("高危预警"));
                    Assert.IsTrue(badge.AdvisoryText.Contains("营火休整"));
                    Assert.IsTrue(badge.AmbientForecastText.Contains("下次异象"));

                    // An existing live card re-renders the same forecast in English
                    // without a second refresh, advancing time, or changing the digest.
                    var digestBefore = badge.WorldBulletinText;
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.AreEqual("High risk", badge.RiskLabelText);
                    StringAssert.StartsWith("Gale: Rest at a campfire until next dawn.", badge.AdvisoryText);
                    StringAssert.IsMatch(@"Clock: (Dawn|Day|Dusk|Night) in \d+ min\.$",
                        badge.AdvisoryText);
                    StringAssert.StartsWith("In ", badge.AmbientForecastText);
                    Assert.AreEqual(digestBefore, badge.WorldBulletinText);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    StringAssert.Contains("高危预警", badge.RiskLabelText);
                    StringAssert.Contains("下次异象", badge.AmbientForecastText);

                    // Recovery is a new weather observation, not a countdown expiry.
                    // Both setting changes act on the same already-open card.
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    StringAssert.StartsWith("Gale: Rest at a campfire until next dawn.", badge.AdvisoryText);
                    boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.Clear);
                    StringAssert.StartsWith("Gale:", badge.AdvisoryText);
                    badge.Refresh(25f);
                    Assert.IsFalse(badge.LastRecommendCampfireRest);
                    StringAssert.StartsWith("Clear: Good conditions for travel.", badge.AdvisoryText);
                    StringAssert.DoesNotContain("campfire", badge.AdvisoryText);
                    StringAssert.DoesNotContain("Clock:", badge.AdvisoryText);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    StringAssert.Contains("行路平稳", badge.RiskLabelText);
                    Assert.AreEqual(0, badge.HazardousRegionCount);
                }

                Assert.AreEqual(0, root.transform.childCount);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Texture2D>().Length, texBefore);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}