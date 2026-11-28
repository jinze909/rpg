using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeGrandTourPersistenceE2ETests
    {
        [Test]
        public void AllFourRegions_PlayModeControllerFullFourRegionTourPreservesFogWalletSuppliesAndSlotLoad()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            for (int startIdx = 0; startIdx < specs.Count; startIdx++)
            {
                RpgWorldMapId startMap = specs[startIdx].MapId;
                var host = new GameObject("FourRegionGrandTour_" + startMap);
                var ctrl = host.AddComponent<RpgWorld500xPlayModeController>();
                try
                {
                    ctrl.Initialize(
                        overrideMap: startMap,
                        saveStorage: new RpgWorld500xInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });

                    var boot = ctrl.Bootstrapper;
                    var manager = ctrl.SaveSlotManager;

                    // 1. Traverse all four regions in order, funding wallet and buying two supplies along the route.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    int startVisited = boot.Driver.Facade.DistrictTracker.VisitedChunkCount;
                    Assert.Greater(startVisited, 0, startMap.ToString());

                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(200);
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        boot.Driver.Facade.BountyAndSupply.TryPurchaseSupply("flare", 1),
                        startMap.ToString());

                    RpgWorldMapId currentMap = startMap;
                    for (int step = 1; step < specs.Count; step++)
                    {
                        RpgWorldMapId targetMap = specs[(startIdx + step) % specs.Count].MapId;
                        Assert.IsTrue(boot.SwitchMap(targetMap), currentMap + "->" + targetMap);
                        ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                        Assert.AreEqual(targetMap, boot.Driver.Facade.CurrentMapId, targetMap.ToString());
                        Assert.Greater(boot.Driver.Facade.DistrictTracker.VisitedChunkCount, 0, targetMap.ToString());

                        if (step == 1)
                        {
                            boot.Driver.Facade.BountyAndSupply.AddSaltSilver(200);
                            Assert.AreEqual(
                                RpgCampSupplyPurchaseStatus.Succeeded,
                                boot.Driver.Facade.BountyAndSupply.TryPurchaseSupply("lamp_oil", 1),
                                targetMap.ToString());
                        }

                        currentMap = targetMap;
                    }

                    RpgWorldMapId finalMap = currentMap;
                    int tourSilver = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), finalMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), finalMap.ToString());

                    Assert.IsTrue(
                        manager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string saveErr),
                        saveErr);

                    // 2. Return to startMap and confirm start region fog survived the full four-region tour.
                    Assert.IsTrue(boot.SwitchMap(startMap), finalMap + "->" + startMap);
                    Assert.AreEqual(startMap, boot.Driver.Facade.CurrentMapId, startMap.ToString());
                    Assert.GreaterOrEqual(boot.Driver.Facade.DistrictTracker.VisitedChunkCount, startVisited, startMap.ToString());

                    // 3. Mutate wallet and reload Slot1; confirm finalMap, wallet, and dual supplies restore cleanly.
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(300);
                    Assert.IsTrue(
                        manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string loadErr),
                        loadErr);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);

                    Assert.AreEqual(finalMap, boot.Driver.Facade.CurrentMapId, finalMap.ToString());
                    Assert.AreEqual(tourSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, finalMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), finalMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), finalMap.ToString());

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
