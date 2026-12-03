using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionPlayModeRumorLoreAndSaveSlotsE2ETests
    {
        [Test]
        public void AllFourRegions_PlayModeControllerDrivesRumorLoreSaveSlotsAndQuickSaveCleanly()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var host = new GameObject("FourRegionRumorLoreSaveSlots_" + spec.MapId);
                var ctrl = host.AddComponent<RpgMapPlayModeController>();
                try
                {
                    ctrl.Initialize(
                        overrideMap: spec.MapId,
                        saveStorage: new RpgMapInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });

                    // 1. Open FieldRumorAndLore via hotkey and verify dock sync + recon modal lock.
                    ctrl.ProcessInputFrame(new RpgMapInputFrame
                    {
                        RequestedModalToggle = RpgMapModalKind.FieldRumorAndLore
                    }, 0.05f);
                    Assert.AreEqual(RpgMapModalKind.FieldRumorAndLore, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());
                    Assert.AreEqual(RpgMapModalKind.FieldRumorAndLore, ctrl.QuickMenuDockHud.ActiveHighlightedModal, spec.MapId.ToString());
                    Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId.ToString());

                    // 2. Switch directly to SaveSlots via hotkey and verify dock sync + modal lock.
                    ctrl.ProcessInputFrame(new RpgMapInputFrame
                    {
                        RequestedModalToggle = RpgMapModalKind.SaveSlots
                    }, 0.05f);
                    Assert.AreEqual(RpgMapModalKind.SaveSlots, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());
                    Assert.AreEqual(RpgMapModalKind.SaveSlots, ctrl.QuickMenuDockHud.ActiveHighlightedModal, spec.MapId.ToString());
                    Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId.ToString());

                    // 3. Close SaveSlots via Escape (closing frame keeps open-world recon locked), then restore.
                    ctrl.ProcessInputFrame(new RpgMapInputFrame { CloseModalPressed = true }, 0.05f);
                    Assert.AreEqual(RpgMapModalKind.None, ctrl.MenuRouter.ActiveModal, spec.MapId.ToString());
                    Assert.AreEqual(RpgMapModalKind.None, ctrl.QuickMenuDockHud.ActiveHighlightedModal, spec.MapId.ToString());
                    Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId.ToString());

                    ctrl.ProcessInputFrame(new RpgMapInputFrame(), 0.05f);
                    Assert.IsTrue(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId.ToString());

                    // 4. Trigger QuickAutoSavePressed and verify AutoSave slot is populated and reloadable.
                    ctrl.Bootstrapper.Driver.Facade.BountyAndSupply.AddSaltSilver(75);
                    ctrl.ProcessInputFrame(new RpgMapInputFrame { QuickAutoSavePressed = true }, 0.05f);
                    StringAssert.Contains("自动存档成功", ctrl.LastAutoSaveStatusZh, spec.MapId.ToString());
                    Assert.IsTrue(
                        ctrl.SaveSlotManager.InspectSlot(RpgMapSaveSlotId.AutoSave).IsOccupied,
                        spec.MapId.ToString());

                    ctrl.Bootstrapper.Driver.Facade.BountyAndSupply.AddSaltSilver(50);
                    Assert.IsTrue(
                        ctrl.SaveSlotManager.TryLoadSlot(
                            ctrl.Bootstrapper,
                            RpgMapSaveSlotId.AutoSave,
                            out _,
                            out string loadErr),
                        loadErr);
                    Assert.AreEqual(75, ctrl.Bootstrapper.Driver.Facade.BountyAndSupply.SaltSilverBalance, spec.MapId.ToString());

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
