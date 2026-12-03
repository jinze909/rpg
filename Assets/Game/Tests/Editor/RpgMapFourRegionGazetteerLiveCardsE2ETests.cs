using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionGazetteerLiveCardsE2ETests
    {
        [Test]
        public void AllFourRegions_GazetteerAndProvisioningDistinguishOptionalGearFromCompletePreparation()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);
            foreach (var origin in specs)
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: origin.MapId,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    var facade = boot.Driver.Facade;
                    foreach (var spec in specs)
                        facade.Atmosphere.SetWeather(spec.MapId, RpgMapWeatherKind.Clear);
                    var shop = facade.BountyAndSupply;
                    shop.AddSaltSilver(400);
                    foreach (string id in new[] { "gauze", "rations", "rations", "iron_clamps" })
                        Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply(id, 1), id);

                    int balance = shop.SaltSilverBalance;
                    var before = new Dictionary<string, int>(StringComparer.Ordinal);
                    foreach (var fact in boot.Store)
                        before.Add(fact.Key, fact.Value);
                    var cards = RpgMapWorldGazetteerService.BuildLiveWorldCards(boot);
                    Assert.AreEqual(4, cards.Count);
                    foreach (var spec in specs)
                    {
                        var plan = RpgMapCampProvisioningService.BuildProvisioningPlan(boot, spec.MapId);
                        Assert.IsTrue(plan.Itinerary.IsReachable);
                        Assert.IsEmpty(plan.Lines);
                        Assert.AreEqual(0, plan.TotalRequiredSaltSilver);
                        Assert.IsFalse(plan.ReadinessBefore.HasVisibilityPrep);
                        Assert.IsFalse(plan.ReadinessBefore.HasStealthOrFlarePrep);
                        StringAssert.Contains("当前路线无需补购", RpgMapCampProvisioningService.FormatPlanBreakdownZh(plan));
                        var card = cards.Find(c => c.MapId == spec.MapId);
                        Assert.AreEqual(0, card.ProvisioningCostSaltSilver);
                        Assert.IsTrue(card.CanAffordProvisioning);
                        StringAssert.Contains("仍可选备辅助物资", card.FormattedCardZh);
                        StringAssert.DoesNotContain("行囊已齐备", card.FormattedCardZh);
                        StringAssert.Contains("仍可选备辅助物资", plan.SummaryZh);
                        StringAssert.DoesNotContain("行囊已齐备", plan.SummaryZh);
                        var receipt = RpgMapCampProvisioningService.ExecuteAutoProvisioning(boot, spec.MapId);
                        Assert.IsTrue(receipt.AlreadyPrepared);
                        Assert.IsTrue(receipt.FullyProvisioned);
                        Assert.AreEqual(0, receipt.TotalSpentSaltSilver);
                        Assert.AreEqual(balance, receipt.RemainingSaltSilver);
                        Assert.IsEmpty(receipt.PurchasedLines);
                        StringAssert.Contains("仍可选备辅助物资", receipt.SummaryZh);
                        StringAssert.DoesNotContain("行囊已齐备", receipt.SummaryZh);
                        StringAssert.DoesNotContain("行囊已齐全", receipt.SummaryZh);
                    }
                    Assert.AreEqual(balance, shop.SaltSilverBalance);
                    CollectionAssert.AreEquivalent(before, boot.Store);

                    foreach (string id in new[] { "lamp_oil", "flare" })
                        Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply(id, 1), id);
                    balance = shop.SaltSilverBalance;
                    cards = RpgMapWorldGazetteerService.BuildLiveWorldCards(boot);
                    foreach (var spec in specs)
                    {
                        var plan = RpgMapCampProvisioningService.BuildProvisioningPlan(boot, spec.MapId);
                        Assert.IsEmpty(plan.Lines);
                        Assert.AreEqual("行囊已齐备（无需补购）", RpgMapCampProvisioningService.FormatPlanBreakdownZh(plan));
                        var card = cards.Find(c => c.MapId == spec.MapId);
                        StringAssert.Contains("行囊已齐备", card.FormattedCardZh);
                        StringAssert.DoesNotContain("仍可选备辅助物资", card.FormattedCardZh);
                        StringAssert.Contains("行囊已齐备", plan.SummaryZh);
                        var receipt = RpgMapCampProvisioningService.ExecuteAutoProvisioning(boot, spec.MapId);
                        Assert.IsTrue(receipt.AlreadyPrepared);
                        Assert.IsTrue(receipt.FullyProvisioned);
                        Assert.AreEqual(0, receipt.TotalSpentSaltSilver);
                        Assert.AreEqual(balance, receipt.RemainingSaltSilver);
                        Assert.IsEmpty(receipt.PurchasedLines);
                        StringAssert.Contains("行囊已齐备", receipt.SummaryZh);
                        StringAssert.DoesNotContain("仍可选备辅助物资", receipt.SummaryZh);
                    }
                    Assert.AreEqual(balance, shop.SaltSilverBalance);
                }
            }
        }

        [Test]
        public void AllFourRegions_GazetteerLiveCardsReflectRestoredFactsAndHonorExplicitReaderOverrideWithZeroLeak()
        {
            // Warm up one-time runtime caches before steady-state leak baseline.
            using (var warmupBoot = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.Soundwell,
                overrideTileSlices: new Sprite[] { null }))
            {
                RpgMapWorldGazetteerService.BuildLiveWorldCards(warmupBoot);
            }

            int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
            int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

            using (var boot = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.Soundwell,
                overrideTileSlices: new Sprite[] { null }))
            {
                var facade = boot.Driver.Facade;
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var spec in RpgExpandedWorldScale.AllSpecs)
                {
                    store[RpgMapContentCatalog.GetCaches(spec.MapId)[0].MakinomKey] = 1;
                    store[RpgMapContentCatalog.GetShortcuts(spec.MapId)[0].MakinomKey] = 1;
                    store[RpgMapBountyAndSupplyCatalog.GetBounties(spec.MapId)[0].MakinomKey] = 1;
                    store[RpgMapRegionalReputationService.ReputationKey(spec.MapId)] = 400;
                }

                var snapshot = RpgMapSaveSnapshotSerializer.Capture(
                    RpgWorldMapId.Soundwell,
                    facade.Session.Host.PlayerPosition,
                    store,
                    facade.Atmosphere);
                Assert.IsTrue(
                    boot.TryImportSaveJson(RpgMapSaveSnapshotSerializer.Serialize(snapshot), out string error),
                    error);

                string expectedAllyRank = RpgMapRegionalReputationService.GetRankNameZh(
                    RpgRegionalReputationRank.Ally);

                var liveCards = RpgMapWorldGazetteerService.BuildLiveWorldCards(boot);
                Assert.AreEqual(4, liveCards.Count);

                foreach (var spec in RpgExpandedWorldScale.AllSpecs)
                {
                    var card = liveCards.Find(c => c.MapId == spec.MapId);
                    Assert.AreEqual(spec.MapId, card.MapId);
                    Assert.AreEqual(1, card.LootedCaches, "Expected looted cache in " + spec.MapId);
                    Assert.AreEqual(1, card.UnlockedShortcuts, "Expected unlocked shortcut in " + spec.MapId);
                    Assert.AreEqual(1, card.ClaimedBounties, "Expected claimed bounty in " + spec.MapId);
                    Assert.Greater(card.CompletionPercent, 0, "Expected positive completion in " + spec.MapId);
                    Assert.AreEqual(expectedAllyRank, card.ReputationRankZh, "Expected Ally rank in " + spec.MapId);
                    Assert.Greater(card.CampDiscountPercent, 0, "Expected positive camp discount in " + spec.MapId);
                }

                // Explicit reader override renders zeroed snapshot without mutating live bootstrapper store.
                var overriddenCards = RpgMapWorldGazetteerService.BuildLiveWorldCards(boot, _ => 0);
                Assert.AreEqual(4, overriddenCards.Count);
                foreach (var spec in RpgExpandedWorldScale.AllSpecs)
                {
                    var overridden = overriddenCards.Find(c => c.MapId == spec.MapId);
                    Assert.AreEqual(0, overridden.CompletionPercent, "Expected zeroed override completion in " + spec.MapId);
                    Assert.AreEqual(0, overridden.CampDiscountPercent, "Expected zeroed override discount in " + spec.MapId);
                    Assert.AreEqual(1, boot.Store[RpgMapContentCatalog.GetCaches(spec.MapId)[0].MakinomKey]);
                }
            }

            Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Texture2D>().Length, texBefore);
            Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore);
        }
    }
}
