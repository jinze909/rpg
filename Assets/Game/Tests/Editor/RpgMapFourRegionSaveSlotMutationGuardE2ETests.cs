using System;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionSaveSlotMutationGuardE2ETests
    {
        private sealed class GuardedStorage : IRpgMapSaveSlotStorage
        {
            private readonly RpgMapInMemorySaveSlotStorage _inner =
                new RpgMapInMemorySaveSlotStorage();

            public bool RejectMutations;
            public bool ThrowOnMutation;

            public bool TryRead(string storageKey, out string payload) =>
                _inner.TryRead(storageKey, out payload);

            public void Write(string storageKey, string payload)
            {
                if (ThrowOnMutation)
                {
                    throw new InvalidOperationException("Storage unavailable");
                }

                if (!RejectMutations)
                {
                    _inner.Write(storageKey, payload);
                }
            }

            public void Delete(string storageKey)
            {
                if (ThrowOnMutation)
                {
                    throw new InvalidOperationException("Storage unavailable");
                }

                if (!RejectMutations)
                {
                    _inner.Delete(storageKey);
                }
            }
        }

        [Test]
        public void SaveSlotManager_AcrossAllFourRegions_ConfirmsSaveCopyDeleteAndPreservesCheckpointOnRejectedOrThrowingStorage()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.That(specs.Count, Is.EqualTo(4));

            for (int i = 0; i < specs.Count; i++)
            {
                var mapId = specs[i].MapId;
                var storage = new GuardedStorage();
                var manager = new RpgMapSaveSlotManager(storage);
                int initialSilver = 40 + i * 10;
                string slot1Key = RpgMapSaveSlotManager.GetStorageKey(RpgMapSaveSlotId.Slot1);

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: mapId,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(initialSilver);
                    Assert.IsTrue(manager.TrySaveSlot(boot, RpgMapSaveSlotId.Slot1, out _, out string err), err);
                    Assert.IsTrue(storage.TryRead(slot1Key, out string originalPayload));
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(20);

                    storage.RejectMutations = true;
                    Assert.IsFalse(manager.TrySaveSlot(boot, RpgMapSaveSlotId.Slot1, out _, out err));
                    StringAssert.Contains("写入未确认", err);
                    Assert.IsFalse(manager.TryAutoSave(boot, out _, out err));
                    Assert.IsFalse(manager.TryCopySlot(RpgMapSaveSlotId.Slot1, RpgMapSaveSlotId.Slot2, out err));
                    Assert.IsFalse(manager.DeleteSlot(RpgMapSaveSlotId.Slot1));
                    Assert.IsFalse(manager.InspectSlot(RpgMapSaveSlotId.Slot2).IsOccupied);
                    Assert.IsTrue(storage.TryRead(slot1Key, out string retainedPayload));
                    Assert.That(retainedPayload, Is.EqualTo(originalPayload));
                    Assert.That(manager.InspectSlot(RpgMapSaveSlotId.Slot1).SaltSilverBalance, Is.EqualTo(initialSilver));

                    storage.ThrowOnMutation = true;
                    Assert.IsFalse(manager.TrySaveSlot(boot, RpgMapSaveSlotId.Slot1, out _, out err));
                    StringAssert.Contains("失败", err);
                    Assert.IsFalse(manager.TryCopySlot(RpgMapSaveSlotId.Slot1, RpgMapSaveSlotId.Slot2, out err));
                    Assert.IsFalse(manager.DeleteSlot(RpgMapSaveSlotId.Slot1));
                    Assert.That(manager.InspectSlot(RpgMapSaveSlotId.Slot1).SaltSilverBalance, Is.EqualTo(initialSilver));

                    storage.ThrowOnMutation = false;
                    storage.RejectMutations = false;
                    Assert.IsTrue(manager.TrySaveSlot(boot, RpgMapSaveSlotId.Slot1, out var saved, out err), err);
                    Assert.That(saved.SaltSilverBalance, Is.EqualTo(initialSilver + 20));
                    Assert.IsTrue(manager.TryCopySlot(RpgMapSaveSlotId.Slot1, RpgMapSaveSlotId.Slot2, out err), err);
                    Assert.That(manager.InspectSlot(RpgMapSaveSlotId.Slot2).SaltSilverBalance, Is.EqualTo(initialSilver + 20));
                    Assert.IsTrue(manager.DeleteSlot(RpgMapSaveSlotId.Slot1));
                    Assert.IsFalse(manager.InspectSlot(RpgMapSaveSlotId.Slot1).IsOccupied);
                    Assert.That(manager.InspectSlot(RpgMapSaveSlotId.Slot2).SaltSilverBalance, Is.EqualTo(initialSilver + 20));
                }
            }
        }

        private sealed class PartialWriteStorage : IRpgMapSaveSlotStorage
        {
            private readonly RpgMapInMemorySaveSlotStorage _inner =
                new RpgMapInMemorySaveSlotStorage();
            public bool DamageNextWrite;
            public bool ThrowAfterDamage;
            public bool RejectRecovery;
            public bool ThrowOnRead;
            private bool _damaged;
            public int WriteAttempts;

            public bool TryRead(string storageKey, out string payload)
            {
                if (ThrowOnRead) throw new InvalidOperationException("Read unavailable");
                return _inner.TryRead(storageKey, out payload);
            }

            public void Write(string storageKey, string payload)
            {
                WriteAttempts++;
                if (DamageNextWrite)
                {
                    DamageNextWrite = false;
                    _damaged = true;
                    _inner.Write(storageKey, "{partial");
                    if (ThrowAfterDamage) throw new InvalidOperationException("Partial write");
                    return;
                }

                if (_damaged && RejectRecovery) return;
                _damaged = false;
                _inner.Write(storageKey, payload);
            }

            public void Delete(string storageKey)
            {
                if (_damaged && RejectRecovery) return;
                _damaged = false;
                _inner.Delete(storageKey);
            }
        }

        [Test]
        public void AllFourRegions_SaveAndCopyRestorePriorEnvelopeAfterPartialWrite()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);
            foreach (var spec in specs)
            {
                var storage = new PartialWriteStorage();
                var manager = new RpgMapSaveSlotManager(storage);
                const RpgMapSaveSlotId slot = RpgMapSaveSlotId.Slot1;
                const RpgMapSaveSlotId other = RpgMapSaveSlotId.Slot2;
                const RpgMapSaveSlotId empty = RpgMapSaveSlotId.Slot3;
                string key = RpgMapSaveSlotManager.GetStorageKey(slot);
                string otherKey = RpgMapSaveSlotManager.GetStorageKey(other);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                {
                    var shop = boot.Driver.Facade.BountyAndSupply;
                    shop.AddSaltSilver(40);
                    Assert.IsTrue(manager.TrySaveSlot(boot, slot, out _, out string error), error);
                    Assert.IsTrue(storage.TryRead(key, out string original));
                    shop.AddSaltSilver(20);
                    Assert.IsTrue(manager.TrySaveSlot(boot, other, out _, out error), error);
                    Assert.IsTrue(storage.TryRead(otherKey, out string otherOriginal));

                    storage.DamageNextWrite = true;
                    Assert.IsFalse(manager.TrySaveSlot(boot, slot, out _, out error));
                    StringAssert.Contains("写入未确认", error);
                    Assert.IsTrue(storage.TryRead(key, out string retained));
                    Assert.AreEqual(original, retained);
                    Assert.AreEqual(40, manager.InspectSlot(slot).SaltSilverBalance);

                    storage.DamageNextWrite = true;
                    storage.ThrowAfterDamage = true;
                    Assert.IsFalse(manager.TryCopySlot(other, slot, out error));
                    StringAssert.Contains("失败", error);
                    Assert.IsTrue(storage.TryRead(key, out retained));
                    Assert.AreEqual(original, retained);

                    storage.ThrowAfterDamage = false;
                    storage.DamageNextWrite = true;
                    Assert.IsFalse(manager.TryCopySlot(other, empty, out error));
                    Assert.IsFalse(manager.InspectSlot(empty).IsOccupied);
                    Assert.IsTrue(storage.TryRead(otherKey, out retained));
                    Assert.AreEqual(otherOriginal, retained);

                    int attemptsBefore = storage.WriteAttempts;
                    storage.ThrowOnRead = true;
                    Assert.IsFalse(manager.TrySaveSlot(boot, slot, out _, out error));
                    StringAssert.Contains("未执行写入", error);
                    Assert.AreEqual(attemptsBefore, storage.WriteAttempts);
                    storage.ThrowOnRead = false;

                    storage.RejectRecovery = true;
                    storage.DamageNextWrite = true;
                    Assert.IsFalse(manager.TrySaveSlot(boot, slot, out _, out error));
                    StringAssert.Contains("原档恢复未确认", error);
                    Assert.IsTrue(manager.InspectSlot(slot).IsCorrupted);
                    Assert.IsTrue(storage.TryRead(otherKey, out retained));
                    Assert.AreEqual(otherOriginal, retained);

                    storage.RejectRecovery = false;
                    Assert.IsTrue(manager.TrySaveSlot(boot, slot, out var saved, out error), error);
                    Assert.AreEqual(60, saved.SaltSilverBalance);
                    Assert.IsFalse(manager.InspectSlot(slot).IsCorrupted);
                }
            }
        }

        [Test]
        public void SaveSlotManager_AllFourRegions_DistinctSlotsRemainIsolatedAcrossSaveCopyAndDelete()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.That(specs.Count, Is.EqualTo(4));

            var storage = new RpgMapInMemorySaveSlotStorage();
            var manager = new RpgMapSaveSlotManager(storage);
            var manualSlots = new[]
            {
                RpgMapSaveSlotId.Slot1,
                RpgMapSaveSlotId.Slot2,
                RpgMapSaveSlotId.Slot3
            };

            for (int i = 0; i < manualSlots.Length; i++)
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: specs[i].MapId,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver((i + 1) * 100);
                    Assert.IsTrue(manager.TrySaveSlot(boot, manualSlots[i], out _, out string err), err);
                }
            }

            using (var autoBoot = new RpgMapSceneBootstrapper(
                initialMapId: specs[3].MapId,
                overrideTileSlices: new Sprite[] { null }))
            {
                autoBoot.Driver.Facade.BountyAndSupply.AddSaltSilver(400);
                Assert.IsTrue(manager.TryAutoSave(autoBoot, out var autoSummary, out string err), err);
                Assert.That(autoSummary.SaltSilverBalance, Is.EqualTo(400));
            }

            for (int i = 0; i < manualSlots.Length; i++)
            {
                var summary = manager.InspectSlot(manualSlots[i]);
                Assert.IsTrue(summary.IsOccupied);
                Assert.That(summary.SaltSilverBalance, Is.EqualTo((i + 1) * 100));
            }

            Assert.IsTrue(manager.DeleteSlot(RpgMapSaveSlotId.Slot2));
            Assert.IsFalse(manager.InspectSlot(RpgMapSaveSlotId.Slot2).IsOccupied);
            Assert.That(manager.InspectSlot(RpgMapSaveSlotId.Slot1).SaltSilverBalance, Is.EqualTo(100));
            Assert.That(manager.InspectSlot(RpgMapSaveSlotId.Slot3).SaltSilverBalance, Is.EqualTo(300));
        }
    }
}
