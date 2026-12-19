using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapSaveSlotAndCampMerchantHudE2ETests
    {
        [Test]
        public void PlayModeController_CampMerchantPurchaseSaveSwitchLoadAndDeleteRoundTripWithZeroLeak()
        {
            // Warm up one-time UGUI/font caches before steady-state leak baseline.
            var warmupGo = new GameObject("MapSaveMerchantWarmupHost");
            var warmupCtrl = warmupGo.AddComponent<RpgMapPlayModeController>();
            try
            {
                warmupCtrl.Initialize(
                    overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                warmupCtrl.MenuRouter.OpenModal(RpgMapModalKind.CampMerchant);
                warmupCtrl.MenuRouter.OpenModal(RpgMapModalKind.SaveSlots);
                warmupCtrl.MenuRouter.CloseAll();
            }
            finally
            {
                warmupCtrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(warmupGo);
            }

            int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
            int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

            var hostGo = new GameObject("MapSaveMerchantE2EHost");
            var ctrl = hostGo.AddComponent<RpgMapPlayModeController>();
            try
            {
                var storage = new RpgMapInMemorySaveSlotStorage();
                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: storage,
                    overrideTileSlices: new Sprite[] { null });

                var boot = ctrl.Bootstrapper;
                var economy = boot.Driver.Facade.BountyAndSupply;
                economy.AddSaltSilver(100);
                ctrl.CampHaven.Reputation.AddPoints(RpgWorldMapId.EchoWell, 800);

                // Purchase discounted supply via CampMerchant modal.
                Assert.IsTrue(ctrl.MenuRouter.OpenModal(RpgMapModalKind.CampMerchant));
                Assert.IsTrue(ctrl.MenuRouter.MerchantPanel.IsVisible);
                StringAssert.Contains(RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "折扣 30%" : "30% discount", ctrl.MenuRouter.MerchantPanel.HeaderText);
                Assert.IsTrue(ctrl.MenuRouter.MerchantPanel.TryClickBuySupply("flare"));
                Assert.AreEqual(79, economy.SaltSilverBalance);
                Assert.AreEqual(1, economy.GetOwnedSupplyCount("flare"));

                // Switch to SaveSlots modal (mutual exclusion) and persist Slot1.
                const RpgMapSaveSlotId slot = RpgMapSaveSlotId.Slot1;
                string slotKey = RpgMapSaveSlotManager.GetStorageKey(slot);
                Assert.IsTrue(ctrl.MenuRouter.OpenModal(RpgMapModalKind.SaveSlots));
                Assert.IsFalse(ctrl.MenuRouter.MerchantPanel.IsVisible);
                Assert.IsTrue(ctrl.MenuRouter.SaveSlotPanel.IsVisible);
                Assert.IsTrue(ctrl.MenuRouter.SaveSlotPanel.TryClickSave(slot));
                Assert.IsTrue(storage.TryRead(slotKey, out _));

                // Mutate map, wallet, and inventory after saving.
                Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.RedSaltHarbor));
                Assert.IsTrue(ctrl.MenuRouter.OpenModal(RpgMapModalKind.CampMerchant));
                Assert.IsTrue(ctrl.MenuRouter.MerchantPanel.TryClickBuySupply("flare"));
                Assert.AreEqual(RpgWorldMapId.RedSaltHarbor, boot.Driver.Facade.CurrentMapId);
                Assert.AreEqual(49, economy.SaltSilverBalance);
                Assert.AreEqual(2, economy.GetOwnedSupplyCount("flare"));

                // Load Slot1 and verify map, wallet, and owned supply restore cleanly.
                Assert.IsTrue(ctrl.MenuRouter.OpenModal(RpgMapModalKind.SaveSlots));
                Assert.IsTrue(ctrl.MenuRouter.SaveSlotPanel.TryClickLoad(slot));
                Assert.AreEqual(RpgWorldMapId.EchoWell, boot.Driver.Facade.CurrentMapId);
                Assert.AreEqual(79, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                Assert.AreEqual(1, boot.Driver.Facade.BountyAndSupply.GetOwnedSupplyCount("flare"));

                // Delete Slot1 and confirm storage cleanup.
                Assert.IsTrue(ctrl.MenuRouter.SaveSlotPanel.TryClickDelete(slot));
                Assert.IsTrue(ctrl.MenuRouter.SaveSlotPanel.TryClickConfirmDelete());
                Assert.IsFalse(storage.TryRead(slotKey, out _));

                ctrl.MenuRouter.CloseAll();
                Assert.IsFalse(ctrl.MenuRouter.HasAnyModalOpen);
            }
            finally
            {
                ctrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(hostGo);
            }

            Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Texture2D>().Length, texBefore);
            Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore);
        }
    }
}
