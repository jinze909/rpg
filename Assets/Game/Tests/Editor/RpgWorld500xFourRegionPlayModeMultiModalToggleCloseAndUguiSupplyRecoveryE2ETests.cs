using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeMultiModalToggleCloseAndUguiSupplyRecoveryE2ETests
    {
        [Test]
        public void AllFourRegions_PlayModeControllerSameModalToggleClosesOnClosingFrameAndRecoversUguiSupplyAndAutoSave()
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

            Assert.Greater(flareSlotIndex, 0, "Expected flare in camp supply catalog");
            Assert.Greater(lampOilSlotIndex, 0, "Expected lamp_oil in camp supply catalog");

            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var host = new GameObject("FourRegionMultiModalToggleClose_" + spec.MapId);
                var ctrl = host.AddComponent<RpgWorld500xPlayModeController>();
                try
                {
                    ctrl.Initialize(
                        overrideMap: spec.MapId,
                        saveStorage: new RpgWorld500xInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });

                    var boot = ctrl.Bootstrapper;
                    var shop = boot.Driver.Facade.BountyAndSupply;
                    shop.AddSaltSilver(320);
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("flare", 2),
                        spec.MapId.ToString());
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("lamp_oil", 2),
                        spec.MapId.ToString());
                    int expectedSilver = shop.SaltSilverBalance;

                    ctrl.SupplyHotbarHud.Refresh(0f);
                    var flareBtn = host.transform.Find(
                        "World500xPlayModeUiRoot/World500xFieldSupplyHotbarHud/SupplyHotbarPanel/SupplySlot_flare")
                        .GetComponent<Button>();
                    var lampOilBtn = host.transform.Find(
                        "World500xPlayModeUiRoot/World500xFieldSupplyHotbarHud/SupplyHotbarPanel/SupplySlot_lamp_oil")
                        .GetComponent<Button>();
                    Assert.IsNotNull(flareBtn, spec.MapId.ToString());
                    Assert.IsNotNull(lampOilBtn, spec.MapId.ToString());

                    // 1. Open WorldAtlas via toggle while pressing flare hotkey: supply hotkey must stay blocked.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                    {
                        RequestedModalToggle = RpgWorld500xModalKind.WorldAtlas,
                        RequestedSupplySlotIndex = flareSlotIndex
                    }, 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.WorldAtlas, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());
                    Assert.AreEqual(RpgWorld500xModalKind.WorldAtlas, ctrl.QuickMenuDockHud.ActiveHighlightedModal, spec.MapId.ToString());
                    Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId.ToString());
                    Assert.AreEqual(2, shop.GetOwnedSupplyCount("flare"), spec.MapId.ToString());
                    Assert.AreEqual(2, shop.GetOwnedSupplyCount("lamp_oil"), spec.MapId.ToString());

                    // 2. Direct switch to CacheAndShortcut while pressing lamp_oil hotkey: still blocked.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                    {
                        RequestedModalToggle = RpgWorld500xModalKind.CacheAndShortcut,
                        RequestedSupplySlotIndex = lampOilSlotIndex
                    }, 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.CacheAndShortcut, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());
                    Assert.AreEqual(RpgWorld500xModalKind.CacheAndShortcut, ctrl.QuickMenuDockHud.ActiveHighlightedModal, spec.MapId.ToString());
                    Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId.ToString());
                    Assert.AreEqual(2, shop.GetOwnedSupplyCount("flare"), spec.MapId.ToString());
                    Assert.AreEqual(2, shop.GetOwnedSupplyCount("lamp_oil"), spec.MapId.ToString());

                    // 3. Same-modal toggle closes CacheAndShortcut on the closing frame while keeping recon and supply locked.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                    {
                        RequestedModalToggle = RpgWorld500xModalKind.CacheAndShortcut,
                        RequestedSupplySlotIndex = flareSlotIndex
                    }, 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.QuickMenuDockHud.ActiveHighlightedModal, spec.MapId.ToString());
                    Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId.ToString());
                    Assert.AreEqual(2, shop.GetOwnedSupplyCount("flare"), spec.MapId.ToString());
                    Assert.AreEqual(2, shop.GetOwnedSupplyCount("lamp_oil"), spec.MapId.ToString());

                    // 4. Next clean frame restores open-world recon and live UGUI supply hotbar clicks for both items.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.IsTrue(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId.ToString());
                    flareBtn.onClick.Invoke();
                    lampOilBtn.onClick.Invoke();
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("flare"), spec.MapId.ToString());
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"), spec.MapId.ToString());

                    // 5. QuickAutoSave persists post-recovery dual-supply stock across mutation and reload.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { QuickAutoSavePressed = true }, 0.05f);
                    StringAssert.Contains("自动存档成功", ctrl.LastAutoSaveStatusZh, spec.MapId.ToString());
                    Assert.IsTrue(ctrl.SaveSlotManager.InspectSlot(RpgWorld500xSaveSlotId.AutoSave).IsOccupied, spec.MapId.ToString());

                    shop.AddSaltSilver(250);
                    Assert.IsTrue(
                        ctrl.SaveSlotManager.TryLoadSlot(
                            boot,
                            RpgWorld500xSaveSlotId.AutoSave,
                            out _,
                            out string loadErr),
                        loadErr);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);

                    Assert.AreEqual(spec.MapId, boot.Driver.Facade.CurrentMapId, spec.MapId.ToString());
                    Assert.AreEqual(expectedSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, spec.MapId.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), spec.MapId.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), spec.MapId.ToString());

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
