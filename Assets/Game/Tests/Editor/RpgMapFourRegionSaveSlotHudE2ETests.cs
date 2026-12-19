using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionSaveSlotHudE2ETests
    {
        private static readonly RpgWorldMapId[] FourRegions =
        {
            RpgWorldMapId.EchoWell,
            RpgWorldMapId.RedSaltHarbor,
            RpgWorldMapId.WhitewaterCrossing,
            RpgWorldMapId.MineCamp
        };

        [Test]
        public void FourRegion_SaveSlotHudPanel_SavesRestoresAndDeletesAcrossAllFourSlotsWithZeroSpriteLeak()
        {
            // Warm up one-time UGUI/font and per-region caches before steady-state leak baseline.
            var warmupGo = new GameObject("MapFourRegionSaveSlotWarmupHost");
            var warmupCtrl = warmupGo.AddComponent<RpgMapPlayModeController>();
            try
            {
                warmupCtrl.Initialize(
                    overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(),
                    overrideTileSlices: new Sprite[] { null });
                for (int i = 1; i < FourRegions.Length; i++)
                {
                    Assert.IsTrue(warmupCtrl.Bootstrapper.SwitchMap(FourRegions[i]));
                }

                Assert.IsTrue(warmupCtrl.MenuRouter.OpenModal(RpgMapModalKind.SaveSlots));
                warmupCtrl.MenuRouter.CloseAll();
            }
            finally
            {
                warmupCtrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(warmupGo);
            }

            int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

            var hostGo = new GameObject("MapFourRegionSaveSlotE2EHost");
            var ctrl = hostGo.AddComponent<RpgMapPlayModeController>();
            try
            {
                var storage = new RpgMapInMemorySaveSlotStorage();
                var inspector = new RpgMapSaveSlotManager(storage);
                List<RpgMapSaveSlotSummary> initialSlots = inspector.ListAllSlots();
                Assert.AreEqual(FourRegions.Length, initialSlots.Count);

                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: storage,
                    overrideTileSlices: new Sprite[] { null });

                var boot = ctrl.Bootstrapper;
                var panel = ctrl.MenuRouter.SaveSlotPanel;

                Assert.IsTrue(ctrl.MenuRouter.OpenModal(RpgMapModalKind.SaveSlots));
                Assert.IsTrue(panel.IsVisible);
                Assert.AreEqual(4, panel.DisplayedSlotRowCount);
                StringAssert.Contains("0/4", panel.HeaderText);

                int[] expectedBalances = new int[FourRegions.Length];
                for (int i = 0; i < FourRegions.Length; i++)
                {
                    if (boot.Driver.Facade.CurrentMapId != FourRegions[i])
                    {
                        Assert.IsTrue(boot.SwitchMap(FourRegions[i]));
                    }

                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(100);
                    expectedBalances[i] = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;

                    RpgMapSaveSlotId slotId = initialSlots[i].SlotId;
                    Assert.IsTrue(panel.TryClickSave(slotId));
                    Assert.AreEqual(
                        string.Format(RpgUiLocalization.Get("map.save_slot.status.saved"),
                            RpgMapSaveSlotManager.GetLocalizedSlotDisplayName(slotId),
                            boot.Driver.Facade.Session.Host.Layout.Spec.DisplayNameZh, expectedBalances[i]),
                        panel.StatusText);
                    StringAssert.Contains((i + 1) + "/4", panel.HeaderText);
                    Assert.IsTrue(storage.TryRead(RpgMapSaveSlotManager.GetStorageKey(slotId), out _));
                }

                // Restore all 4 regions in reverse order via SaveSlotHudPanel Load buttons.
                for (int i = FourRegions.Length - 1; i >= 0; i--)
                {
                    RpgMapSaveSlotId slotId = initialSlots[i].SlotId;
                    Assert.IsTrue(panel.TryClickLoad(slotId));
                    Assert.AreEqual(
                        string.Format(RpgUiLocalization.Get("map.save_slot.status.loaded"),
                            RpgMapSaveSlotManager.GetLocalizedSlotDisplayName(slotId),
                            boot.Driver.Facade.Session.Host.Layout.Spec.DisplayNameZh, expectedBalances[i]),
                        panel.StatusText);
                    Assert.AreEqual(FourRegions[i], boot.Driver.Facade.CurrentMapId);
                    Assert.AreEqual(expectedBalances[i], boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                }

                // Delete all 4 slots and confirm repeated delete returns false.
                for (int i = 0; i < FourRegions.Length; i++)
                {
                    RpgMapSaveSlotId slotId = initialSlots[i].SlotId;
                    Assert.IsTrue(panel.TryClickDelete(slotId));
                    Assert.IsTrue(panel.TryClickConfirmDelete());
                    Assert.IsFalse(panel.TryClickDelete(slotId));
                    Assert.IsFalse(storage.TryRead(RpgMapSaveSlotManager.GetStorageKey(slotId), out _));
                }

                StringAssert.Contains("0/4", panel.HeaderText);
                ctrl.MenuRouter.CloseAll();
                Assert.IsFalse(ctrl.MenuRouter.HasAnyModalOpen);
            }
            finally
            {
                ctrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(hostGo);
            }

            Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore);
        }

        [Test]
        public void FourRegion_SaveSlotHudPanel_IsolatesCorruptSlotAndRecoversViaOverwriteAndDelete()
        {
            var hostGo = new GameObject("MapFourRegionSaveSlotCorruptHost");
            var ctrl = hostGo.AddComponent<RpgMapPlayModeController>();
            try
            {
                var storage = new RpgMapInMemorySaveSlotStorage();
                string slot3Key = RpgMapSaveSlotManager.GetStorageKey(RpgMapSaveSlotId.Slot3);
                storage.Write(slot3Key, "{corrupt-payload");

                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: storage,
                    overrideTileSlices: new Sprite[] { null });

                var boot = ctrl.Bootstrapper;
                var panel = ctrl.MenuRouter.SaveSlotPanel;

                Assert.IsTrue(ctrl.MenuRouter.OpenModal(RpgMapModalKind.SaveSlots));
                Assert.IsFalse(panel.TryClickLoad(RpgMapSaveSlotId.Slot3));

                boot.Driver.Facade.BountyAndSupply.AddSaltSilver(125);
                int echoWellSilver = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                Assert.IsTrue(panel.TryClickSave(RpgMapSaveSlotId.Slot1));

                Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.WhitewaterCrossing));
                boot.Driver.Facade.BountyAndSupply.AddSaltSilver(125);
                int crossingSilver = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                Assert.IsTrue(panel.TryClickSave(RpgMapSaveSlotId.Slot2));

                // Corrupt Slot3 is excluded from valid slot count and cannot be loaded.
                StringAssert.Contains("2/4", panel.HeaderText);
                Assert.IsFalse(panel.TryClickLoad(RpgMapSaveSlotId.Slot3));

                // Valid slots still load cleanly across regions.
                Assert.IsTrue(panel.TryClickLoad(RpgMapSaveSlotId.Slot1));
                Assert.AreEqual(RpgWorldMapId.EchoWell, boot.Driver.Facade.CurrentMapId);
                Assert.AreEqual(echoWellSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);

                Assert.IsTrue(panel.TryClickLoad(RpgMapSaveSlotId.Slot2));
                Assert.AreEqual(RpgWorldMapId.WhitewaterCrossing, boot.Driver.Facade.CurrentMapId);
                Assert.AreEqual(crossingSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);

                // Overwriting corrupt Slot3 from MineCamp recovers the slot.
                Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.MineCamp));
                boot.Driver.Facade.BountyAndSupply.AddSaltSilver(125);
                int mineCampSilver = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                Assert.IsTrue(panel.TryClickSave(RpgMapSaveSlotId.Slot3));
                Assert.IsTrue(storage.TryRead(slot3Key, out string beforeConfirmation));
                Assert.AreEqual("{corrupt-payload", beforeConfirmation, "The first tap cannot replace an occupied save.");
                StringAssert.Contains("2/4", panel.HeaderText);
                Assert.IsTrue(panel.TryClickConfirmOverwrite());
                StringAssert.Contains("3/4", panel.HeaderText);

                Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.RedSaltHarbor));
                Assert.IsTrue(panel.TryClickLoad(RpgMapSaveSlotId.Slot3));
                Assert.AreEqual(RpgWorldMapId.MineCamp, boot.Driver.Facade.CurrentMapId);
                Assert.AreEqual(mineCampSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);

                // Re-corrupt Slot3 and verify Refresh + Delete cleans it up.
                storage.Write(slot3Key, "{corrupt-again");
                panel.Refresh();
                Assert.IsFalse(panel.TryClickLoad(RpgMapSaveSlotId.Slot3));
                Assert.IsTrue(panel.TryClickDelete(RpgMapSaveSlotId.Slot3));
                Assert.IsTrue(panel.TryClickConfirmDelete());
                Assert.IsFalse(storage.TryRead(slot3Key, out _));
                StringAssert.Contains("2/4", panel.HeaderText);
            }
            finally
            {
                ctrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        [Test]
        public void FourRegion_SaveSlotHudPanel_RejectsStaleSaveAndLoadAfterExternalRegionReplacement()
        {
            var hostGo = new GameObject("MapFourRegionSaveSlotRevisionHost");
            var ctrl = hostGo.AddComponent<RpgMapPlayModeController>();
            try
            {
                var storage = new RpgMapInMemorySaveSlotStorage();
                DateTime fixedClock = new DateTime(2026, 11, 27, 12, 30, 0, DateTimeKind.Utc);
                var externalManager = new RpgMapSaveSlotManager(storage, () => fixedClock);
                const RpgMapSaveSlotId slot = RpgMapSaveSlotId.Slot1;
                string slotKey = RpgMapSaveSlotManager.GetStorageKey(slot);

                ctrl.Initialize(
                    overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: storage,
                    overrideTileSlices: new Sprite[] { null });

                var boot = ctrl.Bootstrapper;
                var panel = ctrl.MenuRouter.SaveSlotPanel;

                Assert.IsTrue(ctrl.MenuRouter.OpenModal(RpgMapModalKind.SaveSlots));
                boot.Driver.Facade.BountyAndSupply.AddSaltSilver(90);
                int liveSilver = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                Assert.IsTrue(panel.TryClickSave(slot));

                // Externally replace Slot1 with RedSaltHarbor state while HUD still holds older revision.
                string harborPayload;
                using (var extBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.RedSaltHarbor,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    extBoot.Driver.Facade.BountyAndSupply.AddSaltSilver(210);
                    Assert.IsTrue(externalManager.TrySaveSlot(extBoot, slot, out _, out string err), err);
                    Assert.IsTrue(storage.TryRead(slotKey, out harborPayload));
                }

                // Stale Save must be rejected without clobbering external RedSaltHarbor save.
                Assert.IsFalse(panel.TryClickSave(slot));
                Assert.AreEqual(RpgUiLocalization.Get("map.save_slot.status.slot_changed"), panel.StatusText);
                Assert.IsTrue(storage.TryRead(slotKey, out string afterStaleSave));
                Assert.AreEqual(harborPayload, afterStaleSave);

                // Externally replace Slot1 again with WhitewaterCrossing state before Load.
                int crossingExternalSilver;
                using (var extBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.WhitewaterCrossing,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    extBoot.Driver.Facade.BountyAndSupply.AddSaltSilver(340);
                    crossingExternalSilver = extBoot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                    Assert.IsTrue(externalManager.TrySaveSlot(extBoot, slot, out _, out string err), err);
                }

                // Stale Load must be rejected without altering live EchoWell state.
                Assert.IsFalse(panel.TryClickLoad(slot));
                Assert.AreEqual(RpgUiLocalization.Get("map.save_slot.status.slot_changed"), panel.StatusText);
                Assert.AreEqual(RpgWorldMapId.EchoWell, boot.Driver.Facade.CurrentMapId);
                Assert.AreEqual(liveSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);

                // After auto-refresh from rejected action, intentional Load succeeds and restores WhitewaterCrossing.
                Assert.IsTrue(panel.TryClickLoad(slot));
                Assert.AreEqual(RpgWorldMapId.WhitewaterCrossing, boot.Driver.Facade.CurrentMapId);
                Assert.AreEqual(crossingExternalSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
            }
            finally
            {
                ctrl.Shutdown();
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }
    }
}
