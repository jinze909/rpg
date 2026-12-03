using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapWorldGazetteerTests
    {
        [Test]
        public void BuildWorldCards_CoversAllFourRegionsAndReflectsLiveCompletionProgress()
        {
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;

            List<RpgMapRegionGazetteerCard> emptyCards = RpgMapWorldGazetteerService.BuildWorldCards(read);
            Assert.AreEqual(4, emptyCards.Count);

            int totalCaches = 0;
            int totalShortcuts = 0;
            int totalBounties = 0;
            int totalAmbients = 0;
            for (int i = 0; i < emptyCards.Count; i++)
            {
                RpgMapRegionGazetteerCard c = emptyCards[i];
                Assert.AreEqual(0, c.CompletionPercent);
                Assert.IsFalse(string.IsNullOrWhiteSpace(c.FactionNameZh));
                Assert.Greater(c.ConnectedRouteCount, 0);
                Assert.IsTrue(c.FormattedCardZh.Contains(c.MapDisplayNameZh));
                Assert.IsFalse(c.HasLiveProvisioningData);
                totalCaches += c.TotalCaches;
                totalShortcuts += c.TotalShortcuts;
                totalBounties += c.TotalBounties;
                totalAmbients += c.AmbientZoneCount;
            }

            Assert.AreEqual(42, totalCaches);
            Assert.AreEqual(16, totalShortcuts);
            Assert.AreEqual(12, totalBounties);
            Assert.AreEqual(12, totalAmbients);

            // Mark one Soundwell cache, shortcut, and bounty completed -> completion rises cleanly.
            store[RpgMapContentCatalog.GetCaches(RpgWorldMapId.Soundwell)[0].MakinomKey] = 1;
            store[RpgMapContentCatalog.GetShortcuts(RpgWorldMapId.Soundwell)[0].MakinomKey] = 1;
            store[RpgMapBountyAndSupplyCatalog.GetBounties(RpgWorldMapId.Soundwell)[0].MakinomKey] = 1;

            List<RpgMapRegionGazetteerCard> updated = RpgMapWorldGazetteerService.BuildWorldCards(read);
            RpgMapRegionGazetteerCard soundwell = updated.Find(c => c.MapId == RpgWorldMapId.Soundwell);
            Assert.AreEqual(1, soundwell.LootedCaches);
            Assert.AreEqual(1, soundwell.UnlockedShortcuts);
            Assert.AreEqual(1, soundwell.ClaimedBounties);
            Assert.Greater(soundwell.CompletionPercent, 0);
        }

        [Test]
        public void BuildLiveWorldCards_AttachesLiveRouteRiskProvisioningCostAndReflectsAutoRestock()
        {
            using (var boot = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.Soundwell,
                overrideTileSlices: new Sprite[] { null }))
            {
                RpgMapGrandRuntimeFacade facade = boot.Driver.Facade;
                facade.Atmosphere.SetWeather(RpgWorldMapId.Soundwell, RpgMapWeatherKind.Clear);
                facade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.Clear);
                facade.Atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.GaleStorm);

                List<RpgMapRegionGazetteerCard> beforeCards =
                    RpgMapWorldGazetteerService.BuildLiveWorldCards(boot, elapsedSeconds: 5f);
                Assert.AreEqual(4, beforeCards.Count);

                RpgMapRegionGazetteerCard soundwell = beforeCards.Find(c => c.MapId == RpgWorldMapId.Soundwell);
                Assert.IsTrue(soundwell.HasLiveProvisioningData);
                Assert.AreEqual(0, soundwell.RouteHopCount);
                Assert.IsTrue(soundwell.FormattedCardZh.Contains("本境"));

                RpgMapRegionGazetteerCard mineCamp = beforeCards.Find(c => c.MapId == RpgWorldMapId.MineCamp);
                Assert.IsTrue(mineCamp.HasLiveProvisioningData);
                Assert.AreEqual(2, mineCamp.RouteHopCount);
                Assert.IsTrue(mineCamp.IsHazardousRoute);
                Assert.Greater(mineCamp.ProvisioningCostSaltSilver, 0);
                Assert.IsFalse(mineCamp.CanAffordProvisioning);
                Assert.IsTrue(mineCamp.FormattedCardZh.Contains("2跳险途"));
                Assert.IsTrue(mineCamp.FormattedCardZh.Contains("盐银不足"));

                // Funding Salt-Silver marks the hazardous route affordable before purchase.
                facade.BountyAndSupply.AddSaltSilver(300);
                List<RpgMapRegionGazetteerCard> fundedCards =
                    RpgMapWorldGazetteerService.BuildLiveWorldCards(boot, elapsedSeconds: 5f);
                RpgMapRegionGazetteerCard mineFunded = fundedCards.Find(c => c.MapId == RpgWorldMapId.MineCamp);
                Assert.IsTrue(mineFunded.CanAffordProvisioning);
                Assert.IsTrue(mineFunded.FormattedCardZh.Contains("可备齐"));

                // Executing auto-provisioning clears pending restock cost to zero.
                RpgMapProvisioningReceipt receipt = RpgMapCampProvisioningService.ExecuteAutoProvisioning(
                    boot, RpgWorldMapId.MineCamp, allowPartialIfUnderBudget: false, elapsedSeconds: 5f);
                Assert.IsTrue(receipt.FullyProvisioned);

                List<RpgMapRegionGazetteerCard> afterCards =
                    RpgMapWorldGazetteerService.BuildLiveWorldCards(boot, elapsedSeconds: 5f);
                RpgMapRegionGazetteerCard mineAfter = afterCards.Find(c => c.MapId == RpgWorldMapId.MineCamp);
                Assert.AreEqual(0, mineAfter.ProvisioningCostSaltSilver);
                Assert.IsTrue(mineAfter.CanAffordProvisioning);
                Assert.IsTrue(mineAfter.FormattedCardZh.Contains("行囊已齐备"));
            }
        }

        [Test]
        public void BuildLiveWorldCards_DefaultReaderReflectsRestoredWorldFactsAndPreservesExplicitOverride()
        {
            using (var boot = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.Soundwell,
                overrideTileSlices: new Sprite[] { null }))
            {
                var map = RpgWorldMapId.Soundwell;
                var facade = boot.Driver.Facade;
                var store = new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    [RpgMapContentCatalog.GetCaches(map)[0].MakinomKey] = 1,
                    [RpgMapContentCatalog.GetShortcuts(map)[0].MakinomKey] = 1,
                    [RpgMapBountyAndSupplyCatalog.GetBounties(map)[0].MakinomKey] = 1,
                    [RpgMapRegionalReputationService.ReputationKey(map)] = 400
                };
                var snapshot = RpgMapSaveSnapshotSerializer.Capture(
                    map, facade.Session.Host.PlayerPosition, store, facade.Atmosphere);
                Assert.IsTrue(boot.TryImportSaveJson(
                    RpgMapSaveSnapshotSerializer.Serialize(snapshot), out string error), error);

                var card = RpgMapWorldGazetteerService.BuildLiveWorldCards(boot)
                    .Find(c => c.MapId == map);
                Assert.AreEqual(1, card.LootedCaches);
                Assert.AreEqual(1, card.UnlockedShortcuts);
                Assert.AreEqual(1, card.ClaimedBounties);
                Assert.Greater(card.CompletionPercent, 0);
                Assert.AreEqual(RpgMapRegionalReputationService.GetRankNameZh(
                    RpgRegionalReputationRank.Ally), card.ReputationRankZh);
                Assert.Greater(card.CampDiscountPercent, 0);

                // A supplied reader is still honored for callers rendering another snapshot.
                var overridden = RpgMapWorldGazetteerService.BuildLiveWorldCards(boot, _ => 0)
                    .Find(c => c.MapId == map);
                Assert.AreEqual(0, overridden.CompletionPercent);
                Assert.AreEqual(0, overridden.CampDiscountPercent);
                Assert.AreEqual(1, boot.Store[RpgMapContentCatalog.GetCaches(map)[0].MakinomKey]);
            }
        }

        [Test]
        public void BuildLiveWorldCards_WithPreferSafestRouteReflectsDirectClearPathToMineCamp()
        {
            using (var boot = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.WhitewaterCrossing,
                overrideTileSlices: new Sprite[] { null }))
            {
                RpgMapGrandRuntimeFacade facade = boot.Driver.Facade;
                facade.Atmosphere.SetWeather(RpgWorldMapId.WhitewaterCrossing, RpgMapWeatherKind.Clear);
                facade.Atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.Clear);
                facade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.GaleStorm);

                List<RpgMapRegionGazetteerCard> safestCards =
                    RpgMapWorldGazetteerService.BuildLiveWorldCards(
                        boot, elapsedSeconds: 5f, preferSafestRoute: true);
                RpgMapRegionGazetteerCard mineCard = safestCards.Find(c => c.MapId == RpgWorldMapId.MineCamp);
                Assert.IsTrue(mineCard.HasLiveProvisioningData);
                Assert.AreEqual(1, mineCard.RouteHopCount);
                Assert.IsFalse(mineCard.IsHazardousRoute);
                Assert.IsTrue(mineCard.FormattedCardZh.Contains("1跳可达"));
            }
        }

        [Test]
        public void SearchGazetteer_FindsCrossRegionMatchesSupportsMapFilterAndHandlesEmptyQuery()
        {
            Assert.AreEqual(0, RpgMapWorldGazetteerService.SearchGazetteer("").Count);
            Assert.AreEqual(0, RpgMapWorldGazetteerService.SearchGazetteer("   ").Count);

            List<RpgMapGazetteerSearchHit> bountyHits =
                RpgMapWorldGazetteerService.SearchGazetteer("声井测绘初录");
            Assert.GreaterOrEqual(bountyHits.Count, 1);
            Assert.AreEqual(RpgWorldMapId.Soundwell, bountyHits[0].MapId);
            Assert.AreEqual(RpgMapGazetteerEntryKind.Bounty, bountyHits[0].Kind);

            // Filtering to RedSaltHarbor excludes Soundwell-only results.
            List<RpgMapGazetteerSearchHit> filteredOut =
                RpgMapWorldGazetteerService.SearchGazetteer("声井测绘初录", filterMapId: RpgWorldMapId.RedSaltHarbor);
            Assert.AreEqual(0, filteredOut.Count);
        }
    }
}
