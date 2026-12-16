using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionItineraryHudE2ETests
    {
        [Test]
        public void AllFourRegions_ItineraryProvisionButtonDistinguishesOptionalGearFromCompletePreparation()
        {
            Font chineseFont = Resources.Load<Font>("Fonts/RpgCjk");
            Assert.IsNotNull(chineseFont);
            var root = new GameObject("MapItineraryOptionalGearRoot");
            string originalLocale = RpgUiLocalization.Language;
            try
            {
                // This test pins exact Chinese receipts and captures Chinese evidence.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var specs = RpgExpandedWorldScale.AllSpecs;
                Assert.AreEqual(4, specs.Count);
                foreach (var origin in specs)
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: origin.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapTravelItineraryHudPanel(root.transform, boot))
                    {
                        var facade = boot.Driver.Facade;
                        foreach (var spec in specs)
                            facade.Atmosphere.SetWeather(spec.MapId, RpgMapWeatherKind.Clear);
                        var shop = facade.BountyAndSupply;
                        shop.AddSaltSilver(400);
                        var button = root.transform.Find(
                            "MapTravelItineraryHudPanel/ItineraryModalBox/AutoProvisionItineraryButton")
                            .GetComponent<UnityEngine.UI.Button>();
                        var label = button.GetComponentInChildren<UnityEngine.UI.Text>(true);

                        // Capture an actual cross-region route rather than the empty same-region itinerary.
                        var visualDestination = origin.MapId == RpgWorldMapId.MineCamp
                            ? RpgWorldMapId.EchoWell : RpgWorldMapId.MineCamp;
                        Assert.IsTrue(panel.Show(visualDestination));
                        AssertCrossRegionRows(panel, origin.MapId, visualDestination);
                        Assert.IsTrue(button.interactable);
                        StringAssert.Contains("一键整备", label.text);
                        var modal = root.transform.Find("MapTravelItineraryHudPanel/ItineraryModalBox");
                        Assert.IsNotNull(modal);
                        var canvas = modal.GetComponentInParent<Canvas>();
                        Assert.IsNotNull(canvas);
                        AssertItineraryFonts(modal, chineseFont);
                        RpgFrameCapture.CaptureStoryCanvas(canvas,
                            "map-itinerary-" + origin.MapId + "-purchase-zh");

                        foreach (string id in new[] { "gauze", "rations", "rations", "iron_clamps" })
                            Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply(id, 1), id);
                        int balance = shop.SaltSilverBalance;
                        foreach (var destination in specs)
                        {
                            Assert.IsTrue(panel.TrySelectDestination(destination.MapId));
                            Assert.IsTrue(panel.LastProvisioningPlan.Itinerary.IsReachable);
                            Assert.IsEmpty(panel.LastProvisioningPlan.Lines);
                            Assert.IsFalse(button.interactable);
                            StringAssert.Contains("仍可选备辅助物资", label.text);
                            StringAssert.DoesNotContain("行囊已齐备", label.text);
                            AssertItineraryFonts(modal, chineseFont);
                            if (destination.MapId == visualDestination)
                            {
                                AssertCrossRegionRows(panel, origin.MapId, visualDestination);
                                RpgFrameCapture.CaptureStoryCanvas(canvas,
                                    "map-itinerary-" + origin.MapId + "-optional-zh");
                            }
                            Assert.IsFalse(panel.TryClickAutoProvision());
                            button.onClick.Invoke();
                            Assert.AreEqual(balance, shop.SaltSilverBalance);
                        }

                        foreach (string id in new[] { "lamp_oil", "flare" })
                            Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply(id, 1), id);
                        balance = shop.SaltSilverBalance;
                        foreach (var destination in specs)
                        {
                            Assert.IsTrue(panel.TrySelectDestination(destination.MapId));
                            Assert.IsEmpty(panel.LastProvisioningPlan.Lines);
                            Assert.IsFalse(button.interactable);
                            Assert.AreEqual("行囊已齐备（无需补购）", label.text);
                            AssertItineraryFonts(modal, chineseFont);
                            if (destination.MapId == visualDestination)
                            {
                                AssertCrossRegionRows(panel, origin.MapId, visualDestination);
                                RpgFrameCapture.CaptureStoryCanvas(canvas,
                                    "map-itinerary-" + origin.MapId + "-complete-zh");
                            }
                            Assert.IsFalse(panel.TryClickAutoProvision());
                            Assert.AreEqual(balance, shop.SaltSilverBalance);
                        }
                    }
                    Assert.AreEqual(0, root.transform.childCount);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLocale);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertCrossRegionRows(RpgMapTravelItineraryHudPanel panel,
            RpgWorldMapId origin, RpgWorldMapId destination)
        {
            Assert.AreNotEqual(origin, destination);
            Assert.AreEqual(origin, panel.LastItinerary.OriginMapId);
            Assert.AreEqual(destination, panel.SelectedDestination);
            Assert.IsTrue(panel.LastItinerary.IsReachable);
            Assert.Greater(panel.LastItinerary.HopCount, 0);
            Assert.AreEqual(panel.LastItinerary.HopCount, panel.DisplayedLegRowCount);
        }

        private static void AssertItineraryFonts(Transform modal, Font expected)
        {
            var labels = modal.GetComponentsInChildren<UnityEngine.UI.Text>(true);
            Assert.GreaterOrEqual(labels.Length, 10);
            foreach (var label in labels)
            {
                Assert.AreSame(expected, label.font, label.name);
                Assert.GreaterOrEqual(label.fontSize, 16, label.name);
            }
        }

        [Test]
        public void AllFourRegions_ItineraryRejectsStaleOriginProvisioningBeforeChargingWallet()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);
            for (int i = 0; i < specs.Count; i++)
            {
                var origin = specs[i].MapId;
                var destination = specs[(i + 1) % specs.Count].MapId;
                var relocated = specs[(i + 2) % specs.Count].MapId;
                for (int inputPath = 0; inputPath < 2; inputPath++)
                {
                    var root = new GameObject("StaleProvisioning_" + origin + "_" + inputPath);
                    try
                    {
                        using (var boot = new RpgMapSceneBootstrapper(
                            initialMapId: origin, overrideTileSlices: new Sprite[] { null }))
                        using (var panel = new RpgMapTravelItineraryHudPanel(root.transform, boot))
                        {
                            foreach (var spec in specs)
                                boot.Driver.Facade.Atmosphere.SetWeather(spec.MapId, RpgMapWeatherKind.Clear);
                            boot.Driver.Facade.BountyAndSupply.AddSaltSilver(400);
                            Assert.IsTrue(panel.Show(destination));
                            Assert.AreEqual(origin, panel.LastItinerary.OriginMapId);
                            var button = root.transform.Find(
                                "MapTravelItineraryHudPanel/ItineraryModalBox/AutoProvisionItineraryButton")
                                .GetComponent<UnityEngine.UI.Button>();
                            Assert.IsTrue(button.IsInteractable());
                            Assert.IsTrue(boot.SwitchMap(relocated));
                            var shop = boot.Driver.Facade.BountyAndSupply;
                            int wallet = shop.SaltSilverBalance;
                            var supplies = RpgMapBountyAndSupplyCatalog.GetCampSupplies();
                            var stock = new Dictionary<string, int>();
                            foreach (var item in supplies)
                                stock[item.Id] = shop.GetOwnedSupplyCount(item.Id);

                            if (inputPath == 0)
                                Assert.IsTrue(panel.TryClickAutoProvision());
                            else
                                button.onClick.Invoke();

                            Assert.AreEqual(wallet, shop.SaltSilverBalance);
                            foreach (var item in supplies)
                                Assert.AreEqual(stock[item.Id], shop.GetOwnedSupplyCount(item.Id), item.Id);
                            Assert.AreEqual(RpgUiLocalization.Get("map.itinerary.panel.feedback.origin_changed_quote"), panel.FeedbackText);
                            Assert.AreEqual(relocated, panel.LastItinerary.OriginMapId);
                            Assert.AreEqual(destination, panel.SelectedDestination);
                            Assert.IsTrue(button.IsInteractable());

                            Assert.IsTrue(panel.TryClickAutoProvision());
                            Assert.Greater(panel.LastProvisioningReceipt.TotalSpentSaltSilver, 0);
                            Assert.AreEqual(wallet - panel.LastProvisioningReceipt.TotalSpentSaltSilver,
                                shop.SaltSilverBalance);
                        }
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(root);
                    }
                }
            }
        }

        [Test]
        public void AllFourRegions_ItineraryRejectsDepartureFromStaleOriginAndReplans()
        {
            var root = new GameObject("MapStaleItineraryOriginRoot");
            try
            {
                var specs = RpgExpandedWorldScale.AllSpecs;
                Assert.AreEqual(4, specs.Count);
                for (int i = 0; i < specs.Count; i++)
                {
                    var origin = specs[i].MapId;
                    var destination = specs[(i + 1) % specs.Count].MapId;
                    var relocated = specs[(i + 2) % specs.Count].MapId;
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: origin, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapTravelItineraryHudPanel(root.transform, boot))
                    {
                        Assert.IsTrue(panel.Show(destination, elapsedSeconds: 10f));
                        Assert.AreEqual(origin, panel.LastItinerary.OriginMapId);
                        Assert.Greater(panel.LastItinerary.Legs.Count, 0);
                        Assert.IsTrue(boot.SwitchMap(relocated));

                        var atmosphere = boot.Driver.Facade.Atmosphere;
                        var before = atmosphere.GetSnapshot(relocated);
                        int wallet = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                        Assert.IsTrue(panel.TryClickDepartFirstLeg());
                        Assert.AreEqual(relocated, boot.Driver.Facade.CurrentMapId);
                        var after = atmosphere.GetSnapshot(relocated);
                        Assert.AreEqual(before.DayCount, after.DayCount);
                        Assert.AreEqual(before.TimeOfDayMinutes, after.TimeOfDayMinutes);
                        Assert.AreEqual(wallet, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                        Assert.AreEqual(RpgUiLocalization.Get("map.itinerary.panel.feedback.origin_changed_route"), panel.FeedbackText);
                        Assert.AreEqual(relocated, panel.LastItinerary.OriginMapId);
                        Assert.AreEqual(destination, panel.SelectedDestination);
                        Assert.Greater(panel.LastItinerary.Legs.Count, 0);

                        var next = panel.LastItinerary.Legs[0].Route.ToMap;
                        Assert.IsTrue(panel.TryClickDepartFirstLeg());
                        Assert.AreEqual(next, boot.Driver.Facade.CurrentMapId);
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void TravelItineraryHudPanel_PlansMultiHopHonorsActiveBuffAutoProvisionsAndClosesWithZeroLeak()
        {
            var root = new GameObject("MapFourRegionItineraryHudE2ERoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupPanel = new RpgMapTravelItineraryHudPanel(root.transform, warmupBoot))
                {
                    warmupPanel.Show(RpgWorldMapId.MineCamp, elapsedSeconds: 0f);
                    warmupPanel.Hide();
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                var buffStore = new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    ["rpg.world.supply.item.lamp_oil"] = 1
                };
                var supplyUse = new RpgMapFieldSupplyUseService(
                    k => buffStore.TryGetValue(k, out int v) ? v : 0,
                    (k, v) => buffStore[k] = v);
                Assert.IsTrue(supplyUse.TryConsumeSupply("lamp_oil", 2f).Succeeded);

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapTravelItineraryHudPanel(root.transform, boot, supplyUse))
                {
                    var facade = boot.Driver.Facade;
                    facade.Atmosphere.SetWeather(RpgWorldMapId.EchoWell, RpgMapWeatherKind.Clear);
                    facade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.Clear);
                    facade.Atmosphere.SetWeather(RpgWorldMapId.WhitewaterCrossing, RpgMapWeatherKind.Clear);
                    facade.Atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.GaleStorm);
                    facade.BountyAndSupply.AddSaltSilver(300);

                    // Plan EchoWell -> MineCamp (2 hops) with active lamp_oil buff.
                    Assert.IsTrue(panel.Show(RpgWorldMapId.MineCamp, elapsedSeconds: 10f));
                    Assert.IsTrue(panel.IsVisible);
                    Assert.IsTrue(panel.TryClickAutoProvision());
                    Assert.IsTrue(panel.LastProvisioningReceipt.FullyProvisioned);
                    Assert.AreEqual(0, facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"));
                    Assert.AreEqual(2, facade.BountyAndSupply.GetOwnedSupplyCount("rations"));
                    Assert.AreEqual(1, facade.BountyAndSupply.GetOwnedSupplyCount("flare"));

                    // Switching to RedSaltHarbor updates header & keeps panel responsive.
                    Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.RedSaltHarbor));
                    panel.Refresh(15f);
                    Assert.IsTrue(panel.Show(RpgWorldMapId.WhitewaterCrossing, elapsedSeconds: 15f));
                    Assert.IsTrue(panel.TryClickClose());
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
