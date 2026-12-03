using System;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapGazetteerAndBudgetProvisioningE2ETests
    {
        [Test]
        public void PlayModeE2E_GazetteerLiveCardsSyncWithBudgetCappedProvisioningAndSaveSlotRollback()
        {
            var hostGo = new GameObject("MapGazetteerBudgetE2ETestHost");
            var ctrl = hostGo.AddComponent<RpgMapPlayModeController>();
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.Soundwell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                ctrl.MenuRouter.OpenModal(RpgMapModalKind.WorldGazetteer);
                ctrl.Shutdown();

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                DateTime clock = new DateTime(2026, 11, 25, 21, 0, 0, DateTimeKind.Utc);
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.Soundwell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    utcNowProvider: () => clock,
                    overrideTileSlices: new Sprite[] { null });

                RpgMapGrandRuntimeFacade facade = ctrl.Bootstrapper.Driver.Facade;
                facade.Atmosphere.SetWeather(RpgWorldMapId.Soundwell, RpgMapWeatherKind.Clear);
                facade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.Clear);
                facade.Atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.GaleStorm);

                // 1. Open WorldGazetteer (G) -> MineCamp shows 2-hop hazardous route & insufficient Salt-Silver.
                Assert.IsTrue(RpgMapPlayModeController.TryResolveModalHotkey(KeyCode.G, out RpgMapModalKind gazetteerModal));
                ctrl.ProcessInputFrame(new RpgMapInputFrame { RequestedModalToggle = gazetteerModal }, 0.1f);
                Assert.AreEqual(RpgMapModalKind.WorldGazetteer, ctrl.MenuRouter.ActiveModal);
                Assert.AreEqual(4, ctrl.MenuRouter.GazetteerPanel.LastCards.Count);

                RpgMapRegionGazetteerCard mineInitial = FindCard(ctrl.MenuRouter.GazetteerPanel.LastCards, RpgWorldMapId.MineCamp);
                Assert.IsTrue(mineInitial.HasLiveProvisioningData);
                Assert.AreEqual(2, mineInitial.RouteHopCount);
                Assert.IsTrue(mineInitial.IsHazardousRoute);
                Assert.Greater(mineInitial.ProvisioningCostSaltSilver, 0);
                Assert.IsFalse(mineInitial.CanAffordProvisioning);
                Assert.IsTrue(mineInitial.FormattedCardZh.Contains("2跳险途"));
                Assert.IsTrue(mineInitial.FormattedCardZh.Contains("盐银不足"));

                // 2. Fund 300 Salt-Silver and open ExpeditionReadiness (P) -> verify breakdown, strict cap deny, and partial cap buy.
                facade.BountyAndSupply.AddSaltSilver(300);
                Assert.IsTrue(RpgMapPlayModeController.TryResolveModalHotkey(KeyCode.P, out RpgMapModalKind prepModal));
                ctrl.ProcessInputFrame(new RpgMapInputFrame { RequestedModalToggle = prepModal }, 0.1f);
                Assert.AreEqual(RpgMapModalKind.ExpeditionReadiness, ctrl.MenuRouter.ActiveModal);

                string breakdownBefore = ctrl.MenuRouter.ReadinessPanel.FormatProvisioningBreakdownForDestination(RpgWorldMapId.MineCamp);
                Assert.IsTrue(breakdownBefore.Contains("合计"));
                Assert.IsTrue(breakdownBefore.Contains("盐银"));

                Assert.IsTrue(ctrl.MenuRouter.ReadinessPanel.TryAutoProvisionForDestination(
                    RpgWorldMapId.MineCamp, allowPartialIfUnderBudget: false, maxBudgetSaltSilver: 35));
                Assert.AreEqual(0, ctrl.MenuRouter.ReadinessPanel.LastProvisioningReceipt.TotalSpentSaltSilver);
                Assert.AreEqual(300, facade.BountyAndSupply.SaltSilverBalance);
                Assert.IsTrue(ctrl.MenuRouter.ReadinessPanel.FeedbackText.Contains("超出预算上限"));

                Assert.IsTrue(ctrl.MenuRouter.ReadinessPanel.TryAutoProvisionForDestination(
                    RpgWorldMapId.MineCamp, allowPartialIfUnderBudget: true, maxBudgetSaltSilver: 35));
                int partialSpent = ctrl.MenuRouter.ReadinessPanel.LastProvisioningReceipt.TotalSpentSaltSilver;
                Assert.Greater(partialSpent, 0);
                Assert.LessOrEqual(partialSpent, 35);
                int partialBalance = facade.BountyAndSupply.SaltSilverBalance;
                Assert.AreEqual(300 - partialSpent, partialBalance);

                // 3. Save partial-provisioning checkpoint to Slot2 (O).
                Assert.IsTrue(RpgMapPlayModeController.TryResolveModalHotkey(KeyCode.O, out RpgMapModalKind saveModal));
                ctrl.ProcessInputFrame(new RpgMapInputFrame { RequestedModalToggle = saveModal }, 0.1f);
                Assert.AreEqual(RpgMapModalKind.SaveSlots, ctrl.MenuRouter.ActiveModal);
                Assert.IsTrue(ctrl.MenuRouter.SaveSlotPanel.TryClickSave(RpgMapSaveSlotId.Slot2));

                // 4. Complete full provisioning for MineCamp -> breakdown and Gazetteer live card both flip to fully stocked.
                ctrl.ProcessInputFrame(new RpgMapInputFrame { RequestedModalToggle = prepModal }, 0.1f);
                Assert.IsTrue(ctrl.MenuRouter.ReadinessPanel.TryAutoProvisionForDestination(
                    RpgWorldMapId.MineCamp, allowPartialIfUnderBudget: false));
                Assert.IsTrue(ctrl.MenuRouter.ReadinessPanel.LastProvisioningReceipt.FullyProvisioned);
                Assert.AreEqual(
                    "行囊已齐备（无需补购）",
                    ctrl.MenuRouter.ReadinessPanel.FormatProvisioningBreakdownForDestination(RpgWorldMapId.MineCamp));

                ctrl.ProcessInputFrame(new RpgMapInputFrame { RequestedModalToggle = gazetteerModal }, 0.1f);
                RpgMapRegionGazetteerCard mineStocked = FindCard(ctrl.MenuRouter.GazetteerPanel.LastCards, RpgWorldMapId.MineCamp);
                Assert.AreEqual(0, mineStocked.ProvisioningCostSaltSilver);
                Assert.IsTrue(mineStocked.CanAffordProvisioning);
                Assert.IsTrue(mineStocked.FormattedCardZh.Contains("行囊已齐备"));

                // 5. Reload Slot2 -> wallet rolls back to partialBalance and Gazetteer restores pending restock cost.
                ctrl.ProcessInputFrame(new RpgMapInputFrame { RequestedModalToggle = saveModal }, 0.1f);
                Assert.IsTrue(ctrl.MenuRouter.SaveSlotPanel.TryClickLoad(RpgMapSaveSlotId.Slot2));
                Assert.AreEqual(partialBalance, ctrl.Bootstrapper.Driver.Facade.BountyAndSupply.SaltSilverBalance);

                ctrl.ProcessInputFrame(new RpgMapInputFrame { RequestedModalToggle = gazetteerModal }, 0.1f);
                RpgMapRegionGazetteerCard mineRolledBack = FindCard(ctrl.MenuRouter.GazetteerPanel.LastCards, RpgWorldMapId.MineCamp);
                Assert.Greater(mineRolledBack.ProvisioningCostSaltSilver, 0);
                Assert.IsTrue(mineRolledBack.CanAffordProvisioning);
                Assert.IsTrue(mineRolledBack.FormattedCardZh.Contains("可备齐"));

                ctrl.Shutdown();
                Assert.AreEqual(0, hostGo.transform.childCount);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Texture2D>().Length, texBefore);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore);
            }
            finally
            {
                ctrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        private static RpgMapRegionGazetteerCard FindCard(
            System.Collections.Generic.IReadOnlyList<RpgMapRegionGazetteerCard> cards,
            RpgWorldMapId mapId)
        {
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i].MapId == mapId)
                {
                    return cards[i];
                }
            }

            Assert.Fail("Expected gazetteer card for map: " + mapId);
            return default;
        }
    }
}
