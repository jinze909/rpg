using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeClosingFrameSupplyLockE2ETests
    {
        [Test]
        public void AllFourRegions_PlayModeControllerClosingFrameBlocksFlareHotkeyAndNextFrameRecovers()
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
                var host = new GameObject("FourRegionClosingFrameSupplyLock_" + spec.MapId);
                var ctrl = host.AddComponent<RpgWorld500xPlayModeController>();
                try
                {
                    ctrl.Initialize(
                        overrideMap: spec.MapId,
                        saveStorage: new RpgWorld500xInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });

                    var shop = ctrl.Bootstrapper.Driver.Facade.BountyAndSupply;
                    shop.AddSaltSilver(200);
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("flare", 2),
                        spec.MapId.ToString());

                    // 1. Open SaveSlots modal via dock button.
                    Assert.IsTrue(
                        ctrl.QuickMenuDockHud.TryClickModalButton(RpgWorld500xModalKind.SaveSlots),
                        spec.MapId.ToString());
                    Assert.AreEqual(RpgWorld500xModalKind.SaveSlots, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());

                    // 2. Combined Escape + flare hotkey on the closing frame must close modal without spending flare.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                    {
                        CloseModalPressed = true,
                        RequestedSupplySlotIndex = flareSlotIndex
                    }, 0.1f);
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());
                    Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId.ToString());
                    Assert.AreEqual(2, shop.GetOwnedSupplyCount("flare"), spec.MapId.ToString());

                    // 3. Next open-world frame restores both recon availability and flare hotkey consumption.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                    {
                        RequestedSupplySlotIndex = flareSlotIndex
                    }, 0.1f);
                    Assert.IsTrue(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId.ToString());
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("flare"), spec.MapId.ToString());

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
