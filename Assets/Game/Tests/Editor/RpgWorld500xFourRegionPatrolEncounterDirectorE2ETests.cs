using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    [TestFixture]
    public sealed class RpgWorld500xFourRegionPatrolEncounterDirectorE2ETests
    {
        [Test]
        public void AllFourRegions_PatrolRejectsForeignEncounterBridgeAndRecovers()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);
            for (int i = 0; i < specs.Count; i++)
            {
                var region = specs[i].MapId;
                var map = RpgWorld500xMapLayout.Build(region);
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                int reads = 0, writes = 0;
                var foreignBridge = new RpgWorldOrkExplorationBridge(
                    specs[(i + 1) % specs.Count].MapId,
                    k => { reads++; return store.TryGetValue(k, out int v) ? v : 0; },
                    (k, v) => { writes++; store[k] = v; });
                int initialReads = reads;
                int initialWrites = writes;
                var before = new Dictionary<string, int>(store, StringComparer.Ordinal);

                var error = Assert.Throws<ArgumentException>(() =>
                    new RpgWorld500xPatrolAndEncounterDirector(map, foreignBridge));
                Assert.AreEqual("bridge", error.ParamName);
                Assert.AreEqual(initialReads, reads);
                Assert.AreEqual(initialWrites, writes);
                CollectionAssert.AreEquivalent(before, store);
                Assert.IsFalse(foreignBridge.IsInDangerEncounter);

                var localStore = new Dictionary<string, int>(StringComparer.Ordinal);
                var localBridge = new RpgWorldOrkExplorationBridge(region,
                    k => localStore.TryGetValue(k, out int v) ? v : 0,
                    (k, v) => localStore[k] = v);
                var director = new RpgWorld500xPatrolAndEncounterDirector(map, localBridge);
                var spawn = new Vector2(map.PlayerSpawn.x + 0.5f, map.PlayerSpawn.y + 0.5f);
                Assert.IsTrue(director.TryGetNearestActiveThreat(spawn, out var nearest));
                Assert.AreEqual(nearest.MarkerId, director.Step(nearest.Position, false, 0.1f));
                Assert.IsTrue(localBridge.IsInDangerEncounter);
                Assert.IsFalse(foreignBridge.IsInDangerEncounter);
                CollectionAssert.AreEquivalent(before, store);
            }
        }

        [Test]
        public void AllFourRegions_PatrolDirector_SpawnsActiveThreatsAndTriggersContactEncounter()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count, "Expected exactly 4 regions in 500x world scale.");

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                RpgWorld500xMapLayout map = RpgWorld500xMapLayout.Build(spec.MapId);
                var bridge = new RpgWorldOrkExplorationBridge(
                    spec.MapId,
                    k => store.TryGetValue(k, out int v) ? v : 0,
                    (k, v) => store[k] = v);
                var director = new RpgWorld500xPatrolAndEncounterDirector(map, bridge);

                var spawn = new Vector2(map.PlayerSpawn.x + 0.5f, map.PlayerSpawn.y + 0.5f);
                Assert.IsTrue(director.TryGetNearestActiveThreat(spawn, out RpgWorldPatrolSnapshot nearest), $"Region {spec.MapId} should spawn at least one active patrol threat.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(nearest.MarkerId), $"Nearest patrol MarkerId should not be empty in {spec.MapId}.");
                Assert.AreEqual(RpgWorldPatrolState.Patrolling, nearest.State, $"Initial patrol state should be Patrolling in {spec.MapId}.");
                Assert.IsFalse(bridge.IsInDangerEncounter);

                string triggered = director.Step(nearest.Position, playerSprinting: true, deltaSeconds: 0.1f);
                Assert.AreEqual(nearest.MarkerId, triggered, $"Direct contact with '{nearest.MarkerId}' should trigger danger encounter in {spec.MapId}.");
                Assert.IsTrue(bridge.IsInDangerEncounter, $"Bridge should enter danger encounter after patrol contact in {spec.MapId}.");
            }
        }

        [Test]
        public void AllFourRegions_PatrolRejectsOffMapOriginsWithoutAdvancingAndRecovers()
        {
            foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
            {
                int reads = 0;
                int writes = 0;
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                var map = RpgWorld500xMapLayout.Build(spec.MapId);
                var bridge = new RpgWorldOrkExplorationBridge(spec.MapId,
                    k => { reads++; return store.TryGetValue(k, out int v) ? v : 0; },
                    (k, v) => { writes++; store[k] = v; });
                var director = new RpgWorld500xPatrolAndEncounterDirector(map, bridge);
                var spawn = new Vector2(map.PlayerSpawn.x + 0.5f, map.PlayerSpawn.y + 0.5f);
                Assert.IsTrue(director.TryGetNearestActiveThreat(spawn, out var before));
                int initialReads = reads;
                int initialWrites = writes;

                foreach (Vector2 invalid in new[]
                {
                    new Vector2(-0.01f, spawn.y),
                    new Vector2(map.Width, spawn.y),
                    new Vector2(spawn.x, -0.01f),
                    new Vector2(spawn.x, map.Height),
                    new Vector2(float.MaxValue, spawn.y),
                    new Vector2(float.NaN, spawn.y),
                    new Vector2(spawn.x, float.PositiveInfinity)
                })
                {
                    Assert.IsFalse(director.TryGetNearestActiveThreat(invalid, out _), spec.MapId.ToString());
                    Assert.IsEmpty(director.Step(invalid, true, 5f), spec.MapId.ToString());
                }
                Assert.AreEqual(initialReads, reads, "Invalid coordinates must not read persisted threat state.");
                Assert.AreEqual(initialWrites, writes);
                Assert.IsFalse(bridge.IsInDangerEncounter);
                Assert.IsTrue(director.TryGetNearestActiveThreat(spawn, out var after));
                Assert.AreEqual(before.MarkerId, after.MarkerId);
                Assert.AreEqual(before.Position, after.Position);
                Assert.AreEqual(before.State, after.State);

                // A valid in-map boundary is still a legal query; contact recovers normally.
                Assert.IsTrue(director.TryGetNearestActiveThreat(Vector2.zero, out _));
                Assert.AreEqual(before.MarkerId, director.Step(before.Position, false, 0.1f));
                Assert.IsTrue(bridge.IsInDangerEncounter);
            }
        }

        [Test]
        public void AllFourRegions_PatrolDirector_RemainsPatrollingWithoutEncounterWhenPlayerIsFarOutsideLeash()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count, "Expected exactly 4 regions in 500x world scale.");

            foreach (RpgExpandedMapSpec spec in specs)
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                RpgWorld500xMapLayout map = RpgWorld500xMapLayout.Build(spec.MapId);
                var bridge = new RpgWorldOrkExplorationBridge(
                    spec.MapId,
                    k => store.TryGetValue(k, out int v) ? v : 0,
                    (k, v) => store[k] = v);
                var director = new RpgWorld500xPatrolAndEncounterDirector(map, bridge);

                var spawn = new Vector2(map.PlayerSpawn.x + 0.5f, map.PlayerSpawn.y + 0.5f);
                Assert.IsTrue(director.TryGetNearestActiveThreat(spawn, out RpgWorldPatrolSnapshot nearest));

                var farOutside = new Vector2(-1000f, -1000f);
                for (int i = 0; i < 5; i++)
                {
                    string triggered = director.Step(farOutside, playerSprinting: true, deltaSeconds: 0.1f);
                    Assert.IsEmpty(triggered, $"No encounter should trigger when player is far outside leash in {spec.MapId}.");
                    Assert.IsFalse(bridge.IsInDangerEncounter, $"Bridge must not enter danger encounter when player is far outside leash in {spec.MapId}.");
                }

                Assert.IsTrue(director.TryGetNearestActiveThreat(nearest.Position, out RpgWorldPatrolSnapshot after));
                Assert.AreEqual(RpgWorldPatrolState.Patrolling, after.State, $"Patrol should remain Patrolling when player stays outside leash in {spec.MapId}.");
            }
        }
    }
}
