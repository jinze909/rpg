using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionPlayModeInvalidSupplySlotHotkeyGuardE2ETests
    {
        [Test]
        public void AllFourRegions_PlayModeControllerIgnoresOutOfRangeSupplyHotkeysWithoutSpendingAndRecovers()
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

            Assert.Greater(flareSlotIndex, 0, "Expected flare in camp supply catalog");

            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            int[] invalidIndices = { -1, 0, 99 };

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var host = new GameObject("FourRegionInvalidSupplyHotkeyGuard_" + spec.MapId);
                var ctrl = host.AddComponent<RpgWorld500xPlayModeController>();
                try
                {
                    ctrl.Initialize(
                        overrideMap: spec.MapId,
                        saveStorage: new RpgWorld500xInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });

                    var shop = ctrl.Bootstrapper.Driver.Facade.BountyAndSupply;
                    shop.AddSaltSilver(320);
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("flare", 2),
                        spec.MapId.ToString());
                    Assert.AreEqual(
                        RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("lamp_oil", 2),
                        spec.MapId.ToString());
                    int baselineSilver = shop.SaltSilverBalance;

                    // 1. Out-of-range supply slot indices must be ignored without mutating stock or HUD state.
                    for (int i = 0; i < invalidIndices.Length; i++)
                    {
                        ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                        {
                            RequestedSupplySlotIndex = invalidIndices[i]
                        }, 0.05f);
                        Assert.AreEqual(baselineSilver, shop.SaltSilverBalance, spec.MapId + ":" + invalidIndices[i]);
                        Assert.AreEqual(2, shop.GetOwnedSupplyCount("flare"), spec.MapId + ":" + invalidIndices[i]);
                        Assert.AreEqual(2, shop.GetOwnedSupplyCount("lamp_oil"), spec.MapId + ":" + invalidIndices[i]);
                        Assert.AreEqual(RpgWorld500xModalKind.None, ctrl.MenuRouter.ActiveModal, spec.MapId + ":" + invalidIndices[i]);
                        Assert.IsTrue(ctrl.ReconPulseHud.IsScanButtonInteractable, spec.MapId + ":" + invalidIndices[i]);
                    }

                    // 2. Subsequent valid flare hotkey consumes only flare without touching lamp_oil.
                    ctrl.ProcessInputFrame(new RpgWorld500xInputFrame
                    {
                        RequestedSupplySlotIndex = flareSlotIndex
                    }, 0.1f);
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("flare"), spec.MapId.ToString());
                    Assert.AreEqual(2, shop.GetOwnedSupplyCount("lamp_oil"), spec.MapId.ToString());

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
