using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeSlotChainContinuityE2ETests
    {
        [Test]
        public void AllFourRegions_PlayModeControllerAutoSaveOverwriteSlotCopyChainAndModalContinuityWork()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var host = new GameObject("FourRegionSlotChainContinuity_" + spec.MapId);
                var ctrl = host.AddComponent<RpgWorld500xPlayModeController>();
                try
                {
                    ctrl.Initialize(
                        overrideMap: spec.MapId,
                        saveStorage: new RpgWorld500xInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });

                    var boot = ctrl.Bootstrapper;
                    var shop = boot.Driver.Facade.BountyAndSupply;
                    var manager = ctrl.SaveSlotManager;

                    // 1. Capture initial QuickAutoSave, advance state, and overwrite AutoSave.
                    shop.AddSaltSilver(120);
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("flare", 1),
                        spec.MapId.ToString());
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { QuickAutoSavePressed = true }, 0.05f);
                    StringAssert.Contains("自动存档成功", ctrl.LastAutoSaveStatusZh, spec.MapId.ToString());

                    shop.AddSaltSilver(200);
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("flare", 2),
                        spec.MapId.ToString());
                    int expectedSilver = shop.SaltSilverBalance;
                    Assert.AreEqual(3, shop.GetOwnedSupplyCount("flare"), spec.MapId.ToString());

                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { QuickAutoSavePressed = true }, 0.05f);
                    StringAssert.Contains("自动存档成功", ctrl.LastAutoSaveStatusZh, spec.MapId.ToString());

                    // 2. Chain copy AutoSave -> Slot1 -> Slot2 -> Slot3, then delete upstream slots.
                    Assert.IsTrue(
                        manager.TryCopySlot(RpgWorld500xSaveSlotId.AutoSave, RpgWorld500xSaveSlotId.Slot1, out string copy1Err),
                        copy1Err);
                    Assert.IsTrue(
                        manager.TryCopySlot(RpgWorld500xSaveSlotId.Slot1, RpgWorld500xSaveSlotId.Slot2, out string copy2Err),
                        copy2Err);
                    Assert.IsTrue(
                        manager.TryCopySlot(RpgWorld500xSaveSlotId.Slot2, RpgWorld500xSaveSlotId.Slot3, out string copy3Err),
                        copy3Err);

                    Assert.IsTrue(manager.DeleteSlot(RpgWorld500xSaveSlotId.AutoSave), spec.MapId.ToString());
                    Assert.IsTrue(manager.DeleteSlot(RpgWorld500xSaveSlotId.Slot1), spec.MapId.ToString());
                    Assert.IsTrue(manager.DeleteSlot(RpgWorld500xSaveSlotId.Slot2), spec.MapId.ToString());
                    Assert.IsFalse(manager.InspectSlot(RpgWorld500xSaveSlotId.AutoSave).IsOccupied, spec.MapId.ToString());
                    Assert.IsFalse(manager.InspectSlot(RpgWorld500xSaveSlotId.Slot1).IsOccupied, spec.MapId.ToString());
                    Assert.IsFalse(manager.InspectSlot(RpgWorld500xSaveSlotId.Slot2).IsOccupied, spec.MapId.ToString());
                    Assert.IsTrue(manager.InspectSlot(RpgWorld500xSaveSlotId.Slot3).IsOccupied, spec.MapId.ToString());

                    // 3. Mutate live state, reload Slot3, and verify overwritten checkpoint restores intact.
                    shop.AddSaltSilver(400);
                    Assert.IsTrue(ctrl.SupplyHotbarHud.TryClickUseSupply("flare", 15f), spec.MapId.ToString());
                    Assert.AreEqual(2, shop.GetOwnedSupplyCount("flare"), spec.MapId.ToString());

                    Assert.IsTrue(
                        manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.Slot3, out _, out string loadErr),
                        loadErr);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);

                    Assert.AreEqual(spec.MapId, boot.Driver.Facade.CurrentMapId, spec.MapId.ToString());
                    Assert.AreEqual(expectedSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, spec.MapId.ToString());
                    Assert.AreEqual(3, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), spec.MapId.ToString());

                    // 4. Verify modal switching, dock highlight sync, and recon lock remain healthy after reload.
                    RpgWorld500xModalKind[] sequence =
                    {
                        RpgWorld500xModalKind.WorldAtlas,
                        RpgWorld500xModalKind.CacheAndShortcut,
                        RpgWorld500xModalKind.SaveSlots
                    };
                    for (int i = 0; i < sequence.Length; i++)
                    {
                        ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                        {
                            RequestedModalToggle = sequence[i]
                        }, 0.05f);
                        Assert.AreEqual(sequence[i], ctrl.MenuRouter.ActiveModal, spec.MapId + ":" + sequence[i]);
                        Assert.AreEqual(sequence[i], ctrl.QuickMenuDockHud.ActiveHighlightedModal, spec.MapId + ":" + sequence[i]);
                        Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId + ":" + sequence[i]);
                    }

                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { CloseModalPressed = true }, 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());
                    Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId.ToString());

                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.IsTrue(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId.ToString());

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
    }
}
