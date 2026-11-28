using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeExportImportSlotSyncE2ETests
    {
        [Test]
        public void AllFourRegions_PlayModeControllerExportImportAndCrossInstanceSlotLoadStayIdentical()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var sharedStorage = new RpgWorld500xInMemorySaveSlotStorage();
                int savedSilver;
                string exportedJson;

                // 1. First session: fund wallet, buy flare + lamp_oil, save Slot2, and export raw JSON.
                var firstHost = new GameObject("FourRegionExportImportFirst_" + spec.MapId);
                var firstCtrl = firstHost.AddComponent<RpgWorld500xPlayModeController>();
                try
                {
                    firstCtrl.Initialize(
                        overrideMap: spec.MapId,
                        saveStorage: sharedStorage,
                        overrideTileSlices: new Sprite[] { null });

                    var firstBoot = firstCtrl.Bootstrapper;
                    var firstShop = firstBoot.Driver.Facade.BountyAndSupply;
                    firstShop.AddSaltSilver(360);
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        firstShop.TryPurchaseSupply("flare", 1),
                        spec.MapId.ToString());
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        firstShop.TryPurchaseSupply("lamp_oil", 2),
                        spec.MapId.ToString());
                    savedSilver = firstShop.SaltSilverBalance;

                    Assert.IsTrue(
                        firstCtrl.SaveSlotManager.TrySaveSlot(
                            firstBoot,
                            RpgWorld500xSaveSlotId.Slot2,
                            out _,
                            out string saveErr),
                        saveErr);
                    exportedJson = firstBoot.ExportSaveJson();
                    Assert.IsNotEmpty(exportedJson, spec.MapId.ToString());

                    firstCtrl.Shutdown();
                    Assert.AreEqual(0, firstHost.transform.childCount, spec.MapId.ToString());
                }
                finally
                {
                    firstCtrl.Shutdown();
                    Object.DestroyImmediate(firstHost);
                }

                // 2. Second session booted on another map: verify both raw TryImportSaveJson and Slot2 restore identically.
                RpgWorldMapId otherMap = spec.MapId == RpgWorldMapId.Soundwell
                    ? RpgWorldMapId.RedSaltHarbor
                    : RpgWorldMapId.Soundwell;
                var secondHost = new GameObject("FourRegionExportImportSecond_" + spec.MapId);
                var secondCtrl = secondHost.AddComponent<RpgWorld500xPlayModeController>();
                try
                {
                    secondCtrl.Initialize(
                        overrideMap: otherMap,
                        saveStorage: sharedStorage,
                        overrideTileSlices: new Sprite[] { null });

                    var secondBoot = secondCtrl.Bootstrapper;
                    Assert.IsTrue(
                        secondCtrl.SaveSlotManager.InspectSlot(RpgWorld500xSaveSlotId.Slot2).IsOccupied,
                        spec.MapId.ToString());

                    Assert.IsTrue(secondBoot.TryImportSaveJson(exportedJson, out string importErr), importErr);
                    secondCtrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(spec.MapId, secondBoot.Driver.Facade.CurrentMapId, spec.MapId.ToString());
                    Assert.AreEqual(savedSilver, secondBoot.Driver.Facade.BountyAndSupply.SaltSilverBalance, spec.MapId.ToString());
                    Assert.AreEqual(1, secondBoot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), spec.MapId.ToString());
                    Assert.AreEqual(2, secondBoot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), spec.MapId.ToString());

                    secondBoot.Driver.Facade.BountyAndSupply.AddSaltSilver(500);
                    Assert.IsTrue(
                        secondCtrl.SaveSlotManager.TryLoadSlot(
                            secondBoot,
                            RpgWorld500xSaveSlotId.Slot2,
                            out _,
                            out string loadErr),
                        loadErr);
                    secondCtrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);

                    Assert.AreEqual(spec.MapId, secondBoot.Driver.Facade.CurrentMapId, spec.MapId.ToString());
                    Assert.AreEqual(savedSilver, secondBoot.Driver.Facade.BountyAndSupply.SaltSilverBalance, spec.MapId.ToString());
                    Assert.AreEqual(1, secondBoot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), spec.MapId.ToString());
                    Assert.AreEqual(2, secondBoot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), spec.MapId.ToString());

                    secondCtrl.Shutdown();
                    Assert.AreEqual(0, secondHost.transform.childCount, spec.MapId.ToString());
                }
                finally
                {
                    secondCtrl.Shutdown();
                    Object.DestroyImmediate(secondHost);
                }
            }
        }
    }
}
