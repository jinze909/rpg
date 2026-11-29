using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeSupplyUguiButtonsE2ETests
    {
        [Test]
        public void AllFourRegions_PlayModeControllerSupplyUguiButtonsConsumeDistinctItemsAndRollBackOnSlotLoad()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var host = new GameObject("FourRegionSupplyUguiButtons_" + spec.MapId);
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

                    // 1. Fund wallet, buy lamp_oil x2 + flare x1, refresh hotbar, and resolve live UGUI buttons.
                    shop.AddSaltSilver(320);
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("lamp_oil", 2),
                        spec.MapId.ToString());
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("flare", 1),
                        spec.MapId.ToString());
                    int savedSilver = shop.SaltSilverBalance;

                    ctrl.SupplyHotbarHud.Refresh(0f);
                    var lampOilBtn = host.transform.Find(
                        "World500xPlayModeUiRoot/World500xFieldSupplyHotbarHud/SupplyHotbarPanel/SupplySlot_lamp_oil")
                        .GetComponent<Button>();
                    var flareBtn = host.transform.Find(
                        "World500xPlayModeUiRoot/World500xFieldSupplyHotbarHud/SupplyHotbarPanel/SupplySlot_flare")
                        .GetComponent<Button>();
                    Assert.IsNotNull(lampOilBtn, spec.MapId.ToString());
                    Assert.IsNotNull(flareBtn, spec.MapId.ToString());
                    Assert.IsTrue(lampOilBtn.IsInteractable(), spec.MapId.ToString());
                    Assert.IsTrue(flareBtn.IsInteractable(), spec.MapId.ToString());

                    // 2. Click live UGUI lamp_oil button, verify stock + buff, and save Slot1.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.1f);
                    lampOilBtn.onClick.Invoke();
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"), spec.MapId.ToString());
                    Assert.Greater(
                        ctrl.SupplyHotbarHud.SupplyUseService.GetRemainingBuffSeconds("lamp_oil", 0.1f),
                        0f,
                        spec.MapId.ToString());

                    Assert.IsTrue(
                        manager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string saveErr),
                        saveErr);

                    // 3. Open/close CacheAndShortcut modal, recover open-world frame, and click live UGUI flare button.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                    {
                        RequestedModalToggle = RpgWorld500xModalKind.CacheAndShortcut
                    }, 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.CacheAndShortcut, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());

                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { CloseModalPressed = true }, 0.05f);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.IsTrue(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId.ToString());

                    flareBtn.onClick.Invoke();
                    Assert.AreEqual(0, shop.GetOwnedSupplyCount("flare"), spec.MapId.ToString());
                    Assert.IsFalse(ctrl.SupplyHotbarHud.TryClickUseSupply("flare", 120f), spec.MapId.ToString());

                    // 4. Reload Slot1 and confirm flare restores to 1 while lamp_oil stays 1 and wallet matches.
                    Assert.IsTrue(
                        manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string loadErr),
                        loadErr);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);

                    Assert.AreEqual(spec.MapId, boot.Driver.Facade.CurrentMapId, spec.MapId.ToString());
                    Assert.AreEqual(savedSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, spec.MapId.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), spec.MapId.ToString());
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
