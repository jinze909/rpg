using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeMultiSlotExportImportAndDockRecoveryE2ETests
    {
        [Test]
        public void AllFourRegions_ExportImportSaveJsonAcrossRegions_PreservesSupplyStockAndRestoresDockAndReconControls()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count, "Expected all 4 expanded world regions.");

            for (int i = 0; i < specs.Count; i++)
            {
                RpgWorldMapId startMap = specs[i].MapId;
                RpgWorldMapId otherMap = specs[(i + 1) % specs.Count].MapId;

                var host = new GameObject("FourRegionExportImportDockRecovery_" + startMap);
                var ctrl = host.AddComponent<RpgWorld500xPlayModeController>();
                try
                {
                    ctrl.Initialize(
                        overrideMap: startMap,
                        saveStorage: new RpgWorld500xInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });

                    var boot = ctrl.Bootstrapper;
                    var manager = ctrl.SaveSlotManager;
                    var shop = boot.Driver.Facade.BountyAndSupply;
                    shop.AddSaltSilver(360);
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("flare", 2),
                        startMap.ToString());
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("lamp_oil", 2),
                        startMap.ToString());
                    ctrl.SupplyHotbarHud.Refresh(0f);

                    Assert.IsTrue(ctrl.SupplyHotbarHud.TryClickUseSupply("flare", 10f), startMap.ToString());
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("flare"), startMap.ToString());
                    Assert.AreEqual(2, shop.GetOwnedSupplyCount("lamp_oil"), startMap.ToString());
                    int expectedSilver = shop.SaltSilverBalance;

                    string exportedJson = boot.ExportSaveJson();
                    Assert.IsFalse(string.IsNullOrWhiteSpace(exportedJson), startMap.ToString());

                    // Switch to otherMap, mutate wallet & supply, and save Slot1.
                    Assert.IsTrue(boot.SwitchMap(otherMap), startMap + "->" + otherMap);
                    Assert.AreEqual(otherMap, boot.Driver.Facade.CurrentMapId, otherMap.ToString());
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(400);
                    Assert.IsTrue(ctrl.SupplyHotbarHud.TryClickUseSupply("lamp_oil", 25f), otherMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), otherMap.ToString());
                    Assert.IsTrue(
                        manager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string slot1Err),
                        slot1Err);

                    // Verify dock open + Escape close on otherMap before JSON import.
                    Assert.IsTrue(ctrl.QuickMenuDockHud.TryClickModalButton(RpgWorld500xModalKind.WorldGazetteer), otherMap.ToString());
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.WorldGazetteer, ctrl.MenuRouter.ActiveModal, otherMap.ToString());
                    Assert.AreEqual(RpgWorld500xModalKind.WorldGazetteer, ctrl.QuickMenuDockHud.ActiveHighlightedModal, otherMap.ToString());
                    Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, otherMap.ToString());

                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { CloseModalPressed = true }, 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.MenuRouter.ActiveModal, otherMap.ToString());
                    Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, otherMap.ToString());
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.IsTrue(ctrl.ReconPulseHud.IsScanButtonInteractable, otherMap.ToString());

                    // Import exportedJson from startMap and verify full restoration + dock/recon health.
                    Assert.IsTrue(boot.TryImportSaveJson(exportedJson, out string importErr), importErr);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(startMap, boot.Driver.Facade.CurrentMapId, startMap.ToString());
                    Assert.AreEqual(expectedSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, startMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), startMap.ToString());
                    Assert.AreEqual(2, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), startMap.ToString());

                    Assert.IsTrue(ctrl.QuickMenuDockHud.TryClickModalButton(RpgWorld500xModalKind.ExpeditionDigest), startMap.ToString());
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.ExpeditionDigest, ctrl.MenuRouter.ActiveModal, startMap.ToString());
                    Assert.IsFalse(ctrl.ReconPulseHud.IsScanButtonInteractable, startMap.ToString());

                    Assert.IsTrue(ctrl.QuickMenuDockHud.TryClickModalButton(RpgWorld500xModalKind.ExpeditionDigest), startMap.ToString());
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.MenuRouter.ActiveModal, startMap.ToString());
                    Assert.IsTrue(ctrl.ReconPulseHud.IsScanButtonInteractable, startMap.ToString());

                    // Reload Slot1 saved on otherMap and verify independent slot snapshot remains intact.
                    Assert.IsTrue(manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string load1Err), load1Err);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(otherMap, boot.Driver.Facade.CurrentMapId, otherMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), otherMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), otherMap.ToString());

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
