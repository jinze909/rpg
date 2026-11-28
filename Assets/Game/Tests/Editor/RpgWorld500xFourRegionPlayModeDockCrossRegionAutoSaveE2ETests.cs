using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeDockCrossRegionAutoSaveE2ETests
    {
        [Test]
        public void AllFourRegions_PlayModeControllerDockModalClicksWorkAcrossRegionSwitchAndAutoSaveBounce()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            for (int i = 0; i < specs.Count; i++)
            {
                RpgWorldMapId startMap = specs[i].MapId;
                RpgWorldMapId nextMap = specs[(i + 1) % specs.Count].MapId;

                var host = new GameObject("FourRegionDockCrossRegionAutoSave_" + startMap);
                var ctrl = host.AddComponent<RpgWorld500xPlayModeController>();
                try
                {
                    ctrl.Initialize(
                        overrideMap: startMap,
                        saveStorage: new RpgWorld500xInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });

                    var boot = ctrl.Bootstrapper;
                    var manager = ctrl.SaveSlotManager;

                    // 1. Switch modals via QuickMenuDockHud in startMap and close cleanly.
                    Assert.IsTrue(
                        ctrl.QuickMenuDockHud.TryClickModalButton(RpgWorld500xModalKind.FieldRumorAndLore),
                        startMap.ToString());
                    Assert.AreEqual(RpgWorld500xModalKind.FieldRumorAndLore, ctrl.MenuRouter.ActiveModal, startMap.ToString());
                    Assert.IsTrue(
                        ctrl.QuickMenuDockHud.TryClickModalButton(RpgWorld500xModalKind.ExpeditionDigest),
                        startMap.ToString());
                    Assert.AreEqual(RpgWorld500xModalKind.ExpeditionDigest, ctrl.MenuRouter.ActiveModal, startMap.ToString());

                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { CloseModalPressed = true }, 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.MenuRouter.ActiveModal, startMap.ToString());
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.IsTrue(ctrl.ReconPulseHud.IsScanButtonInteractable, startMap.ToString());

                    // 2. Fund wallet, buy flare + lamp_oil, and save Slot1 in startMap.
                    var startShop = boot.Driver.Facade.BountyAndSupply;
                    startShop.AddSaltSilver(240);
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        startShop.TryPurchaseSupply("flare", 1),
                        startMap.ToString());
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        startShop.TryPurchaseSupply("lamp_oil", 1),
                        startMap.ToString());
                    int baselineSilver = startShop.SaltSilverBalance;
                    Assert.IsTrue(
                        manager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string slot1Err),
                        slot1Err);

                    // 3. Switch to nextMap, verify dock click on WorldGazetteer, consume flare, and QuickAutoSave.
                    Assert.IsTrue(boot.SwitchMap(nextMap), startMap + "->" + nextMap);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.IsTrue(
                        ctrl.QuickMenuDockHud.TryClickModalButton(RpgWorld500xModalKind.WorldGazetteer),
                        nextMap.ToString());
                    Assert.AreEqual(RpgWorld500xModalKind.WorldGazetteer, ctrl.MenuRouter.ActiveModal, nextMap.ToString());

                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { CloseModalPressed = true }, 0.05f);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.IsTrue(ctrl.ReconPulseHud.IsScanButtonInteractable, nextMap.ToString());

                    Assert.IsTrue(ctrl.SupplyHotbarHud.TryClickUseSupply("flare", 15f), nextMap.ToString());
                    Assert.AreEqual(0, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), nextMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), nextMap.ToString());

                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { QuickAutoSavePressed = true }, 0.05f);
                    StringAssert.Contains("自动存档成功", ctrl.LastAutoSaveStatusZh, nextMap.ToString());

                    // 4. Bounce Slot1 (startMap, 1/1) <-> AutoSave (nextMap, 0/1) and verify exact state.
                    Assert.IsTrue(
                        manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string load1Err),
                        load1Err);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(startMap, boot.Driver.Facade.CurrentMapId, startMap.ToString());
                    Assert.AreEqual(baselineSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, startMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), startMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), startMap.ToString());

                    Assert.IsTrue(
                        manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.AutoSave, out _, out string loadAutoErr),
                        loadAutoErr);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(nextMap, boot.Driver.Facade.CurrentMapId, nextMap.ToString());
                    Assert.AreEqual(baselineSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, nextMap.ToString());
                    Assert.AreEqual(0, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), nextMap.ToString());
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
