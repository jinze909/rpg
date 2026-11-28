using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionSupplyHotbarLiveModalGuardTests
    {
        [Test]
        public void AllFourRegions_SupplyClicksCannotConsumeDuringLiveModalOrClosingFrame()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);
            var supplies = RpgWorld500xBountyAndSupplyCatalog.GetCampSupplies();
            int slotIndex = 0;
            for (int i = 0; i < supplies.Count; i++)
                if (supplies[i].Id == "lamp_oil")
                    slotIndex = i + 1;
            Assert.Greater(slotIndex, 0);

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var host = new GameObject("SupplyHotbarLiveModalGuard_" + spec.MapId);
                var controller = host.AddComponent<RpgWorld500xPlayModeController>();
                try
                {
                    controller.Initialize(
                        overrideMap: spec.MapId,
                        saveStorage: new RpgWorld500xInMemorySaveSlotStorage(),
                        overrideTileSlices: new Sprite[] { null });
                    var hud = controller.SupplyHotbarHud;
                    var shop = controller.Bootstrapper.Driver.Facade.BountyAndSupply;
                    shop.AddSaltSilver(200);
                    Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded,
                        shop.TryPurchaseSupply("lamp_oil", 2), spec.MapId.ToString());
                    hud.Refresh(0f);
                    var button = host.transform.Find(
                        "World500xPlayModeUiRoot/World500xFieldSupplyHotbarHud/SupplyHotbarPanel/SupplySlot_lamp_oil")
                        .GetComponent<Button>();
                    Assert.IsTrue(button.IsInteractable(), spec.MapId.ToString());
                    string feedback = hud.FeedbackText;

                    // A dock click opens the modal before ProcessInputFrame updates CanvasGroup.
                    Assert.IsTrue(controller.QuickMenuDockHud.TryClickModalButton(
                        RpgWorld500xModalKind.WorldAtlas), spec.MapId.ToString());
                    Assert.AreEqual(RpgWorld500xModalKind.WorldAtlas, controller.MenuRouter.ActiveModal);
                    AssertBlocked(hud, shop, button, feedback, spec.MapId);

                    controller.ProcessInputFrame(new RpgWorld500xInputFrame
                    {
                        RequestedSupplySlotIndex = slotIndex
                    }, 0.1f);
                    AssertBlocked(hud, shop, button, feedback, spec.MapId);

                    controller.ProcessInputFrame(new RpgWorld500xInputFrame
                    {
                        CloseModalPressed = true,
                        RequestedSupplySlotIndex = slotIndex
                    }, 0.1f);
                    Assert.AreEqual(RpgWorld500xModalKind.None, controller.MenuRouter.ActiveModal);
                    AssertBlocked(hud, shop, button, feedback, spec.MapId);

                    // The next open-world frame allows an actual button callback again.
                    controller.ProcessInputFrame(new RpgWorld500xInputFrame(), 0.1f);
                    Assert.IsTrue(button.IsInteractable(), spec.MapId.ToString());
                    button.onClick.Invoke();
                    Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"), spec.MapId.ToString());
                    Assert.Greater(hud.SupplyUseService.GetRemainingBuffSeconds("lamp_oil", 0.3f),
                        0f, spec.MapId.ToString());
                    controller.Shutdown();
                    Assert.AreEqual(0, host.transform.childCount, spec.MapId.ToString());
                }
                finally
                {
                    controller.Shutdown();
                    Object.DestroyImmediate(host);
                }
            }
        }

        private static void AssertBlocked(
            RpgWorld500xFieldSupplyHotbarHud hud,
            RpgWorld500xFieldBountyAndSupplyService shop,
            Button button, string feedback, RpgWorldMapId map)
        {
            button.onClick.Invoke();
            Assert.IsFalse(hud.TryClickUseSupply("lamp_oil", 0f), map.ToString());
            Assert.AreEqual(2, shop.GetOwnedSupplyCount("lamp_oil"), map.ToString());
            Assert.AreEqual(0f, hud.SupplyUseService.GetRemainingBuffSeconds("lamp_oil", 0f), map.ToString());
            Assert.AreEqual(feedback, hud.FeedbackText, map.ToString());
        }
    }
}
