using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;

namespace Rpg.Tests.Editor
{
    [TestFixture]
    public sealed class RpgMapFourRegionRewardSettlementReentrancyE2ETests
    {
        [Test]
        public void AllFourRegions_BountyClaimReentryAndRejectedWrite_NeverDoublePayAndRetryCleanly()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count, "Expected exactly 4 regions at world-map scale.");

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                var bounties = RpgMapBountyAndSupplyCatalog.GetBounties(spec.MapId);
                Assert.Greater(bounties.Count, 1, $"Region {spec.MapId} should define multiple bounties.");

                RpgMapFieldBountyDef blocked = bounties[0];
                bool blockFirst = true;
                bool reentered = false;
                RpgMapFieldBountyAndSupplyService service = null;

                var completed = new RpgMapCompletionSummary(
                    spec.MapId,
                    visitedChunks: 200, totalChunks: 2814,
                    discoveredMarkers: 12, totalMarkers: 18,
                    lootedCaches: 8, totalCaches: 12,
                    unlockedShortcuts: 4, totalShortcuts: 4,
                    inspectedStorySpots: 4, totalStorySpots: 4);

                service = new RpgMapFieldBountyAndSupplyService(
                    k => store.TryGetValue(k, out int v) ? v : 0,
                    (k, v) =>
                    {
                        if (!reentered)
                        {
                            reentered = true;
                            Assert.AreEqual(0, service.ClaimCompletedBounties(completed).Count,
                                $"Synchronous reentry during bounty write must return empty in {spec.MapId}.");
                        }

                        if (blockFirst && k == blocked.MakinomKey)
                        {
                            return;
                        }

                        store[k] = v;
                    });

                int fullSilver = service.BuildBountyBoardSummary(completed).ClaimableSaltSilver;
                List<RpgMapFieldBountyDef> firstPass = service.ClaimCompletedBounties(completed);
                Assert.IsTrue(reentered);
                Assert.AreEqual(bounties.Count - 1, firstPass.Count);
                Assert.IsFalse(service.IsBountyClaimed(blocked));
                Assert.AreEqual(fullSilver - blocked.SaltSilverReward, service.SaltSilverBalance);

                blockFirst = false;
                List<RpgMapFieldBountyDef> retryPass = service.ClaimCompletedBounties(completed);
                Assert.AreEqual(1, retryPass.Count);
                Assert.AreEqual(blocked.Id, retryPass[0].Id);
                Assert.AreEqual(fullSilver, service.SaltSilverBalance);
                Assert.AreEqual(0, service.ClaimCompletedBounties(completed).Count);
            }
        }

        [Test]
        public void AllFourRegions_ExpeditionMilestoneReentryAndExceptionRecovery_SettleOnceWithoutLeakingLock()
        {
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
            {
                var caches = RpgMapContentCatalog.GetCaches(spec.MapId);
                for (int i = 0; i < Math.Min(3, caches.Count); i++)
                {
                    store[caches[i].MakinomKey] = 1;
                }
            }

            bool failWrite = true;
            bool reenteredCallback = false;
            int unlockedCallbacks = 0;
            RpgMapExpeditionMilestoneService service = null;

            service = new RpgMapExpeditionMilestoneService(
                k => store.TryGetValue(k, out int v) ? v : 0,
                (k, v) =>
                {
                    if (failWrite)
                    {
                        throw new InvalidOperationException("Transient storage failure");
                    }

                    store[k] = v;
                },
                milestone =>
                {
                    unlockedCallbacks++;
                    if (!reenteredCallback)
                    {
                        reenteredCallback = true;
                        Assert.AreEqual(0, service.EvaluateAndClaimAll(out _).Count);
                    }
                });

            Assert.Throws<InvalidOperationException>(() => service.EvaluateAndClaimAll(out _));
            Assert.AreEqual(0, unlockedCallbacks);

            failWrite = false;
            List<RpgMapExpeditionMilestoneDef> claimed = service.EvaluateAndClaimAll(out RpgMapCrossMapProgressSnapshot progress);
            Assert.GreaterOrEqual(progress.LootedCaches, 10);
            Assert.GreaterOrEqual(claimed.Count, 1);
            Assert.IsTrue(reenteredCallback);
            Assert.AreEqual(claimed.Count, unlockedCallbacks);
            Assert.AreEqual(0, service.EvaluateAndClaimAll(out _).Count);
            Assert.AreEqual(claimed.Count, unlockedCallbacks);
        }
    }
}
