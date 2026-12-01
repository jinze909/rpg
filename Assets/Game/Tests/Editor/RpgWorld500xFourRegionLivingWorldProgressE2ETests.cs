using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Four-region E2E regression tests for RpgWorld500xLivingWorldService verifying
    /// read-only progress summaries, nearest unheard-rumor and uninspected-story-spot
    /// queries, first-hearing vs repeat-dialogue semantics, and full progressive drain
    /// to zero across Soundwell, RedSaltHarbor, WhitewaterCrossing, and MineCamp.
    /// </summary>
    public sealed class RpgWorld500xFourRegionLivingWorldProgressE2ETests
    {
        [Test]
        public void AllFourRegions_LivingWorldInteractionsRejectNestedServiceInstancesAndRecover()
        {
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                var npc = RpgWorld500xLivingWorldCatalog.GetFieldNpcs(spec.MapId)[0];
                var spot = RpgWorld500xLivingWorldCatalog.GetStorySpots(spec.MapId)[0];
                var npcPos = new Vector2(npc.Tile.x + 0.5f, npc.Tile.y + 0.5f);
                var spotPos = new Vector2(spot.Tile.x + 0.5f, spot.Tile.y + 0.5f);
                int secondaryReads = 0, secondaryWrites = 0, primaryWrites = 0, checks = 0;
                bool fail = true;
                int Read(string key) => store.TryGetValue(key, out int value) ? value : 0;
                var secondary = new RpgWorld500xLivingWorldService(spec.MapId,
                    new RpgMapExplorationTracker(spec.MapId),
                    key => { secondaryReads++; return Read(key); },
                    (key, value) => { secondaryWrites++; store[key] = value; });
                void CheckNested()
                {
                    checks++;
                    Assert.IsFalse(secondary.TryTalkToNearbyNpc(npcPos, 0.5f,
                        out _, out string line, out string marker, out bool heard));
                    Assert.IsEmpty(line);
                    Assert.IsEmpty(marker);
                    Assert.IsFalse(heard);
                    Assert.IsFalse(secondary.TryInspectNearbyStorySpot(spotPos, 0.5f,
                        out _, out bool inspected));
                    Assert.IsFalse(inspected);
                }

                var primary = new RpgWorld500xLivingWorldService(spec.MapId,
                    new RpgMapExplorationTracker(spec.MapId),
                    key => { CheckNested(); return Read(key); },
                    (key, value) =>
                    {
                        primaryWrites++;
                        CheckNested();
                        if (fail)
                            throw new InvalidOperationException("Injected shared-store write failure");
                        store[key] = value;
                    });

                Assert.Throws<InvalidOperationException>(() =>
                    primary.TryTalkToNearbyNpc(npcPos, 0.5f, out _, out _, out _, out _));
                Assert.IsEmpty(store);
                Assert.AreEqual(0, secondaryReads);
                Assert.AreEqual(0, secondaryWrites);
                fail = false;
                Assert.IsTrue(primary.TryTalkToNearbyNpc(npcPos, 0.5f,
                    out _, out _, out _, out bool firstHearing));
                Assert.IsTrue(firstHearing);
                Assert.IsTrue(primary.TryInspectNearbyStorySpot(spotPos, 0.5f,
                    out _, out bool firstInspection));
                Assert.IsTrue(firstInspection);
                Assert.AreEqual(3, primaryWrites);
                Assert.AreEqual(0, secondaryReads);
                Assert.AreEqual(0, secondaryWrites);
                Assert.Greater(checks, 0);
                Assert.AreEqual(2, store.Count);

                // After the reservation is released, the other instance sees
                // the same persisted completion and can still perform new work.
                Assert.IsTrue(secondary.TryTalkToNearbyNpc(npcPos, 0.5f,
                    out _, out _, out _, out firstHearing));
                Assert.IsFalse(firstHearing);
                Assert.IsTrue(secondary.TryInspectNearbyStorySpot(spotPos, 0.5f,
                    out _, out firstInspection));
                Assert.IsFalse(firstInspection);
                Assert.AreEqual(0, secondaryWrites);
                var nextSpot = RpgWorld500xLivingWorldCatalog.GetStorySpots(spec.MapId)[1];
                var nextPos = new Vector2(nextSpot.Tile.x + 0.5f, nextSpot.Tile.y + 0.5f);
                Assert.IsTrue(secondary.TryInspectNearbyStorySpot(nextPos, 0.5f,
                    out _, out firstInspection));
                Assert.IsTrue(firstInspection);
                Assert.AreEqual(1, secondaryWrites);
                Assert.AreEqual(1, store[nextSpot.MakinomKey]);
            }
        }

        [Test]
        public void AllFourRegions_LivingWorldInteractionsBlockNestedCallbacksAndRecover()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                var npc = RpgWorld500xLivingWorldCatalog.GetFieldNpcs(spec.MapId)[0];
                var spot = RpgWorld500xLivingWorldCatalog.GetStorySpots(spec.MapId)[0];
                var npcPos = new Vector2(npc.Tile.x + 0.5f, npc.Tile.y + 0.5f);
                var spotPos = new Vector2(spot.Tile.x + 0.5f, spot.Tile.y + 0.5f);
                int writes = 0, nestedChecks = 0;
                bool throwBeforeWrite = true;
                RpgWorld500xLivingWorldService service = null;
                void CheckNested()
                {
                    nestedChecks++;
                    Assert.IsFalse(service.TryTalkToNearbyNpc(npcPos, 0.5f,
                        out _, out string dialogue, out string marker, out bool firstHearing));
                    Assert.IsEmpty(dialogue);
                    Assert.IsEmpty(marker);
                    Assert.IsFalse(firstHearing);
                    Assert.IsFalse(service.TryInspectNearbyStorySpot(spotPos, 0.5f, out _, out bool firstInspection));
                    Assert.IsFalse(firstInspection);
                }
                service = new RpgWorld500xLivingWorldService(spec.MapId, new RpgMapExplorationTracker(spec.MapId),
                    key =>
                    {
                        CheckNested();
                        return store.TryGetValue(key, out int value) ? value : 0;
                    },
                    (key, value) =>
                    {
                        writes++;
                        CheckNested();
                        if (throwBeforeWrite)
                            throw new InvalidOperationException("Injected interaction write failure");
                        store[key] = value;
                    });

                Assert.Throws<InvalidOperationException>(() =>
                    service.TryTalkToNearbyNpc(npcPos, 0.5f, out _, out _, out _, out _));
                Assert.AreEqual(1, writes);
                Assert.IsEmpty(store);
                throwBeforeWrite = false;
                Assert.IsTrue(service.TryTalkToNearbyNpc(npcPos, 0.5f,
                    out var talked, out _, out _, out bool heard));
                Assert.AreEqual(npc.Id, talked.Id);
                Assert.IsTrue(heard);
                Assert.AreEqual(2, writes);
                Assert.AreEqual(1, store[npc.RumorMakinomKey]);
                Assert.IsTrue(service.TryTalkToNearbyNpc(npcPos, 0.5f, out _, out _, out _, out heard));
                Assert.IsFalse(heard);
                Assert.AreEqual(2, writes);

                throwBeforeWrite = true;
                Assert.Throws<InvalidOperationException>(() =>
                    service.TryInspectNearbyStorySpot(spotPos, 0.5f, out _, out _));
                Assert.AreEqual(3, writes);
                Assert.AreEqual(1, store.Count);
                throwBeforeWrite = false;
                Assert.IsTrue(service.TryInspectNearbyStorySpot(spotPos, 0.5f, out var inspected, out bool first));
                Assert.AreEqual(spot.Id, inspected.Id);
                Assert.IsTrue(first);
                Assert.AreEqual(4, writes);
                Assert.AreEqual(1, store[spot.MakinomKey]);
                Assert.IsTrue(service.TryInspectNearbyStorySpot(spotPos, 0.5f, out _, out first));
                Assert.IsFalse(first);
                Assert.AreEqual(4, writes);
                Assert.AreEqual(2, store.Count);
                Assert.Greater(nestedChecks, 0);
            }
        }

        [Test]
        public void AllFourRegions_LivingWorldProgressSummaryAndNearestQueries_DrainAllRumorsAndStorySpotsToZero()
        {
            IReadOnlyList<RpgExpandedMapSpec> specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);

            int totalRumorsAcrossWorld = 0;
            int totalStorySpotsAcrossWorld = 0;
            int totalAmbientZonesAcrossWorld = 0;

            for (int r = 0; r < specs.Count; r++)
            {
                RpgExpandedMapSpec spec = specs[r];
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
                Action<string, int> write = (k, v) => store[k] = v;

                var tracker = new RpgMapExplorationTracker(spec.MapId);
                var service = new RpgWorld500xLivingWorldService(spec.MapId, tracker, read, write);

                RpgWorld500xLivingWorldProgressSummary initial = service.BuildLivingWorldProgressSummary();
                Assert.AreEqual(spec.MapId, initial.MapId);
                Assert.AreEqual(0, initial.HeardRumorCount);
                Assert.Greater(initial.TotalRumorCount, 0, $"Region {spec.MapId} must have field NPCs.");
                Assert.AreEqual(initial.TotalRumorCount, initial.RemainingRumorCount);
                Assert.AreEqual(0, initial.InspectedStorySpotCount);
                Assert.Greater(initial.TotalStorySpotCount, 0, $"Region {spec.MapId} must have story spots.");
                Assert.AreEqual(initial.TotalStorySpotCount, initial.RemainingStorySpotCount);
                Assert.Greater(initial.AmbientZoneCount, 0, $"Region {spec.MapId} must have ambient zones.");
                StringAssert.Contains("【风土与传闻】", initial.SummaryZh);

                // Read-only queries and invalid-coordinate guards must not mutate store.
                Assert.IsFalse(service.TryFindNearestUnheardRumorNpc(new Vector2(float.NaN, 0f), out _, out _));
                Assert.IsFalse(service.TryFindNearestUninspectedStorySpot(new Vector2(0f, float.NegativeInfinity), out _, out _));
                Assert.AreEqual(0, store.Count, $"Read-only living-world queries mutated store on {spec.MapId}.");

                // Drain all unheard rumors via nearest-unheard query loop.
                var origin = new Vector2(0f, 0f);
                int heardCount = 0;
                while (service.TryFindNearestUnheardRumorNpc(origin, out RpgFieldNpcDef nearestNpc, out float dist))
                {
                    Assert.GreaterOrEqual(dist, 0f);
                    var npcPos = new Vector2(nearestNpc.Tile.x + 0.5f, nearestNpc.Tile.y + 0.5f);

                    Assert.IsTrue(service.TryTalkToNearbyNpc(
                        npcPos, 6f, out RpgFieldNpcDef talkedNpc, out string firstLine, out _, out bool firstHearing),
                        $"Failed to talk to {nearestNpc.Id} on {spec.MapId}.");
                    Assert.AreEqual(nearestNpc.Id, talkedNpc.Id);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(firstLine));
                    Assert.IsTrue(firstHearing, $"First conversation with {nearestNpc.Id} must set firstHearing=true.");

                    // Repeat conversation must not re-flag firstHearing or double-count progress.
                    Assert.IsTrue(service.TryTalkToNearbyNpc(
                        npcPos, 6f, out RpgFieldNpcDef repeatNpc, out string repeatLine, out _, out bool repeatHearing));
                    Assert.AreEqual(nearestNpc.Id, repeatNpc.Id);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(repeatLine));
                    Assert.IsFalse(repeatHearing, $"Repeat conversation with {nearestNpc.Id} must set firstHearing=false.");

                    heardCount++;
                    RpgWorld500xLivingWorldProgressSummary mid = service.BuildLivingWorldProgressSummary();
                    Assert.AreEqual(heardCount, mid.HeardRumorCount);
                    Assert.AreEqual(initial.TotalRumorCount - heardCount, mid.RemainingRumorCount);
                }

                Assert.AreEqual(initial.TotalRumorCount, heardCount, $"Not all rumors drained on {spec.MapId}.");

                // Drain all uninspected story spots via nearest-uninspected query loop.
                int inspectedCount = 0;
                while (service.TryFindNearestUninspectedStorySpot(origin, out RpgStorySpotDef nearestSpot, out float spotDist))
                {
                    Assert.GreaterOrEqual(spotDist, 0f);
                    var spotPos = new Vector2(nearestSpot.Tile.x + 0.5f, nearestSpot.Tile.y + 0.5f);

                    Assert.IsTrue(service.TryInspectNearbyStorySpot(
                        spotPos, 6f, out RpgStorySpotDef inspectedSpot, out _),
                        $"Failed to inspect {nearestSpot.Id} on {spec.MapId}.");
                    Assert.AreEqual(nearestSpot.Id, inspectedSpot.Id);

                    inspectedCount++;
                    RpgWorld500xLivingWorldProgressSummary mid = service.BuildLivingWorldProgressSummary();
                    Assert.AreEqual(inspectedCount, mid.InspectedStorySpotCount);
                    Assert.AreEqual(initial.TotalStorySpotCount - inspectedCount, mid.RemainingStorySpotCount);
                }

                Assert.AreEqual(initial.TotalStorySpotCount, inspectedCount, $"Not all story spots drained on {spec.MapId}.");

                RpgWorld500xLivingWorldProgressSummary finalSummary = service.BuildLivingWorldProgressSummary();
                Assert.AreEqual(0, finalSummary.RemainingRumorCount);
                Assert.AreEqual(0, finalSummary.RemainingStorySpotCount);
                Assert.IsFalse(service.TryFindNearestUnheardRumorNpc(origin, out _, out _));
                Assert.IsFalse(service.TryFindNearestUninspectedStorySpot(origin, out _, out _));

                totalRumorsAcrossWorld += finalSummary.TotalRumorCount;
                totalStorySpotsAcrossWorld += finalSummary.TotalStorySpotCount;
                totalAmbientZonesAcrossWorld += finalSummary.AmbientZoneCount;
            }

            Assert.AreEqual(24, totalRumorsAcrossWorld);
            Assert.AreEqual(16, totalStorySpotsAcrossWorld);
            Assert.AreEqual(12, totalAmbientZonesAcrossWorld);
        }
    }
}
