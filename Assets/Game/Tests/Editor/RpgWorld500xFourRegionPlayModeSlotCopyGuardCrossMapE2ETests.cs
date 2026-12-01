using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeSlotCopyGuardCrossMapE2ETests
    {
        [Test]
        public void AllFourRegions_SaveSlotWalletSummaryMatchesLiveWalletWithoutRewritingLegacyBalance()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);
            foreach (var spec in specs)
            {
                using (var boot = new RpgWorld500xSceneBootstrapper(
                    initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                {
                    var storage = new RpgWorld500xInMemorySaveSlotStorage();
                    var manager = new RpgWorld500xSaveSlotManager(storage);
                    string walletKey = RpgWorld500xFieldBountyAndSupplyService.WalletSaltSilverKey;
                    Assert.IsTrue(RpgWorld500xSaveSnapshotSerializer.TryDeserialize(
                        boot.ExportSaveJson(), out var snapshot, out string parseError), parseError);
                    snapshot.worldIntFlags.RemoveAll(entry => entry.key == walletKey);
                    snapshot.worldIntFlags.Add(new RpgWorld500xIntKeyEntry { key = walletKey, value = -37 });
                    Assert.IsTrue(boot.TryImportSaveJson(
                        RpgWorld500xSaveSnapshotSerializer.Serialize(snapshot), out string importError), importError);
                    Assert.AreEqual(0, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                    Assert.IsTrue(manager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot1,
                        out var saved, out string saveError), saveError);
                    Assert.AreEqual(0, saved.SaltSilverBalance);
                    Assert.IsTrue(storage.TryRead(RpgWorld500xSaveSlotManager.GetStorageKey(
                        RpgWorld500xSaveSlotId.Slot1), out string original));
                    Assert.AreEqual(0, manager.InspectSlot(RpgWorld500xSaveSlotId.Slot1).SaltSilverBalance);
                    Assert.AreEqual(-37, boot.Store[walletKey]);
                    Assert.IsTrue(manager.TryCopySlot(RpgWorld500xSaveSlotId.Slot1,
                        RpgWorld500xSaveSlotId.Slot2, out string copyError), copyError);
                    Assert.AreEqual(0, manager.InspectSlot(RpgWorld500xSaveSlotId.Slot2).SaltSilverBalance);
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(80);
                    Assert.AreEqual(80, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                    Assert.IsTrue(manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.Slot2,
                        out var loaded, out string loadError), loadError);
                    Assert.AreEqual(0, loaded.SaltSilverBalance);
                    Assert.AreEqual(0, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                    Assert.AreEqual(-37, boot.Store[walletKey]);
                    Assert.IsTrue(storage.TryRead(RpgWorld500xSaveSlotManager.GetStorageKey(
                        RpgWorld500xSaveSlotId.Slot1), out string after));
                    Assert.AreEqual(original, after);
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(42);
                    Assert.IsTrue(manager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot3,
                        out var recovered, out string recoveryError), recoveryError);
                    Assert.AreEqual(42, recovered.SaltSilverBalance);
                }
            }
        }

        [Test]
        public void AllFourRegions_PlayModeControllerRejectsEmptySlotCopyAndBouncesCrossRegionManualSlots()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            for (int i = 0; i < specs.Count; i++)
            {
                RpgWorldMapId startMap = specs[i].MapId;
                RpgWorldMapId nextMap = specs[(i + 1) % specs.Count].MapId;

                var host = new GameObject("FourRegionSlotCopyGuardCrossMap_" + startMap);
                var ctrl = host.AddComponent<RpgWorld500xPlayModeController>();
                try
                {
                    ctrl.Initialize(
                        overrideMap: startMap,
                        saveStorage: new RpgWorld500xInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });

                    var boot = ctrl.Bootstrapper;
                    var manager = ctrl.SaveSlotManager;

                    // 1. Copying from an empty slot must fail cleanly without occupying the target slot.
                    Assert.IsFalse(
                        manager.TryCopySlot(RpgWorld500xSaveSlotId.Slot2, RpgWorld500xSaveSlotId.Slot3, out _),
                        startMap.ToString());
                    Assert.IsFalse(manager.InspectSlot(RpgWorld500xSaveSlotId.Slot2).IsOccupied, startMap.ToString());
                    Assert.IsFalse(manager.InspectSlot(RpgWorld500xSaveSlotId.Slot3).IsOccupied, startMap.ToString());

                    // 2. Save Slot1 in startMap, verify deleting unoccupied Slot2 preserves Slot1.
                    var startShop = boot.Driver.Facade.BountyAndSupply;
                    startShop.AddSaltSilver(180);
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        startShop.TryPurchaseSupply("flare", 2),
                        startMap.ToString());
                    int slot1Silver = startShop.SaltSilverBalance;
                    Assert.IsTrue(
                        manager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string slot1Err),
                        slot1Err);

                    manager.DeleteSlot(RpgWorld500xSaveSlotId.Slot2);
                    Assert.IsFalse(manager.InspectSlot(RpgWorld500xSaveSlotId.Slot2).IsOccupied, startMap.ToString());
                    Assert.IsTrue(manager.InspectSlot(RpgWorld500xSaveSlotId.Slot1).IsOccupied, startMap.ToString());

                    // 3. Switch to nextMap, advance wallet/supply, and save Slot2 in nextMap.
                    Assert.IsTrue(boot.SwitchMap(nextMap), startMap + "->" + nextMap);
                    var nextShop = boot.Driver.Facade.BountyAndSupply;
                    nextShop.AddSaltSilver(150);
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        nextShop.TryPurchaseSupply("flare", 1),
                        nextMap.ToString());
                    int slot2Silver = nextShop.SaltSilverBalance;
                    Assert.AreEqual(3, nextShop.GetOwnedSupplyCount("flare"), nextMap.ToString());
                    Assert.IsTrue(
                        manager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot2, out _, out string slot2Err),
                        slot2Err);

                    // 4. Bounce Slot1 (startMap) <-> Slot2 (nextMap) and verify exact map/wallet/supply restoration.
                    Assert.IsTrue(
                        manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string load1Err),
                        load1Err);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(startMap, boot.Driver.Facade.CurrentMapId, startMap.ToString());
                    Assert.AreEqual(slot1Silver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, startMap.ToString());
                    Assert.AreEqual(2, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), startMap.ToString());

                    Assert.IsTrue(
                        manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.Slot2, out _, out string load2Err),
                        load2Err);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(nextMap, boot.Driver.Facade.CurrentMapId, nextMap.ToString());
                    Assert.AreEqual(slot2Silver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, nextMap.ToString());
                    Assert.AreEqual(3, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), nextMap.ToString());

                    // 5. Verify modal routing and recon lock remain functional after cross-map slot bounce.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                    {
                        RequestedModalToggle = RpgWorld500xModalKind.WorldAtlas
                    }, 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.WorldAtlas, ctrl.MenuRouter.ActiveModal, nextMap.ToString());
                    Assert.AreEqual(RpgWorld500xModalKind.WorldAtlas, ctrl.QuickMenuDockHud.ActiveHighlightedModal, nextMap.ToString());
                    Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, nextMap.ToString());

                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { CloseModalPressed = true }, 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.MenuRouter.ActiveModal, nextMap.ToString());
                    Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, nextMap.ToString());

                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.IsTrue(ctrl.ReconPulseHud.IsScanButtonInteractable, nextMap.ToString());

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
