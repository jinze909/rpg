using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionReadinessHudE2ETests
    {
        [Test]
        public void AllFourRegions_ReadinessRejectsInvalidPreviewWithoutChangingValidReport()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);
            var invalid = (RpgWorldMapId)255;
            for (int i = 0; i < specs.Count; i++)
            {
                var origin = specs[i].MapId;
                var remote = specs[(i + 1) % specs.Count].MapId;
                var root = new GameObject("ReadinessInvalidPreview_" + origin);
                try
                {
                    using (var boot = new RpgWorld500xSceneBootstrapper(
                        initialMapId: origin, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgWorld500xExpeditionReadinessHudPanel(root.transform, boot))
                    {
                        var facade = boot.Driver.Facade;
                        facade.Atmosphere.SetWeather(remote, RpgWorld500xWeatherKind.GaleStorm);
                        facade.BountyAndSupply.AddSaltSilver(300);
                        Assert.IsTrue(panel.Show(5f));
                        Assert.IsTrue(panel.TryPreviewTargetMap(remote));
                        Assert.AreEqual(RpgWorld500xTravelRiskLevel.Hazardous, panel.LastReport.TravelRiskLevel);
                        var report = panel.LastReport;
                        string header = panel.HeaderText;
                        string banner = panel.GradeBannerText;
                        string feedback = panel.FeedbackText;
                        int balance = facade.BountyAndSupply.SaltSilverBalance;
                        int rows = panel.DisplayedRowCount;
                        var store = new System.Collections.Generic.Dictionary<string, int>();
                        foreach (var entry in boot.Store)
                            store.Add(entry.Key, entry.Value);

                        var error = Assert.Throws<System.ArgumentOutOfRangeException>(() =>
                            RpgWorld500xExpeditionReadinessService.EvaluateReadinessForMap(boot, invalid));
                        Assert.AreEqual("targetMapId", error.ParamName);
                        Assert.IsFalse(panel.TryPreviewTargetMap(invalid));
                        Assert.AreEqual(report, panel.LastReport);
                        Assert.AreEqual(header, panel.HeaderText);
                        Assert.AreEqual(banner, panel.GradeBannerText);
                        Assert.AreEqual(feedback, panel.FeedbackText);
                        Assert.AreEqual(rows, panel.DisplayedRowCount);
                        Assert.AreEqual(remote, panel.EvaluatedMapId);
                        Assert.IsTrue(panel.IsPreviewingRemoteMap);
                        Assert.AreEqual(origin, facade.CurrentMapId);
                        Assert.AreEqual(balance, facade.BountyAndSupply.SaltSilverBalance);
                        Assert.AreEqual(store.Count, boot.Store.Count);
                        foreach (var entry in store)
                            Assert.AreEqual(entry.Value, boot.Store[entry.Key], entry.Key);

                        Assert.IsTrue(panel.TryClickRefresh(6f));
                        Assert.AreEqual(remote, panel.EvaluatedMapId);
                        Assert.IsTrue(panel.TryPreviewTargetMap(null));
                        Assert.AreEqual(origin, panel.EvaluatedMapId);
                        Assert.IsFalse(panel.IsPreviewingRemoteMap);
                    }
                    Assert.AreEqual(0, root.transform.childCount);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void ExpeditionReadinessHudPanel_AutoProvisionsSafestRouteAndRefreshesAcrossAllFourRegionsWithZeroLeak()
        {
            var root = new GameObject("World500xFourRegionReadinessE2ERoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: RpgWorldMapId.WhitewaterCrossing,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupPanel = new RpgWorld500xExpeditionReadinessHudPanel(root.transform, warmupBoot))
                {
                    warmupPanel.Show(0f);
                    warmupPanel.Hide();
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                using (var boot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: RpgWorldMapId.WhitewaterCrossing,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgWorld500xExpeditionReadinessHudPanel(root.transform, boot))
                {
                    var facade = boot.Driver.Facade;
                    facade.Atmosphere.SetWeather(RpgWorldMapId.WhitewaterCrossing, RpgWorld500xWeatherKind.Clear);
                    facade.Atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgWorld500xWeatherKind.Clear);
                    facade.Atmosphere.SetWeather(RpgWorldMapId.Soundwell, RpgWorld500xWeatherKind.Clear);
                    facade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgWorld500xWeatherKind.GaleStorm);
                    facade.BountyAndSupply.AddSaltSilver(300);

                    // Safest-route auto-provisioning from WhitewaterCrossing -> MineCamp.
                    Assert.IsTrue(panel.Show(5f));
                    StringAssert.Contains(
                        "合计",
                        panel.FormatProvisioningBreakdownForDestination(RpgWorldMapId.MineCamp, preferSafestRoute: true));
                    Assert.IsTrue(panel.TryAutoProvisionForDestination(
                        RpgWorldMapId.MineCamp,
                        allowPartialIfUnderBudget: false,
                        preferSafestRoute: true));
                    Assert.IsTrue(panel.LastProvisioningReceipt.FullyProvisioned);
                    Assert.AreEqual(
                        "当前路线无需补购，仍可选备辅助物资",
                        panel.FormatProvisioningBreakdownForDestination(RpgWorldMapId.MineCamp, preferSafestRoute: true));

                    // Traverse remaining regions and confirm readiness breakdown stays responsive.
                    RpgWorldMapId[] nextStops =
                    {
                        RpgWorldMapId.MineCamp,
                        RpgWorldMapId.Soundwell,
                        RpgWorldMapId.RedSaltHarbor
                    };
                    for (int i = 0; i < nextStops.Length; i++)
                    {
                        Assert.IsTrue(boot.SwitchMap(nextStops[i]));
                        Assert.IsTrue(panel.Show(10f + i));
                        RpgWorldMapId target = nextStops[(i + 1) % nextStops.Length];
                        string breakdown = panel.FormatProvisioningBreakdownForDestination(target, preferSafestRoute: true);
                        Assert.IsFalse(string.IsNullOrWhiteSpace(breakdown));
                    }

                    Assert.IsTrue(panel.Hide());
                    Assert.IsFalse(panel.IsVisible);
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
