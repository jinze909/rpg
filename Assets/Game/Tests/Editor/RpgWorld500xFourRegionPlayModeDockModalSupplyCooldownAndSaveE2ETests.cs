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
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count, "Expected all 4 expanded world regions.");

            for (int i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                var go = new GameObject($"DockModalSupplyCooldownE2E_{spec.MapId}");
                var ctrl = go.AddComponent<RpgWorld500xPlayModeController>();
                try
                {
                    var storage = new RpgWorld500xInMemorySaveSlotStorage();
                    ctrl.Initialize(
                        overrideMap: spec.MapId,
                        saveStorage: storage,
                        overrideTileSlices: new Sprite[] { null });

                    var supply = ctrl.Bootstrapper.BountyAndSupply;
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
                        ctrl.SaveSlotManager.TrySaveSlot(RpgWorld500xSaveSlotId.Slot1, out string saveErr),
                        $"[{spec.MapId}] Slot1 baseline save should succeed: {saveErr}");

                    Assert.IsTrue(
                        ctrl.QuickMenuDockHud.TryClickModalButton(RpgWorld500xModalId.Map),
                        $"[{spec.MapId}] Dock click should open Map modal.");
                    Assert.AreEqual(RpgWorld500xModalId.Map, ctrl.MenuRouter.ActiveModal);
                    Assert.AreEqual(RpgWorld500xModalId.Map, ctrl.QuickMenuDockHud.ActiveHighlightedModal);
                    Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable);

                    ctrl.ProcessInputFrame(
                        new RpgWorld500xInputFrame { RequestedSupplySlotIndex = 1 },
                        0.016f);
                    Assert.AreEqual(3, supply.GetOwnedSupplyCount("flare"), $"[{spec.MapId}] Supply hotkey must be blocked while dock-opened modal is active.");
                    Assert.AreEqual(3, supply.GetOwnedSupplyCount("lamp_oil"));
                    Assert.AreEqual(RpgWorld500xModalId.Map, ctrl.MenuRouter.ActiveModal);

                    Assert.IsTrue(
                        ctrl.QuickMenuDockHud.TryClickModalButton(RpgWorld500xModalId.Map),
                        $"[{spec.MapId}] Second dock click should close Map modal.");
                    Assert.AreEqual(RpgWorld500xModalId.None, ctrl.MenuRouter.ActiveModal);
                    Assert.AreEqual(RpgWorld500xModalId.None, ctrl.QuickMenuDockHud.ActiveHighlightedModal);
                    Assert.IsTrue(ctrl.ReconPulseHud.IsScanButtonInteractable);

                    Assert.IsTrue(
                        ctrl.SupplyHotbarHud.TryClickUseSupply("flare", 10f),
                        $"[{spec.MapId}] Flare use should succeed after closing dock modal.");
                    Assert.AreEqual(2, supply.GetOwnedSupplyCount("flare"));
                    Assert.Greater(ctrl.SupplyHotbarHud.SupplyUseService.GetRemainingBuffSeconds("flare", 10f), 0f);

                    ctrl.ProcessInputFrame(
                        new RpgWorld500xInputFrame { QuickAutoSavePressed = true },
                        0.016f);
                    StringAssert.Contains("自动存档成功", ctrl.LastAutoSaveStatusZh);
                    Assert.IsTrue(ctrl.SaveSlotManager.InspectSlot(RpgWorld500xSaveSlotId.AutoSave).Exists);

                    Assert.IsTrue(
                        ctrl.SupplyHotbarHud.TryClickUseSupply("flare", 130f),
                        $"[{spec.MapId}] Second flare use should succeed after cooldown elapses.");
                    Assert.AreEqual(1, supply.GetOwnedSupplyCount("flare"));

                    Assert.IsTrue(
                        ctrl.SaveSlotManager.TryLoadSlot(RpgWorld500xSaveSlotId.Slot1, out string loadSlot1Err),
                        $"[{spec.MapId}] Loading Slot1 baseline should succeed: {loadSlot1Err}");
                    Assert.AreEqual(spec.MapId, ctrl.Bootstrapper.Driver.Facade.CurrentMapId);
                    Assert.AreEqual(3, ctrl.Bootstrapper.BountyAndSupply.GetOwnedSupplyCount("flare"));
                    Assert.AreEqual(3, ctrl.Bootstrapper.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"));
                    Assert.AreEqual(RpgWorld500xModalId.None, ctrl.MenuRouter.ActiveModal);

                    Assert.IsTrue(
                        ctrl.SaveSlotManager.TryLoadSlot(RpgWorld500xSaveSlotId.AutoSave, out string loadAutoErr),
                        $"[{spec.MapId}] Loading AutoSave should restore post-first-use flare count: {loadAutoErr}");
                    Assert.AreEqual(spec.MapId, ctrl.Bootstrapper.Driver.Facade.CurrentMapId);
                    Assert.AreEqual(2, ctrl.Bootstrapper.BountyAndSupply.GetOwnedSupplyCount("flare"));
                    Assert.AreEqual(3, ctrl.Bootstrapper.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"));
                }
                finally
                {
                    ctrl.Shutdown();
                    Object.DestroyImmediate(go);
                }
            }
        }

        [Test]
        public void FourRegionTour_SupplyUseAcrossRegions_SlotCopyAndDeletePreserveIndependentSnapshots()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count, "Expected all 4 expanded world regions.");

            var go = new GameObject("FourRegionTourSlotCopyDeleteE2E");
            var ctrl = go.AddComponent<RpgWorld500xPlayModeController>();
            try
            {
                var storage = new RpgWorld500xInMemorySaveSlotStorage();
                ctrl.Initialize(
                    overrideMap: specs[0].MapId,
                    saveStorage: storage,
                    overrideTileSlices: new Sprite[] { null });

                var supply = ctrl.Bootstrapper.BountyAndSupply;
                supply.AddSaltSilver(600);
                Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, supply.TryPurchaseSupply("flare", 2));
                Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, supply.TryPurchaseSupply("lamp_oil", 2));
                ctrl.SupplyHotbarHud.Refresh(0f);

                Assert.IsTrue(ctrl.SaveSlotManager.TrySaveSlot(RpgWorld500xSaveSlotId.Slot1, out string err1), err1);

                ctrl.Bootstrapper.SwitchMap(specs[1].MapId);
                Assert.AreEqual(specs[1].MapId, ctrl.Bootstrapper.Driver.Facade.CurrentMapId);
                Assert.IsTrue(ctrl.SupplyHotbarHud.TryClickUseSupply("flare", 15f));
                Assert.AreEqual(1, ctrl.Bootstrapper.BountyAndSupply.GetOwnedSupplyCount("flare"));
                Assert.IsTrue(ctrl.SaveSlotManager.TrySaveSlot(RpgWorld500xSaveSlotId.Slot2, out string err2), err2);
                Assert.IsTrue(
                    ctrl.SaveSlotManager.TryCopySlot(RpgWorld500xSaveSlotId.Slot2, RpgWorld500xSaveSlotId.Slot3, out string copyErr),
                    copyErr);

                ctrl.Bootstrapper.SwitchMap(specs[2].MapId);
                Assert.AreEqual(specs[2].MapId, ctrl.Bootstrapper.Driver.Facade.CurrentMapId);
                Assert.IsTrue(ctrl.SupplyHotbarHud.TryClickUseSupply("lamp_oil", 30f));
                Assert.AreEqual(1, ctrl.Bootstrapper.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"));
                ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { QuickAutoSavePressed = true }, 0.016f);
                StringAssert.Contains("自动存档成功", ctrl.LastAutoSaveStatusZh);

                ctrl.Bootstrapper.SwitchMap(specs[3].MapId);
                Assert.AreEqual(specs[3].MapId, ctrl.Bootstrapper.Driver.Facade.CurrentMapId);

                ctrl.SaveSlotManager.DeleteSlot(RpgWorld500xSaveSlotId.Slot2);
                Assert.IsFalse(ctrl.SaveSlotManager.InspectSlot(RpgWorld500xSaveSlotId.Slot2).Exists);
                Assert.IsTrue(ctrl.SaveSlotManager.InspectSlot(RpgWorld500xSaveSlotId.Slot3).Exists);

                Assert.IsTrue(ctrl.SaveSlotManager.TryLoadSlot(RpgWorld500xSaveSlotId.Slot3, out string load3Err), load3Err);
                Assert.AreEqual(specs[1].MapId, ctrl.Bootstrapper.Driver.Facade.CurrentMapId);
                Assert.AreEqual(1, ctrl.Bootstrapper.BountyAndSupply.GetOwnedSupplyCount("flare"));
                Assert.AreEqual(2, ctrl.Bootstrapper.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"));

                Assert.IsTrue(ctrl.SaveSlotManager.TryLoadSlot(RpgWorld500xSaveSlotId.AutoSave, out string loadAutoErr), loadAutoErr);
                Assert.AreEqual(specs[2].MapId, ctrl.Bootstrapper.Driver.Facade.CurrentMapId);
                Assert.AreEqual(1, ctrl.Bootstrapper.BountyAndSupply.GetOwnedSupplyCount("flare"));
                Assert.AreEqual(1, ctrl.Bootstrapper.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"));

                Assert.IsTrue(ctrl.SaveSlotManager.TryLoadSlot(RpgWorld500xSaveSlotId.Slot1, out string load1Err), load1Err);
                Assert.AreEqual(specs[0].MapId, ctrl.Bootstrapper.Driver.Facade.CurrentMapId);
                Assert.AreEqual(2, ctrl.Bootstrapper.BountyAndSupply.GetOwnedSupplyCount("flare"));
                Assert.AreEqual(2, ctrl.Bootstrapper.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"));
            }
            finally
            {
                ctrl.Shutdown();
                Object.DestroyImmediate(go);
            }
        }
    }
}
