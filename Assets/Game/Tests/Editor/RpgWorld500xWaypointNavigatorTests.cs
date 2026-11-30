using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xWaypointNavigatorTests
    {
        [Test]
        public void AllFourRegions_WaypointsRejectUnknownCategoriesAndRecover()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var layout = RpgWorld500xMapLayout.Build(spec.MapId);
                var marker = layout.Markers[0];
                var center = new Vector2(marker.Tile.x + 0.5f, marker.Tile.y + 0.5f);
                int reads = 0;
                Func<string, int> read = _ => { reads++; return 0; };

                foreach (var invalid in new[]
                {
                    (RpgWorld500xWaypointCategory)0,
                    (RpgWorld500xWaypointCategory)6,
                    (RpgWorld500xWaypointCategory)255
                })
                {
                    var direct = RpgWorld500xWaypointNavigator.BuildGuidance(
                        spec.MapId, center, invalid, marker.Id, marker.TitleZh, marker.Tile);
                    Assert.IsFalse(direct.IsAvailable);
                    Assert.IsFalse(direct.IsArrived);
                    Assert.IsEmpty(direct.CompassDirectionZh);
                    Assert.AreEqual(0f, direct.DistanceTiles);
                    StringAssert.Contains("目标类别无效", direct.HudReadoutZh);
                    Assert.IsFalse(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                        layout, center, invalid, out var rejected, getInt: read));
                    Assert.IsFalse(rejected.IsAvailable);
                }
                Assert.AreEqual(0, reads);

                var valid = RpgWorld500xWaypointCategory.UndiscoveredLandmark;
                var restored = RpgWorld500xWaypointNavigator.BuildGuidance(
                    spec.MapId, center, valid, marker.Id, marker.TitleZh, marker.Tile);
                Assert.IsTrue(restored.IsAvailable);
                Assert.IsTrue(restored.IsArrived);
                Assert.AreEqual(marker.Id, restored.EntityId);
                Assert.IsTrue(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                    layout, center, valid, out var nearest, getInt: read));
                Assert.AreEqual(marker.Id, nearest.EntityId);
                Assert.IsTrue(nearest.IsArrived);
                Assert.Greater(reads, 0);
            }
        }

        [Test]
        public void CompassDirections_ResolveAllEightCardinalsAndOrigin()
        {
            Assert.AreEqual("正东", RpgWorld500xWaypointNavigator.ResolveCompassDirectionZh(new Vector2(10f, 0f)));
            Assert.AreEqual("东北", RpgWorld500xWaypointNavigator.ResolveCompassDirectionZh(new Vector2(10f, 10f)));
            Assert.AreEqual("正北", RpgWorld500xWaypointNavigator.ResolveCompassDirectionZh(new Vector2(0f, 10f)));
            Assert.AreEqual("西北", RpgWorld500xWaypointNavigator.ResolveCompassDirectionZh(new Vector2(-10f, 10f)));
            Assert.AreEqual("正西", RpgWorld500xWaypointNavigator.ResolveCompassDirectionZh(new Vector2(-10f, 0f)));
            Assert.AreEqual("西南", RpgWorld500xWaypointNavigator.ResolveCompassDirectionZh(new Vector2(-10f, -10f)));
            Assert.AreEqual("正南", RpgWorld500xWaypointNavigator.ResolveCompassDirectionZh(new Vector2(0f, -10f)));
            Assert.AreEqual("东南", RpgWorld500xWaypointNavigator.ResolveCompassDirectionZh(new Vector2(10f, -10f)));
            Assert.AreEqual("当前位置", RpgWorld500xWaypointNavigator.ResolveCompassDirectionZh(Vector2.zero));
        }

        [Test]
        public void BuildGuidance_RoundsUpFractionalRemainingTilesInsteadOfUnderstatingDistance()
        {
            RpgWorld500xWaypointGuidance guidance = RpgWorld500xWaypointNavigator.BuildGuidance(
                RpgWorldMapId.Soundwell,
                new Vector2(280.1f, 780.5f),
                RpgWorld500xWaypointCategory.UnlootedCache,
                "sw_c03", "补给箱", new Vector2Int(290, 780));

            Assert.AreEqual(10.4f, guidance.DistanceTiles, 0.01f);
            Assert.IsFalse(guidance.IsArrived);
            Assert.IsTrue(guidance.HudReadoutZh.StartsWith("正东 11 格"),
                "Waypoint HUD must not show a shorter remaining distance.");
        }

        [Test]
        public void InvalidArrivalThresholds_NeverMarkDistantWaypointsAsArrived()
        {
            RpgWorld500xMapLayout layout = RpgWorld500xMapLayout.Build(RpgWorldMapId.Soundwell);
            RpgMapLandmarkMarker target = layout.Markers[0];
            Vector2 player = new Vector2(target.Tile.x + 0.5f, target.Tile.y + 0.5f);
            Vector2 distantPlayer = player + new Vector2(20f, 0f);

            foreach (float threshold in new[] { float.PositiveInfinity, float.NegativeInfinity, float.NaN })
            {
                var direct = RpgWorld500xWaypointNavigator.BuildGuidance(
                    layout.MapId, distantPlayer, RpgWorld500xWaypointCategory.UndiscoveredLandmark,
                    target.Id, target.TitleZh, target.Tile, threshold);
                Assert.IsFalse(direct.IsArrived);
                Assert.AreEqual(20f, direct.DistanceTiles, 0.01f);
                StringAssert.Contains("20 格", direct.HudReadoutZh);

                Assert.IsTrue(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                    layout, player, RpgWorld500xWaypointCategory.UndiscoveredLandmark,
                    out var nearest, arrivalThresholdTiles: threshold));
                Assert.IsFalse(nearest.IsArrived);
                var nearby = RpgWorld500xWaypointNavigator.FindTopNearbyPointsOfInterest(
                    layout, distantPlayer, 5, arrivalThresholdTiles: threshold);
                Assert.IsNotEmpty(nearby);
                Assert.IsTrue(nearby.TrueForAll(g => !g.IsArrived));
            }

            Assert.IsTrue(RpgWorld500xWaypointNavigator.BuildGuidance(
                layout.MapId, player, RpgWorld500xWaypointCategory.UndiscoveredLandmark,
                target.Id, target.TitleZh, target.Tile, 8f).IsArrived);
        }

        [Test]
        public void AllFourRegions_WaypointsRejectUnusableDistancesAndRecover()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var layout = RpgWorld500xMapLayout.Build(spec.MapId);
                var target = layout.Markers[0];
                var category = RpgWorld500xWaypointCategory.UndiscoveredLandmark;
                foreach (var position in new[]
                {
                    new Vector2(float.NaN, 0f),
                    new Vector2(0f, float.PositiveInfinity),
                    new Vector2(float.NegativeInfinity, 0f),
                    new Vector2(float.MaxValue, float.MaxValue),
                    new Vector2(-3e9f, 0f)
                })
                {
                    var direct = RpgWorld500xWaypointNavigator.BuildGuidance(
                        spec.MapId, position, category, target.Id, target.TitleZh, target.Tile);
                    Assert.IsFalse(direct.IsAvailable, spec.MapId.ToString());
                    Assert.IsFalse(direct.IsArrived);
                    Assert.IsEmpty(direct.CompassDirectionZh);
                    Assert.AreEqual(0f, direct.DistanceTiles);
                    StringAssert.Contains("导航暂不可用", direct.HudReadoutZh);
                    StringAssert.DoesNotContain("格", direct.HudReadoutZh);
                    Assert.IsFalse(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                        layout, position, category, out var nearest));
                    Assert.IsFalse(nearest.IsAvailable);
                    Assert.IsEmpty(RpgWorld500xWaypointNavigator.FindTopNearbyPointsOfInterest(
                        layout, position, 5));
                }

                var center = new Vector2(target.Tile.x + 0.5f, target.Tile.y + 0.5f);
                Assert.IsTrue(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                    layout, center, category, out var recovered));
                Assert.IsTrue(recovered.IsAvailable);
                Assert.IsTrue(recovered.IsArrived);
                Assert.AreEqual(target.Id, recovered.EntityId);
                var nearby = RpgWorld500xWaypointNavigator.FindTopNearbyPointsOfInterest(layout, center, 5);
                Assert.IsNotEmpty(nearby);
                Assert.IsTrue(nearby.TrueForAll(g => g.IsAvailable));
            }
        }

        [Test]
        public void AllFourRegions_WaypointsRejectOffMapEndpointsAndRecoverWithoutReadingProgress()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var layout = RpgWorld500xMapLayout.Build(spec.MapId);
                var target = layout.Markers[0];
                var category = RpgWorld500xWaypointCategory.UndiscoveredLandmark;
                Vector2 center = new Vector2(target.Tile.x + 0.5f, target.Tile.y + 0.5f);
                int reads = 0;
                Func<string, int> read = _ => { reads++; return 0; };

                foreach (var position in new[]
                {
                    new Vector2(-0.01f, center.y),
                    new Vector2(center.x, -0.01f),
                    new Vector2(spec.ExpandedWidth, center.y),
                    new Vector2(center.x, spec.ExpandedHeight)
                })
                {
                    var direct = RpgWorld500xWaypointNavigator.BuildGuidance(
                        spec.MapId, position, category, target.Id, target.TitleZh, target.Tile);
                    Assert.IsFalse(direct.IsAvailable);
                    Assert.IsFalse(direct.IsArrived);
                    Assert.IsEmpty(direct.CompassDirectionZh);
                    Assert.AreEqual(0f, direct.DistanceTiles);
                    StringAssert.Contains("导航暂不可用", direct.HudReadoutZh);
                    Assert.IsFalse(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                        layout, position, category, out _, getInt: read));
                    Assert.IsEmpty(RpgWorld500xWaypointNavigator.FindTopNearbyPointsOfInterest(
                        layout, position, 5, getInt: read));
                }
                Assert.AreEqual(0, reads, "Invalid positions must be rejected before querying progress.");

                foreach (var invalidTarget in new[]
                {
                    new Vector2Int(-1, target.Tile.y),
                    new Vector2Int(target.Tile.x, -1),
                    new Vector2Int(spec.ExpandedWidth, target.Tile.y),
                    new Vector2Int(target.Tile.x, spec.ExpandedHeight)
                })
                {
                    var direct = RpgWorld500xWaypointNavigator.BuildGuidance(
                        spec.MapId, center, category, target.Id, target.TitleZh, invalidTarget);
                    Assert.IsFalse(direct.IsAvailable);
                    Assert.IsFalse(direct.IsArrived);
                    StringAssert.Contains("导航暂不可用", direct.HudReadoutZh);
                }
                var unknown = RpgWorld500xWaypointNavigator.BuildGuidance(
                    (RpgWorldMapId)255, center, category, target.Id, target.TitleZh, target.Tile);
                Assert.IsFalse(unknown.IsAvailable);
                Assert.IsFalse(unknown.IsArrived);

                Assert.IsTrue(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                    layout, center, category, out var recovered, getInt: read));
                Assert.AreEqual(target.Id, recovered.EntityId);
                Assert.IsTrue(recovered.IsArrived);
                Assert.Greater(reads, 0);
                Assert.IsNotEmpty(RpgWorld500xWaypointNavigator.FindTopNearbyPointsOfInterest(
                    layout, center, 5, getInt: read));

                var boundary = RpgWorld500xWaypointNavigator.BuildGuidance(
                    spec.MapId, Vector2.zero, category, target.Id, target.TitleZh,
                    new Vector2Int(spec.ExpandedWidth - 1, spec.ExpandedHeight - 1));
                Assert.IsTrue(boundary.IsAvailable);
                Assert.IsFalse(boundary.IsArrived);
                Assert.Greater(boundary.DistanceTiles, 0f);
            }
        }

        [Test]
        public void AllFourRegions_WaypointLandmarksIgnoreForeignTrackerWithoutHidingOtherPois()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var layout = RpgWorld500xMapLayout.Build(spec.MapId);
                var target = layout.Markers[0];
                var player = new Vector2(target.Tile.x + 0.5f, target.Tile.y + 0.5f);
                var category = RpgWorld500xWaypointCategory.UndiscoveredLandmark;
                var foreignMap = spec.MapId == RpgWorldMapId.Soundwell
                    ? RpgWorldMapId.RedSaltHarbor : RpgWorldMapId.Soundwell;
                var foreign = new RpgMapExplorationTracker(foreignMap);
                var current = new RpgMapExplorationTracker(spec.MapId);
                var saved = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var marker in layout.Markers)
                    saved[RpgMapExplorationTracker.MarkerDiscoveryKey(marker.Id)] = 1;

                int reads = 0;
                Func<string, int> read = key =>
                {
                    reads++;
                    return saved.TryGetValue(key, out int value) ? value : 0;
                };
                Assert.IsFalse(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                    layout, player, category, out var blocked, foreign, getInt: read));
                Assert.IsFalse(blocked.IsAvailable);
                Assert.AreEqual(0, reads);

                var nearby = RpgWorld500xWaypointNavigator.FindTopNearbyPointsOfInterest(
                    layout, player, int.MaxValue, foreign, getInt: read);
                Assert.IsNotEmpty(nearby);
                Assert.IsFalse(nearby.Exists(p => p.Category == category));
                Assert.IsTrue(nearby.Exists(p =>
                    p.Category == RpgWorld500xWaypointCategory.UnlootedCache));
                Assert.AreEqual(0, foreign.DiscoveredMarkerCount);

                // The explicit standalone saved-state path is still available.
                Assert.IsFalse(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                    layout, player, category, out _, getInt: read));
                saved.Remove(RpgMapExplorationTracker.MarkerDiscoveryKey(target.Id));
                Assert.IsTrue(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                    layout, player, category, out var restored, getInt: read));
                Assert.AreEqual(target.Id, restored.EntityId);

                // A matching live tracker remains authoritative over saved facts.
                Assert.IsTrue(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                    layout, player, category, out var live, current, getInt: read));
                Assert.AreEqual(target.Id, live.EntityId);
                Assert.IsTrue(current.TryDiscoverMarker(target.Id));
                Assert.IsTrue(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                    layout, player, category, out var next, current, getInt: read));
                Assert.AreNotEqual(target.Id, next.EntityId);
                Assert.AreEqual(1, current.DiscoveredMarkerCount);
            }
        }

        [Test]
        public void AllFourRegions_WaypointsRejectForeignCacheControllerAndRecover()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var layout = RpgWorld500xMapLayout.Build(spec.MapId);
                var other = spec.MapId == RpgWorldMapId.Soundwell
                    ? RpgWorldMapId.RedSaltHarbor : RpgWorldMapId.Soundwell;
                var saved = new Dictionary<string, int>(StringComparer.Ordinal);
                var caches = RpgWorld500xContentCatalog.GetCaches(spec.MapId);
                var shortcuts = RpgWorld500xContentCatalog.GetShortcuts(spec.MapId);
                foreach (var cache in caches)
                    saved[cache.MakinomKey] = 1;
                foreach (var shortcut in shortcuts)
                    saved[shortcut.MakinomKey] = 1;
                int reads = 0;
                int writes = 0;
                Func<string, int> read = key =>
                {
                    reads++;
                    return saved.TryGetValue(key, out int value) ? value : 0;
                };
                Action<string, int> write = (key, value) => { writes++; saved[key] = value; };
                var foreign = new RpgWorld500xCachesAndShortcutsController(
                    RpgWorld500xMapLayout.Build(other), read, write);
                var cacheCategory = RpgWorld500xWaypointCategory.UnlootedCache;
                var shortcutCategory = RpgWorld500xWaypointCategory.LockedShortcut;
                var player = new Vector2(caches[0].Tile.x + 0.5f, caches[0].Tile.y + 0.5f);
                int beforeReads = reads;
                Assert.IsFalse(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                    layout, player, cacheCategory, out var blocked, cachesCtrl: foreign, getInt: read));
                Assert.IsFalse(blocked.IsAvailable);
                Assert.IsFalse(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                    layout, player, shortcutCategory, out blocked, cachesCtrl: foreign, getInt: read));
                Assert.IsFalse(blocked.IsAvailable);
                Assert.AreEqual(beforeReads, reads);

                var nearby = RpgWorld500xWaypointNavigator.FindTopNearbyPointsOfInterest(
                    layout, player, int.MaxValue, cachesCtrl: foreign, getInt: read);
                Assert.IsFalse(nearby.Exists(p => p.Category == cacheCategory || p.Category == shortcutCategory));
                Assert.IsTrue(nearby.Exists(p => p.Category == RpgWorld500xWaypointCategory.UndiscoveredLandmark));

                // Standalone saved-state queries and matching live controllers still work.
                Assert.IsFalse(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                    layout, player, cacheCategory, out _, getInt: read));
                Assert.IsFalse(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                    layout, player, shortcutCategory, out _, getInt: read));
                saved[caches[0].MakinomKey] = 0;
                saved[shortcuts[0].MakinomKey] = 0;
                var local = new RpgWorld500xCachesAndShortcutsController(layout, read, write);
                Assert.AreEqual(spec.MapId, local.MapId);
                Assert.IsTrue(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                    layout, player, cacheCategory, out var cacheHit, cachesCtrl: local, getInt: read));
                Assert.AreEqual(caches[0].Id, cacheHit.EntityId);
                Assert.IsTrue(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                    layout, player, shortcutCategory, out var shortcutHit, cachesCtrl: local, getInt: read));
                Assert.AreEqual(shortcuts[0].Id, shortcutHit.EntityId);
                Assert.AreEqual(0, writes);
            }
        }

        [Test]
        public void LandmarkGuidanceUsesPlayerFacingTitlesAndPreservesEntityIds()
        {
            foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
            {
                RpgWorld500xMapLayout layout = RpgWorld500xMapLayout.Build(spec.MapId);
                Assert.Greater(layout.Markers.Count, 0);
                RpgMapLandmarkMarker target = layout.Markers[0];
                Vector2 player = new Vector2(target.Tile.x + 0.5f, target.Tile.y + 0.5f);
                var tracker = new RpgMapExplorationTracker(spec.MapId);

                Assert.IsTrue(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                    layout, player, RpgWorld500xWaypointCategory.UndiscoveredLandmark,
                    out RpgWorld500xWaypointGuidance nearest, tracker));
                Assert.AreEqual(target.Id, nearest.EntityId);
                Assert.AreEqual(target.TitleZh, nearest.TargetLabelZh);
                Assert.IsTrue(nearest.HudReadoutZh.Contains(target.TitleZh));

                var nearby = RpgWorld500xWaypointNavigator.FindTopNearbyPointsOfInterest(
                    layout, player, 10, tracker);
                Assert.IsTrue(nearby.Exists(p => p.Category == RpgWorld500xWaypointCategory.UndiscoveredLandmark &&
                    p.EntityId == target.Id && p.TargetLabelZh == target.TitleZh &&
                    p.HudReadoutZh.Contains(target.TitleZh)));
            }
        }

        [Test]
        public void LandmarkGuidance_UsesSavedDiscoveryWhenLiveTrackerIsAbsent()
        {
            RpgWorld500xMapLayout layout = RpgWorld500xMapLayout.Build(RpgWorldMapId.Soundwell);
            RpgMapLandmarkMarker target = layout.Markers[0];
            Vector2 player = new Vector2(target.Tile.x + 0.5f, target.Tile.y + 0.5f);
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;

            Assert.IsTrue(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                layout, player, RpgWorld500xWaypointCategory.UndiscoveredLandmark,
                out RpgWorld500xWaypointGuidance first, getInt: read));
            Assert.AreEqual(target.Id, first.EntityId);

            store[RpgMapExplorationTracker.MarkerDiscoveryKey(target.Id)] = 1;
            Assert.IsTrue(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                layout, player, RpgWorld500xWaypointCategory.UndiscoveredLandmark,
                out RpgWorld500xWaypointGuidance next, getInt: read));
            Assert.AreNotEqual(target.Id, next.EntityId);
            var nearby = RpgWorld500xWaypointNavigator.FindTopNearbyPointsOfInterest(
                layout, player, 100, getInt: read);
            Assert.IsFalse(nearby.Exists(p =>
                p.Category == RpgWorld500xWaypointCategory.UndiscoveredLandmark &&
                p.EntityId == target.Id));

            // Restoring a save from before discovery makes the waypoint available again.
            store.Clear();
            Assert.IsTrue(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                layout, player, RpgWorld500xWaypointCategory.UndiscoveredLandmark,
                out RpgWorld500xWaypointGuidance restored, getInt: read));
            Assert.AreEqual(target.Id, restored.EntityId);
        }

        [Test]
        public void LandmarkGuidance_AllRegionsStopRecommendingCompletedLandmarksAndRestoreOldSave()
        {
            foreach (RpgExpandedMapSpec spec in RpgExpandedWorldScale.AllSpecs)
            {
                RpgWorld500xMapLayout layout = RpgWorld500xMapLayout.Build(spec.MapId);
                Assert.Greater(layout.Markers.Count, 0);
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
                foreach (RpgMapLandmarkMarker marker in layout.Markers)
                    store[RpgMapExplorationTracker.MarkerDiscoveryKey(marker.Id)] = 1;

                RpgMapLandmarkMarker target = layout.Markers[0];
                Vector2 player = new Vector2(target.Tile.x + 0.5f, target.Tile.y + 0.5f);
                Assert.IsFalse(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                    layout, player, RpgWorld500xWaypointCategory.UndiscoveredLandmark,
                    out _, getInt: read), spec.MapId.ToString());
                Assert.IsFalse(RpgWorld500xWaypointNavigator.FindTopNearbyPointsOfInterest(
                    layout, player, int.MaxValue, getInt: read).Exists(
                        p => p.Category == RpgWorld500xWaypointCategory.UndiscoveredLandmark));

                store.Remove(RpgMapExplorationTracker.MarkerDiscoveryKey(target.Id));
                Assert.IsTrue(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                    layout, player, RpgWorld500xWaypointCategory.UndiscoveredLandmark,
                    out RpgWorld500xWaypointGuidance restored, getInt: read));
                Assert.AreEqual(target.Id, restored.EntityId);
                Assert.IsTrue(restored.IsArrived);
                var nearby = RpgWorld500xWaypointNavigator.FindTopNearbyPointsOfInterest(
                    layout, player, int.MaxValue, getInt: read);
                Assert.AreEqual(1, nearby.FindAll(
                    p => p.Category == RpgWorld500xWaypointCategory.UndiscoveredLandmark).Count);
            }
        }


        [Test]
        public void CacheAndShortcutGuidance_PrefersLiveControllerAfterSaveRollback()
        {
            var layout = RpgWorld500xMapLayout.Build(RpgWorldMapId.Soundwell);
            var cache = RpgWorld500xContentCatalog.GetCaches(layout.MapId)[0];
            var shortcut = RpgWorld500xContentCatalog.GetShortcuts(layout.MapId)[0];
            var live = new Dictionary<string, int>(StringComparer.Ordinal);
            var stale = new Dictionary<string, int>(StringComparer.Ordinal)
            {
                [cache.MakinomKey] = 1,
                [shortcut.MakinomKey] = 1
            };
            Func<string, int> readLive = k => live.TryGetValue(k, out int v) ? v : 0;
            Func<string, int> readStale = k => stale.TryGetValue(k, out int v) ? v : 0;
            var controller = new RpgWorld500xCachesAndShortcutsController(
                layout, readLive, (k, v) => live[k] = v);
            var cacheCenter = new Vector2(cache.Tile.x + 0.5f, cache.Tile.y + 0.5f);
            var shortcutCenter = new Vector2(shortcut.TriggerTile.x + 0.5f, shortcut.TriggerTile.y + 0.5f);

            // The restored session has not looted or unlocked either target.
            Assert.IsTrue(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                layout, cacheCenter, RpgWorld500xWaypointCategory.UnlootedCache,
                out var cacheTarget, cachesCtrl: controller, getInt: readStale));
            Assert.AreEqual(cache.Id, cacheTarget.EntityId);
            Assert.IsTrue(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                layout, shortcutCenter, RpgWorld500xWaypointCategory.LockedShortcut,
                out var shortcutTarget, cachesCtrl: controller, getInt: readStale));
            Assert.AreEqual(shortcut.Id, shortcutTarget.EntityId);

            var nearby = RpgWorld500xWaypointNavigator.FindTopNearbyPointsOfInterest(
                layout, cacheCenter, int.MaxValue, cachesCtrl: controller, getInt: readStale);
            Assert.IsTrue(nearby.Exists(p => p.EntityId == cache.Id &&
                p.Category == RpgWorld500xWaypointCategory.UnlootedCache));
            Assert.IsTrue(nearby.Exists(p => p.EntityId == shortcut.Id &&
                p.Category == RpgWorld500xWaypointCategory.LockedShortcut));

            // Standalone guidance still uses the persisted reader.
            var standalone = RpgWorld500xWaypointNavigator.FindTopNearbyPointsOfInterest(
                layout, cacheCenter, int.MaxValue, getInt: readStale);
            Assert.IsFalse(standalone.Exists(p => p.EntityId == cache.Id &&
                p.Category == RpgWorld500xWaypointCategory.UnlootedCache));
            Assert.IsFalse(standalone.Exists(p => p.EntityId == shortcut.Id &&
                p.Category == RpgWorld500xWaypointCategory.LockedShortcut));

            // Actual interactions remove targets even if a separate reader is stale at zero.
            stale.Clear();
            Assert.IsTrue(controller.TryLootNearbyCache(cacheCenter, 0.5f, out var looted));
            Assert.AreEqual(cache.Id, looted.Id);
            Assert.IsTrue(controller.TryUnlockNearbyShortcut(shortcutCenter, 0.5f, out var unlocked));
            Assert.AreEqual(shortcut.Id, unlocked.Id);
            nearby = RpgWorld500xWaypointNavigator.FindTopNearbyPointsOfInterest(
                layout, cacheCenter, int.MaxValue, cachesCtrl: controller, getInt: readStale);
            Assert.IsFalse(nearby.Exists(p => p.EntityId == cache.Id &&
                p.Category == RpgWorld500xWaypointCategory.UnlootedCache));
            Assert.IsFalse(nearby.Exists(p => p.EntityId == shortcut.Id &&
                p.Category == RpgWorld500xWaypointCategory.LockedShortcut));
        }

        [Test]
        public void TryFindNearestTarget_SkipsLootedCachesAndRanksTopNearbyPois()
        {
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
            Action<string, int> write = (k, v) => store[k] = v;

            RpgWorld500xMapLayout soundwell = RpgWorld500xMapLayout.Build(RpgWorldMapId.Soundwell);
            var tracker = new RpgMapExplorationTracker(RpgWorldMapId.Soundwell);
            var cachesCtrl = new RpgWorld500xCachesAndShortcutsController(soundwell, read, write);

            Vector2 player = new Vector2(290.5f, 780.5f);

            // Nearest cache is sw_c03 right at (290, 780)
            Assert.IsTrue(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                soundwell, player, RpgWorld500xWaypointCategory.UnlootedCache,
                out RpgWorld500xWaypointGuidance first, tracker, cachesCtrl, read));
            Assert.AreEqual("sw_c03", first.EntityId);
            Assert.IsTrue(first.IsArrived);
            Assert.IsTrue(first.HudReadoutZh.Contains("已抵达"));
            Assert.AreEqual("北廊听音带", first.DistrictNameZh);

            // After looting sw_c03, navigator advances to next nearest unlooted cache
            Assert.IsTrue(cachesCtrl.TryLootNearbyCache(player, 6f, out _));
            Assert.IsTrue(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                soundwell, player, RpgWorld500xWaypointCategory.UnlootedCache,
                out RpgWorld500xWaypointGuidance next, tracker, cachesCtrl, read));
            Assert.AreNotEqual("sw_c03", next.EntityId);
            Assert.IsFalse(next.IsArrived);
            Assert.IsTrue(next.HudReadoutZh.Contains("格"));

            // Top nearby POIs returns sorted ascending distances
            List<RpgWorld500xWaypointGuidance> top5 = RpgWorld500xWaypointNavigator.FindTopNearbyPointsOfInterest(
                soundwell, player, 5, tracker, cachesCtrl, read);
            Assert.AreEqual(5, top5.Count);
            for (int i = 1; i < top5.Count; i++)
            {
                Assert.LessOrEqual(top5[i - 1].DistanceTiles, top5[i].DistanceTiles);
            }

            // Invalid player coordinates return empty cleanly
            Assert.IsFalse(RpgWorld500xWaypointNavigator.TryFindNearestTarget(
                soundwell, new Vector2(float.NaN, 0f), RpgWorld500xWaypointCategory.FieldNpc, out _));
        }
    }
}
