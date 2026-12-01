using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeDockClickAndSupplyRecoveryE2ETests
    {
        [Test]
        public void AllFourRegions_PlayModeControllerQuickMenuDockClicksSwitchModalsAndRestoreOpenWorldSupplyUse()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            RpgWorld500xModalKind[] dockSequence =
            {
                RpgWorld500xModalKind.WorldAtlas,
                RpgWorld500xModalKind.SaveSlots,
                RpgWorld500xModalKind.CacheAndShortcut
            };

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var host = new GameObject("FourRegionDockClickSupplyRecovery_" + spec.MapId);
                var ctrl = host.AddComponent<RpgWorld500xPlayModeController>();
                try
                {
                    ctrl.Initialize(
                        overrideMap: spec.MapId,
                        saveStorage: new RpgWorld500xInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });

                    var boot = ctrl.Bootstrapper;
                    var shop = boot.Driver.Facade.BountyAndSupply;
                    shop.AddSaltSilver(260);
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("lamp_oil", 2),
                        spec.MapId.ToString());
                    int expectedSilver = shop.SaltSilverBalance;

                    // 1. Drive modal switching directly via QuickMenuDockHud button clicks.
                    for (int i = 0; i < dockSequence.Length; i++)
                    {
                        RpgWorld500xModalKind target = dockSequence[i];
                        Assert.IsTrue(
                            ctrl.QuickMenuDockHud.TryClickModalButton(target),
                            spec.MapId + ":" + target);
                        Assert.AreEqual(target, ctrl.MenuRouter.ActiveModal, spec.MapId + ":" + target);
                        Assert.AreEqual(target, ctrl.QuickMenuDockHud.ActiveHighlightedModal, spec.MapId + ":" + target);
                    }

                    // 2. Close via Escape (closing frame keeps recon locked), then recover open-world actions.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { CloseModalPressed = true }, 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.QuickMenuDockHud.ActiveHighlightedModal, spec.MapId.ToString());
                    Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId.ToString());

                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.IsTrue(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId.ToString());

                    // 3. Open-world supply hotbar use and QuickAutoSave recovery succeed cleanly.
                    Assert.IsTrue(ctrl.SupplyHotbarHud.TryClickUseSupply("lamp_oil", 10f), spec.MapId.ToString());
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"), spec.MapId.ToString());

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
