using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeFullModalCycleAndSaveE2ETests
    {
        private static readonly KeyCode[] All16ModalKeys =
        {
            KeyCode.J, KeyCode.M, KeyCode.B, KeyCode.K,
            KeyCode.T, KeyCode.N, KeyCode.O, KeyCode.L,
            KeyCode.U, KeyCode.C, KeyCode.H, KeyCode.V,
            KeyCode.P, KeyCode.X, KeyCode.G, KeyCode.Y
        };

        [Test]
        public void AllFourRegions_PlayModeControllerReverse16ModalCyclePreservesReconLockAndSaveRollback()
        {
            var resolvedModals = new List<RpgWorld500xModalKind>(16);
            for (int i = 0; i < All16ModalKeys.Length; i++)
            {
                Assert.IsTrue(
                    RpgWorld500xPlayModeController.TryResolveModalHotkey(All16ModalKeys[i], out RpgWorld500xModalKind modal),
                    "Expected hotkey mapping for " + All16ModalKeys[i]);
                resolvedModals.Add(modal);
            }

            Assert.AreEqual(16, resolvedModals.Count);

            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var host = new GameObject("FourRegionReverse16ModalCycle_" + spec.MapId);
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

                    // 1. Seed wallet + dual supplies and capture Slot1 checkpoint.
                    shop.AddSaltSilver(250);
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("flare", 2),
                        spec.MapId.ToString());
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("lamp_oil", 1),
                        spec.MapId.ToString());
                    int savedSilver = shop.SaltSilverBalance;
                    Assert.IsTrue(
                        manager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string saveErr),
                        saveErr);

                    // 2. Cycle through all 16 modals in reverse order; dock sync and recon lock must hold throughout.
                    for (int i = resolvedModals.Count - 1; i >= 0; i--)
                    {
                        RpgWorld500xModalKind modal = resolvedModals[i];
                        ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                        {
                            RequestedModalToggle = modal
                        }, 0.05f);
                        Assert.AreEqual(modal, ctrl.MenuRouter.ActiveModal, spec.MapId + ":" + modal);
                        Assert.AreEqual(modal, ctrl.QuickMenuDockHud.ActiveHighlightedModal, spec.MapId + ":" + modal);
                        Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId + ":" + modal);
                    }

                    // 3. Close via Escape (closing frame retains recon lock), then restore recon on idle frame.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { CloseModalPressed = true }, 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.QuickMenuDockHud.ActiveHighlightedModal, spec.MapId.ToString());
                    Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId.ToString());

                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.IsTrue(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId.ToString());

                    // 4. Mutate wallet, reload Slot1, and verify exact restoration + zero-child Shutdown.
                    shop.AddSaltSilver(400);
                    Assert.IsTrue(
                        manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string loadErr),
                        loadErr);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);

                    Assert.AreEqual(spec.MapId, boot.Driver.Facade.CurrentMapId, spec.MapId.ToString());
                    Assert.AreEqual(savedSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, spec.MapId.ToString());
                    Assert.AreEqual(2, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), spec.MapId.ToString());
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
