using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xCampfireJournalDigestTests
    {
        [Test]
        public void AllFourRegions_CampfireDigestDistinguishesOptionalGearFromCompletePreparation()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                using (var boot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: spec.MapId,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    var facade = boot.Driver.Facade;
                    foreach (var region in RpgExpandedWorldScale.AllSpecs)
                        facade.Atmosphere.SetWeather(region.MapId, RpgWorld500xWeatherKind.Clear);
                    var shop = facade.BountyAndSupply;
                    shop.AddSaltSilver(400);
                    foreach (string id in new[] { "gauze", "rations", "rations", "iron_clamps" })
                        Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply(id, 1), id);

                    int balance = shop.SaltSilverBalance;
                    var before = new Dictionary<string, int>(StringComparer.Ordinal);
                    foreach (var fact in boot.Store)
                        before.Add(fact.Key, fact.Value);
                    var plan = RpgWorld500xCampProvisioningService.BuildProvisioningPlan(boot, spec.MapId);
                    Assert.IsEmpty(plan.Lines);
                    Assert.AreEqual(0, plan.TotalRequiredSaltSilver);
                    Assert.IsFalse(plan.ReadinessBefore.HasVisibilityPrep);
                    Assert.IsFalse(plan.ReadinessBefore.HasStealthOrFlarePrep);
                    var optional = RpgWorld500xCampfireJournalDigestService.BuildDigest(boot);
                    Assert.AreEqual(plan.ReadinessBefore.Score, optional.ReadinessScore);
                    StringAssert.Contains("当前天时无需补购，仍可选备辅助物资", optional.FormattedDigestZh);
                    StringAssert.DoesNotContain("行囊已齐备", optional.FormattedDigestZh);
                    Assert.AreEqual(balance, shop.SaltSilverBalance);
                    CollectionAssert.AreEquivalent(before, boot.Store);

                    foreach (string id in new[] { "lamp_oil", "flare" })
                        Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply(id, 1), id);
                    balance = shop.SaltSilverBalance;
                    before.Clear();
                    foreach (var fact in boot.Store)
                        before.Add(fact.Key, fact.Value);
                    plan = RpgWorld500xCampProvisioningService.BuildProvisioningPlan(boot, spec.MapId);
                    Assert.IsEmpty(plan.Lines);
                    Assert.IsTrue(plan.ReadinessBefore.HasHealingStock);
                    Assert.IsTrue(plan.ReadinessBefore.HasVisibilityPrep);
                    Assert.IsTrue(plan.ReadinessBefore.HasStealthOrFlarePrep);
                    Assert.IsTrue(plan.ReadinessBefore.HasShortcutTools);
                    var stocked = RpgWorld500xCampfireJournalDigestService.BuildDigest(boot);
                    StringAssert.Contains("行囊已齐备", stocked.FormattedDigestZh);
                    StringAssert.DoesNotContain("仍可选备辅助物资", stocked.FormattedDigestZh);
                    Assert.AreEqual(balance, shop.SaltSilverBalance);
                    CollectionAssert.AreEquivalent(before, boot.Store);
                }
            }
        }

        [Test]
        public void AllFourRegions_DigestSupplyTotalSaturatesWithoutChangingSavedInventory()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                using (var boot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: spec.MapId,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    var facade = boot.Driver.Facade;
                    var flags = new Dictionary<string, int>(StringComparer.Ordinal);
                    foreach (var entry in boot.Store)
                        flags[entry.Key] = entry.Value;
                    foreach (var item in RpgWorld500xBountyAndSupplyCatalog.GetCampSupplies())
                        flags[item.OwnedCountKey] = 0;

                    const string gauzeKey = "rpg.return.world.supply.item.gauze";
                    const string rationsKey = "rpg.return.world.supply.item.rations";
                    flags[gauzeKey] = int.MaxValue;
                    flags[rationsKey] = 2;
                    var snapshot = RpgWorld500xSaveSnapshotSerializer.Capture(
                        spec.MapId, facade.Session.Host.PlayerPosition, flags, facade.Atmosphere);
                    Assert.IsTrue(boot.TryImportSaveJson(
                        RpgWorld500xSaveSnapshotSerializer.Serialize(snapshot), out string error), error);

                    var capped = RpgWorld500xCampfireJournalDigestService.BuildDigest(boot);
                    Assert.AreEqual(int.MaxValue, capped.TotalOwnedSupplyItems);
                    StringAssert.Contains("随身补给 " + int.MaxValue + "+ 件", capped.FormattedDigestZh);
                    Assert.AreEqual(int.MaxValue, boot.Store[gauzeKey]);
                    Assert.AreEqual(2, boot.Store[rationsKey]);

                    flags[gauzeKey] = 3;
                    snapshot = RpgWorld500xSaveSnapshotSerializer.Capture(
                        spec.MapId, boot.Driver.Facade.Session.Host.PlayerPosition, flags,
                        boot.Driver.Facade.Atmosphere);
                    Assert.IsTrue(boot.TryImportSaveJson(
                        RpgWorld500xSaveSnapshotSerializer.Serialize(snapshot), out error), error);
                    var normal = RpgWorld500xCampfireJournalDigestService.BuildDigest(boot);
                    Assert.AreEqual(5, normal.TotalOwnedSupplyItems);
                    StringAssert.Contains("随身补给 5 件", normal.FormattedDigestZh);
                    Assert.AreEqual(3, boot.Store[gauzeKey]);
                    Assert.AreEqual(2, boot.Store[rationsKey]);
                }
            }
        }

        [Test]
        public void BuildDigest_IgnoresRepeatableAmbientZonesAndAdvancesToAdjacentRegionWhenDone()
        {
            using (var boot = new RpgWorld500xSceneBootstrapper(
                initialMapId: RpgWorldMapId.Soundwell,
                overrideTileSlices: new Sprite[] { null }))
            {
                const RpgWorldMapId map = RpgWorldMapId.Soundwell;
                var facade = boot.Driver.Facade;
                facade.Atmosphere.SetWeather(map, RpgWorld500xWeatherKind.Clear);
                Vector2 player = facade.Session.Host.PlayerPosition;
                var scanner = new RpgWorld500xFieldReconScannerService();
                Assert.IsTrue(scanner.TryFindNearestByKind(map, player,
                    RpgWorld500xReconPingKind.HiddenCache, out RpgWorld500xReconPing cachePing, 900f));
                Assert.IsTrue(scanner.TryFindNearestByKind(map, player,
                    RpgWorld500xReconPingKind.AmbientEventZone, out _, 900f));

                // Restore a fixture with all completion-tracked local POIs done.
                // Claim flags isolate the exploration guidance from milestone reminders.
                var flags = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var entry in boot.Store)
                    flags[entry.Key] = entry.Value;
                string remainingCacheKey = null;
                foreach (var cache in RpgWorld500xContentCatalog.GetCaches(map))
                {
                    flags[cache.MakinomKey] = 1;
                    if (cache.Id == cachePing.EntityId)
                        remainingCacheKey = cache.MakinomKey;
                }
                foreach (var shortcut in RpgWorld500xContentCatalog.GetShortcuts(map))
                    flags[shortcut.MakinomKey] = 1;
                foreach (var npc in RpgWorld500xLivingWorldCatalog.GetFieldNpcs(map))
                    flags[npc.RumorMakinomKey] = 1;
                foreach (var spot in RpgWorld500xLivingWorldCatalog.GetStorySpots(map))
                    flags[spot.MakinomKey] = 1;
                foreach (var milestone in RpgWorld500xExpeditionMilestoneService.AllMilestones)
                    flags[milestone.MakinomKey] = 1;
                Assert.IsNotNull(remainingCacheKey);

                var snapshot = RpgWorld500xSaveSnapshotSerializer.Capture(map, player, flags, facade.Atmosphere);
                Assert.IsTrue(boot.TryImportSaveJson(RpgWorld500xSaveSnapshotSerializer.Serialize(snapshot), out string error), error);
                RpgWorld500xExpeditionDigest done = RpgWorld500xCampfireJournalDigestService.BuildDigest(boot);
                Assert.AreEqual(0, done.ClaimableMilestoneCount);
                StringAssert.Contains("相邻区域", done.NextObjectiveHintZh);
                StringAssert.DoesNotContain("环境异象", done.NextObjectiveHintZh);

                // Reopen one real objective; it must be recommended instead of an ambient event.
                flags[remainingCacheKey] = 0;
                snapshot = RpgWorld500xSaveSnapshotSerializer.Capture(map, player, flags, facade.Atmosphere);
                Assert.IsTrue(boot.TryImportSaveJson(RpgWorld500xSaveSnapshotSerializer.Serialize(snapshot), out error), error);
                RpgWorld500xExpeditionDigest pending = RpgWorld500xCampfireJournalDigestService.BuildDigest(boot);
                StringAssert.Contains("优先前往近处未探索目标", pending.NextObjectiveHintZh);
                StringAssert.Contains(cachePing.FormattedPingZh, pending.NextObjectiveHintZh);
                StringAssert.DoesNotContain("环境异象", pending.NextObjectiveHintZh);
            }
        }

        [Test]
        public void BuildDigest_GuidesToUnfinishedRegionThroughCompletedTransitAndStopsWhenDone()
        {
            using (var boot = new RpgWorld500xSceneBootstrapper(
                initialMapId: RpgWorldMapId.Soundwell,
                overrideTileSlices: new Sprite[] { null }))
            {
                var facade = boot.Driver.Facade;
                facade.Atmosphere.SetWeather(RpgWorldMapId.Soundwell, RpgWorld500xWeatherKind.Clear);
                var flags = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var entry in boot.Store)
                    flags[entry.Key] = entry.Value;
                foreach (var spec in RpgExpandedWorldScale.AllSpecs)
                {
                    foreach (var cache in RpgWorld500xContentCatalog.GetCaches(spec.MapId))
                        flags[cache.MakinomKey] = 1;
                    foreach (var shortcut in RpgWorld500xContentCatalog.GetShortcuts(spec.MapId))
                        flags[shortcut.MakinomKey] = 1;
                    foreach (var npc in RpgWorld500xLivingWorldCatalog.GetFieldNpcs(spec.MapId))
                        flags[npc.RumorMakinomKey] = 1;
                    foreach (var spot in RpgWorld500xLivingWorldCatalog.GetStorySpots(spec.MapId))
                        flags[spot.MakinomKey] = 1;
                }
                foreach (var milestone in RpgWorld500xExpeditionMilestoneService.AllMilestones)
                    flags[milestone.MakinomKey] = 1;

                string remoteKey = RpgWorld500xContentCatalog.GetCaches(RpgWorldMapId.WhitewaterCrossing)[0].MakinomKey;
                flags[remoteKey] = 0;
                Vector2 player = facade.Session.Host.PlayerPosition;
                var snapshot = RpgWorld500xSaveSnapshotSerializer.Capture(
                    RpgWorldMapId.Soundwell, player, flags, facade.Atmosphere);
                Assert.IsTrue(boot.TryImportSaveJson(RpgWorld500xSaveSnapshotSerializer.Serialize(snapshot), out string error), error);
                var remote = RpgWorld500xCampfireJournalDigestService.BuildDigest(boot);
                StringAssert.Contains("中转", remote.NextObjectiveHintZh);
                StringAssert.Contains(RpgExpandedWorldScale.GetSpec(RpgWorldMapId.WhitewaterCrossing).DisplayNameZh,
                    remote.NextObjectiveHintZh);
                StringAssert.Contains(RpgWorld500xWorldAtlasPortalService.GetConnectedRegions(RpgWorldMapId.Soundwell)[0].RouteNameZh,
                    remote.NextObjectiveHintZh);
                Assert.AreEqual(0, boot.Store[remoteKey]);

                flags[remoteKey] = 1;
                snapshot = RpgWorld500xSaveSnapshotSerializer.Capture(
                    RpgWorldMapId.Soundwell, player, flags, facade.Atmosphere);
                Assert.IsTrue(boot.TryImportSaveJson(RpgWorld500xSaveSnapshotSerializer.Serialize(snapshot), out error), error);
                var done = RpgWorld500xCampfireJournalDigestService.BuildDigest(boot);
                StringAssert.Contains("四境暂无未探索野外目标", done.NextObjectiveHintZh);
                StringAssert.DoesNotContain("中转", done.NextObjectiveHintZh);
            }
        }

        [Test]
        public void BuildDigest_SynthesizesLiveWorldStatePrioritizesHazardAndIncludesActiveSupplyBuffs()
        {
            using (var boot = new RpgWorld500xSceneBootstrapper(
                initialMapId: RpgWorldMapId.Soundwell,
                overrideTileSlices: new Sprite[] { null }))
            {
                boot.Driver.Facade.BountyAndSupply.AddSaltSilver(120);
                Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded,
                    boot.Driver.Facade.BountyAndSupply.TryPurchaseSupply("lamp_oil", 1));

                var supplyStore = new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    ["rpg.return.world.supply.item.lamp_oil"] = 1
                };
                var useSvc = new RpgWorld500xFieldSupplyUseService(
                    k => supplyStore.TryGetValue(k, out int v) ? v : 0,
                    (k, v) => supplyStore[k] = v);
                Assert.IsTrue(useSvc.TryConsumeSupply("lamp_oil", 5f).Succeeded);

                // Clear day -> suggests nearest undiscovered POI via Recon Scanner and reports readiness & pending camp provisioning.
                boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.Soundwell, RpgWorld500xWeatherKind.Clear);
                RpgWorld500xExpeditionDigest clearDigest =
                    RpgWorld500xCampfireJournalDigestService.BuildDigest(boot, elapsedSeconds: 10f, supplyUseService: useSvc);

                Assert.AreEqual(RpgWorldMapId.Soundwell, clearDigest.MapId);
                Assert.AreEqual(98, clearDigest.SaltSilverBalance); // 120 - 22 (lamp_oil)
                Assert.AreEqual(1, clearDigest.TotalOwnedSupplyItems);
                Assert.AreEqual(RpgWorld500xTravelRiskLevel.Safe, clearDigest.TravelRiskLevel);
                Assert.Greater(clearDigest.ReadinessScore, 0);
                Assert.IsFalse(string.IsNullOrWhiteSpace(clearDigest.ReadinessGradeLabelZh));
                Assert.IsTrue(clearDigest.WorldWeatherBulletinZh.Contains("【四境气象速报】"));
                Assert.IsTrue(clearDigest.WorldReputationSummaryZh.Contains("【四境声望总览】"));
                Assert.IsTrue(clearDigest.MilestoneSummaryZh.Contains("【远征里程碑】"));
                Assert.IsTrue(clearDigest.FormattedDigestZh.Contains("远征营火纪要"));
                Assert.IsTrue(clearDigest.FormattedDigestZh.Contains("整备状态："));
                Assert.IsTrue(clearDigest.FormattedDigestZh.Contains("本境待补"));
                Assert.IsTrue(clearDigest.FormattedDigestZh.Contains("【四境气象速报】"));
                Assert.IsTrue(clearDigest.FormattedDigestZh.Contains("【四境声望总览】"));
                Assert.IsTrue(clearDigest.FormattedDigestZh.Contains("【远征里程碑】"));
                Assert.IsTrue(clearDigest.FormattedDigestZh.Contains("灯油照明"));
                Assert.IsTrue(clearDigest.NextObjectiveHintZh.Contains("未探索目标"));

                // GaleStorm -> prioritizes campfire rest advisory over field POI hint and flags hazardous region count.
                boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.Soundwell, RpgWorld500xWeatherKind.GaleStorm);
                RpgWorld500xExpeditionDigest stormDigest =
                    RpgWorld500xCampfireJournalDigestService.BuildDigest(boot, elapsedSeconds: 10f);

                Assert.AreEqual(RpgWorld500xTravelRiskLevel.Hazardous, stormDigest.TravelRiskLevel);
                Assert.GreaterOrEqual(stormDigest.HazardousRegionCount, 1);
                Assert.IsTrue(stormDigest.WorldWeatherBulletinZh.Contains("高危预警"));
                Assert.IsTrue(stormDigest.NextObjectiveHintZh.Contains("营火休整"));

                // Full auto-provisioning updates digest readiness summary to stocked.
                boot.Driver.Facade.BountyAndSupply.AddSaltSilver(200);
                RpgWorld500xProvisioningReceipt receipt = RpgWorld500xCampProvisioningService.ExecuteAutoProvisioning(
                    boot, RpgWorldMapId.Soundwell, allowPartialIfUnderBudget: false, elapsedSeconds: 10f);
                Assert.IsTrue(receipt.FullyProvisioned);

                RpgWorld500xExpeditionDigest stockedDigest =
                    RpgWorld500xCampfireJournalDigestService.BuildDigest(boot, elapsedSeconds: 10f);
                Assert.Greater(stockedDigest.ReadinessScore, stormDigest.ReadinessScore);
                Assert.IsTrue(stockedDigest.FormattedDigestZh.Contains("行囊已齐备"));
            }
        }
    }
}
