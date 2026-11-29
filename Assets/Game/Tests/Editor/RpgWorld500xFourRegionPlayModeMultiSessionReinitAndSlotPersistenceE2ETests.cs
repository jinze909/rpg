using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeMultiSessionReinitAndSlotPersistenceE2ETests
    {
        [Test]
        public void AllFourRegions_SeparatePlayModeControllerInstancesShareStorage_AndRestoreAllSlotsAcrossCleanReinit()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count, "Expected all 4 expanded world regions.");

            for (int i = 0; i < specs.Count; i++)
            {
                RpgWorldMapId startMap = specs[i].MapId;
                RpgWorldMapId nextMap = specs[(i + 1) % specs.Count].MapId;
                RpgWorldMapId reinitMap = specs[(i + 2) % specs.Count].MapId;

                var sharedStorage = new RpgWorld500xInMemorySaveSlotStorage();
                int baselineSilver;

                // Session 1: populate Slot1 (startMap), AutoSave (startMap after flare), and Slot2 (nextMap after lamp_oil).
                var host1 = new GameObject("FourRegionMultiSession1_" + startMap);
                var ctrl1 = host1.AddComponent<RpgWorld500xPlayModeController>();
                try
                {
                    ctrl1.Initialize(
                        overrideMap: startMap,
                        saveStorage: sharedStorage,
                        overrideTileSlices: new Sprite[] { null });

                    var boot1 = ctrl1.Bootstrapper;
                    var manager1 = ctrl1.SaveSlotManager;
                    var shop1 = boot1.Driver.Facade.BountyAndSupply;
                    shop1.AddSaltSilver(480);
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop1.TryPurchaseSupply("flare", 2),
                        startMap.ToString());
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop1.TryPurchaseSupply("lamp_oil", 2),
                        startMap.ToString());
                    baselineSilver = shop1.SaltSilverBalance;
                    ctrl1.SupplyHotbarHud.Refresh(0f);

                    Assert.IsTrue(manager1.TrySaveSlot(boot1, RpgWorld500xSaveSlotId.Slot1, out _, out string err1), err1);

                    Assert.IsTrue(ctrl1.SupplyHotbarHud.TryClickUseSupply("flare", 10f), startMap.ToString());
                    Assert.AreEqual(1, shop1.GetOwnedSupplyCount("flare"), startMap.ToString());
                    ctrl1.ProcessInputFrame(new RpgWorld500xInputFrame { QuickAutoSavePressed = true }, 0.05f);
                    StringAssert.Contains("自动存档成功", ctrl1.LastAutoSaveStatusZh, startMap.ToString());

                    Assert.IsTrue(boot1.SwitchMap(nextMap), startMap + "->" + nextMap);
                    Assert.IsTrue(ctrl1.SupplyHotbarHud.TryClickUseSupply("lamp_oil", 25f), nextMap.ToString());
                    Assert.AreEqual(1, boot1.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), nextMap.ToString());
                    Assert.IsTrue(manager1.TrySaveSlot(boot1, RpgWorld500xSaveSlotId.Slot2, out _, out string err2), err2);

                    ctrl1.Shutdown();
                    Assert.AreEqual(0, host1.transform.childCount, startMap.ToString());
                }
                finally
                {
                    ctrl1.Shutdown();
                    Object.DestroyImmediate(host1);
                }

                // Session 2: cold-boot a brand-new controller on reinitMap sharing storage and verify all slots reload cleanly.
                var host2 = new GameObject("FourRegionMultiSession2_" + reinitMap);
                var ctrl2 = host2.AddComponent<RpgWorld500xPlayModeController>();
                try
                {
                    ctrl2.Initialize(
                        overrideMap: reinitMap,
                        saveStorage: sharedStorage,
                        overrideTileSlices: new Sprite[] { null });

                    var boot2 = ctrl2.Bootstrapper;
                    var manager2 = ctrl2.SaveSlotManager;

                    Assert.IsTrue(manager2.InspectSlot(RpgWorld500xSaveSlotId.Slot1).IsOccupied, reinitMap.ToString());
                    Assert.IsTrue(manager2.InspectSlot(RpgWorld500xSaveSlotId.Slot2).IsOccupied, reinitMap.ToString());
                    Assert.IsTrue(manager2.InspectSlot(RpgWorld500xSaveSlotId.AutoSave).IsOccupied, reinitMap.ToString());
                    Assert.IsFalse(manager2.InspectSlot(RpgWorld500xSaveSlotId.Slot3).IsOccupied, reinitMap.ToString());

                    Assert.IsTrue(manager2.TryLoadSlot(boot2, RpgWorld500xSaveSlotId.Slot2, out _, out string load2Err), load2Err);
                    ctrl2.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(nextMap, boot2.Driver.Facade.CurrentMapId, nextMap.ToString());
                    Assert.AreEqual(1, boot2.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), nextMap.ToString());
                    Assert.AreEqual(1, boot2.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), nextMap.ToString());
                    Assert.IsTrue(ctrl2.ReconPulseHud.IsScanButtonInteractable, nextMap.ToString());

                    Assert.IsTrue(manager2.TryLoadSlot(boot2, RpgWorld500xSaveSlotId.AutoSave, out _, out string loadAutoErr), loadAutoErr);
                    ctrl2.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(startMap, boot2.Driver.Facade.CurrentMapId, startMap.ToString());
                    Assert.AreEqual(1, boot2.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), startMap.ToString());
                    Assert.AreEqual(2, boot2.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), startMap.ToString());

                    Assert.IsTrue(manager2.TryLoadSlot(boot2, RpgWorld500xSaveSlotId.Slot1, out _, out string load1Err), load1Err);
                    ctrl2.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(startMap, boot2.Driver.Facade.CurrentMapId, startMap.ToString());
                    Assert.AreEqual(baselineSilver, boot2.Driver.Facade.BountyAndSupply.SaltSilverBalance, startMap.ToString());
                    Assert.AreEqual(2, boot2.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), startMap.ToString());
                    Assert.AreEqual(2, boot2.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), startMap.ToString());

                    Assert.IsTrue(ctrl2.QuickMenuDockHud.TryClickModalButton(RpgWorld500xModalKind.WorldAtlas), startMap.ToString());
                    ctrl2.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.WorldAtlas, ctrl2.MenuRouter.ActiveModal, startMap.ToString());
                    Assert.IsFalse(ctrl2.ReconPulseHud.IsScanButtonInteractable, startMap.ToString());

                    ctrl2.ProcessInputFrame(new RpgWorld500xInputFrame { CloseModalPressed = true }, 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl2.MenuRouter.ActiveModal, startMap.ToString());
                    ctrl2.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.IsTrue(ctrl2.ReconPulseHud.IsScanButtonInteractable, startMap.ToString());

                    ctrl2.Shutdown();
                    Assert.AreEqual(0, host2.transform.childCount, startMap.ToString());
                }
                finally
                {
                    ctrl2.Shutdown();
                    Object.DestroyImmediate(host2);
                }
            }
        }
    }
}
