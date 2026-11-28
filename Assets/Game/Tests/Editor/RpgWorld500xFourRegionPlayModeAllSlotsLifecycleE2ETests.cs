using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeAllSlotsLifecycleE2ETests
    {
        [Test]
        public void AllFourRegions_PlayModeControllerDrivesAllFourSaveSlotsThroughPopulateReloadAndClearCleanly()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            RpgWorld500xSaveSlotId[] allSlots =
            {
                RpgWorld500xSaveSlotId.AutoSave,
                RpgWorld500xSaveSlotId.Slot1,
                RpgWorld500xSaveSlotId.Slot2,
                RpgWorld500xSaveSlotId.Slot3
            };

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var host = new GameObject("FourRegionAllSlotsLifecycle_" + spec.MapId);
                var ctrl = host.AddComponent<RpgWorld500xPlayModeController>();
                try
                {
                    ctrl.Initialize(
                        overrideMap: spec.MapId,
                        saveStorage: new RpgWorld500xInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });

                    var boot = ctrl.Bootstrapper;
                    var manager = ctrl.SaveSlotManager;

                    // 1. All four slots start empty and reject loading cleanly.
                    for (int i = 0; i < allSlots.Length; i++)
                    {
                        Assert.IsFalse(manager.InspectSlot(allSlots[i]).IsOccupied, spec.MapId + ":" + allSlots[i]);
                        Assert.IsFalse(manager.TryLoadSlot(boot, allSlots[i], out _, out _), spec.MapId + ":" + allSlots[i]);
                    }

                    // 2. Populate all four slots with distinct Salt-Silver checkpoints (100, 200, 300, 400).
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(100);
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame { QuickAutoSavePressed = true }, 0.05f);
                    StringAssert.Contains("自动存档成功", ctrl.LastAutoSaveStatusZh, spec.MapId.ToString());

                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(100);
                    Assert.IsTrue(manager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot1, out _, out string s1Err), s1Err);

                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(100);
                    Assert.IsTrue(manager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot2, out _, out string s2Err), s2Err);

                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(100);
                    Assert.IsTrue(manager.TrySaveSlot(boot, RpgWorld500xSaveSlotId.Slot3, out _, out string s3Err), s3Err);

                    for (int i = 0; i < allSlots.Length; i++)
                    {
                        Assert.IsTrue(manager.InspectSlot(allSlots[i]).IsOccupied, spec.MapId + ":" + allSlots[i]);
                    }

                    // 3. Reload slots in reverse order and verify exact Salt-Silver restoration.
                    int[] expectedSilver = { 100, 200, 300, 400 };
                    for (int i = allSlots.Length - 1; i >= 0; i--)
                    {
                        Assert.IsTrue(
                            manager.TryLoadSlot(boot, allSlots[i], out _, out string loadErr),
                            loadErr);
                        ctrl.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.05f);
                        Assert.AreEqual(spec.MapId, boot.Driver.Facade.CurrentMapId, spec.MapId + ":" + allSlots[i]);
                        Assert.AreEqual(
                            expectedSilver[i],
                            boot.Driver.Facade.BountyAndSupply.SaltSilverBalance,
                            spec.MapId + ":" + allSlots[i]);
                    }

                    // 4. Delete all four slots and verify empty-load guard preserves live balance (100).
                    for (int i = 0; i < allSlots.Length; i++)
                    {
                        Assert.IsTrue(manager.DeleteSlot(allSlots[i]), spec.MapId + ":" + allSlots[i]);
                        Assert.IsFalse(manager.InspectSlot(allSlots[i]).IsOccupied, spec.MapId + ":" + allSlots[i]);
                        Assert.IsFalse(manager.TryLoadSlot(boot, allSlots[i], out _, out _), spec.MapId + ":" + allSlots[i]);
                    }

                    Assert.AreEqual(100, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, spec.MapId.ToString());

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
