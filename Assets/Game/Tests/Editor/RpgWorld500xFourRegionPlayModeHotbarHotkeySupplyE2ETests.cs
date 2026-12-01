using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeHotbarHotkeySupplyE2ETests
    {
        [Test]
        public void AllFourRegions_PlayModeControllerSupplyHotkeyConsumesActivatesBuffRespectsModalLockAndRollsBack()
        {
            var supplies = RpgWorld500xBountyAndSupplyCatalog.GetCampSupplies();
            int lampOilSlotIndex = 0;
            for (int i = 0; i < supplies.Count; i++)
            {
                if (supplies[i].Id == "lamp_oil")
                {
                    lampOilSlotIndex = i + 1;
                    break;
                }
            }

            Assert.Greater(lampOilSlotIndex, 0, "Expected lamp_oil in camp supply catalog");

            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var host = new GameObject("FourRegionHotbarHotkeySupply_" + spec.MapId);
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

                    // 1. Fund wallet, buy lamp_oil x2, and save Slot1 checkpoint.
                    shop.AddSaltSilver(240);
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("lamp_oil", 2),
                        spec.MapId.ToString());
                    int savedSilver = shop.SaltSilverBalance;
                    Assert.IsTrue(
                        manager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string saveErr),
                        saveErr);

                    // 2. Consume lamp_oil via keyboard RequestedSupplySlotIndex and verify active buff.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                    {
                        RequestedSupplySlotIndex = lampOilSlotIndex
                    }, 0.1f);
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"), spec.MapId.ToString());
                    Assert.Greater(
                        ctrl.SupplyHotbarHud.SupplyUseService.GetRemainingBuffSeconds("lamp_oil", 0.1f),
                        0f,
                        spec.MapId.ToString());

                    // 3. Open WorldAtlas modal and verify keyboard supply hotkey is blocked while modal is open.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                    {
                        RequestedModalToggle = RpgWorld500xModalKind.WorldAtlas
                    }, 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.WorldAtlas, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());

                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                    {
                        RequestedSupplySlotIndex = lampOilSlotIndex
                    }, 0.1f);
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"), spec.MapId.ToString());

                    // 4. Close modal, reload Slot1, and verify stock and wallet restore cleanly.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { CloseModalPressed = true }, 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());

                    Assert.IsTrue(
                        manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string loadErr),
                        loadErr);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);

                    Assert.AreEqual(spec.MapId, boot.Driver.Facade.CurrentMapId, spec.MapId.ToString());
                    Assert.AreEqual(savedSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, spec.MapId.ToString());
                    Assert.AreEqual(2, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), spec.MapId.ToString());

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
        public void AllFourRegions_OpeningAndSwitchingModalSuppressSimultaneousWorldActions()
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

            Assert.Greater(flareSlotIndex, 0);
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);
            foreach (RpgExpandedMapSpec spec in specs)
            {
                var host = new GameObject("FourRegionModalOpeningGuard_" + spec.MapId);
                var ctrl = host.AddComponent<RpgWorld500xPlayModeController>();
                try
                {
                    ctrl.Initialize(
                        overrideMap: spec.MapId,
                        saveStorage: new RpgWorld500xInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });

                    var facade = ctrl.Bootstrapper.Driver.Facade;
                    var shop = facade.BountyAndSupply;
                    shop.AddSaltSilver(240);
                    Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("flare", 2), spec.MapId.ToString());
                    int silver = shop.SaltSilverBalance;
                    Vector2 position = facade.Session.Host.PlayerPosition;
                    Assert.IsTrue(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId.ToString());

                    // Both opening a modal and switching to another modal take precedence
                    // over simultaneous movement, recon, interaction and supply requests.
                    foreach (var kind in new[] { RpgWorld500xModalKind.WorldAtlas, RpgWorld500xModalKind.SaveSlots })
                    {
                        ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                        {
                            RequestedModalToggle = kind,
                            RequestedSupplySlotIndex = flareSlotIndex,
                            ReconPulsePressed = true,
                            Move = Vector2.right,
                            Sprint = true,
                            InteractPressed = true
                        }, 0.1f);

                        string context = spec.MapId + ":" + kind;
                        Assert.AreEqual(kind, ctrl.MenuRouter.ActiveModal, context);
                        Assert.AreEqual(kind, ctrl.QuickMenuDockHud.ActiveHighlightedModal, context);
                        Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, context);
                        Assert.AreEqual(2, shop.GetOwnedSupplyCount("flare"), context);
                        Assert.AreEqual(silver, shop.SaltSilverBalance, context);
                        Assert.AreEqual(position, facade.Session.Host.PlayerPosition, context);
                    }

                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { CloseModalPressed = true }, 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.MenuRouter.ActiveModal);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.IsTrue(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId.ToString());
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                    {
                        RequestedSupplySlotIndex = flareSlotIndex
                    }, 0.1f);
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("flare"), spec.MapId.ToString());
                    Assert.AreEqual(silver, shop.SaltSilverBalance, spec.MapId.ToString());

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
