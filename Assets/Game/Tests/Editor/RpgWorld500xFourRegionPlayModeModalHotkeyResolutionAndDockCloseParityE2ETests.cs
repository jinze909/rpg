using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeModalHotkeyResolutionAndDockCloseParityE2ETests
    {
        [Test]
        public void AllFourRegions_ModalHotkeyResolutionAndKeyboardOpenDockCloseParity_PreserveSupplyAndSaveRecovery()
        {
            KeyCode[] boundKeys =
            {
                KeyCode.M, KeyCode.G, KeyCode.P, KeyCode.C, KeyCode.L, KeyCode.J, KeyCode.B, KeyCode.K
            };
            for (int k = 0; k < boundKeys.Length; k++)
            {
                Assert.IsTrue(
                    RpgWorld500xPlayModeController.TryResolveModalHotkey(boundKeys[k], out RpgWorld500xModalKind resolved),
                    $"Expected bound hotkey {boundKeys[k]} to resolve.");
                Assert.AreNotEqual(RpgWorld500xModalKind.None, resolved, boundKeys[k].ToString());
            }

            Assert.IsFalse(
                RpgWorld500xPlayModeController.TryResolveModalHotkey(KeyCode.None, out RpgWorld500xModalKind noneModal),
                "Expected KeyCode.None to be rejected.");
            Assert.AreEqual(RpgWorld500xModalKind.None, noneModal);

            var supplies = RpgWorld500xBountyAndSupplyCatalog.GetCampSupplies();
            int flareSlotIndex = 0;
            for (int i = 0; i < supplies.Count; i++)
            {
                if (supplies[i].Id == "flare")
                {
                    flareSlotIndex = i + 1;
                    break;
                }
            }

            Assert.Greater(flareSlotIndex, 0, "Expected flare in camp supply catalog.");

            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count, "Expected all 4 expanded world regions.");

            RpgWorld500xModalKind[] parityModals =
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

                var host = new GameObject("FourRegionHotkeyDockCloseParity_" + startMap);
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
                    shop.AddSaltSilver(420);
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

                    Assert.IsTrue(manager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string err1), err1);

                    // 1. Verify keyboard-open -> dock-click-close parity across all 5 dock modals while blocking supply hotkeys.
                    for (int m = 0; m < parityModals.Length; m++)
                    {
                        RpgWorld500xModalKind target = parityModals[m];
                        ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                        {
                            RequestedModalToggle = target,
                            RequestedSupplySlotIndex = flareSlotIndex
                        }, 0.05f);

                        Assert.AreEqual(target, ctrl.MenuRouter.ActiveModal, startMap + ":" + target);
                        Assert.AreEqual(target, ctrl.QuickMenuDockHud.ActiveHighlightedModal, startMap + ":" + target);
                        Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, startMap + ":" + target);
                        Assert.AreEqual(2, shop.GetOwnedSupplyCount("flare"), startMap + ":" + target);

                        Assert.IsTrue(ctrl.QuickMenuDockHud.TryClickModalButton(target), startMap + ":dockClose:" + target);
                        ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                        Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.MenuRouter.ActiveModal, startMap + ":" + target);
                        Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.QuickMenuDockHud.ActiveHighlightedModal, startMap + ":" + target);
                        Assert.IsTrue(ctrl.ReconPulseHud.IsScanButtonInteractable, startMap + ":" + target);
                    }

                    // 2. Consume both supplies after parity cycle and capture AutoSave on startMap.
                    Assert.IsTrue(ctrl.SupplyHotbarHud.TryClickUseSupply("flare", 10f), startMap.ToString());
                    Assert.IsTrue(ctrl.SupplyHotbarHud.TryClickUseSupply("lamp_oil", 20f), startMap.ToString());
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("flare"), startMap.ToString());
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"), startMap.ToString());

                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { QuickAutoSavePressed = true }, 0.05f);
                    StringAssert.Contains("自动存档成功", ctrl.LastAutoSaveStatusZh, startMap.ToString());
                    Assert.IsTrue(manager.InspectSlot(RpgWorld500xSaveSlotId.AutoSave).IsOccupied, startMap.ToString());

                    // 3. Switch to nextMap, verify Slot1 and AutoSave restore cleanly back to startMap.
                    Assert.IsTrue(boot.SwitchMap(nextMap), startMap + "->" + nextMap);
                    Assert.AreEqual(nextMap, boot.Driver.Facade.CurrentMapId, nextMap.ToString());

                    Assert.IsTrue(manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string load1Err), load1Err);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(startMap, boot.Driver.Facade.CurrentMapId, startMap.ToString());
                    Assert.AreEqual(baselineSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, startMap.ToString());
                    Assert.AreEqual(2, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), startMap.ToString());
                    Assert.AreEqual(2, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), startMap.ToString());

                    Assert.IsTrue(manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.AutoSave, out _, out string loadAutoErr), loadAutoErr);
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
