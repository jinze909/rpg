using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionWorldActivityDirectorE2ETests
    {
        [Test]
        public void AllFourRegions_ActivityEnvironmentRejectsMalformedFramesWithoutAdvancingSharedClock()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);
            foreach (var spec in specs)
            {
                var layout = RpgWorld500xMapLayout.Build(spec.MapId);
                var tracker = new RpgMapExplorationTracker(spec.MapId);
                var atmosphere = new RpgWorld500xWeatherAndTimeOfDayService(
                    initialMinutes: 1380f, initialDay: 3, gameMinutesPerRealSecond: 1f);
                foreach (var region in specs)
                    atmosphere.SetWeather(region.MapId, RpgWorld500xWeatherKind.GaleStorm);
                var director = new RpgWorld500xWorldActivityDirector(layout, tracker, atmosphere: atmosphere);
                var before = atmosphere.ExportPersistenceState();
                var valid = new Vector2(0.5f, 0.5f);
                var positions = new[]
                {
                    new Vector2(float.NaN, 0.5f),
                    new Vector2(0.5f, float.PositiveInfinity),
                    new Vector2(-0.5f, 0.5f),
                    new Vector2(layout.Width, 0.5f),
                    new Vector2(0.5f, layout.Height)
                };
                foreach (var position in positions)
                {
                    var rejected = director.StepEnvironment(position, 180f, 180f);
                    Assert.IsFalse(rejected.AmbientEvent.IsActive);
                    Assert.AreEqual(3, rejected.Atmosphere.DayCount);
                    Assert.AreEqual(1380f, rejected.Atmosphere.TimeOfDayMinutes, 0.001f);
                    CollectionAssert.AreEquivalent(before, atmosphere.ExportPersistenceState());
                }
                foreach (float invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1f })
                {
                    var badElapsed = director.StepEnvironment(valid, 180f, invalid);
                    Assert.IsFalse(badElapsed.AmbientEvent.IsActive);
                    CollectionAssert.AreEquivalent(before, atmosphere.ExportPersistenceState());
                    var badDelta = director.StepEnvironment(valid, invalid, 180f);
                    Assert.IsFalse(badDelta.AmbientEvent.IsActive);
                    CollectionAssert.AreEquivalent(before, atmosphere.ExportPersistenceState());
                }

                var control = new RpgWorld500xWeatherAndTimeOfDayService(gameMinutesPerRealSecond: 1f);
                control.ImportPersistenceState(before);
                var expected = control.AdvanceRealSeconds(180f, spec.MapId);
                var recovered = director.StepEnvironment(valid, 180f, 180f);
                Assert.AreEqual(4, recovered.Atmosphere.DayCount);
                Assert.AreEqual(120f, recovered.Atmosphere.TimeOfDayMinutes, 0.001f);
                Assert.AreEqual(expected.Weather, recovered.Atmosphere.Weather);
                CollectionAssert.AreEquivalent(control.ExportPersistenceState(), atmosphere.ExportPersistenceState());
            }
        }

        [Test]
        public void AllFourRegions_ActivityDirectorRejectsForeignTrackerBeforeRestoringWorldFacts()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);
            for (int i = 0; i < specs.Count; i++)
            {
                var region = specs[i].MapId;
                var layout = RpgWorld500xMapLayout.Build(region);
                var foreign = new RpgMapExplorationTracker(specs[(i + 1) % specs.Count].MapId);
                var shortcut = RpgWorld500xContentCatalog.GetShortcuts(region)[0];
                var cache = RpgWorld500xContentCatalog.GetCaches(region)[0];
                var npc = RpgWorld500xLivingWorldCatalog.GetFieldNpcs(region)[0];
                var store = new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    [shortcut.MakinomKey] = 1
                };
                int reads = 0, writes = 0, toasts = 0;
                Func<string, int> read = k => { reads++; return store.TryGetValue(k, out int v) ? v : 0; };
                Action<string, int> write = (k, v) => { writes++; store[k] = v; };
                Action<string, string> toast = (title, body) => toasts++;
                string foreignWaypoint = foreign.TrackedMarkerId;

                var error = Assert.Throws<ArgumentException>(() =>
                    new RpgWorld500xWorldActivityDirector(layout, foreign, read, write, onToast: toast));
                Assert.AreEqual("explorationTracker", error.ParamName);
                Assert.AreEqual(0, reads);
                Assert.AreEqual(0, writes);
                Assert.AreEqual(0, toasts);
                Assert.AreEqual(1, store.Count);
                Assert.AreEqual(1, store[shortcut.MakinomKey]);
                Assert.AreEqual(foreignWaypoint, foreign.TrackedMarkerId);

                var local = new RpgMapExplorationTracker(region);
                var director = new RpgWorld500xWorldActivityDirector(layout, local, read, write, onToast: toast);
                Assert.Greater(reads, 0);
                Assert.AreEqual(0, writes);
                Assert.IsTrue(director.CachesAndShortcuts.IsShortcutUnlocked(shortcut.Id));
                var cachePos = new Vector2(cache.Tile.x + 0.5f, cache.Tile.y + 0.5f);
                Assert.IsTrue(director.TryInteractPriority(cachePos, 0.5f, out var loot));
                Assert.AreEqual(RpgWorld500xInteractionKind.CacheLooted, loot.Kind);
                Assert.AreEqual(cache.SaltSilverReward, director.TotalSaltSilverEarned);
                Assert.AreEqual(1, store[cache.MakinomKey]);
                var npcPos = new Vector2(npc.Tile.x + 0.5f, npc.Tile.y + 0.5f);
                Assert.IsTrue(director.TryInteractPriority(npcPos, 0.5f, out var talk));
                Assert.AreEqual(RpgWorld500xInteractionKind.NpcDialogue, talk.Kind);
                Assert.AreEqual(1, store[npc.RumorMakinomKey]);
                Assert.AreEqual(2, director.InteractionCount);
                Assert.AreEqual(2, toasts);
                Assert.AreEqual(foreignWaypoint, foreign.TrackedMarkerId);
            }
        }

        [Test]
        public void AllFourRegions_PriorityDispatchRejectsNestedPersistenceAndToastInteractions()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var layout = RpgWorld500xMapLayout.Build(spec.MapId);
                var tracker = new RpgMapExplorationTracker(spec.MapId);
                var npc = RpgWorld500xLivingWorldCatalog.GetFieldNpcs(spec.MapId)[0];
                var spot = RpgWorld500xLivingWorldCatalog.GetStorySpots(spec.MapId)[0];
                var npcPos = new Vector2(npc.Tile.x + 0.5f, npc.Tile.y + 0.5f);
                var spotPos = new Vector2(spot.Tile.x + 0.5f, spot.Tile.y + 0.5f);
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                RpgWorld500xWorldActivityDirector director = null;
                int nested = 0;
                int toasts = 0;
                bool readProbe = true;
                bool writeProbe = true;
                bool throwToast = false;
                Action probe = () =>
                {
                    Assert.IsFalse(director.TryInteractPriority(spotPos, 0.5f, out var blocked));
                    Assert.AreEqual(RpgWorld500xInteractionKind.None, blocked.Kind);
                    Assert.IsFalse(blocked.Succeeded);
                    nested++;
                };

                director = new RpgWorld500xWorldActivityDirector(layout, tracker,
                    k =>
                    {
                        if (director != null && k == npc.RumorMakinomKey && readProbe)
                        {
                            readProbe = false;
                            probe();
                        }
                        return store.TryGetValue(k, out int value) ? value : 0;
                    },
                    (k, v) =>
                    {
                        if (k == npc.RumorMakinomKey && writeProbe)
                        {
                            writeProbe = false;
                            probe();
                        }
                        store[k] = v;
                    },
                    onToast: (title, body) =>
                    {
                        toasts++;
                        if (toasts == 1)
                            probe();
                        if (throwToast)
                            throw new InvalidOperationException("Injected toast failure");
                    });

                Assert.IsTrue(director.TryInteractPriority(npcPos, 0.5f, out var first));
                Assert.AreEqual(RpgWorld500xInteractionKind.NpcDialogue, first.Kind);
                Assert.IsTrue(first.FirstTimeDiscovery);
                Assert.AreEqual(3, nested);
                Assert.AreEqual(1, toasts);
                Assert.AreEqual(1, director.InteractionCount);
                Assert.AreEqual(1, store[npc.RumorMakinomKey]);
                Assert.IsFalse(store.ContainsKey(spot.MakinomKey));

                // A later independent input remains valid, even after an exception
                // in presentation after the interaction has committed.
                throwToast = true;
                Assert.Throws<InvalidOperationException>(() =>
                    director.TryInteractPriority(spotPos, 0.5f, out _));
                Assert.AreEqual(1, store[spot.MakinomKey]);
                throwToast = false;
                Assert.IsTrue(director.TryInteractPriority(spotPos, 0.5f, out var repeat));
                Assert.AreEqual(RpgWorld500xInteractionKind.StorySpotInspected, repeat.Kind);
                Assert.IsFalse(repeat.FirstTimeDiscovery);
                Assert.AreEqual(3, director.InteractionCount);
                Assert.AreEqual(3, toasts);
                Assert.AreEqual(0, director.TotalSaltSilverEarned);
            }
        }

        [Test]
        public void AllFourRegions_WorldActivityDirectorTracksFirstHearingStorySpotCacheAndShortcutConsistently()
        {
            int verifiedRegions = 0;

            foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
            {
                var npcs = RpgWorld500xLivingWorldCatalog.GetFieldNpcs(spec.MapId);
                var spots = RpgWorld500xLivingWorldCatalog.GetStorySpots(spec.MapId);
                var caches = RpgWorld500xContentCatalog.GetCaches(spec.MapId);
                var shortcuts = RpgWorld500xContentCatalog.GetShortcuts(spec.MapId);

                Assert.IsNotEmpty(npcs, "Expected field NPCs in " + spec.MapId);
                Assert.IsNotEmpty(spots, "Expected story spots in " + spec.MapId);
                Assert.IsNotEmpty(caches, "Expected supply caches in " + spec.MapId);
                Assert.IsNotEmpty(shortcuts, "Expected shortcuts in " + spec.MapId);

                foreach (bool discoverLandmarkFirst in new[] { false, true })
                {
                    var store = new Dictionary<string, int>(StringComparer.Ordinal);
                    var layout = RpgWorld500xMapLayout.Build(spec.MapId);
                    var tracker = new RpgMapExplorationTracker(spec.MapId);
                    var director = new RpgWorld500xWorldActivityDirector(
                        layout,
                        tracker,
                        k => store.TryGetValue(k, out int v) ? v : 0,
                        (k, v) => store[k] = v);

                    // Non-finite probe fails closed.
                    Assert.IsFalse(director.TryInteractPriority(new Vector2(float.NaN, 0f), 6f, out _));
                    Assert.AreEqual(0, director.InteractionCount);

                    RpgFieldNpcDef npc = npcs[0];
                    if (discoverLandmarkFirst && !string.IsNullOrEmpty(npc.RumorTargetMarkerId))
                    {
                        tracker.TryDiscoverMarker(npc.RumorTargetMarkerId);
                    }

                    bool targetKnownBefore = !string.IsNullOrEmpty(npc.RumorTargetMarkerId) &&
                                             tracker.IsMarkerDiscovered(npc.RumorTargetMarkerId);
                    Vector2 npcPos = new Vector2(npc.Tile.x + 0.5f, npc.Tile.y + 0.5f);

                    Assert.IsTrue(director.TryInteractPriority(npcPos, 0.5f, out var firstTalk));
                    Assert.AreEqual(RpgWorld500xInteractionKind.NpcDialogue, firstTalk.Kind);
                    Assert.IsTrue(firstTalk.FirstTimeDiscovery);
                    Assert.AreEqual(1, store[npc.RumorMakinomKey]);
                    Assert.AreEqual(
                        targetKnownBefore ? string.Empty : (npc.RumorTargetMarkerId ?? string.Empty),
                        firstTalk.RevealedMarkerId);

                    // Repeat talk never double-counts as a newly heard rumor.
                    Assert.IsTrue(director.TryInteractPriority(npcPos, 0.5f, out var repeatTalk));
                    Assert.AreEqual(RpgWorld500xInteractionKind.NpcDialogue, repeatTalk.Kind);
                    Assert.IsFalse(repeatTalk.FirstTimeDiscovery);
                    Assert.AreEqual(firstTalk.RevealedMarkerId, repeatTalk.RevealedMarkerId);
                    Assert.AreEqual(1, director.LivingWorld.BuildLivingWorldProgressSummary().HeardRumorCount);

                    // Story spot, supply cache, and shortcut interactions persist cleanly in the same director.
                    RpgStorySpotDef spot = spots[0];
                    Vector2 spotPos = new Vector2(spot.Tile.x + 0.5f, spot.Tile.y + 0.5f);
                    Assert.IsTrue(director.TryInteractPriority(spotPos, 0.5f, out _));
                    Assert.AreEqual(1, store[spot.MakinomKey]);
                    Assert.AreEqual(1, director.LivingWorld.BuildLivingWorldProgressSummary().InspectedStorySpotCount);

                    RpgSupplyCacheDef cache = caches[0];
                    Vector2 cachePos = new Vector2(cache.Tile.x + 0.5f, cache.Tile.y + 0.5f);
                    Assert.IsTrue(director.TryInteractPriority(cachePos, 0.5f, out _));
                    Assert.AreEqual(1, store[cache.MakinomKey]);

                    RpgWorldShortcutDef shortcut = shortcuts[0];
                    Vector2 shortcutPos = new Vector2(shortcut.TriggerTile.x + 0.5f, shortcut.TriggerTile.y + 0.5f);
                    Assert.IsTrue(director.TryInteractPriority(shortcutPos, 0.5f, out _));
                    Assert.AreEqual(1, store[shortcut.MakinomKey]);

                    Assert.AreEqual(5, director.InteractionCount);
                }

                verifiedRegions++;
            }

            Assert.AreEqual(4, verifiedRegions);
        }
    }
}
