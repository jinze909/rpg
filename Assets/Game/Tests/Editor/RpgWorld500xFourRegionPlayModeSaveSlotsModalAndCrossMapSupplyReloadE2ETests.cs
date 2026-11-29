using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeSaveSlotsModalAndCrossMapSupplyReloadE2ETests
    {
        [Test]
        public void AllFourRegions_SaveSlotsModalBlocksSupplyHotkeys_AndCrossMapReloadRestoresIndependentSnapshots()
        {
            var supplies = RpgWorld500xBountyAndSupplyCatalog.GetCampSupplies();
            int flareSlotIndex = 0;
            int lampOilSlotIndex = 0;
            for (int i = 0; i < supplies.Count; i++)
            {
                if (supplies[i].Id == "flare")
                {
                    flareSlotIndex = i + 1;
                }
                else if (supplies[i].Id == "lamp_oil")
                {
                    lampOilSlotIndex = i + 1;
                }
            }

            Assert.Greater(flareSlotIndex, 0, "Expected flare in camp supply catalog.");
            Assert.Greater(lampOilSlotIndex, 0, "Expected lamp_oil in camp supply catalog.");

            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count, "Expected all 4 expanded world regions.");

            for (int i = 0; i < specs.Count; i++)
            {
                RpgWorldMapId startMap = specs[i].MapId;
                RpgWorldMapId nextMap = specs[(i + 1) % specs.Count].MapId;

                var host = new GameObject("FourRegionSaveSlotsCrossMapReload_" + startMap);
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
                    shop.AddSaltSilver(400);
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

                    Assert.IsTrue(
                        manager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string slot1Err),
                        slot1Err);

                    // 1. Open SaveSlots modal via keyboard toggle while pressing flare hotkey: supply hotkey must stay blocked.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                    {
                        RequestedModalToggle = RpgWorld500xModalKind.SaveSlots,
                        RequestedSupplySlotIndex = flareSlotIndex
                    }, 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.SaveSlots, ctrl.MenuRouter.ActiveModal, startMap.ToString());
                    Assert.AreEqual(RpgWorld500xModalKind.SaveSlots, ctrl.QuickMenuDockHud.ActiveHighlightedModal, startMap.ToString());
                    Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, startMap.ToString());
                    Assert.AreEqual(2, shop.GetOwnedSupplyCount("flare"), startMap.ToString());
                    Assert.AreEqual(2, shop.GetOwnedSupplyCount("lamp_oil"), startMap.ToString());

                    // 2. Close SaveSlots modal via Escape on closing frame while pressing lamp_oil hotkey: still locked.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                    {
                        CloseModalPressed = true,
                        RequestedSupplySlotIndex = lampOilSlotIndex
                    }, 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.MenuRouter.ActiveModal, startMap.ToString());
                    Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, startMap.ToString());
                    Assert.AreEqual(2, shop.GetOwnedSupplyCount("lamp_oil"), startMap.ToString());

                    // 3. Clean frame restores open-world recon and supply use; capture AutoSave on startMap.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.IsTrue(ctrl.ReconPulseHud.IsScanButtonInteractable, startMap.ToString());
                    Assert.IsTrue(ctrl.SupplyHotbarHud.TryClickUseSupply("flare", 10f), startMap.ToString());
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("flare"), startMap.ToString());

                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { QuickAutoSavePressed = true }, 0.05f);
                    StringAssert.Contains("自动存档成功", ctrl.LastAutoSaveStatusZh, startMap.ToString());
                    Assert.IsTrue(manager.InspectSlot(RpgWorld500xSaveSlotId.AutoSave).IsOccupied, startMap.ToString());

                    // 4. Switch to nextMap, toggle SaveSlots via dock click open/close, consume lamp_oil, and save Slot2.
                    Assert.IsTrue(boot.SwitchMap(nextMap), startMap + "->" + nextMap);
                    Assert.AreEqual(nextMap, boot.Driver.Facade.CurrentMapId, nextMap.ToString());
                    Assert.IsTrue(ctrl.QuickMenuDockHud.TryClickModalButton(RpgWorld500xModalKind.SaveSlots), nextMap.ToString());
                    Assert.AreEqual(RpgWorld500xModalKind.SaveSlots, ctrl.MenuRouter.ActiveModal, nextMap.ToString());
                    Assert.IsTrue(ctrl.QuickMenuDockHud.TryClickModalButton(RpgWorld500xModalKind.SaveSlots), nextMap.ToString());
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.MenuRouter.ActiveModal, nextMap.ToString());
                    Assert.IsTrue(ctrl.ReconPulseHud.IsScanButtonInteractable, nextMap.ToString());

                    Assert.IsTrue(ctrl.SupplyHotbarHud.TryClickUseSupply("lamp_oil", 25f), nextMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), nextMap.ToString());
                    Assert.IsTrue(
                        manager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot2, out _, out string slot2Err),
                        slot2Err);

                    // 5. Reload AutoSave (startMap, flare=1, lamp_oil=2), Slot2 (nextMap, flare=1, lamp_oil=1), and Slot1 (startMap, flare=2, lamp_oil=2).
                    Assert.IsTrue(manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.AutoSave, out _, out string loadAutoErr), loadAutoErr);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(startMap, boot.Driver.Facade.CurrentMapId, startMap.ToString());
                    Assert.AreEqual(baselineSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, startMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), startMap.ToString());
                    Assert.AreEqual(2, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), startMap.ToString());

                    Assert.IsTrue(manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.Slot2, out _, out string load2Err), load2Err);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(nextMap, boot.Driver.Facade.CurrentMapId, nextMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), nextMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), nextMap.ToString());

                    Assert.IsTrue(manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string load1Err), load1Err);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(startMap, boot.Driver.Facade.CurrentMapId, startMap.ToString());
                    Assert.AreEqual(baselineSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, startMap.ToString());
                    Assert.AreEqual(2, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), startMap.ToString());
                    Assert.AreEqual(2, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), startMap.ToString());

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
