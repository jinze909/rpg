using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFieldBountyAndSupplyTests
    {
        [Test]
        public void AllFourRegions_PurchaseRejectsChangedWalletOrStockBeforeWritingAndCanRetry()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            const string walletKey = RpgWorld500xFieldBountyAndSupplyService.WalletSaltSilverKey;
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            foreach (bool discounted in new[] { false, true })
            foreach (bool changeWallet in new[] { false, true })
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                string stockKey = "rpg.return.world.supply.item.flare";
                store[walletKey] = 100;
                store[stockKey] = 0;
                store[RpgWorld500xRegionalReputationService.ReputationKey(spec.MapId)] = 800;
                string changingKey = changeWallet ? walletKey : stockKey;
                int targetReads = 0, writes = 0;
                bool inject = true;
                Func<string, int> read = key =>
                {
                    if (inject && key == changingKey && ++targetReads == 2)
                        store[key] = changeWallet ? 70 : 2;
                    return store.TryGetValue(key, out int value) ? value : 0;
                };
                Action<string, int> write = (key, value) => { writes++; store[key] = value; };
                var shop = new RpgWorld500xFieldBountyAndSupplyService(read, write);
                var camp = new RpgWorld500xCampHavenService(read, write);
                int charged = 0;
                RpgCampSupplyPurchaseStatus Buy() => discounted
                    ? camp.TryPurchaseDiscountedSupply(spec.MapId, "flare", 1, out charged)
                    : shop.TryPurchaseSupply("flare", 1);

                Assert.AreEqual(RpgCampSupplyPurchaseStatus.QuoteChanged, Buy());
                Assert.AreEqual(0, writes);
                Assert.AreEqual(0, charged);
                Assert.AreEqual(changeWallet ? 70 : 100, store[walletKey]);
                Assert.AreEqual(changeWallet ? 0 : 2, store[stockKey]);

                inject = false;
                Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, Buy());
                int cost = discounted ? 21 : 30;
                Assert.AreEqual((changeWallet ? 70 : 100) - cost, store[walletKey]);
                Assert.AreEqual(changeWallet ? 1 : 3, store[stockKey]);
                Assert.AreEqual(2, writes);
                if (discounted)
                    Assert.AreEqual(cost, charged);
            }
        }

        [Test]
        public void AllFourRegions_PurchaseRejectsNestedMerchantCallbacksAndReleasesReservation()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            const string walletKey = RpgWorld500xFieldBountyAndSupplyService.WalletSaltSilverKey;
            const string stockKey = "rpg.return.world.supply.item.flare";
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            foreach (bool outerDiscounted in new[] { false, true })
            foreach (bool enterOnRead in new[] { false, true })
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    [walletKey] = 100,
                    [stockKey] = 0,
                    [RpgWorld500xRegionalReputationService.ReputationKey(spec.MapId)] = 800
                };
                RpgWorld500xFieldBountyAndSupplyService shop = null;
                RpgWorld500xCampHavenService camp = null;
                RpgCampSupplyPurchaseStatus nested = RpgCampSupplyPurchaseStatus.Succeeded;
                int nestedCharge = -1, outerCharge = 0, writes = 0;
                bool inject = true, throwOnWrite = false;
                void TryNested()
                {
                    inject = false;
                    nested = outerDiscounted
                        ? shop.TryPurchaseSupply("flare", 1)
                        : camp.TryPurchaseDiscountedSupply(spec.MapId, "flare", 1, out nestedCharge);
                }
                Func<string, int> read = key =>
                {
                    if (inject && enterOnRead && key == stockKey)
                        TryNested();
                    return store.TryGetValue(key, out int value) ? value : 0;
                };
                Action<string, int> write = (key, value) =>
                {
                    if (throwOnWrite)
                        throw new InvalidOperationException("storage unavailable");
                    store[key] = value;
                    writes++;
                    if (inject && !enterOnRead && key == walletKey)
                        TryNested();
                };
                shop = new RpgWorld500xFieldBountyAndSupplyService(read, write);
                camp = new RpgWorld500xCampHavenService(read, write);
                RpgCampSupplyPurchaseStatus Buy() => outerDiscounted
                    ? camp.TryPurchaseDiscountedSupply(spec.MapId, "flare", 1, out outerCharge)
                    : shop.TryPurchaseSupply("flare", 1);

                Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, Buy());
                Assert.IsFalse(inject);
                Assert.AreEqual(RpgCampSupplyPurchaseStatus.PurchaseInProgress, nested);
                if (!outerDiscounted)
                    Assert.AreEqual(0, nestedCharge);
                int cost = outerDiscounted ? 21 : 30;
                Assert.AreEqual(100 - cost, store[walletKey]);
                Assert.AreEqual(1, store[stockKey]);
                Assert.AreEqual(2, writes);

                // A thrown storage callback must not permanently lock either
                // entry point; retry after recovery purchases exactly one item.
                throwOnWrite = true;
                Assert.Throws<InvalidOperationException>(() => Buy());
                Assert.AreEqual(100 - cost, store[walletKey]);
                Assert.AreEqual(1, store[stockKey]);
                throwOnWrite = false;
                Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, Buy());
                Assert.AreEqual(100 - 2 * cost, store[walletKey]);
                Assert.AreEqual(2, store[stockKey]);
                Assert.AreEqual(4, writes);
                if (outerDiscounted)
                    Assert.AreEqual(cost, outerCharge);
            }
        }

        [Test]
        public void All12BountiesAnd6CampSupplies_HaveUniqueIdsValidKeysAndPositiveRewards()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var keys = new HashSet<string>(StringComparer.Ordinal);
            int totalBounties = 0;

            foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
            {
                IReadOnlyList<RpgWorld500xFieldBountyDef> bounties =
                    RpgWorld500xBountyAndSupplyCatalog.GetBounties(spec.MapId);
                Assert.AreEqual(3, bounties.Count, spec.DisplayNameEn);
                totalBounties += bounties.Count;

                for (int i = 0; i < bounties.Count; i++)
                {
                    RpgWorld500xFieldBountyDef b = bounties[i];
                    Assert.IsTrue(ids.Add(b.Id), b.Id);
                    Assert.IsTrue(keys.Add(b.MakinomKey), b.MakinomKey);
                    Assert.IsTrue(b.MakinomKey.StartsWith("rpg.return.world.bounty.", StringComparison.Ordinal));
                    Assert.IsFalse(string.IsNullOrWhiteSpace(b.TitleZh));
                    Assert.IsFalse(string.IsNullOrWhiteSpace(b.DescriptionZh));
                    Assert.Greater(b.TargetCount, 0);
                    Assert.Greater(b.SaltSilverReward, 0);
                }
            }

            Assert.AreEqual(12, totalBounties);

            IReadOnlyList<RpgWorld500xCampSupplyItemDef> supplies =
                RpgWorld500xBountyAndSupplyCatalog.GetCampSupplies();
            Assert.AreEqual(6, supplies.Count);
            for (int i = 0; i < supplies.Count; i++)
            {
                RpgWorld500xCampSupplyItemDef item = supplies[i];
                Assert.IsTrue(ids.Add(item.Id), item.Id);
                Assert.IsTrue(keys.Add(item.OwnedCountKey), item.OwnedCountKey);
                Assert.IsTrue(item.OwnedCountKey.StartsWith("rpg.return.world.supply.item.", StringComparison.Ordinal));
                Assert.Greater(item.SaltSilverCost, 0);
                Assert.Greater(item.MaxStock, 0);
            }
        }

        [Test]
        public void RegionalBountyProgressCannotUseAnotherRegionsCompletion()
        {
            foreach (RpgExpandedMapSpec source in RpgExpandedWorldScale.AllSpecs)
            {
                var summary = new RpgWorld500xMapCompletionSummary(
                    source.MapId,
                    visitedChunks: 120, totalChunks: 2814,
                    discoveredMarkers: 12, totalMarkers: 18,
                    lootedCaches: 8, totalCaches: 12,
                    unlockedShortcuts: 4, totalShortcuts: 4,
                    inspectedStorySpots: 4, totalStorySpots: 4);

                foreach (RpgExpandedMapSpec destination in RpgExpandedWorldScale.AllSpecs)
                {
                    foreach (var bounty in RpgWorld500xBountyAndSupplyCatalog.GetBounties(destination.MapId))
                    {
                        int progress = RpgWorld500xFieldBountyAndSupplyService.EvaluateProgressCount(bounty, summary);
                        if (source.MapId == destination.MapId)
                            Assert.GreaterOrEqual(progress, bounty.TargetCount, bounty.Id);
                        else
                            Assert.AreEqual(0, progress, bounty.Id);
                    }
                }
            }
        }

        [Test]
        public void BountiesClaimIdempotentlyAndCampSupplyExchangeEnforcesBalanceAndStock()
        {
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            var service = new RpgWorld500xFieldBountyAndSupplyService(
                k => store.TryGetValue(k, out int v) ? v : 0,
                (k, v) => store[k] = v);

            var summary = new RpgWorld500xMapCompletionSummary(
                RpgWorldMapId.Soundwell,
                visitedChunks: 120, totalChunks: 2814,
                discoveredMarkers: 6, totalMarkers: 18,
                lootedCaches: 4, totalCaches: 12,
                unlockedShortcuts: 1, totalShortcuts: 4,
                inspectedStorySpots: 2, totalStorySpots: 4);

            // Claims sw_b01 (40) + sw_b02 (50) = 90 salt silver; sw_b03 needs 2 shortcuts so stays unclaimed
            List<RpgWorld500xFieldBountyDef> firstClaim = service.ClaimCompletedBounties(summary);
            Assert.AreEqual(2, firstClaim.Count);
            Assert.AreEqual(90, service.SaltSilverBalance);

            // Duplicate claim grants nothing
            Assert.AreEqual(0, service.ClaimCompletedBounties(summary).Count);
            Assert.AreEqual(90, service.SaltSilverBalance);

            // Purchase 2 damp_cloth (25 * 2 = 50 -> remaining 40)
            Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, service.TryPurchaseSupply("damp_cloth", 2));
            Assert.AreEqual(40, service.SaltSilverBalance);
            Assert.AreEqual(2, service.GetOwnedSupplyCount("damp_cloth"));
            Assert.AreEqual(4, service.GetRemainingStock("damp_cloth"));

            // Purchase exceeding remaining balance fails cleanly
            Assert.AreEqual(RpgCampSupplyPurchaseStatus.InsufficientSaltSilver, service.TryPurchaseSupply("iron_clamps", 2));
            Assert.AreEqual(40, service.SaltSilverBalance);

            // Purchase exceeding max stock fails cleanly
            Assert.AreEqual(RpgCampSupplyPurchaseStatus.OutOfStock, service.TryPurchaseSupply("damp_cloth", 10));
            Assert.AreEqual(RpgCampSupplyPurchaseStatus.UnknownItem, service.TryPurchaseSupply("unknown_item", 1));
            Assert.AreEqual(RpgCampSupplyPurchaseStatus.InvalidQuantity, service.TryPurchaseSupply("gauze", 0));
        }

        [Test]
        public void BountyClaimsAcrossAllRegionsPayOnlyConfirmedFlagsAndRetryRejectedClaims()
        {
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                var bounties = RpgWorld500xBountyAndSupplyCatalog.GetBounties(spec.MapId);
                var rejected = bounties[0];
                bool reject = true;
                var service = new RpgWorld500xFieldBountyAndSupplyService(
                    k => store.TryGetValue(k, out int v) ? v : 0,
                    (k, v) =>
                    {
                        if (!reject || k != rejected.MakinomKey)
                            store[k] = v;
                    });
                var completed = new RpgWorld500xMapCompletionSummary(
                    spec.MapId,
                    visitedChunks: 200, totalChunks: 2814,
                    discoveredMarkers: 12, totalMarkers: 18,
                    lootedCaches: 8, totalCaches: 12,
                    unlockedShortcuts: 4, totalShortcuts: 4,
                    inspectedStorySpots: 4, totalStorySpots: 4);

                int total = service.BuildBountyBoardSummary(completed).ClaimableSaltSilver;
                Assert.AreEqual(2, service.ClaimCompletedBounties(completed).Count);
                Assert.IsFalse(service.IsBountyClaimed(rejected));
                Assert.AreEqual(total - rejected.SaltSilverReward, service.SaltSilverBalance);
                Assert.AreEqual(1, service.BuildBountyBoardSummary(completed).ClaimableCount);
                Assert.IsEmpty(service.ClaimCompletedBounties(completed));
                Assert.AreEqual(total - rejected.SaltSilverReward, service.SaltSilverBalance);

                reject = false;
                var retried = service.ClaimCompletedBounties(completed);
                Assert.AreEqual(1, retried.Count);
                Assert.AreEqual(rejected.Id, retried[0].Id);
                Assert.AreEqual(total, service.SaltSilverBalance);
                Assert.AreEqual(0, service.BuildBountyBoardSummary(completed).ClaimableCount);
                Assert.IsEmpty(service.ClaimCompletedBounties(completed));
                Assert.AreEqual(total, service.SaltSilverBalance);

                var readOnly = new RpgWorld500xFieldBountyAndSupplyService();
                Assert.IsEmpty(readOnly.ClaimCompletedBounties(completed));
                Assert.AreEqual(0, readOnly.SaltSilverBalance);
            }
        }

        [Test]
        public void AllFourRegions_BountyClaimsRequireConfirmedWalletCreditAndRetryCleanRejections()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                const string wallet = RpgWorld500xFieldBountyAndSupplyService.WalletSaltSilverKey;
                store[wallet] = 10;
                bool rejectWallet = true;
                bool partialWallet = false;
                bool rejectCompensation = false;
                var bounties = RpgWorld500xBountyAndSupplyCatalog.GetBounties(spec.MapId);
                var service = new RpgWorld500xFieldBountyAndSupplyService(
                    k => store.TryGetValue(k, out int v) ? v : 0,
                    (k, v) =>
                    {
                        if (k == wallet)
                        {
                            if (rejectWallet || (rejectCompensation && v == 10))
                                return;
                            if (partialWallet && v > 10)
                            {
                                store[k] = 11;
                                return;
                            }
                        }

                        store[k] = v;
                    });
                var completed = new RpgWorld500xMapCompletionSummary(
                    spec.MapId, visitedChunks: 200, totalChunks: 2814,
                    discoveredMarkers: 12, totalMarkers: 18,
                    lootedCaches: 8, totalCaches: 12,
                    unlockedShortcuts: 4, totalShortcuts: 4,
                    inspectedStorySpots: 4, totalStorySpots: 4);
                int total = service.BuildBountyBoardSummary(completed).ClaimableSaltSilver;

                Assert.IsEmpty(service.ClaimCompletedBounties(completed));
                Assert.AreEqual(10, service.SaltSilverBalance);
                Assert.AreEqual(3, service.BuildBountyBoardSummary(completed).ClaimableCount);

                rejectWallet = false;
                partialWallet = true;
                Assert.IsEmpty(service.ClaimCompletedBounties(completed));
                Assert.AreEqual(10, service.SaltSilverBalance);
                Assert.AreEqual(3, service.BuildBountyBoardSummary(completed).ClaimableCount);

                // If the partial credit itself cannot be undone, stop the batch
                // and keep its claim flag to prevent a second full reward.
                rejectCompensation = true;
                Assert.IsEmpty(service.ClaimCompletedBounties(completed));
                Assert.AreEqual(11, service.SaltSilverBalance);
                Assert.IsTrue(service.IsBountyClaimed(bounties[0]));
                Assert.IsFalse(service.IsBountyClaimed(bounties[1]));
                Assert.AreEqual(2, service.BuildBountyBoardSummary(completed).ClaimableCount);

                rejectCompensation = false;
                partialWallet = false;
                Assert.AreEqual(2, service.ClaimCompletedBounties(completed).Count);
                Assert.AreEqual(11 + total - bounties[0].SaltSilverReward, service.SaltSilverBalance);
                Assert.IsEmpty(service.ClaimCompletedBounties(completed));

                // A fresh store near the existing currency cap keeps saturation
                // semantics and never overflows on a confirmed reward.
                store.Clear();
                store[wallet] = int.MaxValue - 1;
                Assert.AreEqual(3, service.ClaimCompletedBounties(completed).Count);
                Assert.AreEqual(int.MaxValue, service.SaltSilverBalance);
                Assert.IsEmpty(service.ClaimCompletedBounties(completed));
            }
        }

        [Test]
        public void BountyClaimReentryAndStorageExceptionDoNotDuplicateOrBlockRetry()
        {
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            var completed = new RpgWorld500xMapCompletionSummary(
                RpgWorldMapId.Soundwell,
                visitedChunks: 120, totalChunks: 2814,
                discoveredMarkers: 6, totalMarkers: 18,
                lootedCaches: 0, totalCaches: 12,
                unlockedShortcuts: 0, totalShortcuts: 4,
                inspectedStorySpots: 0, totalStorySpots: 4);
            bool fail = true;
            bool reentered = false;
            RpgWorld500xFieldBountyAndSupplyService service = null;
            service = new RpgWorld500xFieldBountyAndSupplyService(
                k => store.TryGetValue(k, out int v) ? v : 0,
                (k, v) =>
                {
                    if (fail)
                        throw new InvalidOperationException("Storage unavailable");
                    if (!reentered)
                    {
                        reentered = true;
                        Assert.IsEmpty(service.ClaimCompletedBounties(completed));
                    }
                    store[k] = v;
                });

            Assert.Throws<InvalidOperationException>(() => service.ClaimCompletedBounties(completed));
            Assert.AreEqual(0, service.SaltSilverBalance);
            fail = false;
            Assert.AreEqual(1, service.ClaimCompletedBounties(completed).Count);
            Assert.IsTrue(reentered);
            Assert.AreEqual(40, service.SaltSilverBalance);
            Assert.IsEmpty(service.ClaimCompletedBounties(completed));
            Assert.AreEqual(40, service.SaltSilverBalance);
        }

        [Test]
        public void AllFourRegions_BountyClaimsRejectNestedInstancesAndAllowRetry()
        {
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                var completed = new RpgWorld500xMapCompletionSummary(
                    spec.MapId, visitedChunks: 200, totalChunks: 2814,
                    discoveredMarkers: 12, totalMarkers: 18,
                    lootedCaches: 8, totalCaches: 12,
                    unlockedShortcuts: 4, totalShortcuts: 4,
                    inspectedStorySpots: 4, totalStorySpots: 4);
                var otherRegion = spec.MapId == RpgWorldMapId.Soundwell
                    ? RpgWorldMapId.RedSaltHarbor : RpgWorldMapId.Soundwell;
                var later = new RpgWorld500xMapCompletionSummary(
                    otherRegion, visitedChunks: 200, totalChunks: 2814,
                    discoveredMarkers: 12, totalMarkers: 18,
                    lootedCaches: 8, totalCaches: 12,
                    unlockedShortcuts: 4, totalShortcuts: 4,
                    inspectedStorySpots: 4, totalStorySpots: 4);
                Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
                int secondaryReads = 0, secondaryWrites = 0, nestedChecks = 0;
                bool fail = true;
                bool probeNested = true;
                var secondary = new RpgWorld500xFieldBountyAndSupplyService(
                    k => { secondaryReads++; return read(k); },
                    (k, v) => { secondaryWrites++; store[k] = v; });
                int expected = secondary.BuildBountyBoardSummary(completed).ClaimableSaltSilver;
                int laterExpected = secondary.BuildBountyBoardSummary(later).ClaimableSaltSilver;
                Assert.Greater(expected, 0);
                Assert.Greater(laterExpected, 0);
                int baselineReads = secondaryReads;

                Action checkNested = () =>
                {
                    // Probe only while the primary claim is in flight. A later
                    // ordinary balance read must not start a new claim itself.
                    if (!probeNested) return;
                    nestedChecks++;
                    Assert.IsEmpty(secondary.ClaimCompletedBounties(completed));
                    Assert.IsEmpty(secondary.ClaimCompletedBounties(later));
                };
                var primary = new RpgWorld500xFieldBountyAndSupplyService(
                    k => { checkNested(); return read(k); },
                    (k, v) =>
                    {
                        checkNested();
                        if (fail) throw new InvalidOperationException("Storage unavailable");
                        store[k] = v;
                    });
                Assert.Throws<InvalidOperationException>(() => primary.ClaimCompletedBounties(completed));
                Assert.IsEmpty(store);
                Assert.AreEqual(baselineReads, secondaryReads);
                Assert.AreEqual(0, secondaryWrites);

                fail = false;
                Assert.AreEqual(3, primary.ClaimCompletedBounties(completed).Count);
                Assert.Greater(nestedChecks, 0);
                Assert.AreEqual(baselineReads, secondaryReads);
                Assert.AreEqual(0, secondaryWrites);
                probeNested = false;
                Assert.AreEqual(expected, primary.SaltSilverBalance);
                Assert.IsEmpty(secondary.ClaimCompletedBounties(completed));
                Assert.AreEqual(0, secondaryWrites);

                // A later independent regional claim remains legitimate.
                Assert.AreEqual(3, secondary.ClaimCompletedBounties(later).Count);
                Assert.AreEqual(expected + laterExpected, secondary.SaltSilverBalance);
                Assert.IsEmpty(primary.ClaimCompletedBounties(later));
                Assert.AreEqual(expected + laterExpected, primary.SaltSilverBalance);
            }
        }

        [Test]
        public void ExtremeQuantityAndWalletCreditNeverOverflowSavedCurrencyOrInventory()
        {
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            var service = new RpgWorld500xFieldBountyAndSupplyService(
                k => store.TryGetValue(k, out int v) ? v : 0,
                (k, v) => store[k] = v);

            service.AddSaltSilver(int.MaxValue);
            Assert.AreEqual(int.MaxValue, service.SaltSilverBalance);
            Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded,
                service.TryPurchaseSupply("gauze", 2));
            int balanceBeforeInvalidPurchase = service.SaltSilverBalance;

            Assert.AreEqual(RpgCampSupplyPurchaseStatus.OutOfStock,
                service.TryPurchaseSupply("gauze", int.MaxValue),
                "An overflowing quantity must never credit currency or corrupt stock.");
            Assert.AreEqual(balanceBeforeInvalidPurchase, service.SaltSilverBalance);
            Assert.AreEqual(2, service.GetOwnedSupplyCount("gauze"));

            service.AddSaltSilver(100);
            Assert.AreEqual(int.MaxValue, service.SaltSilverBalance,
                "A reward near the int limit must saturate, not wrap negative.");
        }

        [Test]
        public void BuildBountyBoardSummary_PreviewsClaimableAndRemainingRewardsWithoutMutatingState()
        {
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            var service = new RpgWorld500xFieldBountyAndSupplyService(
                k => store.TryGetValue(k, out int v) ? v : 0,
                (k, v) => store[k] = v);

            var initialProgress = new RpgWorld500xMapCompletionSummary(
                RpgWorldMapId.Soundwell,
                visitedChunks: 10, totalChunks: 2814,
                discoveredMarkers: 2, totalMarkers: 18,
                lootedCaches: 1, totalCaches: 12,
                unlockedShortcuts: 0, totalShortcuts: 4,
                inspectedStorySpots: 0, totalStorySpots: 4);

            RpgWorld500xBountyBoardSummary before = service.BuildBountyBoardSummary(initialProgress);
            Assert.AreEqual(RpgWorldMapId.Soundwell, before.MapId);
            Assert.AreEqual(3, before.TotalBounties);
            Assert.AreEqual(0, before.ClaimedCount);
            Assert.AreEqual(0, before.ClaimableCount);
            Assert.AreEqual(0, before.ClaimableSaltSilver);
            Assert.AreEqual(150, before.RemainingSaltSilver);
            StringAssert.Contains("待完成 3 项", before.SummaryZh);

            var readyProgress = new RpgWorld500xMapCompletionSummary(
                RpgWorldMapId.Soundwell,
                visitedChunks: 120, totalChunks: 2814,
                discoveredMarkers: 6, totalMarkers: 18,
                lootedCaches: 4, totalCaches: 12,
                unlockedShortcuts: 1, totalShortcuts: 4,
                inspectedStorySpots: 2, totalStorySpots: 4);

            RpgWorld500xBountyBoardSummary claimable = service.BuildBountyBoardSummary(readyProgress);
            Assert.AreEqual(0, claimable.ClaimedCount);
            Assert.AreEqual(2, claimable.ClaimableCount);
            Assert.AreEqual(90, claimable.ClaimableSaltSilver);
            Assert.AreEqual(150, claimable.RemainingSaltSilver);
            StringAssert.Contains("可领 2 项（+90 盐银）", claimable.SummaryZh);
            // Strictly read-only: wallet and flags remain untouched.
            Assert.AreEqual(0, service.SaltSilverBalance);
            Assert.AreEqual(0, store.Count);

            service.ClaimCompletedBounties(readyProgress);
            RpgWorld500xBountyBoardSummary afterPartialClaim = service.BuildBountyBoardSummary(readyProgress);
            Assert.AreEqual(2, afterPartialClaim.ClaimedCount);
            Assert.AreEqual(0, afterPartialClaim.ClaimableCount);
            Assert.AreEqual(0, afterPartialClaim.ClaimableSaltSilver);
            Assert.AreEqual(60, afterPartialClaim.RemainingSaltSilver);
            StringAssert.Contains("已领 2/3", afterPartialClaim.SummaryZh);
            StringAssert.Contains("待完成 1 项", afterPartialClaim.SummaryZh);

            var completedProgress = new RpgWorld500xMapCompletionSummary(
                RpgWorldMapId.Soundwell,
                visitedChunks: 200, totalChunks: 2814,
                discoveredMarkers: 6, totalMarkers: 18,
                lootedCaches: 4, totalCaches: 12,
                unlockedShortcuts: 2, totalShortcuts: 4,
                inspectedStorySpots: 2, totalStorySpots: 4);

            service.ClaimCompletedBounties(completedProgress);
            RpgWorld500xBountyBoardSummary cleared = service.BuildBountyBoardSummary(completedProgress);
            Assert.AreEqual(3, cleared.ClaimedCount);
            Assert.AreEqual(0, cleared.ClaimableCount);
            Assert.AreEqual(0, cleared.RemainingSaltSilver);
            StringAssert.Contains("本境悬赏已全部结清", cleared.SummaryZh);
        }

        [Test]
        public void GetMaxAffordableQuantity_CapsByWalletBalanceAndRemainingStock()
        {
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            var service = new RpgWorld500xFieldBountyAndSupplyService(
                k => store.TryGetValue(k, out int v) ? v : 0,
                (k, v) => store[k] = v);

            Assert.AreEqual(0, service.GetMaxAffordableQuantity(null));
            Assert.AreEqual(0, service.GetMaxAffordableQuantity(""));
            Assert.AreEqual(0, service.GetMaxAffordableQuantity("unknown_item"));
            Assert.AreEqual(0, service.GetMaxAffordableQuantity("gauze"));

            service.AddSaltSilver(40);
            Assert.AreEqual(2, service.GetMaxAffordableQuantity("gauze"));       // 40 / 18 = 2 (< 10 stock)
            Assert.AreEqual(2, service.GetMaxAffordableQuantity("rations"));     // 40 / 15 = 2 (< 12 stock)
            Assert.AreEqual(1, service.GetMaxAffordableQuantity("iron_clamps")); // 40 / 35 = 1 (< 4 stock)

            service.AddSaltSilver(int.MaxValue);
            Assert.AreEqual(4, service.GetMaxAffordableQuantity("iron_clamps")); // capped at maxStock 4
            Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, service.TryPurchaseSupply("iron_clamps", 3));
            Assert.AreEqual(1, service.GetMaxAffordableQuantity("iron_clamps"));
            Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, service.TryPurchaseSupply("iron_clamps", 1));
            Assert.AreEqual(0, service.GetMaxAffordableQuantity("iron_clamps"));
        }
    }
}