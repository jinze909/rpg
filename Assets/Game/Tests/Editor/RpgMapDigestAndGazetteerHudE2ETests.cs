using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapDigestAndGazetteerHudE2ETests
    {
        [Test]
        public void ExpeditionDigestAndWorldGazetteerHudPanels_SyncAcrossWeatherChangesRouteToggleAndSearchWithZeroLeak()
        {
            var root = new GameObject("MapDigestGazetteerE2ERoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupDigest = new RpgMapExpeditionDigestHudPanel(root.transform, warmupBoot))
                using (var warmupGazetteer = new RpgMapWorldGazetteerHudPanel(root.transform, warmupBoot))
                {
                    warmupDigest.Show();
                    warmupDigest.Hide();
                    warmupGazetteer.Show();
                    warmupGazetteer.Hide();
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var digest = new RpgMapExpeditionDigestHudPanel(root.transform, boot))
                using (var gazetteer = new RpgMapWorldGazetteerHudPanel(root.transform, boot))
                {
                    var atmosphere = boot.Driver.Facade.Atmosphere;
                    atmosphere.SetWeather(RpgWorldMapId.EchoWell, RpgMapWeatherKind.Clear);
                    atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.Clear);
                    atmosphere.SetWeather(RpgWorldMapId.WhitewaterCrossing, RpgMapWeatherKind.Clear);
                    atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.Clear);

                    // Verify safe baseline on ExpeditionDigest.
                    Assert.IsTrue(digest.Show());
                    Assert.IsTrue(digest.IsVisible);
                    Assert.AreEqual(RpgMapTravelRiskLevel.Safe, digest.LastDigest.TravelRiskLevel);
                    Assert.AreEqual(0, digest.HazardousRegionCount);

                    // Escalate weather in two regions -> digest reflects Hazardous risk and hazard count.
                    atmosphere.SetWeather(RpgWorldMapId.EchoWell, RpgMapWeatherKind.GaleStorm);
                    atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.GaleStorm);
                    digest.Refresh();
                    Assert.AreEqual(RpgMapTravelRiskLevel.Hazardous, digest.LastDigest.TravelRiskLevel);
                    Assert.GreaterOrEqual(digest.HazardousRegionCount, 2);
                    Assert.IsTrue(digest.TryClickClose());
                    Assert.IsFalse(digest.IsVisible);

                    // Open WorldGazetteer on the same bootstrapper: verify 4 regions, safest-route toggle, and search.
                    Assert.IsTrue(gazetteer.Show());
                    Assert.IsTrue(gazetteer.IsVisible);
                    Assert.AreEqual(RpgMapGazetteerHudTab.RegionOverview, gazetteer.ActiveTab);
                    Assert.AreEqual(4, gazetteer.DisplayedRowCount);
                    Assert.AreEqual(4, gazetteer.LastCards.Count);
                    Assert.IsFalse(gazetteer.PreferSafestRoute);
                    StringAssert.Contains(
                        RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "路径：最短耗时" : "Route: fastest",
                        gazetteer.StatusText);
                    bool isZh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
                    StringAssert.Contains(isZh ? "补给箱 42" : "Caches 42", gazetteer.HeaderText);
                    StringAssert.Contains(isZh ? "捷径 16" : "Shortcuts 16", gazetteer.HeaderText);
                    StringAssert.Contains(isZh ? "悬赏 12" : "Bounties 12", gazetteer.HeaderText);

                    Assert.IsTrue(gazetteer.TryToggleSafestRoute());
                    Assert.IsTrue(gazetteer.PreferSafestRoute);
                    StringAssert.Contains(
                        RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "路径：避险优先" : "Route: safest first",
                        gazetteer.StatusText);

                    Assert.IsTrue(gazetteer.TrySearch("声井测绘初录"));
                    Assert.Greater(gazetteer.LastSearchHitCount, 0);
                    Assert.IsTrue(gazetteer.TryClickClearSearch());
                    Assert.AreEqual(0, gazetteer.LastSearchHitCount);
                    Assert.IsTrue(gazetteer.TryClickClose());
                    Assert.IsFalse(gazetteer.IsVisible);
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
