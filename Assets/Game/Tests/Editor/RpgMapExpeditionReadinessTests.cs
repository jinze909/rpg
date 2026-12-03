using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapExpeditionReadinessTests
    {
        [Test]
        public void EvaluateReadiness_ScoresWeatherRiskSupplyPrepAndActiveBuffsDeterministically()
        {
            using (var boot = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.Soundwell,
                overrideTileSlices: new Sprite[] { null }))
            {
                // GaleStorm with zero supplies -> Critical readiness and recommends lamp_oil, flare, gauze, rations, iron_clamps.
                boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.Soundwell, RpgMapWeatherKind.GaleStorm);
                RpgMapExpeditionReadinessReport stormEmpty =
                    RpgMapExpeditionReadinessService.EvaluateReadiness(boot, elapsedSeconds: 5f);

                Assert.AreEqual(RpgMapReadinessGrade.Critical, stormEmpty.Grade);
                Assert.AreEqual(5, stormEmpty.Score);
                Assert.AreEqual(RpgMapTravelRiskLevel.Hazardous, stormEmpty.TravelRiskLevel);
                Assert.IsFalse(stormEmpty.HasHealingStock);
                Assert.IsFalse(stormEmpty.HasVisibilityPrep);
                Assert.IsFalse(stormEmpty.HasShortcutTools);
                Assert.Greater(stormEmpty.LockedShortcutCount, 0);
                CollectionAssert.Contains(stormEmpty.RecommendedSupplyIds, "gauze");
                CollectionAssert.Contains(stormEmpty.RecommendedSupplyIds, "lamp_oil");
                CollectionAssert.Contains(stormEmpty.RecommendedSupplyIds, "flare");
                CollectionAssert.Contains(stormEmpty.RecommendedSupplyIds, "iron_clamps");
                Assert.IsTrue(stormEmpty.ChecklistSummaryZh.Contains("高危缺备"));

                // Stock all core supplies + switch to Clear weather -> WellPrepared with zero missing recommendations.
                RpgMapFieldBountyAndSupplyService shop = boot.Driver.Facade.BountyAndSupply;
                shop.AddSaltSilver(300);
                Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("gauze", 1));
                Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("rations", 1));
                Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("lamp_oil", 1));
                Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("flare", 1));
                Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("iron_clamps", 1));

                boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.Soundwell, RpgMapWeatherKind.Clear);
                RpgMapExpeditionReadinessReport wellPrepped =
                    RpgMapExpeditionReadinessService.EvaluateReadiness(boot, elapsedSeconds: 5f);

                Assert.AreEqual(RpgMapReadinessGrade.WellPrepared, wellPrepped.Grade);
                Assert.GreaterOrEqual(wellPrepped.Score, 95);
                Assert.IsTrue(wellPrepped.HasHealingStock);
                Assert.IsTrue(wellPrepped.HasVisibilityPrep);
                Assert.IsTrue(wellPrepped.HasStealthOrFlarePrep);
                Assert.IsTrue(wellPrepped.HasShortcutTools);
                Assert.AreEqual(0, wellPrepped.RecommendedSupplyIds.Count);
                Assert.IsTrue(wellPrepped.ChecklistSummaryZh.Contains("整备齐全"));

                // Active lamp_oil buff satisfies visibility prep even when owned stock drops to 0.
                var buffStore = new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    ["rpg.return.world.supply.item.lamp_oil"] = 1
                };
                var useSvc = new RpgMapFieldSupplyUseService(
                    k => buffStore.TryGetValue(k, out int v) ? v : 0,
                    (k, v) => buffStore[k] = v);
                Assert.IsTrue(useSvc.TryConsumeSupply("lamp_oil", 2f).Succeeded);
                Assert.AreEqual(0, useSvc.GetOwnedCount("lamp_oil"));

                using (var freshBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.RedSaltHarbor,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    freshBoot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.MistFog);
                    RpgMapExpeditionReadinessReport withActiveBuff =
                        RpgMapExpeditionReadinessService.EvaluateReadiness(freshBoot, elapsedSeconds: 10f, supplyUseService: useSvc);
                    Assert.IsTrue(withActiveBuff.HasVisibilityPrep);
                    CollectionAssert.DoesNotContain(withActiveBuff.RecommendedSupplyIds, "lamp_oil");
                }
            }
        }

        [Test]
        public void FullyStockedExpedition_StillRecommendsRestInHazardousWeather()
        {
            using (var boot = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.Soundwell,
                overrideTileSlices: new Sprite[] { null }))
            {
                var facade = boot.Driver.Facade;
                var shop = facade.BountyAndSupply;
                shop.AddSaltSilver(300);
                foreach (string id in new[] { "gauze", "rations", "lamp_oil", "flare", "iron_clamps" })
                {
                    Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply(id, 1), id);
                }

                int balance = shop.SaltSilverBalance;
                facade.Atmosphere.SetWeather(RpgWorldMapId.Soundwell, RpgMapWeatherKind.GaleStorm);
                var storm = RpgMapExpeditionReadinessService.EvaluateReadiness(boot);
                Assert.AreEqual(RpgMapTravelRiskLevel.Hazardous, storm.TravelRiskLevel);
                Assert.AreEqual(0, storm.RecommendedSupplyIds.Count);
                StringAssert.Contains("整备齐全", storm.ChecklistSummaryZh);
                StringAssert.Contains("建议营火休整", storm.ChecklistSummaryZh);
                StringAssert.DoesNotContain("可直接启程", storm.ChecklistSummaryZh);

                facade.Atmosphere.SetWeather(RpgWorldMapId.Soundwell, RpgMapWeatherKind.Clear);
                var clear = RpgMapExpeditionReadinessService.EvaluateReadiness(boot);
                Assert.AreEqual(RpgMapTravelRiskLevel.Safe, clear.TravelRiskLevel);
                Assert.AreEqual(0, clear.RecommendedSupplyIds.Count);
                StringAssert.Contains("可直接启程", clear.ChecklistSummaryZh);
                StringAssert.DoesNotContain("建议营火休整", clear.ChecklistSummaryZh);
                Assert.AreEqual(balance, shop.SaltSilverBalance);
            }
        }

        [Test]
        public void EvaluateReadinessForMap_PreEvaluatesRemoteHazardousDestinationBeforeTravel()
        {
            using (var boot = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.Soundwell,
                overrideTileSlices: new Sprite[] { null }))
            {
                boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.Soundwell, RpgMapWeatherKind.Clear);
                boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.GaleStorm);

                RpgMapExpeditionReadinessReport localClear =
                    RpgMapExpeditionReadinessService.EvaluateReadiness(boot, elapsedSeconds: 5f);
                Assert.AreEqual(RpgWorldMapId.Soundwell, localClear.MapId);
                Assert.AreEqual(RpgMapTravelRiskLevel.Safe, localClear.TravelRiskLevel);

                RpgMapExpeditionReadinessReport remoteStorm =
                    RpgMapExpeditionReadinessService.EvaluateReadinessForMap(boot, RpgWorldMapId.MineCamp, elapsedSeconds: 5f);
                Assert.AreEqual(RpgWorldMapId.MineCamp, remoteStorm.MapId);
                Assert.AreEqual(RpgMapTravelRiskLevel.Hazardous, remoteStorm.TravelRiskLevel);
                Assert.AreEqual(RpgMapReadinessGrade.Critical, remoteStorm.Grade);
                Assert.AreEqual(5, remoteStorm.Score);
                CollectionAssert.Contains(remoteStorm.RecommendedSupplyIds, "lamp_oil");
                CollectionAssert.Contains(remoteStorm.RecommendedSupplyIds, "flare");
                Assert.AreEqual(RpgWorldMapId.Soundwell, boot.Driver.Facade.CurrentMapId);
            }
        }
    }
}
