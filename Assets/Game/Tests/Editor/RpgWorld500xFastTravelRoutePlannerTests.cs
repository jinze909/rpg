using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFastTravelRoutePlannerTests
    {
        [Test]
        public void AllFourRegions_BeaconQueriesUseTrueDistanceBeforeStableIdTie()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var beacons = new List<RpgMapLandmarkMarker>();
                foreach (var marker in RpgWorldLandmarkCatalog.GetMarkers(spec.MapId))
                    if (marker.SupportsFastTravel)
                        beacons.Add(marker);

                // Select a catalog-order inversion so a lexicographically
                // earlier but farther beacon used to override the nearer one.
                RpgMapLandmarkMarker first = default;
                RpgMapLandmarkMarker second = default;
                for (int i = 0; i < beacons.Count && string.IsNullOrEmpty(first.Id); i++)
                {
                    for (int j = i + 1; j < beacons.Count; j++)
                    {
                        if (System.StringComparer.Ordinal.Compare(beacons[i].Id, beacons[j].Id) <= 0)
                            continue;
                        first = beacons[i];
                        second = beacons[j];
                        break;
                    }
                }
                Assert.IsNotEmpty(first.Id, spec.MapId.ToString());
                var a = new Vector2(first.Tile.x + 0.5f, first.Tile.y + 0.5f);
                var b = new Vector2(second.Tile.x + 0.5f, second.Tile.y + 0.5f);
                var middle = (a + b) * 0.5f;
                var discovered = new RpgMapExplorationTracker(spec.MapId);
                var undiscovered = new RpgMapExplorationTracker(spec.MapId);
                Assert.IsTrue(discovered.TryDiscoverMarker(first.Id));
                Assert.IsTrue(discovered.TryDiscoverMarker(second.Id));
                foreach (var beacon in beacons)
                    if (beacon.Id != first.Id && beacon.Id != second.Id)
                        Assert.IsTrue(undiscovered.TryDiscoverMarker(beacon.Id));

                Vector2 delta = a - b;
                var step = Mathf.Abs(delta.x) >= Mathf.Abs(delta.y)
                    ? new Vector2(Mathf.Sign(delta.x) * 0.000244140625f, 0f)
                    : new Vector2(0f, Mathf.Sign(delta.y) * 0.000244140625f);
                foreach (var sample in new[] { middle + step, middle, middle - step })
                {
                    string expected = sample == middle + step ? first.Id : second.Id;
                    // Unity Vector2 == is approximate, but the step is
                    // larger than its equality tolerance.
                    Assert.IsTrue(RpgWorld500xFastTravelRoutePlanner.TryFindNearestDiscoveredBeacon(
                        spec.MapId, sample, discovered, out var nearest, out var distance));
                    Assert.AreEqual(expected, nearest.Id, spec.MapId.ToString());
                    Assert.AreEqual(Vector2.Distance(sample,
                        nearest.Id == first.Id ? a : b), distance, 0.001f);
                    Assert.IsTrue(RpgWorld500xFastTravelRoutePlanner.TryFindNearestUndiscoveredBeacon(
                        spec.MapId, sample, undiscovered, out var unlit, out _));
                    Assert.AreEqual(expected, unlit.Id);
                }

                // The same pair has an integer-tile midpoint in each canonical region.
                var destination = new Vector2Int(Mathf.FloorToInt(middle.x), Mathf.FloorToInt(middle.y));
                Assert.AreEqual(middle, new Vector2(destination.x + 0.5f, destination.y + 0.5f));
                var plan = RpgWorld500xFastTravelRoutePlanner.PlanRoute(spec.MapId, a, destination, discovered);
                Assert.AreEqual(second.Id, plan.BestBeaconId);
                var towardFirst = new Vector2Int((int)Mathf.Sign(delta.x), (int)Mathf.Sign(delta.y));
                if (delta.x == 0f) towardFirst.x = 0;
                if (delta.y == 0f) towardFirst.y = 0;
                plan = RpgWorld500xFastTravelRoutePlanner.PlanRoute(
                    spec.MapId, a, destination + towardFirst, discovered);
                Assert.AreEqual(first.Id, plan.BestBeaconId);
                Assert.AreEqual(2, discovered.DiscoveredMarkerCount);
                Assert.AreEqual(beacons.Count - 2, undiscovered.DiscoveredMarkerCount);
            }
        }

        [Test]
        public void AllFourRegions_RouteEstimatesRemainPositiveForExtremeFiniteSpeed()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var tracker = new RpgMapExplorationTracker(spec.MapId);
                var start = new Vector2(0.5f, 0.5f);
                var destination = new Vector2Int(100, 100);
                int discovered = tracker.DiscoveredMarkerCount;
                var normal = RpgWorld500xFastTravelRoutePlanner.PlanRoute(
                    spec.MapId, start, destination, tracker);
                Assert.Greater(normal.EstimatedWalkSeconds, normal.EstimatedSprintSeconds);
                foreach (float speed in new[] { float.MaxValue, float.MaxValue / 2f })
                {
                    var plan = RpgWorld500xFastTravelRoutePlanner.PlanRoute(
                        spec.MapId, start, destination, tracker, moveSpeedMultiplier: speed);
                    Assert.IsFalse(plan.RecommendFastTravel);
                    Assert.AreEqual(normal.DirectWalkTiles, plan.DirectWalkTiles);
                    Assert.Greater(plan.EstimatedWalkSeconds, 0f);
                    Assert.Greater(plan.EstimatedSprintSeconds, 0f);
                    Assert.Greater(plan.EstimatedWalkSeconds, plan.EstimatedSprintSeconds);
                    Assert.IsFalse(float.IsInfinity(plan.EstimatedWalkSeconds));
                    Assert.IsFalse(float.IsInfinity(plan.EstimatedSprintSeconds));
                    StringAssert.Contains("约 1 秒", plan.SummaryZh);
                }
                var zeroLeg = RpgWorld500xFastTravelRoutePlanner.PlanRoute(
                    spec.MapId, start, Vector2Int.zero, tracker, moveSpeedMultiplier: float.MaxValue);
                Assert.AreEqual(0f, zeroLeg.EstimatedWalkSeconds);
                Assert.AreEqual(0f, zeroLeg.EstimatedSprintSeconds);
                var recovered = RpgWorld500xFastTravelRoutePlanner.PlanRoute(
                    spec.MapId, start, destination, tracker);
                Assert.AreEqual(normal.EstimatedWalkSeconds, recovered.EstimatedWalkSeconds);
                Assert.AreEqual(normal.EstimatedSprintSeconds, recovered.EstimatedSprintSeconds);
                Assert.AreEqual(discovered, tracker.DiscoveredMarkerCount);
            }
        }

        [Test]
        public void PlanRoute_RecommendsDiscoveredBeaconWhenFarAndDirectWalkWhenClose()
        {
            var tracker = new RpgMapExplorationTracker(RpgWorldMapId.RedSaltHarbor);
            Assert.IsTrue(tracker.TryDiscoverMarker("rsh.salt-market"));

            // Player far west (200, 520), destination near salt-market (1740, 1280)
            RpgWorld500xRoutePlan farPlan = RpgWorld500xFastTravelRoutePlanner.PlanRoute(
                RpgWorldMapId.RedSaltHarbor,
                new Vector2(200f, 520f),
                new Vector2Int(1740, 1280),
                tracker,
                moveSpeedMultiplier: 0.90f);

            Assert.IsTrue(farPlan.RecommendFastTravel);
            Assert.AreEqual("rsh.salt-market", farPlan.BestBeaconId);
            Assert.Greater(farPlan.TilesSavedByFastTravel, 1000f);
            Assert.Less(farPlan.WalkAfterBeaconTiles, 100f);
            Assert.Greater(farPlan.EstimatedWalkSeconds, farPlan.EstimatedSprintSeconds);
            Assert.IsTrue(farPlan.SummaryZh.Contains("建议传送至"));

            // Player already standing right next to destination -> recommends direct walk
            RpgWorld500xRoutePlan closePlan = RpgWorld500xFastTravelRoutePlanner.PlanRoute(
                RpgWorldMapId.RedSaltHarbor,
                new Vector2(1735f, 1278f),
                new Vector2Int(1740, 1280),
                tracker);

            Assert.IsFalse(closePlan.RecommendFastTravel);
            Assert.AreEqual(0f, closePlan.TilesSavedByFastTravel);
            Assert.IsTrue(closePlan.SummaryZh.Contains("直行更近"));
        }

        [Test]
        public void AllFourRegions_RoutePlannerRejectsInvalidPositionsAndUnknownRegion()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var tracker = new RpgMapExplorationTracker(spec.MapId);
                RpgMapLandmarkMarker beacon = default;
                bool found = false;
                foreach (var marker in RpgWorldLandmarkCatalog.GetMarkers(spec.MapId))
                {
                    if (!marker.SupportsFastTravel)
                        continue;
                    beacon = marker;
                    found = true;
                    break;
                }
                Assert.IsTrue(found, spec.MapId.ToString());
                Assert.IsTrue(tracker.TryDiscoverMarker(beacon.Id));
                int discovered = tracker.DiscoveredMarkerCount;

                foreach (Vector2 position in new[]
                {
                    new Vector2(float.NaN, 0f),
                    new Vector2(0f, float.PositiveInfinity),
                    new Vector2(float.NegativeInfinity, 0f)
                })
                {
                    var invalid = RpgWorld500xFastTravelRoutePlanner.PlanRoute(
                        spec.MapId, position, beacon.Tile, tracker);
                    Assert.IsFalse(invalid.RecommendFastTravel);
                    Assert.IsEmpty(invalid.BestBeaconId);
                    Assert.AreEqual(0f, invalid.EstimatedWalkSeconds);
                    Assert.AreEqual(0f, invalid.EstimatedSprintSeconds);
                    Assert.IsFalse(invalid.CrossesDangerZone);
                    StringAssert.Contains("路线暂不可用", invalid.SummaryZh);
                }

                var unknown = RpgWorld500xFastTravelRoutePlanner.PlanRoute(
                    (RpgWorldMapId)255, Vector2.zero, beacon.Tile, tracker);
                Assert.IsFalse(unknown.RecommendFastTravel);
                Assert.IsEmpty(unknown.BestBeaconId);
                StringAssert.Contains("路线暂不可用", unknown.SummaryZh);

                var center = new Vector2(beacon.Tile.x + 0.5f, beacon.Tile.y + 0.5f);
                var recovered = RpgWorld500xFastTravelRoutePlanner.PlanRoute(
                    spec.MapId, center + new Vector2(100f, 0f), beacon.Tile, tracker);
                Assert.IsTrue(recovered.RecommendFastTravel);
                Assert.AreEqual(beacon.Id, recovered.BestBeaconId);
                Assert.AreEqual(0f, recovered.WalkAfterBeaconTiles, 0.01f);
                Assert.AreEqual(discovered, tracker.DiscoveredMarkerCount);
            }
        }

        [Test]
        public void AllFourRegions_RouteAndBeaconQueriesRejectOffMapCoordinatesAndRecover()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var tracker = new RpgMapExplorationTracker(spec.MapId);
                RpgMapLandmarkMarker beacon = default;
                bool found = false;
                foreach (var marker in RpgWorldLandmarkCatalog.GetMarkers(spec.MapId))
                {
                    if (!marker.SupportsFastTravel)
                        continue;
                    beacon = marker;
                    found = true;
                    break;
                }
                Assert.IsTrue(found, spec.MapId.ToString());
                Assert.IsTrue(tracker.TryDiscoverMarker(beacon.Id));
                int discovered = tracker.DiscoveredMarkerCount;
                Vector2 center = new Vector2(beacon.Tile.x + 0.5f, beacon.Tile.y + 0.5f);

                foreach (Vector2 position in new[]
                {
                    new Vector2(-0.01f, center.y),
                    new Vector2(center.x, -0.01f),
                    new Vector2(spec.ExpandedWidth, center.y),
                    new Vector2(center.x, spec.ExpandedHeight),
                    new Vector2(float.MaxValue, float.MaxValue)
                })
                {
                    var plan = RpgWorld500xFastTravelRoutePlanner.PlanRoute(
                        spec.MapId, position, beacon.Tile, tracker);
                    Assert.IsFalse(plan.RecommendFastTravel);
                    Assert.IsEmpty(plan.BestBeaconId);
                    Assert.AreEqual(0f, plan.DirectWalkTiles);
                    Assert.AreEqual(0f, plan.EstimatedWalkSeconds);
                    Assert.IsFalse(plan.CrossesDangerZone);
                    StringAssert.Contains("路线暂不可用", plan.SummaryZh);

                    Assert.IsFalse(RpgWorld500xFastTravelRoutePlanner.TryFindNearestDiscoveredBeacon(
                        spec.MapId, position, tracker, out _, out float discoveredDistance));
                    Assert.AreEqual(0f, discoveredDistance);
                    Assert.IsFalse(RpgWorld500xFastTravelRoutePlanner.TryFindNearestUndiscoveredBeacon(
                        spec.MapId, position, tracker, out _, out float undiscoveredDistance));
                    Assert.AreEqual(0f, undiscoveredDistance);
                }

                foreach (Vector2Int destination in new[]
                {
                    new Vector2Int(-1, beacon.Tile.y),
                    new Vector2Int(beacon.Tile.x, -1),
                    new Vector2Int(spec.ExpandedWidth, beacon.Tile.y),
                    new Vector2Int(beacon.Tile.x, spec.ExpandedHeight),
                    new Vector2Int(int.MaxValue, int.MinValue)
                })
                {
                    var plan = RpgWorld500xFastTravelRoutePlanner.PlanRoute(
                        spec.MapId, center, destination, tracker);
                    Assert.IsFalse(plan.RecommendFastTravel);
                    Assert.IsEmpty(plan.BestBeaconId);
                    Assert.AreEqual(0f, plan.DirectWalkTiles);
                    Assert.AreEqual(0f, plan.EstimatedSprintSeconds);
                    StringAssert.Contains("路线暂不可用", plan.SummaryZh);
                }

                var recovered = RpgWorld500xFastTravelRoutePlanner.PlanRoute(
                    spec.MapId, center, beacon.Tile, tracker);
                Assert.AreEqual(0f, recovered.DirectWalkTiles, 0.01f);
                StringAssert.Contains("直行更近", recovered.SummaryZh);
                Assert.IsTrue(RpgWorld500xFastTravelRoutePlanner.TryFindNearestDiscoveredBeacon(
                    spec.MapId, center, tracker, out var nearest, out float distance));
                Assert.AreEqual(beacon.Id, nearest.Id);
                Assert.AreEqual(0f, distance, 0.01f);
                Assert.IsTrue(RpgWorld500xFastTravelRoutePlanner.TryFindNearestUndiscoveredBeacon(
                    spec.MapId, center, tracker, out var undiscovered, out _));
                Assert.IsFalse(tracker.IsMarkerDiscovered(undiscovered.Id));

                // The lower and last valid tile boundaries remain usable.
                var boundary = RpgWorld500xFastTravelRoutePlanner.PlanRoute(
                    spec.MapId, Vector2.zero,
                    new Vector2Int(spec.ExpandedWidth - 1, spec.ExpandedHeight - 1), tracker);
                Assert.Greater(boundary.DirectWalkTiles, 0f);
                StringAssert.DoesNotContain("路线暂不可用", boundary.SummaryZh);
                Assert.AreEqual(discovered, tracker.DiscoveredMarkerCount);
            }
        }

        [Test]
        public void AllFourRegions_BeaconQueriesRejectForeignTrackerAndRecover()
        {
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var otherMap = spec.MapId == RpgWorldMapId.Soundwell
                    ? RpgWorldMapId.RedSaltHarbor : RpgWorldMapId.Soundwell;
                var foreign = new RpgMapExplorationTracker(otherMap);
                var current = new RpgMapExplorationTracker(spec.MapId);
                RpgMapLandmarkMarker beacon = default;
                foreach (var marker in RpgWorldLandmarkCatalog.GetMarkers(spec.MapId))
                    if (marker.SupportsFastTravel)
                    {
                        beacon = marker;
                        break;
                    }
                Assert.IsNotEmpty(beacon.Id);
                Assert.IsTrue(current.TryDiscoverMarker(beacon.Id));
                Vector2 center = new Vector2(beacon.Tile.x + 0.5f, beacon.Tile.y + 0.5f);

                // A stale tracker must not invent undiscovered local beacons.
                var rejected = RpgWorld500xFastTravelRoutePlanner.BuildBeaconNetworkSummary(spec.MapId, foreign);
                Assert.AreEqual(0, rejected.TotalBeaconCount);
                Assert.AreEqual(0, rejected.UndiscoveredBeaconCount);
                StringAssert.Contains("区域探索状态不匹配", rejected.SummaryZh);
                Assert.IsFalse(RpgWorld500xFastTravelRoutePlanner.TryFindNearestUndiscoveredBeacon(
                    spec.MapId, center, foreign, out _, out float distance));
                Assert.AreEqual(0f, distance);
                Assert.IsFalse(RpgWorld500xFastTravelRoutePlanner.TryFindNearestDiscoveredBeacon(
                    spec.MapId, center, foreign, out _, out distance));
                Assert.AreEqual(0f, distance);

                var route = RpgWorld500xFastTravelRoutePlanner.PlanRoute(
                    spec.MapId, Vector2.zero, beacon.Tile, foreign);
                Assert.IsFalse(route.RecommendFastTravel);
                Assert.IsEmpty(route.BestBeaconId);
                Assert.AreEqual(0f, route.EstimatedWalkSeconds);
                StringAssert.Contains("区域探索状态不匹配", route.SummaryZh);

                // A caller explicitly requesting a walking-only route may omit
                // the tracker, and a current tracker restores real discovery.
                var walking = RpgWorld500xFastTravelRoutePlanner.PlanRoute(
                    spec.MapId, Vector2.zero, beacon.Tile, null);
                Assert.Greater(walking.DirectWalkTiles, 0f);
                Assert.IsFalse(walking.RecommendFastTravel);
                var recovered = RpgWorld500xFastTravelRoutePlanner.BuildBeaconNetworkSummary(spec.MapId, current);
                Assert.Greater(recovered.TotalBeaconCount, 1);
                Assert.AreEqual(1, recovered.DiscoveredBeaconCount);
                Assert.IsTrue(RpgWorld500xFastTravelRoutePlanner.TryFindNearestDiscoveredBeacon(
                    spec.MapId, center, current, out var nearest, out distance));
                Assert.AreEqual(beacon.Id, nearest.Id);
                Assert.AreEqual(0f, distance, 0.01f);
                Assert.IsTrue(RpgWorld500xFastTravelRoutePlanner.TryFindNearestUndiscoveredBeacon(
                    spec.MapId, center, current, out var undiscovered, out _));
                Assert.AreNotEqual(beacon.Id, undiscovered.Id);
                Assert.AreEqual(1, current.DiscoveredMarkerCount);
                Assert.AreEqual(0, foreign.DiscoveredMarkerCount);
            }
        }

        [Test]
        public void PlanRoute_FlagsDangerZoneCrossingAlongRecommendedLeg()
        {
            var tracker = new RpgMapExplorationTracker(RpgWorldMapId.Soundwell);
            IReadOnlyList<RpgMapLandmarkMarker> markers = RpgWorldLandmarkCatalog.GetMarkers(RpgWorldMapId.Soundwell);

            RpgMapLandmarkMarker danger = default;
            bool found = false;
            for (int i = 0; i < markers.Count; i++)
            {
                if (markers[i].Category == RpgMapMarkerCategory.DangerZone)
                {
                    danger = markers[i];
                    found = true;
                    break;
                }
            }

            Assert.IsTrue(found, "Soundwell must contain at least one DangerZone marker.");

            // Walk directly across the DangerZone marker (short segment so direct walk is recommended)
            Vector2 start = new Vector2(danger.Tile.x - 10f, danger.Tile.y);
            Vector2Int end = new Vector2Int(danger.Tile.x + 10, danger.Tile.y);
            RpgWorld500xRoutePlan plan = RpgWorld500xFastTravelRoutePlanner.PlanRoute(
                RpgWorldMapId.Soundwell, start, end, tracker);

            Assert.IsFalse(plan.RecommendFastTravel);
            Assert.IsTrue(plan.CrossesDangerZone);
            Assert.IsTrue(plan.SummaryZh.Contains("途经危险区"));
        }

        [Test]
        public void BeaconNetworkSummaryAndNearestQueries_AreReadOnlyHandleInvalidInputAndTrackDiscoveries()
        {
            var tracker = new RpgMapExplorationTracker(RpgWorldMapId.RedSaltHarbor);

            // Invalid enum, null tracker, and non-finite coordinates are rejected safely.
            RpgWorld500xBeaconNetworkSummary invalidSummary =
                RpgWorld500xFastTravelRoutePlanner.BuildBeaconNetworkSummary((RpgWorldMapId)255, tracker);
            Assert.AreEqual(0, invalidSummary.TotalBeaconCount);
            StringAssert.Contains("未知大区", invalidSummary.SummaryZh);

            Assert.IsFalse(RpgWorld500xFastTravelRoutePlanner.TryFindNearestDiscoveredBeacon(
                (RpgWorldMapId)255, Vector2.zero, tracker, out _, out _));
            Assert.IsFalse(RpgWorld500xFastTravelRoutePlanner.TryFindNearestUndiscoveredBeacon(
                RpgWorldMapId.RedSaltHarbor, new Vector2(float.NaN, 0f), tracker, out _, out _));
            Assert.IsFalse(RpgWorld500xFastTravelRoutePlanner.TryFindNearestDiscoveredBeacon(
                RpgWorldMapId.RedSaltHarbor, Vector2.zero, null, out _, out _));

            RpgWorld500xBeaconNetworkSummary before =
                RpgWorld500xFastTravelRoutePlanner.BuildBeaconNetworkSummary(RpgWorldMapId.RedSaltHarbor, tracker);
            Assert.Greater(before.TotalBeaconCount, 1);
            Assert.Greater(before.UndiscoveredBeaconCount, 0);
            Assert.AreEqual(before.TotalBeaconCount - before.DiscoveredBeaconCount, before.UndiscoveredBeaconCount);
            StringAssert.Contains("【传送烽火】", before.SummaryZh);

            Assert.IsTrue(RpgWorld500xFastTravelRoutePlanner.TryFindNearestUndiscoveredBeacon(
                RpgWorldMapId.RedSaltHarbor, new Vector2(1000f, 1000f), tracker,
                out RpgMapLandmarkMarker targetBeacon, out float distBefore));
            Assert.IsTrue(targetBeacon.SupportsFastTravel);
            Assert.GreaterOrEqual(distBefore, 0f);
            Assert.IsFalse(tracker.IsMarkerDiscovered(targetBeacon.Id));

            // Discover targetBeacon -> summary increments and nearest discovered/undiscovered update.
            Assert.IsTrue(tracker.TryDiscoverMarker(targetBeacon.Id));
            RpgWorld500xBeaconNetworkSummary after =
                RpgWorld500xFastTravelRoutePlanner.BuildBeaconNetworkSummary(RpgWorldMapId.RedSaltHarbor, tracker);
            Assert.AreEqual(before.DiscoveredBeaconCount + 1, after.DiscoveredBeaconCount);
            Assert.AreEqual(before.UndiscoveredBeaconCount - 1, after.UndiscoveredBeaconCount);
            Assert.Greater(after.CoverageRatio, before.CoverageRatio);

            Vector2 beaconCenter = new Vector2(targetBeacon.Tile.x + 0.5f, targetBeacon.Tile.y + 0.5f);
            Assert.IsTrue(RpgWorld500xFastTravelRoutePlanner.TryFindNearestDiscoveredBeacon(
                RpgWorldMapId.RedSaltHarbor, beaconCenter, tracker,
                out RpgMapLandmarkMarker nearestDisc, out float discDist));
            Assert.AreEqual(targetBeacon.Id, nearestDisc.Id);
            Assert.AreEqual(0f, discDist, 0.01f);

            if (after.UndiscoveredBeaconCount > 0)
            {
                Assert.IsTrue(RpgWorld500xFastTravelRoutePlanner.TryFindNearestUndiscoveredBeacon(
                    RpgWorldMapId.RedSaltHarbor, beaconCenter, tracker,
                    out RpgMapLandmarkMarker nextUndisc, out _));
                Assert.AreNotEqual(targetBeacon.Id, nextUndisc.Id);
            }
        }
    }
}
