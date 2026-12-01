using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xCampHavenServiceTests
    {
        [Test]
        public void AllFourRegions_CampRestAndRouteRejectRetiredBootstrapperBeforeAccessAndRecover()
        {
            var haven = new RpgWorld500xCampHavenService();
            Assert.AreEqual("bootstrapper", Assert.Throws<ArgumentNullException>(
                () => haven.RestAndSyncCampHaven(null)).ParamName);
            Assert.AreEqual("bootstrapper", Assert.Throws<ArgumentNullException>(
                () => RpgWorld500xCampHavenService.PlanRouteFromCurrentPosition(null, Vector2Int.zero)).ParamName);
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                foreach (bool retireSessionOnly in new[] { false, true })
                {
                    using (var boot = new RpgWorld500xSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    {
                        var facade = boot.Driver.Facade;
                        var destination = facade.Session.Host.Layout.Markers[0].Tile;
                        var atmosphere = facade.Atmosphere;
                        if (retireSessionOnly)
                            facade.Session.Dispose();
                        else
                            boot.Dispose();

                        Assert.IsTrue(boot.IsDisposed);
                        var before = atmosphere.GetSnapshot(spec.MapId);
                        var facts = new Dictionary<string, int>();
                        foreach (var pair in boot.Store)
                            facts.Add(pair.Key, pair.Value);

                        Assert.AreEqual("bootstrapper", Assert.Throws<ArgumentNullException>(
                            () => haven.RestAndSyncCampHaven(boot)).ParamName);
                        Assert.AreEqual("bootstrapper", Assert.Throws<ArgumentNullException>(
                            () => RpgWorld500xCampHavenService.PlanRouteFromCurrentPosition(
                                boot, destination)).ParamName);
                        var after = atmosphere.GetSnapshot(spec.MapId);
                        Assert.AreEqual(before.DayCount, after.DayCount);
                        Assert.AreEqual(before.FormattedClock, after.FormattedClock);
                        Assert.AreEqual(before.Weather, after.Weather);
                        Assert.AreEqual(facts.Count, boot.Store.Count);
                        foreach (var pair in facts)
                            Assert.AreEqual(pair.Value, boot.Store[pair.Key]);
                    }
                }

                using (var live = new RpgWorld500xSceneBootstrapper(
                    initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                {
                    var destination = live.Driver.Facade.Session.Host.Layout.Markers[0].Tile;
                    var route = RpgWorld500xCampHavenService.PlanRouteFromCurrentPosition(live, destination);
                    Assert.AreEqual(spec.MapId, route.MapId);
                    var rested = haven.RestAndSyncCampHaven(live);
                    Assert.AreEqual(spec.MapId, rested.MapId);
                    Assert.AreEqual("06:00", rested.Atmosphere.FormattedClock);
                    Assert.IsTrue(RpgWorld500xSaveSnapshotSerializer.TryDeserialize(
                        rested.SaveSnapshotJson, out _, out _));
                }
            }
        }

        [Test]
        public void AllFourRegions_CampTradeRejectsUnknownRegionBeforeReadingOrCharging()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            const string wallet = RpgWorld500xFieldBountyAndSupplyService.WalletSaltSilverKey;
            var invalid = (RpgWorldMapId)255;
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var facts = new Dictionary<string, int>(StringComparer.Ordinal) { [wallet] = 100 };
                int reads = 0, writes = 0;
                var haven = new RpgWorld500xCampHavenService(k =>
                {
                    reads++;
                    return facts.TryGetValue(k, out int v) ? v : 0;
                }, (k, v) => { writes++; facts[k] = v; });
                haven.Reputation.AddPoints(spec.MapId, 800);
                int readsBefore = reads, writesBefore = writes;
                Assert.AreEqual(0, haven.GetDiscountedUnitCost(invalid, "flare"));
                Assert.AreEqual(0, haven.GetMaxAffordableDiscountedQuantity(invalid, "flare"));
                var rejected = haven.BuildSupplyRestockQuote(invalid, "flare", 1);
                Assert.IsFalse(rejected.IsValidItem);
                Assert.IsFalse(rejected.CanFulfillRequested);
                Assert.AreEqual(0, rejected.MaxAffordableQuantity);
                Assert.AreEqual(0, rejected.TotalDiscountedCost);
                StringAssert.Contains("未知营地区域", rejected.SummaryZh);
                Assert.AreEqual(RpgCampSupplyPurchaseStatus.InvalidRegion,
                    haven.TryPurchaseDiscountedSupply(invalid, "flare", 1, out int charged));
                Assert.AreEqual(0, charged);
                Assert.AreEqual(readsBefore, reads);
                Assert.AreEqual(writesBefore, writes);
                Assert.AreEqual(100, facts[wallet]);
                var valid = haven.BuildSupplyRestockQuote(spec.MapId, "flare", 1);
                Assert.IsTrue(valid.CanFulfillRequested);
                Assert.AreEqual(21, valid.DiscountedUnitCost);
                Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded,
                    haven.TryPurchaseDiscountedSupply(spec.MapId, "flare", 1, out charged));
                Assert.AreEqual(21, charged);
                Assert.AreEqual(79, facts[wallet]);
                Assert.AreEqual(1, haven.BuildSupplyRestockQuote(spec.MapId, "flare", 1).OwnedCount);
            }
        }

        [Test]
        public void TryPurchaseDiscountedSupply_AppliesReputationDiscountAndPreventsOverflow()
        {
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            var haven = new RpgWorld500xCampHavenService(
                k => store.TryGetValue(k, out int v) ? v : 0,
                (k, v) => store[k] = v);

            // Elevate RedSaltHarbor to Sworn (30% discount): flare base cost 30 -> 21
            haven.Reputation.AddPoints(RpgWorldMapId.RedSaltHarbor, 800);
            store[RpgWorld500xFieldBountyAndSupplyService.WalletSaltSilverKey] = 50;

            Assert.AreEqual(21, haven.GetDiscountedUnitCost(RpgWorldMapId.RedSaltHarbor, "flare"));
            Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded,
                haven.TryPurchaseDiscountedSupply(RpgWorldMapId.RedSaltHarbor, "flare", 2, out int charged));
            Assert.AreEqual(42, charged);
            Assert.AreEqual(8, store[RpgWorld500xFieldBountyAndSupplyService.WalletSaltSilverKey]);

            // Overflow quantity safely rejected as OutOfStock
            Assert.AreEqual(RpgCampSupplyPurchaseStatus.OutOfStock,
                haven.TryPurchaseDiscountedSupply(RpgWorldMapId.RedSaltHarbor, "flare", int.MaxValue, out _));
        }

        [Test]
        public void AllFourRegions_DiscountedPurchaseRejectsChangedPriceAndCanRetry()
        {
            const string wallet = RpgWorld500xFieldBountyAndSupplyService.WalletSaltSilverKey;
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                string rankKey = RpgWorld500xRegionalReputationService.ReputationKey(spec.MapId);
                foreach (var change in new[] { (Before: 800, After: 0), (Before: 0, After: 800),
                    (Before: 800, After: 900) })
                {
                    // Simulate the authoritative rank changing during the wallet
                    // read, after the first price was sampled.
                    var store = new Dictionary<string, int>(StringComparer.Ordinal)
                    {
                        [wallet] = 100,
                        [rankKey] = change.Before
                    };
                    var catalog = RpgWorld500xBountyAndSupplyCatalog.GetCampSupplies();
                    string stockKey = null;
                    foreach (var item in catalog)
                        if (item.Id == "flare")
                            stockKey = item.OwnedCountKey;
                    Assert.IsNotEmpty(stockKey);
                    bool changeOnRead = true;
                    int writes = 0;
                    Func<string, int> read = key =>
                    {
                        if (key == wallet && changeOnRead)
                        {
                            changeOnRead = false;
                            store[rankKey] = change.After;
                        }
                        return store.TryGetValue(key, out int value) ? value : 0;
                    };
                    var haven = new RpgWorld500xCampHavenService(read,
                        (key, value) => { writes++; store[key] = value; });
                    int expectedCost = change.After >= 750 ? 21 : 30;

                    var result = haven.TryPurchaseDiscountedSupply(spec.MapId, "flare", 1, out int charged);
                    if (change.Before == 800 && change.After == 900)
                    {
                        // Same rank and effective price: the offer is still valid.
                        Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, result);
                    }
                    else
                    {
                        Assert.AreEqual(RpgCampSupplyPurchaseStatus.QuoteChanged, result);
                        Assert.AreEqual(0, charged);
                        Assert.AreEqual(0, writes);
                        Assert.AreEqual(100, store[wallet]);
                        Assert.IsFalse(store.ContainsKey(stockKey));
                        Assert.AreEqual(change.After, store[rankKey]);
                        Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded,
                            haven.TryPurchaseDiscountedSupply(spec.MapId, "flare", 1, out charged));
                    }

                    Assert.AreEqual(expectedCost, charged);
                    Assert.AreEqual(100 - expectedCost, store[wallet]);
                    Assert.AreEqual(1, store[stockKey]);
                    Assert.AreEqual(change.After, store[rankKey]);
                    Assert.AreEqual(2, writes);
                }
            }
        }

        [Test]
        public void TryPurchaseDiscountedSupply_RejectsUnconfirmedWalletDebitBeforeGrantingStock()
        {
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            const string wallet = RpgWorld500xFieldBountyAndSupplyService.WalletSaltSilverKey;
            store[wallet] = 50;
            bool allowDebit = false;
            int stockWrites = 0;
            Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
            var haven = new RpgWorld500xCampHavenService(read, (k, v) =>
            {
                if (k == wallet)
                {
                    if (allowDebit) store[k] = v;
                    return;
                }
                stockWrites++;
                store[k] = v;
            });
            haven.Reputation.AddPoints(RpgWorldMapId.RedSaltHarbor, 800);
            stockWrites = 0;
            Assert.AreEqual(21, haven.GetDiscountedUnitCost(RpgWorldMapId.RedSaltHarbor, "flare"));

            Assert.AreEqual(RpgCampSupplyPurchaseStatus.WalletWriteFailed,
                haven.TryPurchaseDiscountedSupply(RpgWorldMapId.RedSaltHarbor, "flare", 1, out int rejectedCharge));
            Assert.AreEqual(0, rejectedCharge);
            Assert.AreEqual(50, store[wallet]);
            Assert.AreEqual(0, stockWrites);
            Assert.AreEqual(0, haven.BuildSupplyRestockQuote(RpgWorldMapId.RedSaltHarbor, "flare", 1).OwnedCount);

            allowDebit = true;
            Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded,
                haven.TryPurchaseDiscountedSupply(RpgWorldMapId.RedSaltHarbor, "flare", 1, out int charged));
            Assert.AreEqual(21, charged);
            Assert.AreEqual(29, store[wallet]);
            Assert.AreEqual(1, stockWrites);
            Assert.AreEqual(1, haven.BuildSupplyRestockQuote(RpgWorldMapId.RedSaltHarbor, "flare", 1).OwnedCount);
        }

        [Test]
        public void BuildSupplyRestockQuoteAndMaxAffordable_AreReadOnlyAndHandleReputationAndOverflow()
        {
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            var haven = new RpgWorld500xCampHavenService(
                k => store.TryGetValue(k, out int v) ? v : 0,
                (k, v) => store[k] = v);

            haven.Reputation.AddPoints(RpgWorldMapId.RedSaltHarbor, 800);
            store[RpgWorld500xFieldBountyAndSupplyService.WalletSaltSilverKey] = 50;

            Assert.AreEqual(2, haven.GetMaxAffordableDiscountedQuantity(RpgWorldMapId.RedSaltHarbor, "flare"));
            Assert.AreEqual(0, haven.GetMaxAffordableDiscountedQuantity(RpgWorldMapId.RedSaltHarbor, "unknown_item"));

            RpgWorld500xCampSupplyQuote okQuote = haven.BuildSupplyRestockQuote(RpgWorldMapId.RedSaltHarbor, "flare", 2);
            Assert.IsTrue(okQuote.IsValidItem);
            Assert.AreEqual("flare", okQuote.ItemId);
            Assert.AreEqual(30, okQuote.BaseUnitCost);
            Assert.AreEqual(21, okQuote.DiscountedUnitCost);
            Assert.AreEqual(9, okQuote.UnitSavings);
            Assert.AreEqual(30, okQuote.DiscountPercent);
            Assert.AreEqual(2, okQuote.MaxAffordableQuantity);
            Assert.AreEqual(42, okQuote.TotalDiscountedCost);
            Assert.IsTrue(okQuote.CanFulfillRequested);
            Assert.That(okQuote.SummaryZh, Does.Contain("【营地补给报价】"));

            RpgWorld500xCampSupplyQuote tooManyQuote = haven.BuildSupplyRestockQuote(RpgWorldMapId.RedSaltHarbor, "flare", 3);
            Assert.IsTrue(tooManyQuote.IsValidItem);
            Assert.AreEqual(63, tooManyQuote.TotalDiscountedCost);
            Assert.IsFalse(tooManyQuote.CanFulfillRequested);

            RpgWorld500xCampSupplyQuote overflowQuote = haven.BuildSupplyRestockQuote(RpgWorldMapId.RedSaltHarbor, "flare", int.MaxValue);
            Assert.IsTrue(overflowQuote.IsValidItem);
            Assert.AreEqual(int.MaxValue, overflowQuote.TotalDiscountedCost);
            Assert.IsFalse(overflowQuote.CanFulfillRequested);

            RpgWorld500xCampSupplyQuote invalidQuote = haven.BuildSupplyRestockQuote(RpgWorldMapId.RedSaltHarbor, "nonexistent", 1);
            Assert.IsFalse(invalidQuote.IsValidItem);
            Assert.IsFalse(invalidQuote.CanFulfillRequested);
            Assert.That(invalidQuote.SummaryZh, Does.Contain("未知补给项"));

            // Strictly read-only: wallet Salt-Silver remains untouched.
            Assert.AreEqual(50, store[RpgWorld500xFieldBountyAndSupplyService.WalletSaltSilverKey]);
        }

        [Test]
        public void AllFourRegions_CampQuoteUsesOneStockAndRankSampleAndLocalizedItemName()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            const string wallet = RpgWorld500xFieldBountyAndSupplyService.WalletSaltSilverKey;
            RpgWorld500xCampSupplyItemDef flare = default;
            foreach (var item in RpgWorld500xBountyAndSupplyCatalog.GetCampSupplies())
                if (item.Id == "flare")
                    flare = item;
            Assert.AreEqual("flare", flare.Id);
            Assert.GreaterOrEqual(flare.MaxStock, 2);

            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                int rankReads = 0;
                int stockReads = 0;
                int walletReads = 0;
                int writes = 0;
                string reputationKey = RpgWorld500xRegionalReputationService.ReputationKey(spec.MapId);
                var haven = new RpgWorld500xCampHavenService(k =>
                {
                    if (k == reputationKey)
                        return ++rankReads == 1 ? 800 : 0;
                    if (k == flare.OwnedCountKey)
                        return ++stockReads == 1 ? 0 : flare.MaxStock;
                    if (k == wallet)
                    {
                        walletReads++;
                        return 50;
                    }
                    return 0;
                }, (_, __) => writes++);

                var quote = haven.BuildSupplyRestockQuote(spec.MapId, flare.Id, 2);
                Assert.IsTrue(quote.IsValidItem);
                Assert.AreEqual(0, quote.OwnedCount);
                Assert.AreEqual(flare.MaxStock, quote.RemainingCapacity);
                Assert.AreEqual(30, quote.DiscountPercent);
                Assert.AreEqual(21, quote.DiscountedUnitCost);
                Assert.AreEqual(42, quote.TotalDiscountedCost);
                Assert.AreEqual(2, quote.MaxAffordableQuantity);
                Assert.IsTrue(quote.CanFulfillRequested);
                Assert.AreEqual(flare.Id, quote.ItemId);
                StringAssert.Contains(flare.DisplayNameZh, quote.SummaryZh);
                StringAssert.DoesNotContain(flare.Id, quote.SummaryZh);
                Assert.AreEqual(1, rankReads);
                Assert.AreEqual(1, stockReads);
                Assert.AreEqual(1, walletReads);
                Assert.AreEqual(0, writes);

                // A new quote observes the changed stock and reputation.
                var updated = haven.BuildSupplyRestockQuote(spec.MapId, flare.Id, 1);
                Assert.AreEqual(flare.MaxStock, updated.OwnedCount);
                Assert.AreEqual(0, updated.DiscountPercent);
                Assert.AreEqual(30, updated.DiscountedUnitCost);
                Assert.AreEqual(0, updated.MaxAffordableQuantity);
                Assert.IsFalse(updated.CanFulfillRequested);
                Assert.AreEqual(0, writes);
            }
        }

        [Test]
        public void PlanRouteFromCurrentPosition_RespectsEncounterLockAndRestoresBeaconAfterVictory()
        {
            using (var boot = new RpgWorld500xSceneBootstrapper(
                initialMapId: RpgWorldMapId.RedSaltHarbor,
                overrideTileSlices: new Sprite[] { null }))
            {
                var host = boot.Driver.Facade.Session.Host;
                Assert.IsTrue(host.Tracker.TryDiscoverMarker("rsh.salt-market"));
                var destination = new Vector2Int(1740, 1280);
                var before = RpgWorld500xCampHavenService.PlanRouteFromCurrentPosition(boot, destination);
                Assert.IsTrue(before.RecommendFastTravel);
                Assert.AreEqual("rsh.salt-market", before.BestBeaconId);

                RpgMapLandmarkMarker danger = default;
                bool found = false;
                foreach (RpgMapLandmarkMarker marker in host.Layout.Markers)
                {
                    if (marker.Category == RpgMapMarkerCategory.DangerZone)
                    {
                        danger = marker;
                        found = true;
                        break;
                    }
                }

                Assert.IsTrue(found);
                Assert.IsTrue(host.Bridge.TryTriggerDangerZoneEncounter(
                    danger.Id, new Vector2(danger.Tile.x + 0.5f, danger.Tile.y + 0.5f)));
                Vector2 position = host.PlayerPosition;
                var locked = RpgWorld500xCampHavenService.PlanRouteFromCurrentPosition(boot, destination);
                Assert.IsFalse(locked.RecommendFastTravel);
                Assert.IsEmpty(locked.BestBeaconId);
                Assert.AreEqual(0f, locked.TilesSavedByFastTravel);
                Assert.AreEqual(locked.DirectWalkTiles, locked.WalkAfterBeaconTiles);
                Assert.Greater(locked.EstimatedWalkSeconds, before.EstimatedWalkSeconds);
                Assert.That(locked.SummaryZh, Does.Contain("传送暂不可用"));
                Assert.AreEqual(position, host.PlayerPosition);
                Assert.IsTrue(host.Bridge.IsInDangerEncounter);

                // The locked route must use the actual walking segment, not the
                // previously selected beacon's shorter segment or danger estimate.
                var atmosphere = boot.Driver.Facade.Atmosphere.GetSnapshot(RpgWorldMapId.RedSaltHarbor);
                var direct = RpgWorld500xFastTravelRoutePlanner.PlanRoute(
                    RpgWorldMapId.RedSaltHarbor, position, destination, null,
                    atmosphere.MovementSpeedMultiplier);
                Assert.AreEqual(direct.EstimatedWalkSeconds, locked.EstimatedWalkSeconds, 0.001f);
                Assert.AreEqual(direct.EstimatedSprintSeconds, locked.EstimatedSprintSeconds, 0.001f);
                Assert.AreEqual(direct.CrossesDangerZone, locked.CrossesDangerZone);
                Assert.IsEmpty(locked.BestBeaconTitleZh);
                Assert.AreEqual(default(Vector2Int), locked.BestBeaconTile);
                var repeated = RpgWorld500xCampHavenService.PlanRouteFromCurrentPosition(boot, destination);
                Assert.AreEqual(locked.SummaryZh, repeated.SummaryZh);
                Assert.AreEqual(position, host.PlayerPosition);
                Assert.IsTrue(host.Bridge.IsInDangerEncounter);

                Assert.IsTrue(host.Bridge.TryResolveDangerZoneVictory(danger.Id, true, out _));
                var after = RpgWorld500xCampHavenService.PlanRouteFromCurrentPosition(boot, destination);
                Assert.IsTrue(after.RecommendFastTravel);
                Assert.AreEqual("rsh.salt-market", after.BestBeaconId);
                Assert.That(after.SummaryZh, Does.Not.Contain("传送暂不可用"));
            }
        }

        [Test]
        public void AllFourRegions_CampHavenRejectsRestDuringDangerAndRecoversAfterVictory()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                using (var boot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                {
                    var facade = boot.Driver.Facade;
                    var host = facade.Session.Host;
                    facade.Atmosphere.SetWeather(spec.MapId, RpgWorld500xWeatherKind.GaleStorm);
                    RpgMapLandmarkMarker danger = default;
                    bool found = false;
                    foreach (var marker in host.Layout.Markers)
                    {
                        if (marker.Category == RpgMapMarkerCategory.DangerZone)
                        {
                            danger = marker;
                            found = true;
                            break;
                        }
                    }
                    Assert.IsTrue(found, spec.MapId.ToString());
                    Assert.IsTrue(host.Bridge.TryTriggerDangerZoneEncounter(
                        danger.Id, new Vector2(danger.Tile.x + 0.5f, danger.Tile.y + 0.5f)));
                    var before = facade.Atmosphere.GetSnapshot(spec.MapId);
                    var facts = new Dictionary<string, int>();
                    foreach (var pair in boot.Store)
                        facts.Add(pair.Key, pair.Value);
                    int balance = facade.BountyAndSupply.SaltSilverBalance;
                    Vector2 position = host.PlayerPosition;
                    var haven = new RpgWorld500xCampHavenService();
                    var blocked = haven.RestAndSyncCampHaven(boot);
                    Assert.AreEqual(spec.MapId, blocked.MapId);
                    Assert.AreEqual(before.DayCount, blocked.Atmosphere.DayCount);
                    Assert.AreEqual(before.FormattedClock, blocked.Atmosphere.FormattedClock);
                    Assert.AreEqual(before.Weather, blocked.Atmosphere.Weather);
                    Assert.AreEqual(0, blocked.NewlyClaimedBountyCount);
                    Assert.IsEmpty(blocked.SaveSnapshotJson);
                    StringAssert.Contains("暂不可营地休整", blocked.SummaryZh);
                    var after = facade.Atmosphere.GetSnapshot(spec.MapId);
                    Assert.AreEqual(before.DayCount, after.DayCount);
                    Assert.AreEqual(before.FormattedClock, after.FormattedClock);
                    Assert.AreEqual(before.Weather, after.Weather);
                    Assert.AreEqual(balance, facade.BountyAndSupply.SaltSilverBalance);
                    Assert.AreEqual(position, host.PlayerPosition);
                    Assert.AreEqual(facts.Count, boot.Store.Count);
                    foreach (var pair in facts)
                        Assert.AreEqual(pair.Value, boot.Store[pair.Key]);
                    Assert.IsTrue(host.Bridge.IsInDangerEncounter);

                    Assert.IsTrue(host.Bridge.TryResolveDangerZoneVictory(danger.Id, true, out _));
                    var rested = haven.RestAndSyncCampHaven(boot);
                    Assert.IsFalse(host.Bridge.IsInDangerEncounter);
                    Assert.AreEqual("06:00", rested.Atmosphere.FormattedClock);
                    // Existing regional campfire rule: Soundwell storms subside
                    // into mist; the other three regions clear.
                    var expectedWeather = spec.MapId == RpgWorldMapId.Soundwell
                        ? RpgWorld500xWeatherKind.MistFog
                        : RpgWorld500xWeatherKind.Clear;
                    Assert.AreEqual(expectedWeather, rested.Atmosphere.Weather, spec.MapId.ToString());
                    Assert.IsTrue(RpgWorld500xSaveSnapshotSerializer.TryDeserialize(
                        rested.SaveSnapshotJson, out _, out _));
                    StringAssert.Contains("营地休整完成", rested.SummaryZh);
                }
            }
        }

        [Test]
        public void CampRestPersistsReputationInLiveSaveEvenWithStandaloneHaven()
        {
            using (var boot = new RpgWorld500xSceneBootstrapper(
                initialMapId: RpgWorldMapId.RedSaltHarbor,
                overrideTileSlices: new Sprite[] { null }))
            {
                var map = RpgWorldMapId.RedSaltHarbor;
                var host = boot.Driver.Facade.Session.Host;
                Assert.IsTrue(host.Tracker.TryDiscoverMarker("rsh.salt-market"));
                string key = RpgWorld500xRegionalReputationService.ReputationKey(map);

                // No external read/write delegates are needed for a live rest.
                var haven = new RpgWorld500xCampHavenService();
                var rested = haven.RestAndSyncCampHaven(boot);
                Assert.Greater(rested.Reputation.Points, 0);
                Assert.IsTrue(boot.Store.TryGetValue(key, out int savedPoints));
                Assert.AreEqual(rested.Reputation.Points, savedPoints);

                using (var restored = new RpgWorld500xSceneBootstrapper(
                    initialMapId: map, overrideTileSlices: new Sprite[] { null }))
                {
                    Assert.IsTrue(restored.TryImportSaveJson(rested.SaveSnapshotJson, out string error), error);
                    Assert.AreEqual(savedPoints, restored.Store[key]);
                    var liveReader = new RpgWorld500xRegionalReputationService(
                        k => restored.Store.TryGetValue(k, out int v) ? v : 0);
                    Assert.AreEqual(rested.Reputation.Rank, liveReader.GetSnapshot(map).Rank);
                    Assert.AreEqual(rested.Reputation.CampSupplyDiscountPercent,
                        liveReader.GetSnapshot(map).CampSupplyDiscountPercent);
                }
            }
        }

        [Test]
        public void RestAndSyncCampHaven_AdvancesToDawnSavesSnapshotAndPlansRoute()
        {
            using (var boot = new RpgWorld500xSceneBootstrapper(
                initialMapId: RpgWorldMapId.RedSaltHarbor,
                overrideTileSlices: new Sprite[] { null }))
            {
                boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgWorld500xWeatherKind.GaleStorm);
                boot.Driver.Facade.Session.Host.Tracker.TryDiscoverMarker("rsh.salt-market");

                var haven = new RpgWorld500xCampHavenService(
                    k => boot.Store.TryGetValue(k, out int v) ? v : 0,
                    (k, v) =>
                    {
                        // Delegate into bootstrapper's wallet/reputation via facade store if needed.
                    });

                RpgWorld500xCampHavenSummary summary = haven.RestAndSyncCampHaven(boot);
                Assert.AreEqual(RpgWorldMapId.RedSaltHarbor, summary.MapId);
                Assert.AreEqual("06:00", summary.Atmosphere.FormattedClock);
                Assert.AreEqual(RpgWorld500xWeatherKind.Clear, summary.Atmosphere.Weather);
                Assert.IsTrue(RpgWorld500xSaveSnapshotSerializer.TryDeserialize(summary.SaveSnapshotJson, out _, out _));
                Assert.IsTrue(summary.SummaryZh.Contains("营地休整完成"));

                RpgWorld500xRoutePlan route = RpgWorld500xCampHavenService.PlanRouteFromCurrentPosition(
                    boot, new Vector2Int(1740, 1280));
                Assert.IsTrue(route.RecommendFastTravel);
                Assert.AreEqual("rsh.salt-market", route.BestBeaconId);
            }
        }
        [Test]
        public void BothSupplyPurchasePathsConfirmStockAndRefundRejectedWritesAcrossFourRegions()
        {
            const string wallet = RpgWorld500xFieldBountyAndSupplyService.WalletSaltSilverKey;
            const string stock = "rpg.return.world.supply.item.flare";
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                foreach (bool discounted in new[] { false, true })
                {
                    var store = new Dictionary<string, int>(StringComparer.Ordinal) { [wallet] = 100 };
                    bool rejectDebit = true;
                    bool rejectStock = true;
                    bool rejectRefund = false;
                    int stockWrites = 0;
                    Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
                    Action<string, int> write = (k, v) =>
                    {
                        if (k == wallet && ((rejectDebit && v < 100) || (rejectRefund && v == 100)))
                            return;
                        if (k == stock)
                        {
                            stockWrites++;
                            if (rejectStock)
                                return;
                        }
                        store[k] = v;
                    };
                    var haven = new RpgWorld500xCampHavenService(read, write);
                    var shop = new RpgWorld500xFieldBountyAndSupplyService(read, write);
                    haven.Reputation.AddPoints(spec.MapId, 800);
                    int charge = 0;
                    RpgCampSupplyPurchaseStatus Buy() => discounted
                        ? haven.TryPurchaseDiscountedSupply(spec.MapId, "flare", 1, out charge)
                        : shop.TryPurchaseSupply("flare", 1);
                    int cost = discounted ? 21 : 30;
                    Assert.AreEqual(RpgCampSupplyPurchaseStatus.WalletWriteFailed, Buy());
                    Assert.AreEqual(100, read(wallet));
                    Assert.AreEqual(0, stockWrites);

                    rejectDebit = false;
                    Assert.AreEqual(RpgCampSupplyPurchaseStatus.InventoryWriteFailed, Buy());
                    Assert.AreEqual(100, read(wallet));
                    Assert.AreEqual(0, read(stock));
                    if (discounted) Assert.AreEqual(0, charge);

                    rejectStock = false;
                    Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, Buy());
                    Assert.AreEqual(100 - cost, read(wallet));
                    Assert.AreEqual(1, read(stock));
                    if (discounted) Assert.AreEqual(cost, charge);

                    // A store refusing both the stock grant and the refund
                    // must never advertise success or a clean rollback.
                    store[wallet] = 100;
                    rejectStock = true;
                    rejectRefund = true;
                    Assert.AreEqual(RpgCampSupplyPurchaseStatus.RollbackFailed, Buy());
                    Assert.AreEqual(100 - cost, read(wallet));
                    Assert.AreEqual(1, read(stock));
                    if (discounted) Assert.AreEqual(cost, charge);
                }
            }
        }

    }
}
