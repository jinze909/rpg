using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeRapidModalCycleAndAllSlotCopyChainE2ETests
    {
        [Test]
        public void AllFourRegions_RapidModalKeyboardCycleBlocksSupplyHotkeys_AndSlotCopyChainPreservesCrossRegionState()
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

            RpgWorld500xModalKind[] cycle =
            {
                RpgWorld500xModalKind.WorldAtlas,
                RpgWorld500xModalKind.WorldGazetteer,
                RpgWorld500xModalKind.ExpeditionDigest,
                RpgWorld500xModalKind.CacheAndShortcut,
                RpgWorld500xModalKind.SaveSlots
            };

            for (int i = 0; i < specs.Count; i++)
            {
                RpgWorldMapId startMap = specs[i].MapId;
                RpgWorldMapId nextMap = specs[(i + 1) % specs.Count].MapId;

                var host = new GameObject("FourRegionRapidModalCycleCopyChain_" + startMap);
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
                    shop.AddSaltSilver(450);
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

                    // 1. Rapidly cycle 5 distinct modals while hammering supply hotkeys on every frame.
                    for (int m = 0; m < cycle.Length; m++)
                    {
                        RpgWorld500xModalKind target = cycle[m];
                        int hotkeySlot = (m % 2 == 0) ? flareSlotIndex : lampOilSlotIndex;
                        ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                        {
                            RequestedModalToggle = target,
                            RequestedSupplySlotIndex = hotkeySlot
                        }, 0.05f);

                        Assert.AreEqual(target, ctrl.MenuRouter.ActiveModal, startMap + ":" + target);
                        Assert.AreEqual(target, ctrl.QuickMenuDockHud.ActiveHighlightedModal, startMap + ":" + target);
                        Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, startMap + ":" + target);
                        Assert.AreEqual(2, shop.GetOwnedSupplyCount("flare"), startMap + ":" + target);
                        Assert.AreEqual(2, shop.GetOwnedSupplyCount("lamp_oil"), startMap + ":" + target);
                    }

                    // 2. Closing frame via Escape keeps both recon and supply hotkey blocked.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                    {
                        CloseModalPressed = true,
                        RequestedSupplySlotIndex = flareSlotIndex
                    }, 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.MenuRouter.ActiveModal, startMap.ToString());
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.QuickMenuDockHud.ActiveHighlightedModal, startMap.ToString());
                    Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, startMap.ToString());
                    Assert.AreEqual(2, shop.GetOwnedSupplyCount("flare"), startMap.ToString());
                    Assert.AreEqual(2, shop.GetOwnedSupplyCount("lamp_oil"), startMap.ToString());

                    // 3. Clean frame restores open-world controls; build Slot1 -> Slot2 -> Slot3 copy chain and delete sources.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.IsTrue(ctrl.ReconPulseHud.IsScanButtonInteractable, startMap.ToString());
                    Assert.IsTrue(ctrl.SupplyHotbarHud.TryClickUseSupply("flare", 10f), startMap.ToString());
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("flare"), startMap.ToString());

                    Assert.IsTrue(manager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string err1), err1);
                    Assert.IsTrue(manager.TryCopySlot(RpgWorld500xSaveSlotId.Slot1, RpgWorld500xSaveSlotId.Slot2, out string copy12Err), copy12Err);
                    Assert.IsTrue(manager.TryCopySlot(RpgWorld500xSaveSlotId.Slot2, RpgWorld500xSaveSlotId.Slot3, out string copy23Err), copy23Err);
                    manager.DeleteSlot(RpgWorld500xSaveSlotId.Slot1);
                    manager.DeleteSlot(RpgWorld500xSaveSlotId.Slot2);

                    Assert.IsFalse(manager.InspectSlot(RpgWorld500xSaveSlotId.Slot1).IsOccupied, startMap.ToString());
                    Assert.IsFalse(manager.InspectSlot(RpgWorld500xSaveSlotId.Slot2).IsOccupied, startMap.ToString());
                    Assert.IsTrue(manager.InspectSlot(RpgWorld500xSaveSlotId.Slot3).IsOccupied, startMap.ToString());

                    // 4. Switch to nextMap, consume lamp_oil, capture AutoSave.
                    Assert.IsTrue(boot.SwitchMap(nextMap), startMap + "->" + nextMap);
                    Assert.AreEqual(nextMap, boot.Driver.Facade.CurrentMapId, nextMap.ToString());
                    Assert.IsTrue(ctrl.SupplyHotbarHud.TryClickUseSupply("lamp_oil", 25f), nextMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), nextMap.ToString());
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { QuickAutoSavePressed = true }, 0.05f);
                    StringAssert.Contains("自动存档成功", ctrl.LastAutoSaveStatusZh, nextMap.ToString());

                    // 5. Reload Slot3 (surviving copy-chain tail) -> startMap, flare=1, lamp_oil=2.
                    Assert.IsTrue(manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.Slot3, out _, out string load3Err), load3Err);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(startMap, boot.Driver.Facade.CurrentMapId, startMap.ToString());
                    Assert.AreEqual(baselineSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, startMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), startMap.ToString());
                    Assert.AreEqual(2, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), startMap.ToString());

                    // 6. Reload AutoSave -> nextMap, flare=1, lamp_oil=1.
                    Assert.IsTrue(manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.AutoSave, out _, out string loadAutoErr), loadAutoErr);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(nextMap, boot.Driver.Facade.CurrentMapId, nextMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), nextMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), nextMap.ToString());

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
