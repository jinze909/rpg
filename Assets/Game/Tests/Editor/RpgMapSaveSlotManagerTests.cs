using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapSaveSlotManagerTests
    {

        [Test]
        public void SlotReaderAcceptsTheFrozenPreRenameWorldMapEnvelope()
        {
            // Build-time fixture from the v1 envelope and FNV-1a wire format
            // at 59e4eee8, before the world-map types were renamed. Do not
            // recalculate it with the current serializer: that would hide a
            // wire-format drift. The 2026-12 runtime rename moved its world keys
            // to rpg.world.*; its checksum was recomputed with an independent
            // FNV-1a implementation (no player saves existed).
            const string legacyKey = "rpg.world.save_slot.slot_1";
            const string envelope = "{\"envelopeVersion\":1,\"savedAtUtcIso\":\"2026-11-27T21:20:00Z\",\"customLabelZh\":\"旧声井档\",\"snapshotJson\":\"{\\\"schemaVersion\\\":1,\\\"activeMapId\\\":1,\\\"playerTileX\\\":100.5,\\\"playerTileY\\\":200.25,\\\"worldIntFlags\\\":[{\\\"key\\\":\\\"rpg.world.cache.sw_c03\\\",\\\"value\\\":1},{\\\"key\\\":\\\"rpg.world.supply.salt_silver_balance\\\",\\\"value\\\":145}],\\\"atmosphereState\\\":[],\\\"checksum\\\":\\\"73b14a54ab8d2a1a\\\"}\"}";
            var storage = new RpgMapInMemorySaveSlotStorage();
            storage.Write(legacyKey, envelope);
            var manager = new RpgMapSaveSlotManager(storage);

            var slot = manager.InspectSlot(RpgMapSaveSlotId.Slot1);
            Assert.That(slot.IsOccupied, Is.True);
            Assert.That(slot.IsCorrupted, Is.False, slot.DiagnosticMessageZh);
            Assert.That(slot.MapId, Is.EqualTo(RpgWorldMapId.EchoWell));
            Assert.That(slot.SaltSilverBalance, Is.EqualTo(145));
            Assert.That(slot.WorldFlagCount, Is.EqualTo(2));
            Assert.That(slot.SavedAtUtcIso, Is.EqualTo("2026-11-27T21:20:00Z"));
            Assert.That(slot.CustomLabelZh, Is.EqualTo("旧声井档"));
            Assert.That(storage.TryRead(legacyKey, out var unchanged), Is.True);
            Assert.That(unchanged, Is.EqualTo(envelope), "Inspect must not rewrite a legacy save.");
        }

        private sealed class RejectableStorage : IRpgMapSaveSlotStorage
        {
            private readonly RpgMapInMemorySaveSlotStorage _inner =
                new RpgMapInMemorySaveSlotStorage();
            public bool RejectMutations;
            public bool ThrowOnMutation;
            public bool DamageOnDelete;
            public bool ThrowAfterDelete;

            public bool TryRead(string storageKey, out string payload) =>
                _inner.TryRead(storageKey, out payload);

            public void Write(string storageKey, string payload)
            {
                if (ThrowOnMutation) throw new InvalidOperationException("Storage unavailable");
                if (!RejectMutations) _inner.Write(storageKey, payload);
            }

            public void Delete(string storageKey)
            {
                if (ThrowOnMutation) throw new InvalidOperationException("Storage unavailable");
                if (RejectMutations) return;
                if (DamageOnDelete)
                    _inner.Write(storageKey, "partial deletion");
                else
                    _inner.Delete(storageKey);
                if (ThrowAfterDelete)
                    throw new InvalidOperationException("Delete interrupted");
            }
        }

        [Test]
        public void SaveCopyAndDelete_RequireStorageConfirmationAndPreserveOldCheckpointOnRejectedWrites()
        {
            var storage = new RejectableStorage();
            var manager = new RpgMapSaveSlotManager(storage);
            const RpgMapSaveSlotId oldSlot = RpgMapSaveSlotId.Slot1;
            const RpgMapSaveSlotId newSlot = RpgMapSaveSlotId.Slot2;
            string oldKey = RpgMapSaveSlotManager.GetStorageKey(oldSlot);

            using (var boot = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.EchoWell,
                overrideTileSlices: new Sprite[] { null }))
            {
                boot.Driver.Facade.BountyAndSupply.AddSaltSilver(40);
                Assert.IsTrue(manager.TrySaveSlot(boot, oldSlot, out _, out string error), error);
                Assert.IsTrue(storage.TryRead(oldKey, out string original));
                boot.Driver.Facade.BountyAndSupply.AddSaltSilver(20);

                storage.RejectMutations = true;
                Assert.IsFalse(manager.TrySaveSlot(boot, oldSlot, out _, out error));
                StringAssert.Contains("写入未确认", error);
                Assert.IsFalse(manager.TryAutoSave(boot, out _, out error));
                Assert.IsFalse(manager.TryCopySlot(oldSlot, newSlot, out error));
                Assert.IsFalse(manager.DeleteSlot(oldSlot));
                Assert.IsFalse(manager.InspectSlot(newSlot).IsOccupied);
                Assert.IsTrue(storage.TryRead(oldKey, out string retained));
                Assert.AreEqual(original, retained);
                Assert.AreEqual(40, manager.InspectSlot(oldSlot).SaltSilverBalance);

                storage.ThrowOnMutation = true;
                Assert.IsFalse(manager.TrySaveSlot(boot, oldSlot, out _, out error));
                StringAssert.Contains("失败", error);
                Assert.IsFalse(manager.TryCopySlot(oldSlot, newSlot, out error));
                Assert.IsFalse(manager.DeleteSlot(oldSlot));
                Assert.AreEqual(40, manager.InspectSlot(oldSlot).SaltSilverBalance);

                storage.ThrowOnMutation = false;
                storage.RejectMutations = false;
                Assert.IsTrue(manager.TrySaveSlot(boot, oldSlot, out var saved, out error), error);
                Assert.AreEqual(60, saved.SaltSilverBalance);
                Assert.IsTrue(manager.TryCopySlot(oldSlot, newSlot, out error), error);
                Assert.AreEqual(60, manager.InspectSlot(newSlot).SaltSilverBalance);
                Assert.IsTrue(manager.DeleteSlot(oldSlot));
                Assert.IsFalse(manager.InspectSlot(oldSlot).IsOccupied);
                Assert.AreEqual(60, manager.InspectSlot(newSlot).SaltSilverBalance);
            }
        }

        [Test]
        public void DeleteSlot_RecoversOriginalEnvelopeAfterPartialOrInterruptedDeletion()
        {
            const RpgMapSaveSlotId manual = RpgMapSaveSlotId.Slot1;
            const RpgMapSaveSlotId auto = RpgMapSaveSlotId.AutoSave;
            string manualKey = RpgMapSaveSlotManager.GetStorageKey(manual);
            string autoKey = RpgMapSaveSlotManager.GetStorageKey(auto);

            foreach (bool damage in new[] { false, true })
            {
                var storage = new RejectableStorage();
                var manager = new RpgMapSaveSlotManager(storage);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(40);
                    Assert.IsTrue(manager.TryAutoSave(boot, out _, out string error), error);
                    Assert.IsTrue(manager.TrySaveSlot(boot, manual, out _, out error), error);
                    Assert.IsTrue(storage.TryRead(manualKey, out string original));
                    Assert.IsTrue(storage.TryRead(autoKey, out string originalAuto));

                    // Test both a surviving damaged payload and an exception
                    // after the adapter removed the entire slot.
                    storage.DamageOnDelete = damage;
                    storage.ThrowAfterDelete = !damage;
                    Assert.IsFalse(manager.DeleteSlot(manual));
                    Assert.IsTrue(storage.TryRead(manualKey, out string retained));
                    Assert.AreEqual(original, retained);
                    Assert.AreEqual(40, manager.InspectSlot(manual).SaltSilverBalance);
                    Assert.IsTrue(storage.TryRead(autoKey, out string retainedAuto));
                    Assert.AreEqual(originalAuto, retainedAuto);

                    // Preserve even a blank occupied payload on failed delete.
                    storage.Write(manualKey, string.Empty);
                    Assert.IsFalse(manager.DeleteSlot(manual));
                    Assert.IsTrue(storage.TryRead(manualKey, out retained));
                    Assert.AreEqual(string.Empty, retained);
                    Assert.IsTrue(manager.InspectSlot(manual).IsCorrupted);

                    storage.DamageOnDelete = false;
                    storage.ThrowAfterDelete = false;
                    Assert.IsTrue(manager.DeleteSlot(manual));
                    Assert.IsFalse(manager.InspectSlot(manual).IsOccupied);
                    Assert.IsTrue(storage.TryRead(autoKey, out retainedAuto));
                    Assert.AreEqual(originalAuto, retainedAuto);
                }
            }
        }

        [Test]
        public void SaveSlots_RejectEncounterSnapshotsWithoutOverwritingCheckpoints()
        {
            var storage = new RpgMapInMemorySaveSlotStorage();
            var manager = new RpgMapSaveSlotManager(storage);
            using (var boot = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.EchoWell,
                overrideTileSlices: new Sprite[] { null }))
            {
                const RpgMapSaveSlotId manual = RpgMapSaveSlotId.Slot1;
                const RpgMapSaveSlotId empty = RpgMapSaveSlotId.Slot2;
                string autoKey = RpgMapSaveSlotManager.GetStorageKey(RpgMapSaveSlotId.AutoSave);
                string manualKey = RpgMapSaveSlotManager.GetStorageKey(manual);
                var facade = boot.Driver.Facade;
                var host = facade.Session.Host;
                facade.BountyAndSupply.AddSaltSilver(30);
                Assert.IsTrue(manager.TryAutoSave(boot, out _, out string error), error);
                Assert.IsTrue(manager.TrySaveSlot(boot, manual, out _, out error), error);
                Assert.IsTrue(storage.TryRead(autoKey, out string originalAuto));
                Assert.IsTrue(storage.TryRead(manualKey, out string originalManual));

                RpgMapLandmarkMarker danger = default;
                bool found = false;
                foreach (RpgMapLandmarkMarker marker in host.Layout.Markers)
                {
                    if (marker.Category == RpgMapMarkerCategory.DangerZone)
                    {
                        danger = marker;
                        found = true;
                        break;
                    }
                }
                Assert.IsTrue(found);
                Assert.IsTrue(host.Bridge.TryTriggerDangerZoneEncounter(
                    danger.Id, new Vector2(danger.Tile.x + 0.5f, danger.Tile.y + 0.5f)));
                facade.BountyAndSupply.AddSaltSilver(10);
                Assert.IsFalse(manager.TryAutoSave(boot, out _, out error));
                Assert.That(error, Does.Contain("遭遇战进行中"));
                Assert.IsFalse(manager.TrySaveSlot(boot, manual, out _, out error));
                Assert.IsFalse(manager.TrySaveSlot(boot, empty, out _, out error));
                Assert.IsTrue(storage.TryRead(autoKey, out string unchangedAuto));
                Assert.IsTrue(storage.TryRead(manualKey, out string unchangedManual));
                Assert.AreEqual(originalAuto, unchangedAuto);
                Assert.AreEqual(originalManual, unchangedManual);
                Assert.IsFalse(manager.InspectSlot(empty).IsOccupied);
                Assert.IsTrue(host.Bridge.IsInDangerEncounter);
                Assert.AreEqual(40, facade.BountyAndSupply.SaltSilverBalance);

                Assert.IsTrue(host.Bridge.TryResolveDangerZoneVictory(danger.Id, true, out _));
                Assert.IsTrue(manager.TryAutoSave(boot, out var saved, out error), error);
                Assert.AreEqual(facade.BountyAndSupply.SaltSilverBalance, saved.SaltSilverBalance);
                Assert.IsTrue(manager.TrySaveSlot(boot, manual, out _, out error), error);
                Assert.IsTrue(storage.TryRead(autoKey, out string updatedAuto));
                Assert.AreNotEqual(originalAuto, updatedAuto);
            }
        }

        [Test]
        public void AllSaveSlots_UseSafeWorldKeysAndChineseLabels()
        {
            Assert.AreEqual(4, RpgMapSaveSlotManager.AllSlots.Count);
            var seenKeys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < RpgMapSaveSlotManager.AllSlots.Count; i++)
            {
                RpgMapSaveSlotId slotId = RpgMapSaveSlotManager.AllSlots[i];
                string key = RpgMapSaveSlotManager.GetStorageKey(slotId);
                Assert.IsTrue(RpgMapEnrichedContentAuditor.IsSafeWorldKey(key), key);
                Assert.IsTrue(seenKeys.Add(key), "Duplicate slot storage key: " + key);
                Assert.IsFalse(string.IsNullOrWhiteSpace(RpgMapSaveSlotManager.GetSlotDisplayNameZh(slotId)));
            }
        }

        [Test]
        public void SaveLoadCopyDeleteAndMostRecentSelection_WorkDeterministicallyAcrossSlots()
        {
            DateTime clock = new DateTime(2026, 11, 23, 8, 0, 0, DateTimeKind.Utc);
            var storage = new RpgMapInMemorySaveSlotStorage();
            var manager = new RpgMapSaveSlotManager(storage, () => clock);

            // All 4 slots start empty.
            List<RpgMapSaveSlotSummary> initial = manager.ListAllSlots();
            Assert.AreEqual(4, initial.Count);
            for (int i = 0; i < initial.Count; i++)
            {
                Assert.IsFalse(initial[i].IsOccupied);
                Assert.IsFalse(initial[i].IsCorrupted);
            }
            Assert.IsFalse(manager.TryFindMostRecentValidSlot(out _));

            using (var boot = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.EchoWell,
                overrideTileSlices: new Sprite[] { null }))
            {
                boot.Driver.Facade.BountyAndSupply.AddSaltSilver(95);
                Assert.IsTrue(manager.TryAutoSave(boot, out RpgMapSaveSlotSummary autoSum, out string err), err);
                Assert.IsTrue(autoSum.IsOccupied);
                Assert.IsFalse(autoSum.IsCorrupted);
                Assert.AreEqual(RpgWorldMapId.EchoWell, autoSum.MapId);
                Assert.AreEqual(95, autoSum.SaltSilverBalance);
                Assert.AreEqual("2026-11-23T08:00:00Z", autoSum.SavedAtUtcIso);

                // Advance clock, travel to RedSaltHarbor, add Salt-Silver, save to Slot1.
                clock = clock.AddMinutes(45);
                Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.RedSaltHarbor));
                boot.Driver.Facade.BountyAndSupply.AddSaltSilver(120);
                Assert.IsTrue(manager.TrySaveSlot(
                    boot, RpgMapSaveSlotId.Slot1, out RpgMapSaveSlotSummary slot1Sum, out err, "赤盐港补给前"), err);
                Assert.AreEqual(RpgWorldMapId.RedSaltHarbor, slot1Sum.MapId);
                Assert.AreEqual(215, slot1Sum.SaltSilverBalance);
                Assert.AreEqual("赤盐港补给前", slot1Sum.CustomLabelZh);

                // Most recent valid slot must be Slot1.
                Assert.IsTrue(manager.TryFindMostRecentValidSlot(out RpgMapSaveSlotSummary recent));
                Assert.AreEqual(RpgMapSaveSlotId.Slot1, recent.SlotId);

                // Copy Slot1 -> Slot2 and verify.
                Assert.IsTrue(manager.TryCopySlot(RpgMapSaveSlotId.Slot1, RpgMapSaveSlotId.Slot2, out err), err);
                RpgMapSaveSlotSummary slot2Sum = manager.InspectSlot(RpgMapSaveSlotId.Slot2);
                Assert.IsTrue(slot2Sum.IsOccupied);
                Assert.AreEqual(RpgWorldMapId.RedSaltHarbor, slot2Sum.MapId);
                Assert.AreEqual(215, slot2Sum.SaltSilverBalance);

                // Reject copying onto self.
                Assert.IsFalse(manager.TryCopySlot(RpgMapSaveSlotId.Slot1, RpgMapSaveSlotId.Slot1, out _));
            }

            // Restore AutoSave into a fresh bootstrapper -> returns to EchoWell with 95 Salt-Silver.
            using (var restored = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.MineCamp,
                overrideTileSlices: new Sprite[] { null }))
            {
                Assert.IsTrue(manager.TryLoadSlot(
                    restored, RpgMapSaveSlotId.AutoSave, out RpgMapSaveSlotSummary loaded, out string err), err);
                Assert.AreEqual(RpgWorldMapId.EchoWell, loaded.MapId);
                Assert.AreEqual(RpgWorldMapId.EchoWell, restored.Driver.Facade.CurrentMapId);
                Assert.AreEqual(95, restored.Driver.Facade.BountyAndSupply.SaltSilverBalance);
            }

            // Delete Slot2 and verify empty.
            Assert.IsTrue(manager.DeleteSlot(RpgMapSaveSlotId.Slot2));
            Assert.IsFalse(manager.DeleteSlot(RpgMapSaveSlotId.Slot2));
            Assert.IsFalse(manager.InspectSlot(RpgMapSaveSlotId.Slot2).IsOccupied);
        }

        [Test]
        public void MostRecentSlot_OrdersSubsecondAndLegacyTimestampsAndRestoresLatestProgress()
        {
            DateTime clock = new DateTime(2026, 11, 24, 8, 0, 0, DateTimeKind.Utc);
            var storage = new RpgMapInMemorySaveSlotStorage();
            var manager = new RpgMapSaveSlotManager(storage, () => clock);

            using (var boot = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.EchoWell,
                overrideTileSlices: new Sprite[] { null }))
            {
                boot.Driver.Facade.BountyAndSupply.AddSaltSilver(10);
                Assert.IsTrue(manager.TryAutoSave(boot, out var auto, out string error), error);
                Assert.AreEqual("2026-11-24T08:00:00Z", auto.SavedAtUtcIso);

                clock = clock.AddMilliseconds(100);
                boot.Driver.Facade.BountyAndSupply.AddSaltSilver(20);
                Assert.IsTrue(manager.TrySaveSlot(boot, RpgMapSaveSlotId.Slot1, out var manual, out error), error);
                Assert.AreEqual("2026-11-24T08:00:00.1000000Z", manual.SavedAtUtcIso);

                // A fresh manager must find the most recent persisted checkpoint,
                // not merely remember which save method was last invoked.
                var reopened = new RpgMapSaveSlotManager(storage, () => clock);
                Assert.IsTrue(reopened.TryFindMostRecentValidSlot(out var recent));
                Assert.AreEqual(RpgMapSaveSlotId.Slot1, recent.SlotId);
                boot.Driver.Facade.BountyAndSupply.AddSaltSilver(90);
                Assert.AreEqual(120, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                Assert.IsTrue(reopened.TryLoadSlot(boot, recent.SlotId, out _, out error), error);
                Assert.AreEqual(30, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);

                clock = clock.AddMilliseconds(900);
                boot.Driver.Facade.BountyAndSupply.AddSaltSilver(40);
                Assert.IsTrue(manager.TrySaveSlot(boot, RpgMapSaveSlotId.Slot2, out _, out error), error);
                Assert.IsTrue(reopened.TryFindMostRecentValidSlot(out recent));
                Assert.AreEqual(RpgMapSaveSlotId.Slot2, recent.SlotId);
                Assert.AreEqual(70, recent.SaltSilverBalance);
            }
        }

        [Test]
        public void InvalidSlotId_CannotReadOverwriteCopyOrDeleteAutoSave()
        {
            var storage = new RpgMapInMemorySaveSlotStorage();
            var manager = new RpgMapSaveSlotManager(storage);
            var invalid = (RpgMapSaveSlotId)255;
            string autoKey = RpgMapSaveSlotManager.GetStorageKey(RpgMapSaveSlotId.AutoSave);

            using (var boot = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.EchoWell,
                overrideTileSlices: new Sprite[] { null }))
            {
                boot.Driver.Facade.BountyAndSupply.AddSaltSilver(95);
                Assert.IsTrue(manager.TryAutoSave(boot, out _, out string err), err);
                Assert.IsTrue(storage.TryRead(autoKey, out string original));
                boot.Driver.Facade.BountyAndSupply.AddSaltSilver(50);
                Assert.IsTrue(manager.TrySaveSlot(boot, RpgMapSaveSlotId.Slot1, out _, out err), err);

                Assert.Throws<ArgumentOutOfRangeException>(() => RpgMapSaveSlotManager.GetStorageKey(invalid));
                Assert.IsFalse(manager.TrySaveSlot(boot, invalid, out _, out _));
                Assert.IsFalse(manager.TryLoadSlot(boot, invalid, out _, out _));
                Assert.AreEqual(145, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                Assert.IsFalse(manager.TryCopySlot(invalid, RpgMapSaveSlotId.Slot2, out _));
                Assert.IsFalse(manager.TryCopySlot(RpgMapSaveSlotId.Slot1, invalid, out _));
                Assert.IsFalse(manager.DeleteSlot(invalid));
                Assert.IsFalse(manager.InspectSlot(invalid).IsOccupied);
                Assert.IsFalse(manager.InspectSlot(RpgMapSaveSlotId.Slot2).IsOccupied);
                Assert.IsTrue(storage.TryRead(autoKey, out string after));
                Assert.AreEqual(original, after);
                Assert.IsTrue(manager.TryLoadSlot(boot, RpgMapSaveSlotId.AutoSave, out _, out err), err);
                Assert.AreEqual(95, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
            }
        }

        [Test]
        public void BlankStoredPayload_IsOccupiedCorruptAndCanBeExplicitlyDeleted()
        {
            var storage = new RpgMapInMemorySaveSlotStorage();
            var manager = new RpgMapSaveSlotManager(storage);
            var damaged = RpgMapSaveSlotId.Slot1;
            var untouched = RpgMapSaveSlotId.Slot2;
            string key = RpgMapSaveSlotManager.GetStorageKey(damaged);

            using (var boot = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.EchoWell,
                overrideTileSlices: new Sprite[] { null }))
            {
                boot.Driver.Facade.BountyAndSupply.AddSaltSilver(42);
                Assert.IsTrue(manager.TrySaveSlot(boot, untouched, out _, out string error), error);
                foreach (string payload in new[] { "", "   ", "\t\n" })
                {
                    storage.Write(key, payload);
                    var summary = manager.InspectSlot(damaged);
                    Assert.IsTrue(summary.IsOccupied);
                    Assert.IsTrue(summary.IsCorrupted);
                    Assert.IsFalse(manager.TryLoadSlot(boot, damaged, out var loaded, out _));
                    Assert.IsTrue(loaded.IsOccupied && loaded.IsCorrupted);
                    Assert.IsFalse(manager.TryCopySlot(damaged, untouched, out _));
                    Assert.AreEqual(42, manager.InspectSlot(untouched).SaltSilverBalance);
                    Assert.IsTrue(manager.TryFindMostRecentValidSlot(out var recent));
                    Assert.AreEqual(untouched, recent.SlotId);
                    Assert.IsTrue(manager.DeleteSlot(damaged));
                    Assert.IsFalse(manager.InspectSlot(damaged).IsOccupied);
                }
            }
        }

        // Exercise the production PlayerPrefs adapter without touching a player's
        // real slot keys or relying on a shared in-memory dictionary.
        private sealed class ScopedPlayerPrefsStorage : IRpgMapSaveSlotStorage
        {
            private readonly string _scope;
            private readonly RpgMapPlayerPrefsSaveSlotStorage _storage =
                new RpgMapPlayerPrefsSaveSlotStorage();

            public ScopedPlayerPrefsStorage(string scope) => _scope = scope;
            public string ScopedKey(string storageKey) => storageKey + "." + _scope;
            public bool TryRead(string storageKey, out string payload) =>
                _storage.TryRead(ScopedKey(storageKey), out payload);
            public void Write(string storageKey, string payload) =>
                _storage.Write(ScopedKey(storageKey), payload);
            public void Delete(string storageKey) =>
                _storage.Delete(ScopedKey(storageKey));
        }

        [Test]
        public void PlayerPrefsStorage_FourRegionCheckpointsSurviveFreshManagersAndIsolateSlotMutations()
        {
            string scope = "test_" + Guid.NewGuid().ToString("N");
            var storage = new ScopedPlayerPrefsStorage(scope);
            var slots = RpgMapSaveSlotManager.AllSlots;
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, slots.Count);
            Assert.AreEqual(4, specs.Count);
            var originalPayloads = new Dictionary<RpgMapSaveSlotId, string>();
            DateTime clock = new DateTime(2026, 11, 23, 8, 0, 0, DateTimeKind.Utc);

            try
            {
                var writer = new RpgMapSaveSlotManager(storage, () => clock);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: specs[0].MapId, overrideTileSlices: new Sprite[] { null }))
                {
                    for (int i = 0; i < slots.Count; i++)
                    {
                        string key = RpgMapSaveSlotManager.GetStorageKey(slots[i]);
                        Assert.IsFalse(PlayerPrefs.HasKey(storage.ScopedKey(key)));
                        if (i > 0)
                            Assert.IsTrue(boot.SwitchMap(specs[i].MapId));
                        boot.Driver.Facade.BountyAndSupply.AddSaltSilver(25);
                        clock = clock.AddSeconds(1);
                        Assert.IsTrue(writer.TrySaveSlot(boot, slots[i], out var saved,
                            out string error, "测试档" + i), error);
                        Assert.AreEqual(25 * (i + 1), saved.SaltSilverBalance);
                        Assert.AreEqual(specs[i].MapId, saved.MapId);
                        Assert.IsTrue(PlayerPrefs.HasKey(storage.ScopedKey(key)));
                        originalPayloads.Add(slots[i], PlayerPrefs.GetString(storage.ScopedKey(key)));
                    }
                }

                // No shared adapter or manager instance from the writing session.
                var readerStorage = new ScopedPlayerPrefsStorage(scope);
                var reader = new RpgMapSaveSlotManager(readerStorage);
                Assert.IsTrue(reader.TryFindMostRecentValidSlot(out var latest));
                Assert.AreEqual(RpgMapSaveSlotId.Slot3, latest.SlotId);
                using (var restored = new RpgMapSceneBootstrapper(
                    initialMapId: specs[0].MapId, overrideTileSlices: new Sprite[] { null }))
                {
                    for (int i = slots.Count - 1; i >= 0; i--)
                    {
                        Assert.IsTrue(reader.TryLoadSlot(restored, slots[i], out var loaded,
                            out string error), error);
                        Assert.AreEqual(specs[i].MapId, restored.Driver.Facade.CurrentMapId);
                        Assert.AreEqual(25 * (i + 1), restored.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                        Assert.AreEqual("测试档" + i, loaded.CustomLabelZh);
                    }
                }

                Assert.IsTrue(reader.DeleteSlot(RpgMapSaveSlotId.Slot2));
                var verifierStorage = new ScopedPlayerPrefsStorage(scope);
                var verifier = new RpgMapSaveSlotManager(verifierStorage);
                Assert.IsFalse(verifier.InspectSlot(RpgMapSaveSlotId.Slot2).IsOccupied);
                foreach (var slot in slots)
                {
                    string key = RpgMapSaveSlotManager.GetStorageKey(slot);
                    if (slot == RpgMapSaveSlotId.Slot2)
                        Assert.IsFalse(PlayerPrefs.HasKey(verifierStorage.ScopedKey(key)));
                    else
                        Assert.AreEqual(originalPayloads[slot], PlayerPrefs.GetString(verifierStorage.ScopedKey(key)));
                }

                Assert.IsTrue(verifier.TryCopySlot(RpgMapSaveSlotId.AutoSave,
                    RpgMapSaveSlotId.Slot2, out string copyError), copyError);
                var finalManager = new RpgMapSaveSlotManager(new ScopedPlayerPrefsStorage(scope));
                var copied = finalManager.InspectSlot(RpgMapSaveSlotId.Slot2);
                Assert.IsTrue(copied.IsOccupied);
                Assert.IsFalse(copied.IsCorrupted);
                Assert.AreEqual(specs[0].MapId, copied.MapId);
                Assert.AreEqual(25, copied.SaltSilverBalance);
                Assert.AreEqual("测试档0", copied.CustomLabelZh);
                foreach (var slot in slots)
                {
                    if (slot == RpgMapSaveSlotId.Slot2) continue;
                    string key = RpgMapSaveSlotManager.GetStorageKey(slot);
                    Assert.AreEqual(originalPayloads[slot], PlayerPrefs.GetString(storage.ScopedKey(key)));
                }
            }
            finally
            {
                foreach (var slot in slots)
                    storage.Delete(RpgMapSaveSlotManager.GetStorageKey(slot));
            }
        }

        [Test]
        public void PlayerPrefsStorage_PresentEmptyPayloadRemainsReadableAndDeletable()
        {
            var storage = new RpgMapPlayerPrefsSaveSlotStorage();
            string key = RpgMapSaveSlotManager.StorageKeyPrefix + "test_" + Guid.NewGuid().ToString("N");
            try
            {
                Assert.IsFalse(storage.TryRead(key, out _));
                storage.Write(key, string.Empty);
                Assert.IsTrue(storage.TryRead(key, out string payload));
                Assert.AreEqual(string.Empty, payload);
                storage.Delete(key);
                Assert.IsFalse(storage.TryRead(key, out _));
            }
            finally
            {
                storage.Delete(key);
            }
        }

        [Test]
        public void CorruptedOrTamperedSlot_IsIsolatedWithoutBreakingOtherSlots()
        {
            var storage = new RpgMapInMemorySaveSlotStorage();
            DateTime clock = new DateTime(2026, 11, 23, 12, 0, 0, DateTimeKind.Utc);
            var manager = new RpgMapSaveSlotManager(storage, () => clock);

            using (var boot = new RpgMapSceneBootstrapper(
                initialMapId: RpgWorldMapId.WhitewaterCrossing,
                overrideTileSlices: new Sprite[] { null }))
            {
                boot.Driver.Facade.BountyAndSupply.AddSaltSilver(60);
                Assert.IsTrue(manager.TrySaveSlot(
                    boot, RpgMapSaveSlotId.Slot1, out _, out string err), err);

                // Corrupt Slot3 with malformed JSON and tamper Slot2 with mismatched checksum.
                storage.Write(RpgMapSaveSlotManager.GetStorageKey(RpgMapSaveSlotId.Slot3), "{broken");
                Assert.IsTrue(storage.TryRead(
                    RpgMapSaveSlotManager.GetStorageKey(RpgMapSaveSlotId.Slot1), out string validRaw));
                storage.Write(
                    RpgMapSaveSlotManager.GetStorageKey(RpgMapSaveSlotId.Slot2),
                    validRaw.Replace("60", "99999"));

                List<RpgMapSaveSlotSummary> all = manager.ListAllSlots();
                Assert.AreEqual(4, all.Count);
                Assert.IsFalse(all[0].IsOccupied); // AutoSave
                Assert.IsTrue(all[1].IsOccupied && !all[1].IsCorrupted); // Slot1 valid
                Assert.IsTrue(all[2].IsOccupied && all[2].IsCorrupted); // Slot2 tampered
                Assert.IsTrue(all[3].IsOccupied && all[3].IsCorrupted); // Slot3 malformed

                // Loading or copying corrupted slots fails cleanly without throwing.
                Assert.IsFalse(manager.TryLoadSlot(boot, RpgMapSaveSlotId.Slot2, out _, out _));
                Assert.IsFalse(manager.TryLoadSlot(boot, RpgMapSaveSlotId.Slot3, out _, out _));
                Assert.IsFalse(manager.TryCopySlot(RpgMapSaveSlotId.Slot2, RpgMapSaveSlotId.AutoSave, out _));

                // Most recent valid slot still resolves cleanly to Slot1.
                Assert.IsTrue(manager.TryFindMostRecentValidSlot(out RpgMapSaveSlotSummary recent));
                Assert.AreEqual(RpgMapSaveSlotId.Slot1, recent.SlotId);
            }
        }
    }
}
