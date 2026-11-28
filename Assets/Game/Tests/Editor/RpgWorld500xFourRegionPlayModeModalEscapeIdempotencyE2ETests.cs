using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeModalEscapeIdempotencyE2ETests
    {
        [Test]
        public void AllFourRegions_PlayModeControllerIdleEscapeAndRepeatedSameModalTogglesStayClean()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            RpgWorld500xModalKind[] modals =
            {
                RpgWorld500xModalKind.WorldAtlas,
                RpgWorld500xModalKind.CacheAndShortcut,
                RpgWorld500xModalKind.FieldRumorAndLore,
                RpgWorld500xModalKind.SaveSlots,
                RpgWorld500xModalKind.WorldGazetteer,
                RpgWorld500xModalKind.ExpeditionDigest
            };

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var host = new GameObject("FourRegionModalEscapeIdempotency_" + spec.MapId);
                var ctrl = host.AddComponent<RpgWorld500xPlayModeController>();
                try
                {
                    ctrl.Initialize(
                        overrideMap: spec.MapId,
                        saveStorage: new RpgWorld500xInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });

                    // 1. Pressing CloseModalPressed while no modal is open is a clean no-op.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { CloseModalPressed = true }, 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.QuickMenuDockHud.ActiveHighlightedModal, spec.MapId.ToString());

                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.IsTrue(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId.ToString());

                    // 2. Same-modal toggle opens on first press and closes cleanly on second press.
                    for (int i = 0; i < modals.Length; i++)
                    {
                        RpgWorld500xModalKind modal = modals[i];
                        ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                        {
                            RequestedModalToggle = modal
                        }, 0.05f);
                        Assert.AreEqual(modal, ctrl.MenuRouter.ActiveModal, spec.MapId + ":" + modal);
                        Assert.AreEqual(modal, ctrl.QuickMenuDockHud.ActiveHighlightedModal, spec.MapId + ":" + modal);
                        Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId + ":" + modal);

                        ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                        {
                            RequestedModalToggle = modal
                        }, 0.05f);
                        Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.MenuRouter.ActiveModal, spec.MapId + ":" + modal);
                        Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.QuickMenuDockHud.ActiveHighlightedModal, spec.MapId + ":" + modal);
                    }

                    // 3. After rapid toggles, idle frame restores recon and QuickAutoSave persists wallet/supply.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.IsTrue(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId.ToString());

                    var boot = ctrl.Bootstrapper;
                    var shop = boot.Driver.Facade.BountyAndSupply;
                    shop.AddSaltSilver(140);
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("flare", 1),
                        spec.MapId.ToString());
                    int savedSilver = shop.SaltSilverBalance;

                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { QuickAutoSavePressed = true }, 0.05f);
                    StringAssert.Contains("自动存档成功", ctrl.LastAutoSaveStatusZh, spec.MapId.ToString());

                    shop.AddSaltSilver(250);
                    Assert.IsTrue(
                        ctrl.SaveSlotManager.TryLoadSlot(
                            boot,
                            RpgWorld500xSaveSlotId.AutoSave,
                            out _,
                            out string loadErr),
                        loadErr);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);

                    Assert.AreEqual(savedSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, spec.MapId.ToString());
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
