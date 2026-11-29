using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeModalSwitchSupplyLockE2ETests
    {
        [Test]
        public void AllFourRegions_PlayModeControllerBlocksSupplyHotkeysAcrossDirectModalSwitchAndRecovers()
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

            Assert.Greater(flareSlotIndex, 0, "Expected flare in camp supply catalog");

            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var host = new GameObject("FourRegionModalSwitchSupplyLock_" + spec.MapId);
                var ctrl = host.AddComponent<RpgWorld500xPlayModeController>();
                try
                {
                    ctrl.Initialize(
                        overrideMap: spec.MapId,
                        saveStorage: new RpgWorld500xInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });

                    var boot = ctrl.Bootstrapper;
                    var shop = boot.Driver.Facade.BountyAndSupply;
                    shop.AddSaltSilver(240);
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("flare", 2),
                        spec.MapId.ToString());
                    int expectedSilver = shop.SaltSilverBalance;

                    ctrl.SupplyHotbarHud.Refresh(0f);
                    var flareBtn = host.transform.Find(
                        "World500xPlayModeUiRoot/World500xFieldSupplyHotbarHud/SupplyHotbarPanel/SupplySlot_flare")
                        .GetComponent<Button>();
                    Assert.IsNotNull(flareBtn, spec.MapId.ToString());

                    // 1. Open WorldGazetteer and verify supply hotkey is blocked.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                    {
                        RequestedModalToggle = RpgWorld500xModalKind.WorldGazetteer,
                        RequestedSupplySlotIndex = flareSlotIndex
                    }, 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.WorldGazetteer, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());
                    Assert.AreEqual(RpgWorld500xModalKind.WorldGazetteer, ctrl.QuickMenuDockHud.ActiveHighlightedModal, spec.MapId.ToString());
                    Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId.ToString());
                    Assert.AreEqual(2, shop.GetOwnedSupplyCount("flare"), spec.MapId.ToString());

                    // 2. Direct switch to ExpeditionDigest must continue blocking supply hotkey.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                    {
                        RequestedModalToggle = RpgWorld500xModalKind.ExpeditionDigest,
                        RequestedSupplySlotIndex = flareSlotIndex
                    }, 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.ExpeditionDigest, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());
                    Assert.AreEqual(RpgWorld500xModalKind.ExpeditionDigest, ctrl.QuickMenuDockHud.ActiveHighlightedModal, spec.MapId.ToString());
                    Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId.ToString());
                    Assert.AreEqual(2, shop.GetOwnedSupplyCount("flare"), spec.MapId.ToString());

                    // 3. Closing frame keeps both recon and supply hotkey blocked; next frame restores UGUI click.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                    {
                        CloseModalPressed = true,
                        RequestedSupplySlotIndex = flareSlotIndex
                    }, 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());
                    Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId.ToString());
                    Assert.AreEqual(2, shop.GetOwnedSupplyCount("flare"), spec.MapId.ToString());

                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.IsTrue(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId.ToString());
                    flareBtn.onClick.Invoke();
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("flare"), spec.MapId.ToString());

                    // 4. QuickAutoSave persists post-recovery stock across mutation and reload.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { QuickAutoSavePressed = true }, 0.05f);
                    StringAssert.Contains("自动存档成功", ctrl.LastAutoSaveStatusZh, spec.MapId.ToString());

                    shop.AddSaltSilver(300);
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
