using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionLivingWorldNearestQueriesE2ETests
    {
        [Test]
        public void FourRegion_LivingWorldService_ExhaustsAllRumorsAndStorySpotsViaNearestQueries()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            var sharedStore = new Dictionary<string, int>(StringComparer.Ordinal);
            Func<string, int> read = k => sharedStore.TryGetValue(k, out int v) ? v : 0;
            Action<string, int> write = (k, v) => sharedStore[k] = v;

            var heardNpcIds = new HashSet<string>(StringComparer.Ordinal);
            var inspectedSpotIds = new HashSet<string>(StringComparer.Ordinal);

            for (int r = 0; r < specs.Count; r++)
            {
                RpgWorldMapId region = specs[r].MapId;
                var tracker = new RpgMapExplorationTracker(region);
                var service = new RpgWorld500xLivingWorldService(region, tracker, read, write);

                RpgWorld500xLivingWorldProgressSummary initial = service.BuildLivingWorldProgressSummary();
                Assert.AreEqual(region, initial.MapId);
                Assert.AreEqual(0, initial.HeardRumorCount);
                Assert.AreEqual(6, initial.TotalRumorCount);
                Assert.AreEqual(6, initial.RemainingRumorCount);
                Assert.AreEqual(0, initial.InspectedStorySpotCount);
                Assert.AreEqual(4, initial.TotalStorySpotCount);
                Assert.AreEqual(4, initial.RemainingStorySpotCount);
                Assert.AreEqual(3, initial.AmbientZoneCount);
                StringAssert.Contains("【风土与传闻】", initial.SummaryZh);

                Vector2 cursor = new Vector2(100f, 100f);

                // Exhaust all 6 regional field NPCs via nearest-unheard query chain.
                for (int i = 0; i < initial.TotalRumorCount; i++)
                {
                    int keysBeforeQuery = sharedStore.Count;
                    Assert.IsTrue(service.TryFindNearestUnheardRumorNpc(cursor, out RpgFieldNpcDef npc, out float dist),
                        $"Expected unheard NPC #{i + 1} on {region}.");
                    Assert.GreaterOrEqual(dist, 0f);
                    Assert.AreEqual(keysBeforeQuery, sharedStore.Count,
                        "Nearest-unheard NPC query must be strictly read-only.");

                    Vector2 npcPos = new Vector2(npc.Tile.x + 0.5f, npc.Tile.y + 0.5f);
                    Assert.IsTrue(service.TryTalkToNearbyNpc(npcPos, 6f, out RpgFieldNpcDef talked, out string lineZh, out _));
                    Assert.AreEqual(npc.Id, talked.Id);
                    Assert.IsFalse(string.IsNullOrEmpty(lineZh));
                    Assert.IsTrue(heardNpcIds.Add(npc.Id), $"Duplicate NPC rumor ID {npc.Id}.");

                    cursor = npcPos;
                    RpgWorld500xLivingWorldProgressSummary mid = service.BuildLivingWorldProgressSummary();
                    Assert.AreEqual(i + 1, mid.HeardRumorCount);
                    Assert.AreEqual(initial.TotalRumorCount - (i + 1), mid.RemainingRumorCount);
                }

                Assert.IsFalse(service.TryFindNearestUnheardRumorNpc(cursor, out _, out _));

                // Exhaust all 4 regional story spots via nearest-uninspected query chain.
                for (int i = 0; i < initial.TotalStorySpotCount; i++)
                {
                    int keysBeforeQuery = sharedStore.Count;
                    Assert.IsTrue(service.TryFindNearestUninspectedStorySpot(cursor, out RpgStorySpotDef spot, out float dist),
                        $"Expected uninspected story spot #{i + 1} on {region}.");
                    Assert.GreaterOrEqual(dist, 0f);
                    Assert.AreEqual(keysBeforeQuery, sharedStore.Count,
                        "Nearest-uninspected story spot query must be strictly read-only.");

                    Vector2 spotPos = new Vector2(spot.Tile.x + 0.5f, spot.Tile.y + 0.5f);
                    Assert.IsTrue(service.TryInspectNearbyStorySpot(spotPos, 6f, out RpgStorySpotDef inspected, out bool firstInspection));
                    Assert.AreEqual(spot.Id, inspected.Id);
                    Assert.IsTrue(firstInspection);
                    Assert.IsFalse(string.IsNullOrEmpty(inspected.DescriptionZh));
                    Assert.IsTrue(inspectedSpotIds.Add(spot.Id), $"Duplicate story spot ID {spot.Id}.");

                    cursor = spotPos;
                    RpgWorld500xLivingWorldProgressSummary mid = service.BuildLivingWorldProgressSummary();
                    Assert.AreEqual(i + 1, mid.InspectedStorySpotCount);
                    Assert.AreEqual(initial.TotalStorySpotCount - (i + 1), mid.RemainingStorySpotCount);
                }

                Assert.IsFalse(service.TryFindNearestUninspectedStorySpot(cursor, out _, out _));
            }

            Assert.AreEqual(24, heardNpcIds.Count);
            Assert.AreEqual(16, inspectedSpotIds.Count);
        }

        [Test]
        public void FourRegion_LivingWorldService_InteractionsSelectNearestRatherThanCatalogOrder()
        {
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                int writes = 0;
                var tracker = new RpgMapExplorationTracker(spec.MapId);
                var service = new RpgWorld500xLivingWorldService(spec.MapId, tracker,
                    k => store.TryGetValue(k, out int value) ? value : 0,
                    (k, v) => { writes++; store[k] = v; });
                var npcs = RpgWorld500xLivingWorldCatalog.GetFieldNpcs(spec.MapId);
                var spots = RpgWorld500xLivingWorldCatalog.GetStorySpots(spec.MapId);
                var expectedNpc = npcs[npcs.Count - 1];
                var expectedSpot = spots[spots.Count - 1];
                // Every catalog entry is within range; the nearest is deliberately last.
                float radius = spec.ExpandedWidth + spec.ExpandedHeight;
                var npcTile = new Vector2(expectedNpc.Tile.x + 0.5f, expectedNpc.Tile.y + 0.5f);
                var spotTile = new Vector2(expectedSpot.Tile.x + 0.5f, expectedSpot.Tile.y + 0.5f);

                Assert.IsTrue(service.TryTalkToNearbyNpc(npcTile, radius,
                    out var npc, out _, out _, out var firstHearing));
                Assert.AreEqual(expectedNpc.Id, npc.Id);
                Assert.IsTrue(firstHearing);
                Assert.IsTrue(service.TryTalkToNearbyNpc(npcTile, radius,
                    out npc, out _, out _, out firstHearing));
                Assert.AreEqual(expectedNpc.Id, npc.Id);
                Assert.IsFalse(firstHearing);

                Assert.IsTrue(service.TryInspectNearbyStorySpot(spotTile, radius,
                    out var spot, out var firstInspection));
                Assert.AreEqual(expectedSpot.Id, spot.Id);
                Assert.IsTrue(firstInspection);
                Assert.IsTrue(service.TryInspectNearbyStorySpot(spotTile, radius,
                    out spot, out firstInspection));
                Assert.AreEqual(expectedSpot.Id, spot.Id);
                Assert.IsFalse(firstInspection);
                Assert.AreEqual(2, writes);
                Assert.AreEqual(2, store.Count);
                Assert.AreEqual(1, store[expectedNpc.RumorMakinomKey]);
                Assert.AreEqual(1, store[expectedSpot.MakinomKey]);
            }
        }

        [Test]
        public void FourRegion_LivingWorldService_RejectsOffMapOriginsBeforeReadsOrWrites()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                int reads = 0;
                int writes = 0;
                var tracker = new RpgMapExplorationTracker(spec.MapId);
                var service = new RpgWorld500xLivingWorldService(spec.MapId, tracker,
                    k => { reads++; return store.TryGetValue(k, out int value) ? value : 0; },
                    (k, v) => { writes++; store[k] = v; });

                foreach (var origin in new[]
                {
                    new Vector2(-0.1f, 100f),
                    new Vector2(100f, -0.1f),
                    new Vector2(spec.ExpandedWidth, 100f),
                    new Vector2(100f, spec.ExpandedHeight),
                    new Vector2(float.MaxValue, float.MaxValue),
                    new Vector2(float.MinValue, 100f)
                })
                {
                    Assert.IsFalse(service.TryFindNearestUnheardRumorNpc(origin, out _, out var npcDistance));
                    Assert.AreEqual(0f, npcDistance);
                    Assert.IsFalse(service.TryFindNearestUninspectedStorySpot(origin, out _, out var spotDistance));
                    Assert.AreEqual(0f, spotDistance);
                    Assert.IsFalse(service.TryTalkToNearbyNpc(origin, float.MaxValue, out _, out _, out _, out var heard));
                    Assert.IsFalse(heard);
                    Assert.IsFalse(service.TryInspectNearbyStorySpot(origin, float.MaxValue, out _, out var inspected));
                    Assert.IsFalse(inspected);
                    Assert.IsFalse(service.EvaluateAmbientEvent(origin, 0f).IsActive);
                }
                Assert.AreEqual(0, reads);
                Assert.AreEqual(0, writes);
                Assert.IsEmpty(store);
                Assert.IsTrue(string.IsNullOrEmpty(tracker.TrackedMarkerId));

                // The playable rectangle includes zero but excludes its upper edges.
                Assert.IsTrue(service.TryFindNearestUnheardRumorNpc(Vector2.zero, out var npc, out var distance));
                Assert.IsFalse(float.IsNaN(distance) || float.IsInfinity(distance));
                Assert.IsTrue(service.TryTalkToNearbyNpc(
                    new Vector2(npc.Tile.x + 0.5f, npc.Tile.y + 0.5f), 0.5f,
                    out _, out _, out _, out var firstHearing));
                Assert.IsTrue(firstHearing);
                Assert.IsTrue(service.TryFindNearestUninspectedStorySpot(
                    new Vector2(spec.ExpandedWidth - 0.5f, spec.ExpandedHeight - 0.5f),
                    out var spot, out distance));
                Assert.IsFalse(float.IsNaN(distance) || float.IsInfinity(distance));
                Assert.IsTrue(service.TryInspectNearbyStorySpot(
                    new Vector2(spot.Tile.x + 0.5f, spot.Tile.y + 0.5f), 0.5f, out _, out var firstInspection));
                Assert.IsTrue(firstInspection);
                Assert.AreEqual(2, writes);
            }
        }

        [Test]
        public void FourRegion_LivingWorldService_RejectsNonFiniteQueriesWithoutMutatingStore()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            for (int r = 0; r < specs.Count; r++)
            {
                RpgWorldMapId region = specs[r].MapId;
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                var tracker = new RpgMapExplorationTracker(region);
                var service = new RpgWorld500xLivingWorldService(
                    region,
                    tracker,
                    getInt: k => store.TryGetValue(k, out int v) ? v : 0,
                    setInt: (k, v) => store[k] = v);

                Assert.IsFalse(service.TryFindNearestUnheardRumorNpc(new Vector2(float.NaN, 10f), out _, out _));
                Assert.IsFalse(service.TryFindNearestUnheardRumorNpc(new Vector2(10f, float.PositiveInfinity), out _, out _));
                Assert.IsFalse(service.TryFindNearestUninspectedStorySpot(new Vector2(float.NegativeInfinity, 10f), out _, out _));
                Assert.IsFalse(service.TryFindNearestUninspectedStorySpot(new Vector2(10f, float.NaN), out _, out _));
                Assert.AreEqual(0, store.Count);
            }
        }
    }
}
