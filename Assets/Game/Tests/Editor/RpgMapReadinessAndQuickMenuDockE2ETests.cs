using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapReadinessAndQuickMenuDockE2ETests
    {
        [Test]
        public void QuickMenuDockModalSwitchingAndReadinessSafestProvisioning_IntegrateEndToEndWithZeroLeak()
        {
            var root = new GameObject("MapReadinessQuickMenuE2ERoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.WhitewaterCrossing,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupRouter = new RpgMapMenuRouter(
                    root.transform, warmupBoot, new RpgMapCampHavenService()))
                using (var warmupDock = new RpgMapQuickMenuDockHud(root.transform, warmupRouter))
                using (var warmupReadiness = new RpgMapExpeditionReadinessHudPanel(root.transform, warmupBoot))
                {
                    warmupDock.TryClickModalButton(RpgMapModalKind.ExpeditionReadiness);
                    warmupDock.TryClickModalButton(RpgMapModalKind.ExpeditionReadiness);
                    warmupReadiness.Show(1f);
                    warmupReadiness.TryClickClose();
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.WhitewaterCrossing,
                    overrideTileSlices: new Sprite[] { null }))
                using (var router = new RpgMapMenuRouter(
                    root.transform, boot, new RpgMapCampHavenService()))
                using (var dock = new RpgMapQuickMenuDockHud(root.transform, router))
                using (var readiness = new RpgMapExpeditionReadinessHudPanel(root.transform, boot))
                {
                    // 1. QuickMenuDockHud exposes all 16 modals and keeps active highlight synced with MenuRouter.
                    Assert.AreEqual(16, dock.DisplayedButtonCount);
                    Assert.AreEqual(RpgMapModalKind.None, dock.ActiveHighlightedModal);

                    Assert.IsTrue(dock.TryClickModalButton(RpgMapModalKind.ExpeditionReadiness));
                    Assert.AreEqual(RpgMapModalKind.ExpeditionReadiness, router.ActiveModal);
                    Assert.AreEqual(RpgMapModalKind.ExpeditionReadiness, dock.ActiveHighlightedModal);

                    Assert.IsTrue(dock.TryClickModalButton(RpgMapModalKind.FastTravelBeacons));
                    Assert.AreEqual(RpgMapModalKind.FastTravelBeacons, router.ActiveModal);
                    Assert.AreEqual(RpgMapModalKind.FastTravelBeacons, dock.ActiveHighlightedModal);

                    Assert.IsTrue(dock.TryClickModalButton(RpgMapModalKind.FastTravelBeacons));
                    Assert.AreEqual(RpgMapModalKind.None, router.ActiveModal);
                    Assert.AreEqual(RpgMapModalKind.None, dock.ActiveHighlightedModal);

                    // 2. ExpeditionReadinessHudPanel evaluates safest-route provisioning and stocks required supplies.
                    RpgMapGrandRuntimeFacade facade = boot.Driver.Facade;
                    facade.Atmosphere.SetWeather(RpgWorldMapId.WhitewaterCrossing, RpgMapWeatherKind.Clear);
                    facade.Atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.Clear);
                    facade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.GaleStorm);
                    facade.BountyAndSupply.AddSaltSilver(300);

                    Assert.IsTrue(readiness.Show(5f));
                    string breakdownBefore = readiness.FormatProvisioningBreakdownForDestination(
                        RpgWorldMapId.MineCamp, preferSafestRoute: true);
                    StringAssert.Contains("合计", breakdownBefore);

                    Assert.IsTrue(readiness.TryAutoProvisionForDestination(
                        RpgWorldMapId.MineCamp, allowPartialIfUnderBudget: false, preferSafestRoute: true));
                    Assert.IsTrue(readiness.LastProvisioningReceipt.FullyProvisioned);
                    Assert.Greater(readiness.LastProvisioningReceipt.TotalSpentSaltSilver, 0);
                    Assert.AreEqual(
                        "当前路线无需补购，仍可选备辅助物资",
                        readiness.FormatProvisioningBreakdownForDestination(
                            RpgWorldMapId.MineCamp, preferSafestRoute: true));

                    Assert.IsTrue(readiness.TryClickClose());
                    Assert.IsFalse(readiness.IsVisible);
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
