using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Four-region E2E regression tests for RpgMapCampMerchantHudPanel verifying
    /// that stale reputation-discount quotes and stale cross-region quotes reject charges
    /// and force quote refresh before allowing renewed purchase across EchoWell,
    /// RedSaltHarbor, WhitewaterCrossing, and MineCamp with clean UI disposal.
    /// </summary>
    public sealed class RpgMapFourRegionCampMerchantQuoteGuardE2ETests
    {
        private const string FlareButtonPath =
            "MapCampMerchantHudPanel/MerchantModalBox/MerchantRows/SupplyRow_flare/ActionButton";
        private const string FlareOwnedKey = "rpg.world.supply.item.flare";

        [Test]
        public void AllFourRegions_CampMerchantPanel_RejectsStaleReputationAndRegionQuotes()
        {
            var root = new GameObject("FourRegionCampMerchantQuoteRoot");
            try
            {
                IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
                Assert.AreEqual(4, specs.Count);

                for (int r = 0; r < specs.Count; r++)
                {
                    RpgExpandedMapSpec spec = specs[r];
                    RpgWorldMapId nextMap = specs[(r + 1) % specs.Count].MapId;
                    var regionRoot = new GameObject("RegionMerchant_" + spec.MapId);
                    regionRoot.transform.SetParent(root.transform, false);
                    var hostGo = new GameObject("RegionMerchantHost_" + spec.MapId);
                    var ctrl = hostGo.AddComponent<RpgMapPlayModeController>();

                    try
                    {
                        ctrl.Initialize(
                            overrideMap: spec.MapId,
                            saveStorage: new RpgMapInMemorySaveSlotStorage(),
                            overrideTileSlices: new Sprite[] { null });

                        RpgMapSceneBootstrapper boot = ctrl.Bootstrapper;
                        RpgMapCampHavenService haven = ctrl.CampHaven;
                        boot.Driver.Facade.BountyAndSupply.AddSaltSilver(100);

                        using (var panel = new RpgMapCampMerchantHudPanel(regionRoot.transform, boot, haven))
                        {
                            Assert.IsTrue(panel.Show(RpgCampMerchantTab.Supplies),
                                $"CampMerchantHudPanel failed to show on {spec.MapId}.");
                            int baseCost = haven.GetDiscountedUnitCost(spec.MapId, "flare");
                            Assert.Greater(baseCost, 0);

                            // 1. Reputation changes while modal is open -> stale quote must reject charge.
                            Button.ButtonClickedEvent staleRepClick =
                                regionRoot.transform.Find(FlareButtonPath).GetComponent<Button>().onClick;
                            haven.Reputation.AddPoints(spec.MapId, 800);
                            int discountedCost = haven.GetDiscountedUnitCost(spec.MapId, "flare");
                            Assert.Less(discountedCost, baseCost,
                                $"Expected reputation discount on {spec.MapId}.");

                            staleRepClick.Invoke();
                            Assert.AreEqual(100, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance,
                                $"Stale reputation quote charged silver on {spec.MapId}.");
                            Assert.IsFalse(boot.Store.ContainsKey(FlareOwnedKey));
                            Assert.AreEqual(RpgUiLocalization.Get("map.camp.merchant.feedback.quote_changed"), panel.FeedbackText);
                            StringAssert.Contains(RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "折扣 30%" : "30% discount", panel.HeaderText);

                            // Renewed purchase succeeds at discounted price.
                            Assert.IsTrue(panel.TryClickBuySupply("flare"),
                                $"Renewed discounted purchase failed on {spec.MapId}.");
                            int balanceAfterFirst = 100 - discountedCost;
                            Assert.AreEqual(balanceAfterFirst, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                            Assert.AreEqual(1, boot.Store[FlareOwnedKey]);

                            // 2. Region switches while modal is open -> stale regional quote must reject charge.
                            Button.ButtonClickedEvent staleRegionClick =
                                regionRoot.transform.Find(FlareButtonPath).GetComponent<Button>().onClick;
                            Assert.IsTrue(boot.SwitchMap(nextMap));
                            int nextRegionCost = haven.GetDiscountedUnitCost(nextMap, "flare");
                            Assert.AreEqual(baseCost, nextRegionCost);

                            staleRegionClick.Invoke();
                            Assert.AreEqual(balanceAfterFirst, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance,
                                $"Stale regional quote charged silver after {spec.MapId}->{nextMap}.");
                            Assert.AreEqual(1, boot.Store[FlareOwnedKey]);
                            Assert.AreEqual(RpgUiLocalization.Get("map.camp.merchant.feedback.quote_changed"), panel.FeedbackText);

                            // Renewed purchase on new region succeeds at full price.
                            Assert.IsTrue(panel.TryClickBuySupply("flare"),
                                $"Renewed purchase failed on {nextMap}.");
                            Assert.AreEqual(balanceAfterFirst - nextRegionCost,
                                boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                            Assert.AreEqual(2, boot.Store[FlareOwnedKey]);

                            Assert.IsTrue(panel.Hide());
                            Assert.IsFalse(panel.IsVisible);
                        }
                    }
                    finally
                    {
                        ctrl.Shutdown();
                        UnityEngine.Object.DestroyImmediate(hostGo);
                        UnityEngine.Object.DestroyImmediate(regionRoot);
                    }
                }

                Assert.AreEqual(0, root.transform.childCount);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private const string RoutedFlareButtonPath =
            "MapPlayModeUiRoot/MapCampMerchantHudPanel/MerchantModalBox/MerchantRows/SupplyRow_flare/ActionButton";

        [Test]
        public void AllFourRegions_CampMerchantPanel_RejectsStaleReputationAndRegionQuotesWithZeroLeak()
        {
            var root = new GameObject("FourRegionCampMerchantQuoteRoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                var warmupRoot = new GameObject("FourRegionCampMerchantWarmup");
                var warmupCtrl = warmupRoot.AddComponent<RpgMapPlayModeController>();
                try
                {
                    warmupCtrl.Initialize(
                        overrideMap: RpgWorldMapId.EchoWell,
                        saveStorage: new RpgMapInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });
                    Assert.IsTrue(warmupCtrl.MenuRouter.OpenModal(RpgMapModalKind.CampMerchant));
                    warmupCtrl.MenuRouter.CloseAll();
                }
                finally
                {
                    warmupCtrl.Shutdown();
                    UnityEngine.Object.DestroyImmediate(warmupRoot);
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
                Assert.AreEqual(4, specs.Count);

                for (int r = 0; r < specs.Count; r++)
                {
                    RpgExpandedMapSpec spec = specs[r];
                    RpgWorldMapId nextMap = specs[(r + 1) % specs.Count].MapId;
                    var regionRoot = new GameObject("RegionMerchant_" + spec.MapId);
                    regionRoot.transform.SetParent(root.transform, false);

                    var ctrl = regionRoot.AddComponent<RpgMapPlayModeController>();
                    try
                    {
                        ctrl.Initialize(
                            overrideMap: spec.MapId,
                            saveStorage: new RpgMapInMemorySaveSlotStorage(),
                            overrideTileSlices: new Sprite[] { null });
                        var boot = ctrl.Bootstrapper;
                        var haven = ctrl.CampHaven;
                        boot.Driver.Facade.BountyAndSupply.AddSaltSilver(100);
                        Assert.IsTrue(ctrl.MenuRouter.OpenModal(RpgMapModalKind.CampMerchant),
                            $"CampMerchantHudPanel failed to show on {spec.MapId}.");
                        var panel = ctrl.MenuRouter.MerchantPanel;
                        Assert.AreEqual(30, haven.GetDiscountedUnitCost(spec.MapId, "flare"));

                        // 1. Reputation changes while modal is open -> stale quote must reject charge.
                        Button.ButtonClickedEvent staleRepClick =
                            regionRoot.transform.Find(RoutedFlareButtonPath).GetComponent<Button>().onClick;
                        haven.Reputation.AddPoints(spec.MapId, 800);
                        staleRepClick.Invoke();

                        Assert.AreEqual(100, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance,
                            $"Stale reputation quote charged silver on {spec.MapId}.");
                        Assert.AreEqual(0, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"));
                        Assert.AreEqual(RpgUiLocalization.Get("map.camp.merchant.feedback.quote_changed"), panel.FeedbackText);
                        StringAssert.Contains(RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "折扣 30%" : "30% discount", panel.HeaderText);

                        // Renewed purchase succeeds at discounted price (21 silver).
                        Assert.IsTrue(panel.TryClickBuySupply("flare"),
                            $"Renewed discounted purchase failed on {spec.MapId}.");
                        Assert.AreEqual(79, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                        Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"));

                        // 2. Region switches while modal is open -> stale regional quote must reject charge.
                        Button.ButtonClickedEvent staleRegionClick =
                            regionRoot.transform.Find(RoutedFlareButtonPath).GetComponent<Button>().onClick;
                        Assert.IsTrue(boot.SwitchMap(nextMap));
                        Assert.AreEqual(30, haven.GetDiscountedUnitCost(nextMap, "flare"));
                        staleRegionClick.Invoke();

                        Assert.AreEqual(79, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance,
                            $"Stale regional quote charged silver after {spec.MapId}->{nextMap}.");
                        Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"));
                        Assert.AreEqual(RpgUiLocalization.Get("map.camp.merchant.feedback.quote_changed"), panel.FeedbackText);

                        // Renewed purchase on new region succeeds at full price (30 silver).
                        Assert.IsTrue(panel.TryClickBuySupply("flare"),
                            $"Renewed purchase failed on {nextMap}.");
                        Assert.AreEqual(49, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                        Assert.AreEqual(2, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"));

                        ctrl.MenuRouter.CloseAll();
                        Assert.IsFalse(panel.IsVisible);
                    }
                    finally
                    {
                        ctrl.Shutdown();
                        UnityEngine.Object.DestroyImmediate(regionRoot);
                    }
                }

                Assert.AreEqual(0, root.transform.childCount);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Texture2D>().Length, texBefore,
                    "Texture2D leak detected after four-region CampMerchantHudPanel sweep.");
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore,
                    "Sprite leak detected after four-region CampMerchantHudPanel sweep.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
