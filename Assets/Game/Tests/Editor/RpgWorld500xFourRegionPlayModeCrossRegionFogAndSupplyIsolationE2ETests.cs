using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeCrossRegionFogAndSupplyIsolationE2ETests
    {
        [Test]
        public void AllFourRegions_PlayModeControllerCrossRegionSlotsIsolateFogCoverageWalletAndSupplies()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            for (int i = 0; i < specs.Count; i++)
            {
                RpgWorldMapId startMap = specs[i].MapId;
                RpgWorldMapId nextMap = specs[(i + 1) % specs.Count].MapId;

                var host = new GameObject("FourRegionCrossRegionFogSupplyIso_" + startMap);
                var ctrl = host.AddComponent<RpgWorld500xPlayModeController>();
                try
                {
                    ctrl.Initialize(
                        overrideMap: startMap,
                        saveStorage: new RpgWorld500xInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });

                    var boot = ctrl.Bootstrapper;
                    var manager = ctrl.SaveSlotManager;

                    // 1. Capture startMap baseline fog, buy flare, and save Slot1.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    int startBaselineFog = boot.Driver.Facade.DistrictTracker.VisitedChunkCount;
                    Assert.Greater(startBaselineFog, 0, startMap.ToString());

                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(300);
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        boot.Driver.Facade.BountyAndSupply.TryPurchaseSupply("flare", 1),
                        startMap.ToString());
                    int slot1Silver = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                    Assert.IsTrue(
                        manager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string slot1Err),
                        slot1Err);

                    // 2. Travel to nextMap, record its baseline fog, buy lamp_oil, and save Slot2.
                    Assert.IsTrue(boot.SwitchMap(nextMap), startMap + "->" + nextMap);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    int nextBaselineFog = boot.Driver.Facade.DistrictTracker.VisitedChunkCount;
                    Assert.Greater(nextBaselineFog, 0, nextMap.ToString());

                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        boot.Driver.Facade.BountyAndSupply.TryPurchaseSupply("lamp_oil", 1),
                        nextMap.ToString());
                    int slot2Silver = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                    Assert.IsTrue(
                        manager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot2, out _, out string slot2Err),
                        slot2Err);

                    // 3. Reload Slot1 and verify startMap fog, wallet, and flare-only stock restore cleanly.
                    Assert.IsTrue(
                        manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string load1Err),
                        load1Err);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(startMap, boot.Driver.Facade.CurrentMapId, startMap.ToString());
                    Assert.AreEqual(slot1Silver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, startMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), startMap.ToString());
                    Assert.AreEqual(0, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), startMap.ToString());
                    Assert.AreEqual(startBaselineFog, boot.Driver.Facade.DistrictTracker.VisitedChunkCount, startMap.ToString());

                    // 4. Reload Slot2 and verify nextMap fog, wallet, and dual-supply stock restore cleanly.
                    Assert.IsTrue(
                        manager.TryLoadSlot(boot, RpgWorld500xSaveSlotId.Slot2, out _, out string load2Err),
                        load2Err);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                    Assert.AreEqual(nextMap, boot.Driver.Facade.CurrentMapId, nextMap.ToString());
                    Assert.AreEqual(slot2Silver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, nextMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"), nextMap.ToString());
                    Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("lamp_oil"), nextMap.ToString());
                    Assert.AreEqual(nextBaselineFog, boot.Driver.Facade.DistrictTracker.VisitedChunkCount, nextMap.ToString());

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
