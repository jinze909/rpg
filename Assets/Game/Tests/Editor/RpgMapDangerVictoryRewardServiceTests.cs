using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapDangerVictoryRewardServiceTests
    {
        [Test]
        public void ComputeReward_ScalesByFirstClearAndLockBreakMasteryWithSafeKeys()
        {
            RpgMapLayout soundwell = RpgMapLayout.Build(RpgWorldMapId.Soundwell);
            var codex = new RpgMapThreatCodexService();
            List<RpgMapDangerZoneDossier> dossiers = codex.BuildMapDossiers(soundwell);
            Assert.Greater(dossiers.Count, 0);

            string markerId = dossiers[0].MarkerId;
            string clearKey = RpgMapDangerVictoryRewardService.FirstClearKey(markerId);
            Assert.IsTrue(RpgMapEnrichedContentAuditor.IsSafeWorldKey(clearKey), clearKey);

            RpgMapDangerVictoryReward firstNormal =
                RpgMapDangerVictoryRewardService.ComputeReward(RpgWorldMapId.Soundwell, markerId, lockBreakAchieved: false, isFirstClear: true);
            RpgMapDangerVictoryReward firstLockBreak =
                RpgMapDangerVictoryRewardService.ComputeReward(RpgWorldMapId.Soundwell, markerId, lockBreakAchieved: true, isFirstClear: true);
            RpgMapDangerVictoryReward repeatNormal =
                RpgMapDangerVictoryRewardService.ComputeReward(RpgWorldMapId.Soundwell, markerId, lockBreakAchieved: false, isFirstClear: false);

            Assert.Greater(firstLockBreak.SaltSilverReward, firstNormal.SaltSilverReward);
            Assert.Greater(firstLockBreak.ReputationGain, firstNormal.ReputationGain);
            Assert.Greater(firstNormal.SaltSilverReward, repeatNormal.SaltSilverReward);
            Assert.AreEqual(1, firstNormal.BonusSupplyQuantity);
            Assert.AreEqual(0, repeatNormal.BonusSupplyQuantity);
            Assert.IsTrue(firstLockBreak.SummaryBannerZh.Contains("破锁精通"));
        }

        [Test]
        public void PreviewVictoryRewardAndRemainingFirstClearSummary_AreReadOnlyAndTrackClears()
        {
            RpgMapLayout soundwell = RpgMapLayout.Build(RpgWorldMapId.Soundwell);
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;

            RpgMapFirstClearSummary initial =
                RpgMapDangerVictoryRewardService.SummarizeRemainingFirstClearRewards(soundwell, read);
            Assert.AreEqual(RpgWorldMapId.Soundwell, initial.MapId);
            Assert.Greater(initial.TotalDangerZones, 0);
            Assert.AreEqual(0, initial.ClearedDangerZones);
            Assert.AreEqual(initial.TotalDangerZones, initial.RemainingDangerZones);
            Assert.Greater(initial.RemainingLockBreakSaltSilver, initial.RemainingStandardSaltSilver);
            Assert.Greater(initial.RemainingLockBreakReputation, initial.RemainingStandardReputation);
            Assert.That(initial.SummaryZh, Does.Contain("【首破悬赏余量】"));

            var dangerIds = new List<string>();
            for (int i = 0; i < soundwell.Markers.Count; i++)
            {
                if (soundwell.Markers[i].Category == RpgMapMarkerCategory.DangerZone)
                {
                    dangerIds.Add(soundwell.Markers[i].Id);
                }
            }

            string firstId = dangerIds[0];
            Assert.IsFalse(RpgMapDangerVictoryRewardService.IsFirstClearCompleted(firstId, read));
            RpgMapDangerVictoryReward beforePreview =
                RpgMapDangerVictoryRewardService.PreviewVictoryReward(RpgWorldMapId.Soundwell, firstId, lockBreakAchieved: false, read);
            Assert.IsTrue(beforePreview.IsFirstClear);
            Assert.AreEqual(0, store.Count);

            // Mark first DangerZone cleared and verify preview & remaining summary update accurately.
            store[RpgMapDangerVictoryRewardService.FirstClearKey(firstId)] = 1;
            Assert.IsTrue(RpgMapDangerVictoryRewardService.IsFirstClearCompleted(firstId, read));
            RpgMapDangerVictoryReward afterPreview =
                RpgMapDangerVictoryRewardService.PreviewVictoryReward(RpgWorldMapId.Soundwell, firstId, lockBreakAchieved: false, read);
            Assert.IsFalse(afterPreview.IsFirstClear);
            Assert.Less(afterPreview.SaltSilverReward, beforePreview.SaltSilverReward);

            RpgMapFirstClearSummary afterOne =
                RpgMapDangerVictoryRewardService.SummarizeRemainingFirstClearRewards(soundwell, read);
            Assert.AreEqual(1, afterOne.ClearedDangerZones);
            Assert.AreEqual(initial.TotalDangerZones - 1, afterOne.RemainingDangerZones);
            Assert.AreEqual(initial.RemainingStandardSaltSilver - beforePreview.SaltSilverReward, afterOne.RemainingStandardSaltSilver);

            // Clear all DangerZones -> remaining drops to zero with completed banner.
            for (int i = 0; i < dangerIds.Count; i++)
            {
                store[RpgMapDangerVictoryRewardService.FirstClearKey(dangerIds[i])] = 1;
            }

            RpgMapFirstClearSummary allCleared =
                RpgMapDangerVictoryRewardService.SummarizeRemainingFirstClearRewards(soundwell, read);
            Assert.AreEqual(0, allCleared.RemainingDangerZones);
            Assert.AreEqual(0, allCleared.RemainingStandardSaltSilver);
            Assert.AreEqual(0, allCleared.RemainingLockBreakSaltSilver);
            Assert.That(allCleared.SummaryZh, Does.Contain("已全部完成首破"));
        }

        [Test]
        public void AllFourRegions_GrantVictoryRejectsUnknownNonDangerAndForeignMarkers()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);
            for (int i = 0; i < specs.Count; i++)
            {
                RpgWorldMapId mapId = specs[i].MapId;
                RpgWorldMapId foreignMapId = specs[(i + 1) % specs.Count].MapId;
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
                Action<string, int> write = (k, v) => store[k] = v;

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: mapId, overrideTileSlices: new Sprite[] { null }))
                {
                    var facade = boot.Driver.Facade;
                    var campHaven = new RpgMapCampHavenService(read, write);
                    string validId = null;
                    string nonDangerId = null;
                    string foreignId = null;
                    foreach (var marker in facade.Session.Host.Layout.Markers)
                    {
                        if (marker.Category == RpgMapMarkerCategory.DangerZone)
                            validId = marker.Id;
                        else
                            nonDangerId = marker.Id;
                    }
                    foreach (var marker in RpgMapLayout.Build(foreignMapId).Markers)
                        if (marker.Category == RpgMapMarkerCategory.DangerZone)
                            foreignId = marker.Id;
                    Assert.IsNotEmpty(validId, mapId.ToString());
                    Assert.IsNotEmpty(nonDangerId, mapId.ToString());
                    Assert.IsNotEmpty(foreignId, foreignMapId.ToString());

                    var shop = facade.BountyAndSupply;
                    int balance = shop.SaltSilverBalance;
                    var originalStock = new Dictionary<string, int>();
                    foreach (var item in RpgMapBountyAndSupplyCatalog.GetCampSupplies())
                        originalStock[item.Id] = shop.GetOwnedSupplyCount(item.Id);

                    void AssertRejected(RpgWorldMapId targetMap, string id)
                    {
                        var result = RpgMapDangerVictoryRewardService.GrantVictoryReward(
                            boot, campHaven, targetMap, id, true, read, write);
                        Assert.IsFalse(result.IsFirstClear);
                        Assert.AreEqual(0, result.SaltSilverReward);
                        Assert.AreEqual(0, result.ReputationGain);
                        Assert.AreEqual(0, result.BonusSupplyQuantity);
                        StringAssert.Contains("未发放奖励", result.SummaryBannerZh);
                        Assert.AreEqual(balance, shop.SaltSilverBalance);
                        Assert.IsEmpty(store);
                        foreach (var pair in originalStock)
                            Assert.AreEqual(pair.Value, shop.GetOwnedSupplyCount(pair.Key));
                    }

                    AssertRejected(mapId, null);
                    AssertRejected(mapId, "not_a_real_danger_zone");
                    AssertRejected(mapId, nonDangerId);
                    AssertRejected(mapId, foreignId);
                    AssertRejected(foreignMapId, foreignId);

                    var valid = RpgMapDangerVictoryRewardService.GrantVictoryReward(
                        boot, campHaven, mapId, validId, true, read, write);
                    Assert.IsTrue(valid.IsFirstClear);
                    Assert.Greater(valid.SaltSilverReward, 0);
                    Assert.AreEqual(balance + valid.SaltSilverReward, shop.SaltSilverBalance);
                    Assert.AreEqual(valid.ReputationGain, campHaven.Reputation.GetPoints(mapId));
                    Assert.AreEqual(1, read(RpgMapDangerVictoryRewardService.FirstClearKey(validId)));
                }
            }
        }

        [Test]
        public void AllFourRegions_VictoryRequiresConfirmedFirstClearBeforeRewardAndAllowsRetry()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                {
                    string markerId = null;
                    foreach (var marker in boot.Driver.Facade.Session.Host.Layout.Markers)
                    {
                        if (marker.Category == RpgMapMarkerCategory.DangerZone)
                        {
                            markerId = marker.Id;
                            break;
                        }
                    }
                    Assert.IsNotEmpty(markerId);
                    string clearKey = RpgMapDangerVictoryRewardService.FirstClearKey(markerId);
                    var facts = new Dictionary<string, int>(StringComparer.Ordinal);
                    Func<string, int> read = k => facts.TryGetValue(k, out int v) ? v : 0;
                    bool rejectClear = true;
                    int clearAttempts = 0;
                    Action<string, int> write = (k, v) =>
                    {
                        if (k == clearKey)
                        {
                            clearAttempts++;
                            if (rejectClear) return;
                        }
                        facts[k] = v;
                    };
                    var camp = new RpgMapCampHavenService(read, write);
                    var shop = boot.Driver.Facade.BountyAndSupply;
                    int balance = shop.SaltSilverBalance;
                    var stock = new Dictionary<string, int>();
                    foreach (var item in RpgMapBountyAndSupplyCatalog.GetCampSupplies())
                        stock[item.Id] = shop.GetOwnedSupplyCount(item.Id);

                    for (int attempt = 0; attempt < 2; attempt++)
                    {
                        var rejected = RpgMapDangerVictoryRewardService.GrantVictoryReward(
                            boot, camp, spec.MapId, markerId, true, read, write);
                        Assert.IsFalse(rejected.IsFirstClear);
                        Assert.AreEqual(0, rejected.SaltSilverReward);
                        Assert.AreEqual(0, rejected.ReputationGain);
                        Assert.AreEqual(0, rejected.BonusSupplyQuantity);
                        StringAssert.Contains("首破记录未确认", rejected.SummaryBannerZh);
                        Assert.AreEqual(balance, shop.SaltSilverBalance);
                        Assert.AreEqual(0, camp.Reputation.GetPoints(spec.MapId));
                        Assert.IsEmpty(facts);
                        foreach (var pair in stock)
                            Assert.AreEqual(pair.Value, shop.GetOwnedSupplyCount(pair.Key));
                    }
                    Assert.AreEqual(2, clearAttempts);
                    Assert.IsTrue(RpgMapDangerVictoryRewardService.PreviewVictoryReward(
                        spec.MapId, markerId, true, read).IsFirstClear);

                    rejectClear = false;
                    var first = RpgMapDangerVictoryRewardService.GrantVictoryReward(
                        boot, camp, spec.MapId, markerId, false, read, write);
                    Assert.IsTrue(first.IsFirstClear);
                    Assert.AreEqual(1, read(clearKey));
                    Assert.AreEqual(balance + first.SaltSilverReward, shop.SaltSilverBalance);
                    Assert.AreEqual(first.ReputationGain, camp.Reputation.GetPoints(spec.MapId));
                    Assert.AreEqual(3, clearAttempts);
                    var repeat = RpgMapDangerVictoryRewardService.GrantVictoryReward(
                        boot, camp, spec.MapId, markerId, false, read, write);
                    Assert.IsFalse(repeat.IsFirstClear);
                    Assert.AreEqual(3, clearAttempts);
                    Assert.Less(repeat.SaltSilverReward, first.SaltSilverReward);
                    Assert.AreEqual(balance + first.SaltSilverReward + repeat.SaltSilverReward,
                        shop.SaltSilverBalance);
                    Assert.AreEqual(first.ReputationGain + repeat.ReputationGain,
                        camp.Reputation.GetPoints(spec.MapId));
                }
            }
        }

        [Test]
        public void AllFourRegions_VictoryRejectsNestedSettlementAndAllowsLaterVictory()
        {
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                {
                    string markerId = null;
                    foreach (var marker in boot.Driver.Facade.Session.Host.Layout.Markers)
                    {
                        if (marker.Category == RpgMapMarkerCategory.DangerZone)
                        {
                            markerId = marker.Id;
                            break;
                        }
                    }
                    Assert.IsNotEmpty(markerId);
                    string clearKey = RpgMapDangerVictoryRewardService.FirstClearKey(markerId);
                    var facts = new Dictionary<string, int>(StringComparer.Ordinal);
                    Func<string, int> read = k => facts.TryGetValue(k, out int v) ? v : 0;
                    Action<string, int> write = (k, v) => facts[k] = v;
                    var camp = new RpgMapCampHavenService(read, write);
                    var shop = boot.Driver.Facade.BountyAndSupply;
                    int balance = shop.SaltSilverBalance;
                    int nestedAttempts = 0, clearWrites = 0;
                    bool failWrite = true, readAttempted = false;

                    Action attemptNested = () =>
                    {
                        nestedAttempts++;
                        var nested = RpgMapDangerVictoryRewardService.GrantVictoryReward(
                            boot, camp, spec.MapId, markerId, true, read, write);
                        Assert.IsFalse(nested.IsFirstClear);
                        Assert.AreEqual(0, nested.SaltSilverReward);
                        Assert.AreEqual(0, nested.ReputationGain);
                        Assert.AreEqual(0, nested.BonusSupplyQuantity);
                        StringAssert.Contains("未重复发放", nested.SummaryBannerZh);
                    };
                    Func<string, int> guardedRead = k =>
                    {
                        if (k == clearKey && !readAttempted)
                        {
                            readAttempted = true;
                            attemptNested();
                        }
                        return read(k);
                    };
                    Action<string, int> guardedWrite = (k, v) =>
                    {
                        if (k == clearKey)
                        {
                            attemptNested();
                            if (failWrite)
                                throw new InvalidOperationException("Storage unavailable");
                            clearWrites++;
                        }
                        write(k, v);
                    };

                    Assert.Throws<InvalidOperationException>(() =>
                        RpgMapDangerVictoryRewardService.GrantVictoryReward(
                            boot, camp, spec.MapId, markerId, false, guardedRead, guardedWrite));
                    Assert.AreEqual(2, nestedAttempts);
                    Assert.AreEqual(0, clearWrites);
                    Assert.AreEqual(0, read(clearKey));
                    Assert.AreEqual(balance, shop.SaltSilverBalance);
                    Assert.AreEqual(0, camp.Reputation.GetPoints(spec.MapId));

                    failWrite = false;
                    var first = RpgMapDangerVictoryRewardService.GrantVictoryReward(
                        boot, camp, spec.MapId, markerId, false, guardedRead, guardedWrite);
                    Assert.IsTrue(first.IsFirstClear);
                    Assert.AreEqual(3, nestedAttempts);
                    Assert.AreEqual(1, clearWrites);
                    Assert.AreEqual(balance + first.SaltSilverReward, shop.SaltSilverBalance);
                    Assert.AreEqual(first.ReputationGain, camp.Reputation.GetPoints(spec.MapId));

                    // A later real encounter still grants the normal repeat reward.
                    var repeat = RpgMapDangerVictoryRewardService.GrantVictoryReward(
                        boot, camp, spec.MapId, markerId, false, read, write);
                    Assert.IsFalse(repeat.IsFirstClear);
                    Assert.Greater(repeat.SaltSilverReward, 0);
                    Assert.Less(repeat.SaltSilverReward, first.SaltSilverReward);
                    Assert.AreEqual(balance + first.SaltSilverReward + repeat.SaltSilverReward,
                        shop.SaltSilverBalance);
                    Assert.AreEqual(first.ReputationGain + repeat.ReputationGain,
                        camp.Reputation.GetPoints(spec.MapId));
                }
            }
        }

        [Test]
        public void AllFourRegions_VictoryLootReportsActualInventoryCreditAtStockLimit()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                {
                    string markerId = null;
                    foreach (var marker in boot.Driver.Facade.Session.Host.Layout.Markers)
                        if (marker.Category == RpgMapMarkerCategory.DangerZone)
                        {
                            markerId = marker.Id;
                            break;
                        }
                    Assert.IsNotEmpty(markerId, spec.MapId.ToString());
                    var shop = boot.Driver.Facade.BountyAndSupply;
                    var preview = RpgMapDangerVictoryRewardService.PreviewVictoryReward(
                        spec.MapId, markerId, true);
                    Assert.AreEqual(1, preview.BonusSupplyQuantity);
                    int maxStock = 0;
                    int cost = 0;
                    foreach (var item in RpgMapBountyAndSupplyCatalog.GetCampSupplies())
                        if (item.Id == preview.BonusSupplyId)
                        {
                            maxStock = item.MaxStock;
                            cost = item.SaltSilverCost;
                        }
                    Assert.Greater(maxStock, 0, spec.MapId.ToString());
                    Assert.Less(shop.GetOwnedSupplyCount(preview.BonusSupplyId), maxStock);
                    int beforeStock = shop.GetOwnedSupplyCount(preview.BonusSupplyId);

                    var first = RpgMapDangerVictoryRewardService.GrantVictoryReward(
                        boot, null, spec.MapId, markerId, true);
                    Assert.IsTrue(first.IsFirstClear);
                    Assert.AreEqual(1, first.BonusSupplyQuantity);
                    Assert.AreEqual(preview.BonusSupplyId, first.BonusSupplyId);
                    Assert.AreEqual(beforeStock + 1, shop.GetOwnedSupplyCount(preview.BonusSupplyId));
                    StringAssert.Contains("｜缴获", first.SummaryBannerZh);

                    int remaining = maxStock - shop.GetOwnedSupplyCount(preview.BonusSupplyId);
                    if (remaining > 0)
                    {
                        shop.AddSaltSilver(cost * remaining);
                        Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded,
                            shop.TryPurchaseSupply(preview.BonusSupplyId, remaining));
                    }
                    int wallet = shop.SaltSilverBalance;
                    var capped = RpgMapDangerVictoryRewardService.GrantVictoryReward(
                        boot, null, spec.MapId, markerId, true);
                    Assert.IsFalse(capped.IsFirstClear);
                    Assert.AreEqual(0, capped.BonusSupplyQuantity);
                    Assert.IsEmpty(capped.BonusSupplyId);
                    Assert.IsEmpty(capped.BonusSupplyNameZh);
                    Assert.AreEqual(maxStock, shop.GetOwnedSupplyCount(preview.BonusSupplyId));
                    Assert.AreEqual(wallet + capped.SaltSilverReward, shop.SaltSilverBalance);
                    StringAssert.Contains("补给已达持有上限", capped.SummaryBannerZh);
                    StringAssert.DoesNotContain("｜缴获", capped.SummaryBannerZh);
                }
            }
        }

        [Test]
        public void GrantVictoryReward_CreditsSilverReputationMarksFirstClearAndRespectsRepeatScaling()
        {
            var metaStore = new Dictionary<string, int>(StringComparer.Ordinal);
            Func<string, int> read = k => metaStore.TryGetValue(k, out int v) ? v : 0;
            Action<string, int> write = (k, v) => metaStore[k] = v;

            using (var boot = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.RedSaltHarbor,
                overrideTileSlices: new Sprite[] { null }))
            {
                var campHaven = new RpgMapCampHavenService(read, write);
                List<RpgMapDangerZoneDossier> dossiers =
                    boot.Driver.Facade.ThreatCodex.BuildMapDossiers(boot.Driver.Facade.Session.Host.Layout);
                string markerId = dossiers[0].MarkerId;

                RpgMapDangerVictoryReward first = RpgMapDangerVictoryRewardService.GrantVictoryReward(
                    boot, campHaven, RpgWorldMapId.RedSaltHarbor, markerId, lockBreakAchieved: true, read, write);

                Assert.IsTrue(first.IsFirstClear);
                Assert.AreEqual(first.SaltSilverReward, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                Assert.AreEqual(first.ReputationGain, campHaven.Reputation.GetPoints(RpgWorldMapId.RedSaltHarbor));
                Assert.AreEqual(1, metaStore[RpgMapDangerVictoryRewardService.FirstClearKey(markerId)]);

                // Second clear on same DangerZone is flagged as repeat clear with reduced silver.
                RpgMapDangerVictoryReward repeat = RpgMapDangerVictoryRewardService.GrantVictoryReward(
                    boot, campHaven, RpgWorldMapId.RedSaltHarbor, markerId, lockBreakAchieved: false, read, write);

                Assert.IsFalse(repeat.IsFirstClear);
                Assert.Less(repeat.SaltSilverReward, first.SaltSilverReward);
                Assert.AreEqual(first.SaltSilverReward + repeat.SaltSilverReward,
                    boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
            }
        }
    }
}
