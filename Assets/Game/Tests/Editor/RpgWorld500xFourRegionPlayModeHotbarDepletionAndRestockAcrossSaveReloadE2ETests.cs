using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeHotbarDepletionAndRestockAcrossSaveReloadE2ETests
    {
        [Test]
        public void AllFourRegions_DepleteSupplyViaUguiButton_RejectEmptyClick_RestockAndVerifyCrossRegionSaveReload()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count, "Expected all 4 expanded world regions.");

            for (int i = 0; i < specs.Count; i++)
            {
                RpgWorldMapId startMap = specs[i].MapId;
                RpgWorldMapId nextMap = specs[(i + 1) % specs.Count].MapId;

                var host = new GameObject("FourRegionHotbarDepletionRestock_" + startMap);
                var ctrl = host.AddComponent<RpgWorld500xPlayModeController>();
                try
                {
                    ctrl.Initialize(
                        overrideMap: startMap,
                        saveStorage: new RpgWorld500xInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });

                    var boot = ctrl.Bootstrapper;
                    var manager = ctrl.SaveSlotManager;
                    var shop = boot.Driver.Facade.BountyAndSupply;
                    shop.AddSaltSilver(500);
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("flare", 1),
                        startMap.ToString());
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("lamp_oil", 1),
                        startMap.ToString());
                    int baselineSilver = shop.SaltSilverBalance;
                    ctrl.SupplyHotbarHud.Refresh(0f);

                    var flareBtn = host.transform.Find(
                        "World500xPlayModeUiRoot/World500xFieldSupplyHotbarHud/SupplyHotbarPanel/SupplySlot_flare")
                        .GetComponent<Button>();
                    var lampOilBtn = host.transform.Find(
                        "World500xPlayModeUiRoot/World500xFieldSupplyHotbarHud/SupplyHotbarPanel/SupplySlot_lamp_oil")
                        .GetComponent<Button>();
                    Assert.IsNotNull(flareBtn, startMap.ToString());
                    Assert.IsNotNull(lampOilBtn, startMap.ToString());

                    // 1. Save Slot1 baseline (flare=1, lamp_oil=1) on startMap.
                    Assert.IsTrue(manager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string err1), err1);

                    // 2. Deplete flare via live UGUI click and verify empty use is rejected cleanly.
                    flareBtn.onClick.Invoke();
                    Assert.AreEqual(0, shop.GetOwnedSupplyCount("flare"), startMap.ToString());
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"), startMap.ToString());
                    Assert.IsFalse(ctrl.SupplyHotbarHud.TryClickUseSupply("flare", 140f), startMap.ToString());
                    Assert.AreEqual(0, shop.GetOwnedSupplyCount("flare"), startMap.ToString());

                    // 3. Capture AutoSave with depleted flare (flare=0, lamp_oil=1) on startMap.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { QuickAutoSavePressed = true }, 0.05f);
                    StringAssert.Contains("自动存档成功", ctrl.LastAutoSaveStatusZh, startMap.ToString());
                    Assert.IsTrue(manager.InspectSlot(RpgWorld500xSaveSlotId.AutoSave).IsOccupied, startMap.ToString());

                    // 4. Switch to nextMap, restock 2 flares, deplete lamp_oil via live UGUI click, and save Slot2.
                    Assert.IsTrue(boot.SwitchMap(nextMap), startMap + "->" + nextMap);
                    Assert.AreEqual(nextMap, boot.Driver.Facade.CurrentMapId, nextMap.ToString());
                    var nextShop = boot.Driver.Facade.BountyAndSupply;
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        nextShop.TryPurchaseSupply("flare", 2),
                        nextMap.ToString());
                    ctrl.SupplyHotbarHud.Refresh(0f);
                    lampOilBtn.onClick.Invoke();
                    Assert.AreEqual(2, nextShop.GetOwnedSupplyCount("flare"), nextMap.ToString());
                    Assert.AreEqual(0, nextShop.GetOwnedSupplyCount("lamp_oil"), nextMap.ToString());
                    Assert.IsTrue(manager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot2, out _, out string err2), err2);

                    // 5. Reload AutoSave -> startMap, flare=0, lamp_oil=1.
                    Assert.IsTrue(manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.AutoSave, out _, out string loadAutoErr), loadAutoErr);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(startMap, boot.Driver.Facade.CurrentMapId, startMap.ToString());
                    Assert.AreEqual(baselineSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, startMap.ToString());
                    Assert.AreEqual(0, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), startMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), startMap.ToString());

                    // 6. Reload Slot2 -> nextMap, flare=2, lamp_oil=0.
                    Assert.IsTrue(manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.Slot2, out _, out string load2Err), load2Err);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(nextMap, boot.Driver.Facade.CurrentMapId, nextMap.ToString());
                    Assert.AreEqual(2, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), nextMap.ToString());
                    Assert.AreEqual(0, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), nextMap.ToString());

                    // 7. Reload Slot1 -> startMap, flare=1, lamp_oil=1.
                    Assert.IsTrue(manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string load1Err), load1Err);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(startMap, boot.Driver.Facade.CurrentMapId, startMap.ToString());
                    Assert.AreEqual(baselineSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, startMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), startMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), startMap.ToString());

                    ctrl.Shutdown();
                    Assert.AreEqual(0, host.transform.childCount, startMap.ToString());
                }
                finally
                {
                    ctrl.Shutdown();
                    Object.DestroyImmediate(host);
                }
            }
        }
    }
}
