using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeDockToggleCloseAndCrossRegionAutoSaveOverwriteE2ETests
    {
        [Test]
        public void AllFourRegions_DockToggleCloseAndSequentialCrossRegionAutoSaveOverwritesPreserveManualSlots()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count, "Expected all 4 expanded world regions.");

            for (int i = 0; i < specs.Count; i++)
            {
                RpgWorldMapId startMap = specs[i].MapId;
                RpgWorldMapId midMap = specs[(i + 1) % specs.Count].MapId;
                RpgWorldMapId endMap = specs[(i + 2) % specs.Count].MapId;

                var host = new GameObject("FourRegionDockToggleAutoSaveOverwrite_" + startMap);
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
                        shop.TryPurchaseSupply("flare", 2),
                        startMap.ToString());
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("lamp_oil", 2),
                        startMap.ToString());
                    int baselineSilver = shop.SaltSilverBalance;
                    ctrl.SupplyHotbarHud.Refresh(0f);

                    // 1. Save Slot1 and capture initial AutoSave on startMap (flare=2, lamp_oil=2).
                    Assert.IsTrue(manager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string err1), err1);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { QuickAutoSavePressed = true }, 0.05f);
                    StringAssert.Contains("自动存档成功", ctrl.LastAutoSaveStatusZh, startMap.ToString());
                    Assert.IsTrue(manager.InspectSlot(RpgWorld500xSaveSlotId.AutoSave).IsOccupied, startMap.ToString());

                    // 2. Switch to midMap, dock-toggle CacheAndShortcut open/close, consume flare, save Slot2, overwrite AutoSave.
                    Assert.IsTrue(boot.SwitchMap(midMap), startMap + "->" + midMap);
                    Assert.AreEqual(midMap, boot.Driver.Facade.CurrentMapId, midMap.ToString());

                    Assert.IsTrue(ctrl.QuickMenuDockHud.TryClickModalButton(RpgWorld500xModalKind.CacheAndShortcut), midMap.ToString());
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.CacheAndShortcut, ctrl.MenuRouter.ActiveModal, midMap.ToString());
                    Assert.AreEqual(RpgWorld500xModalKind.CacheAndShortcut, ctrl.QuickMenuDockHud.ActiveHighlightedModal, midMap.ToString());
                    Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, midMap.ToString());

                    Assert.IsTrue(ctrl.QuickMenuDockHud.TryClickModalButton(RpgWorld500xModalKind.CacheAndShortcut), midMap.ToString());
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.MenuRouter.ActiveModal, midMap.ToString());
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.QuickMenuDockHud.ActiveHighlightedModal, midMap.ToString());
                    Assert.IsTrue(ctrl.ReconPulseHud.IsScanButtonInteractable, midMap.ToString());

                    Assert.IsTrue(ctrl.SupplyHotbarHud.TryClickUseSupply("flare", 10f), midMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), midMap.ToString());
                    Assert.IsTrue(manager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot2, out _, out string err2), err2);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { QuickAutoSavePressed = true }, 0.05f);
                    StringAssert.Contains("自动存档成功", ctrl.LastAutoSaveStatusZh, midMap.ToString());

                    // 3. Switch to endMap, consume lamp_oil, overwrite AutoSave a third time (flare=1, lamp_oil=1).
                    Assert.IsTrue(boot.SwitchMap(endMap), midMap + "->" + endMap);
                    Assert.AreEqual(endMap, boot.Driver.Facade.CurrentMapId, endMap.ToString());
                    Assert.IsTrue(ctrl.SupplyHotbarHud.TryClickUseSupply("lamp_oil", 25f), endMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), endMap.ToString());
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { QuickAutoSavePressed = true }, 0.05f);
                    StringAssert.Contains("自动存档成功", ctrl.LastAutoSaveStatusZh, endMap.ToString());

                    // 4. Reload AutoSave -> endMap, flare=1, lamp_oil=1 (latest overwrite wins).
                    Assert.IsTrue(manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.AutoSave, out _, out string loadAutoErr), loadAutoErr);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(endMap, boot.Driver.Facade.CurrentMapId, endMap.ToString());
                    Assert.AreEqual(baselineSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, endMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), endMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), endMap.ToString());

                    // 5. Reload Slot2 -> midMap, flare=1, lamp_oil=2 (manual slot unaffected by AutoSave overwrites).
                    Assert.IsTrue(manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.Slot2, out _, out string load2Err), load2Err);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(midMap, boot.Driver.Facade.CurrentMapId, midMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), midMap.ToString());
                    Assert.AreEqual(2, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), midMap.ToString());

                    // 6. Reload Slot1 -> startMap, flare=2, lamp_oil=2.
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
