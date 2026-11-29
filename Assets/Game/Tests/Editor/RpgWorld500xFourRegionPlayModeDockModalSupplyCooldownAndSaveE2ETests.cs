using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeDockModalSupplyCooldownAndSaveE2ETests
    {
        [Test]
        public void AllFourRegions_DockOpenBlocksSupplyHotkey_CloseRecoversAndCooldownExpiresAcrossSaveReload()
        {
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

            for (int i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                var host = new GameObject($"DockModalSupplyCooldownE2E_{spec.MapId}");
                var ctrl = host.AddComponent<RpgWorld500xPlayModeController>();
                try
                {
                    var storage = new RpgWorld500xInMemorySaveSlotStorage();
                    ctrl.Initialize(
                        overrideMap: spec.MapId,
                        saveStorage: storage,
                        overrideTileSlices: new Sprite[] { null });

                    var boot = ctrl.Bootstrapper;
                    var supply = boot.Driver.Facade.BountyAndSupply;
                    supply.AddSaltSilver(500);
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        supply.TryPurchaseSupply("flare", 3),
                        $"[{spec.MapId}] Should purchase 3 flares.");
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        supply.TryPurchaseSupply("lamp_oil", 3),
                        $"[{spec.MapId}] Should purchase 3 lamp oils.");
                    ctrl.SupplyHotbarHud.Refresh(0f);

                    Assert.IsTrue(
                        ctrl.SaveSlotManager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string saveErr),
                        $"[{spec.MapId}] Slot1 baseline save should succeed: {saveErr}");

                    Assert.IsTrue(
                        ctrl.QuickMenuDockHud.TryClickModalButton(RpgWorld500xModalKind.WorldAtlas),
                        $"[{spec.MapId}] Dock click should open WorldAtlas modal.");
                    ctrl.ProcessInputFrame(
                        new RpgWorld500xInputFrame { RequestedSupplySlotIndex = flareSlotIndex },
                        0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.WorldAtlas, ctrl.MenuRouter.ActiveModal);
                    Assert.AreEqual(RpgWorld500xModalKind.WorldAtlas, ctrl.QuickMenuDockHud.ActiveHighlightedModal);
                    Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable);
                    Assert.AreEqual(3, supply.GetOwnedSupplyCount("flare"), $"[{spec.MapId}] Supply hotkey must be blocked while dock-opened modal is active.");
                    Assert.AreEqual(3, supply.GetOwnedSupplyCount("lamp_oil"));

                    Assert.IsTrue(
                        ctrl.QuickMenuDockHud.TryClickModalButton(RpgWorld500xModalKind.WorldAtlas),
                        $"[{spec.MapId}] Second dock click should close WorldAtlas modal.");
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.MenuRouter.ActiveModal);
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.QuickMenuDockHud.ActiveHighlightedModal);
                    Assert.IsTrue(ctrl.ReconPulseHud.IsScanButtonInteractable);

                    Assert.IsTrue(
                        ctrl.SupplyHotbarHud.TryClickUseSupply("flare", 10f),
                        $"[{spec.MapId}] Flare use should succeed after closing dock modal.");
                    Assert.AreEqual(2, supply.GetOwnedSupplyCount("flare"));
                    Assert.Greater(ctrl.SupplyHotbarHud.SupplyUseService.GetRemainingBuffSeconds("flare", 10f), 0f);

                    ctrl.ProcessInputFrame(
                        new RpgWorld500xInputFrame { QuickAutoSavePressed = true },
                        0.05f);
                    StringAssert.Contains("自动存档成功", ctrl.LastAutoSaveStatusZh);
                    Assert.IsTrue(ctrl.SaveSlotManager.InspectSlot(RpgWorld500xSaveSlotId.AutoSave).IsOccupied);

                    Assert.IsTrue(
                        ctrl.SupplyHotbarHud.TryClickUseSupply("flare", 130f),
                        $"[{spec.MapId}] Second flare use should succeed after cooldown elapses.");
                    Assert.AreEqual(1, supply.GetOwnedSupplyCount("flare"));

                    Assert.IsTrue(
                        ctrl.SaveSlotManager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string loadSlot1Err),
                        $"[{spec.MapId}] Loading Slot1 baseline should succeed: {loadSlot1Err}");
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(spec.MapId, boot.Driver.Facade.CurrentMapId);
                    Assert.AreEqual(3, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"));
                    Assert.AreEqual(3, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"));
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.MenuRouter.ActiveModal);

                    Assert.IsTrue(
                        ctrl.SaveSlotManager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.AutoSave, out _, out string loadAutoErr),
                        $"[{spec.MapId}] Loading AutoSave should restore post-first-use flare count: {loadAutoErr}");
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(spec.MapId, boot.Driver.Facade.CurrentMapId);
                    Assert.AreEqual(2, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"));
                    Assert.AreEqual(3, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"));

                    ctrl.Shutdown();
                    Assert.AreEqual(0, host.transform.childCount, spec.MapId.ToString());
                }
                finally
                {
                    ctrl.Shutdown();
                    Object.DestroyImmediate(host);
                }
            }
        }

        [Test]
        public void FourRegionTour_SupplyUseAcrossRegions_SlotCopyAndDeletePreserveIndependentSnapshots()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count, "Expected all 4 expanded world regions.");

            var host = new GameObject("FourRegionTourSlotCopyDeleteE2E");
            var ctrl = host.AddComponent<RpgWorld500xPlayModeController>();
            try
            {
                var storage = new RpgWorld500xInMemorySaveSlotStorage();
                ctrl.Initialize(
                    overrideMap: specs[0].MapId,
                    saveStorage: storage,
                    overrideTileSlices: new Sprite[] { null });

                var boot = ctrl.Bootstrapper;
                var supply = boot.Driver.Facade.BountyAndSupply;
                supply.AddSaltSilver(600);
                Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, supply.TryPurchaseSupply("flare", 2));
                Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, supply.TryPurchaseSupply("lamp_oil", 2));
                ctrl.SupplyHotbarHud.Refresh(0f);

                Assert.IsTrue(ctrl.SaveSlotManager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string err1), err1);

                Assert.IsTrue(boot.SwitchMap(specs[1].MapId));
                Assert.AreEqual(specs[1].MapId, boot.Driver.Facade.CurrentMapId);
                Assert.IsTrue(ctrl.SupplyHotbarHud.TryClickUseSupply("flare", 15f));
                Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"));
                Assert.IsTrue(ctrl.SaveSlotManager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot2, out _, out string err2), err2);
                Assert.IsTrue(
                    ctrl.SaveSlotManager.TryCopySlot(RpgWorld500xSaveSlotId.Slot2, RpgWorld500xSaveSlotId.Slot3, out string copyErr),
                    copyErr);

                Assert.IsTrue(boot.SwitchMap(specs[2].MapId));
                Assert.AreEqual(specs[2].MapId, boot.Driver.Facade.CurrentMapId);
                Assert.IsTrue(ctrl.SupplyHotbarHud.TryClickUseSupply("lamp_oil", 30f));
                Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"));
                ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { QuickAutoSavePressed = true }, 0.05f);
                StringAssert.Contains("自动存档成功", ctrl.LastAutoSaveStatusZh);

                Assert.IsTrue(boot.SwitchMap(specs[3].MapId));
                Assert.AreEqual(specs[3].MapId, boot.Driver.Facade.CurrentMapId);

                ctrl.SaveSlotManager.DeleteSlot(RpgWorld500xSaveSlotId.Slot2);
                Assert.IsFalse(ctrl.SaveSlotManager.InspectSlot(RpgWorld500xSaveSlotId.Slot2).IsOccupied);
                Assert.IsTrue(ctrl.SaveSlotManager.InspectSlot(RpgWorld500xSaveSlotId.Slot3).IsOccupied);

                Assert.IsTrue(ctrl.SaveSlotManager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.Slot3, out _, out string load3Err), load3Err);
                ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                Assert.AreEqual(specs[1].MapId, boot.Driver.Facade.CurrentMapId);
                Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"));
                Assert.AreEqual(2, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"));

                Assert.IsTrue(ctrl.SaveSlotManager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.AutoSave, out _, out string loadAutoErr), loadAutoErr);
                ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                Assert.AreEqual(specs[2].MapId, boot.Driver.Facade.CurrentMapId);
                Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"));
                Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"));

                Assert.IsTrue(ctrl.SaveSlotManager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string load1Err), load1Err);
                ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                Assert.AreEqual(specs[0].MapId, boot.Driver.Facade.CurrentMapId);
                Assert.AreEqual(2, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"));
                Assert.AreEqual(2, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"));

                ctrl.Shutdown();
                Assert.AreEqual(0, host.transform.childCount);
            }
            finally
            {
                ctrl.Shutdown();
                Object.DestroyImmediate(host);
            }
        }
    }
}
