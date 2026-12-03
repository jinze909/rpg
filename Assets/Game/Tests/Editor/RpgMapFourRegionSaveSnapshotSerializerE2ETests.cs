using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFourRegionSaveSnapshotSerializerE2ETests
    {
        [Test]
        public void SaveSnapshotSerializer_AcrossAllFourRegions_RoundTripsMapStoreAndWeatherIntoLiveBootstrapper()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.That(specs.Count, Is.EqualTo(4));

            for (int i = 0; i < specs.Count; i++)
            {
                var targetMap = specs[i].MapId;
                var initialMap = specs[(i + 1) % specs.Count].MapId;
                int expectedSilver = 120 + i * 25;
                string cacheKey = RpgMapContentCatalog.GetCaches(targetMap)[0].MakinomKey;
                string repKey = RpgMapRegionalReputationService.ReputationKey(targetMap);

                var store = new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    ["rpg.return.world.supply.salt_silver_balance"] = expectedSilver,
                    [cacheKey] = 1,
                    [repKey] = 200 + i * 50
                };
                var atmosphere = new RpgMapWeatherAndTimeOfDayService(initialMinutes: 600f, initialDay: 1);
                for (int j = 0; j < specs.Count; j++)
                {
                    atmosphere.SetWeather(
                        specs[j].MapId,
                        specs[j].MapId == targetMap ? RpgMapWeatherKind.GaleStorm : RpgMapWeatherKind.Clear);
                }

                Vector2 walkableSpawn;
                using (var sourceBoot = new RpgMapSceneBootstrapper(
                    initialMapId: targetMap,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    walkableSpawn = sourceBoot.Driver.Facade.Session.Host.PlayerPosition;
                }

                var snap = RpgMapSaveSnapshotSerializer.Capture(
                    targetMap, walkableSpawn, store, atmosphere);
                string json = RpgMapSaveSnapshotSerializer.Serialize(snap);
                Assert.IsTrue(RpgMapSaveSnapshotSerializer.TryDeserialize(json, out var parsed, out string parseError), parseError);
                Assert.That(parsed, Is.Not.Null);

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: initialMap,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    Assert.IsTrue(boot.TryImportSaveJson(json, out string importError), importError);
                    var facade = boot.Driver.Facade;
                    Assert.That(facade.CurrentMapId, Is.EqualTo(targetMap));
                    Assert.That(facade.BountyAndSupply.SaltSilverBalance, Is.EqualTo(expectedSilver));
                    Assert.That(boot.Store[cacheKey], Is.EqualTo(1));
                    Assert.That(boot.Store[repKey], Is.EqualTo(200 + i * 50));
                    Assert.That(facade.Atmosphere.GetWeather(targetMap), Is.EqualTo(RpgMapWeatherKind.GaleStorm));
                }
            }
        }

        [Test]
        public void SaveSnapshotSerializer_AcrossAllFourRegions_RejectsDuplicateKeysAndTamperedPayloadsWithoutMutatingLiveState()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.That(specs.Count, Is.EqualTo(4));

            for (int i = 0; i < specs.Count; i++)
            {
                var mapId = specs[i].MapId;
                var store = new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    ["rpg.return.world.supply.salt_silver_balance"] = 120
                };
                var atmosphere = new RpgMapWeatherAndTimeOfDayService(initialMinutes: 600f, initialDay: 1);
                var snap = RpgMapSaveSnapshotSerializer.Capture(
                    mapId, new Vector2(100f, 200f), store, atmosphere);
                string canonical = RpgMapSaveSnapshotSerializer.Serialize(snap);
                Assert.IsTrue(RpgMapSaveSnapshotSerializer.TryDeserialize(canonical, out _, out string okError), okError);

                var dupInt = snap.worldIntFlags[0];
                dupInt.value = 999;
                snap.worldIntFlags.Add(dupInt);
                string dupIntJson = RpgMapSaveSnapshotSerializer.Serialize(snap);
                Assert.IsFalse(RpgMapSaveSnapshotSerializer.TryDeserialize(dupIntJson, out var rejectedInt, out string intErr));
                Assert.IsNull(rejectedInt);
                StringAssert.Contains("Duplicate world integer key", intErr);

                snap.worldIntFlags.RemoveAt(snap.worldIntFlags.Count - 1);
                var dupAtmo = snap.atmosphereState[0];
                snap.atmosphereState.Add(dupAtmo);
                string dupAtmoJson = RpgMapSaveSnapshotSerializer.Serialize(snap);
                Assert.IsFalse(RpgMapSaveSnapshotSerializer.TryDeserialize(dupAtmoJson, out var rejectedAtmo, out string atmoErr));
                Assert.IsNull(rejectedAtmo);
                StringAssert.Contains("Duplicate atmosphere key", atmoErr);

                string tampered = canonical.Replace(":120", ":999");
                Assert.IsFalse(RpgMapSaveSnapshotSerializer.TryDeserialize(tampered, out var rejectedTamper, out _));
                Assert.IsNull(rejectedTamper);

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: mapId,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(42);
                    Assert.IsFalse(boot.TryImportSaveJson(dupIntJson, out _));
                    Assert.IsFalse(boot.TryImportSaveJson(tampered, out _));
                    Assert.That(boot.Driver.Facade.CurrentMapId, Is.EqualTo(mapId));
                    Assert.That(boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, Is.EqualTo(42));
                }
            }
        }
    }
}
