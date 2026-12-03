using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapSaveSnapshotSerializerTests
    {
        [Test]
        public void CaptureSerializeAndApply_RoundTripsWorldStateAndFiltersNarrativeKeys()
        {
            var sourceStore = new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["rpg.return.world.cache.sw_c03"] = 1,
                ["rpg.return.world.supply.salt_silver_balance"] = 145,
                ["rpg.return.world.codex.threat.sw.echo-pit"] = 1,
                ["rpg.return.m04.fog_focus"] = 1,
                ["rpg.return.st03.bathhouse"] = 1
            };

            var sourceAtmo = new RpgMapWeatherAndTimeOfDayService(initialMinutes: 1140f, initialDay: 4);
            sourceAtmo.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.GaleStorm);

            RpgMapSaveSnapshot captured = RpgMapSaveSnapshotSerializer.Capture(
                RpgWorldMapId.RedSaltHarbor,
                new Vector2(1700.5f, 1260.25f),
                sourceStore,
                sourceAtmo);

            // Narrative M04/ST03 keys must be strictly excluded.
            Assert.AreEqual(3, captured.worldIntFlags.Count);
            for (int i = 0; i < captured.worldIntFlags.Count; i++)
            {
                Assert.IsTrue(captured.worldIntFlags[i].key.StartsWith("rpg.return.world.", StringComparison.Ordinal));
            }

            string json = RpgMapSaveSnapshotSerializer.Serialize(captured);
            Assert.IsTrue(RpgMapSaveSnapshotSerializer.TryDeserialize(
                json, out RpgMapSaveSnapshot restored, out string error), error);

            var targetStore = new Dictionary<string, int>(StringComparer.Ordinal);
            var targetAtmo = new RpgMapWeatherAndTimeOfDayService(initialMinutes: 0f, initialDay: 1);
            RpgMapSaveSnapshotSerializer.ApplyToStore(restored, (k, v) => targetStore[k] = v, targetAtmo);

            Assert.AreEqual((int)RpgWorldMapId.RedSaltHarbor, restored.activeMapId);
            Assert.AreEqual(1700.5f, restored.playerTileX, 0.01f);
            Assert.AreEqual(1260.25f, restored.playerTileY, 0.01f);
            Assert.AreEqual(1, targetStore["rpg.return.world.cache.sw_c03"]);
            Assert.AreEqual(145, targetStore["rpg.return.world.supply.salt_silver_balance"]);
            Assert.IsFalse(targetStore.ContainsKey("rpg.return.m04.fog_focus"));
            Assert.AreEqual(4, targetAtmo.DayCount);
            Assert.AreEqual(1140f, targetAtmo.TimeOfDayMinutes, 0.05f);
            Assert.AreEqual(RpgMapWeatherKind.GaleStorm, targetAtmo.GetWeather(RpgWorldMapId.RedSaltHarbor));
        }

        [Test]
        public void ChecksummedDuplicateWorldOrAtmosphereKeysAreRejected()
        {
            var store = new Dictionary<string, int>
            {
                ["rpg.return.world.supply.salt_silver_balance"] = 50
            };
            var atmosphere = new RpgMapWeatherAndTimeOfDayService();
            var snap = RpgMapSaveSnapshotSerializer.Capture(
                RpgWorldMapId.Soundwell, new Vector2(100f, 200f), store, atmosphere);
            string canonical = RpgMapSaveSnapshotSerializer.Serialize(snap);
            Assert.IsTrue(RpgMapSaveSnapshotSerializer.TryDeserialize(canonical, out _, out string error), error);

            var duplicate = snap.worldIntFlags[0];
            duplicate.value = 999;
            snap.worldIntFlags.Add(duplicate);
            string ambiguousInts = RpgMapSaveSnapshotSerializer.Serialize(snap);
            Assert.IsFalse(RpgMapSaveSnapshotSerializer.TryDeserialize(
                ambiguousInts, out var rejectedInts, out string intError));
            Assert.IsNull(rejectedInts);
            StringAssert.Contains("Duplicate world integer key", intError);

            snap.worldIntFlags.RemoveAt(snap.worldIntFlags.Count - 1);
            Assert.Greater(snap.atmosphereState.Count, 0);
            var duplicateAtmosphere = snap.atmosphereState[0];
            snap.atmosphereState.Add(duplicateAtmosphere);
            string ambiguousWeather = RpgMapSaveSnapshotSerializer.Serialize(snap);
            Assert.IsFalse(RpgMapSaveSnapshotSerializer.TryDeserialize(
                ambiguousWeather, out var rejectedWeather, out string weatherError));
            Assert.IsNull(rejectedWeather);
            StringAssert.Contains("Duplicate atmosphere key", weatherError);

            // The unchanged schema and checksum still accept the original save.
            Assert.IsTrue(RpgMapSaveSnapshotSerializer.TryDeserialize(canonical, out _, out error), error);
        }

        [Test]
        public void TryDeserialize_RejectsTamperedOrMalformedSnapshotsCleanly()
        {
            var store = new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["rpg.return.world.supply.salt_silver_balance"] = 50
            };

            RpgMapSaveSnapshot snap = RpgMapSaveSnapshotSerializer.Capture(
                RpgWorldMapId.Soundwell, new Vector2(100f, 200f), store);
            string json = RpgMapSaveSnapshotSerializer.Serialize(snap);

            // Tamper with salt silver balance without updating checksum
            string tampered = json.Replace(":50", ":9999");
            Assert.IsFalse(RpgMapSaveSnapshotSerializer.TryDeserialize(tampered, out _, out string checksumErr));
            Assert.IsTrue(checksumErr.Contains("checksum"));

            Assert.IsFalse(RpgMapSaveSnapshotSerializer.TryDeserialize("", out _, out _));
            Assert.IsFalse(RpgMapSaveSnapshotSerializer.TryDeserialize("{not valid json", out _, out _));
        }
    }
}
