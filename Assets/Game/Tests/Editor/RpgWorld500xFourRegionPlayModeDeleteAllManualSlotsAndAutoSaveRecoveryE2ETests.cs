using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeDeleteAllManualSlotsAndAutoSaveRecoveryE2ETests
    {
        [Test]
        public void AllFourRegions_DeleteAllManualSlots_PreservesAutoSaveAndAllowsFreshManualResaveAndReload()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count, "Expected all 4 expanded world regions.");

            for (int i = 0; i < specs.Count; i++)
            {
                RpgWorldMapId startMap = specs[i].MapId;
                RpgWorldMapId nextMap = specs[(i + 1) % specs.Count].MapId;

                var host = new GameObject("FourRegionDeleteManualSlotsAutoSave_" + startMap);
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
                    shop.AddSaltSilver(460);
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("flare", 2),
                        startMap.ToString());
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("lamp_oil", 2),
                        startMap.ToString());
                    int baselineSilver = shop.SaltSilverBalance;
                    ctrl.SupplyHotbarHud.Refresh(0f);

                    // 1. Occupy all 4 slots (Slot1, Slot2, Slot3, AutoSave) on startMap.
                    Assert.IsTrue(manager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string err1), err1);
                    Assert.IsTrue(manager.TryCopySlot(RpgWorld500xSaveSlotId.Slot1, RpgWorld500xSaveSlotId.Slot2, out string copy12Err), copy12Err);
                    Assert.IsTrue(manager.TryCopySlot(RpgWorld500xSaveSlotId.Slot2, RpgWorld500xSaveSlotId.Slot3, out string copy23Err), copy23Err);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { QuickAutoSavePressed = true }, 0.05f);
                    StringAssert.Contains("自动存档成功", ctrl.LastAutoSaveStatusZh, startMap.ToString());

                    Assert.IsTrue(manager.InspectSlot(RpgWorld500xSaveSlotId.AutoSave).IsOccupied, startMap.ToString());
                    Assert.IsTrue(manager.InspectSlot(RpgWorld500xSaveSlotId.Slot1).IsOccupied, startMap.ToString());
                    Assert.IsTrue(manager.InspectSlot(RpgWorld500xSaveSlotId.Slot2).IsOccupied, startMap.ToString());
                    Assert.IsTrue(manager.InspectSlot(RpgWorld500xSaveSlotId.Slot3).IsOccupied, startMap.ToString());

                    // 2. Delete all three manual slots; AutoSave must remain occupied and loading a deleted slot must fail cleanly.
                    manager.DeleteSlot(RpgWorld500xSaveSlotId.Slot1);
                    manager.DeleteSlot(RpgWorld500xSaveSlotId.Slot2);
                    manager.DeleteSlot(RpgWorld500xSaveSlotId.Slot3);

                    Assert.IsFalse(manager.InspectSlot(RpgWorld500xSaveSlotId.Slot1).IsOccupied, startMap.ToString());
                    Assert.IsFalse(manager.InspectSlot(RpgWorld500xSaveSlotId.Slot2).IsOccupied, startMap.ToString());
                    Assert.IsFalse(manager.InspectSlot(RpgWorld500xSaveSlotId.Slot3).IsOccupied, startMap.ToString());
                    Assert.IsTrue(manager.InspectSlot(RpgWorld500xSaveSlotId.AutoSave).IsOccupied, startMap.ToString());

                    Assert.IsFalse(manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out _), startMap.ToString());
                    Assert.AreEqual(startMap, boot.Driver.Facade.CurrentMapId, startMap.ToString());
                    Assert.AreEqual(2, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), startMap.ToString());

                    // 3. Switch to nextMap, consume flare, and re-occupy Slot1 with nextMap state.
                    Assert.IsTrue(boot.SwitchMap(nextMap), startMap + "->" + nextMap);
                    Assert.AreEqual(nextMap, boot.Driver.Facade.CurrentMapId, nextMap.ToString());
                    Assert.IsTrue(ctrl.SupplyHotbarHud.TryClickUseSupply("flare", 10f), nextMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), nextMap.ToString());
                    Assert.IsTrue(manager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string resaveErr), resaveErr);
                    Assert.IsTrue(manager.InspectSlot(RpgWorld500xSaveSlotId.Slot1).IsOccupied, nextMap.ToString());

                    // 4. Reload surviving AutoSave -> startMap, flare=2, lamp_oil=2.
                    Assert.IsTrue(manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.AutoSave, out _, out string loadAutoErr), loadAutoErr);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(startMap, boot.Driver.Facade.CurrentMapId, startMap.ToString());
                    Assert.AreEqual(baselineSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, startMap.ToString());
                    Assert.AreEqual(2, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), startMap.ToString());
                    Assert.AreEqual(2, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), startMap.ToString());

                    // 5. Reload freshly resaved Slot1 -> nextMap, flare=1, lamp_oil=2.
                    Assert.IsTrue(manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string load1Err), load1Err);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(nextMap, boot.Driver.Facade.CurrentMapId, nextMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), nextMap.ToString());
                    Assert.AreEqual(2, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), nextMap.ToString());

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
